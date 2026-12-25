"""Collection database: scan list files, match to IMDb (matcher.py), enrich with cast,
posters, critic scores and (optionally) TMDB data."""
import glob
import json
import re
import os
import shutil
import sqlite3
import threading
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from . import updater
from . import ai, backup, checker, copier, crash, extras, fatitles, fullbackup, imdb_index, issues, online, paths, probe, scores, shared
from .matcher import UNSURE, Matcher, reason
from .parse import parse

SCHEMA = '''
CREATE TABLE IF NOT EXISTS files(
    id INTEGER PRIMARY KEY, raw TEXT UNIQUE, list_file TEXT, present INT DEFAULT 1, added TEXT,
    title TEXT, alt_title TEXT, year INT, resolution TEXT, source TEXT, codec TEXT, bit10 INT, hdr INT,
    audio TEXT, farsi_dubbed INT, dual_audio INT, softsub INT, edition TEXT, grp TEXT,
    tconst INT, conf TEXT, score REAL, manual INT DEFAULT 0, matched INT DEFAULT 0);
CREATE INDEX IF NOT EXISTS files_tconst ON files(tconst);
CREATE TABLE IF NOT EXISTS titles(
    tconst INTEGER PRIMARY KEY, type TEXT, title TEXT, orig TEXT, year INT, endyear INT, runtime INT,
    genres TEXT, rating REAL, votes INT, en_title TEXT, fa_title TEXT, akas TEXT,
    directors TEXT, writers TEXT, cast_ TEXT, crew TEXT, enriched INT DEFAULT 0,
    poster TEXT, poster_url TEXT, poster_tried INT DEFAULT 0,
    plot TEXT, tagline TEXT, countries TEXT, languages TEXT, orig_lang TEXT, tmdb_id INT,
    tmdb_done INT DEFAULT 0, backdrop_url TEXT, tmdb_cast TEXT, collection TEXT, updated TEXT);
CREATE TABLE IF NOT EXISTS user(mkey TEXT PRIMARY KEY, fav INT DEFAULT 0, watched INT DEFAULT 0,
    myrating INT, notes TEXT, updated TEXT);
CREATE TABLE IF NOT EXISTS people(nconst INTEGER PRIMARY KEY, name TEXT);
CREATE TABLE IF NOT EXISTS forced(raw TEXT PRIMARY KEY, tconst INT);
CREATE TABLE IF NOT EXISTS dismissed(ikey TEXT PRIMARY KEY);
CREATE TABLE IF NOT EXISTS views(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT UNIQUE, state TEXT);
CREATE TABLE IF NOT EXISTS wishlist(id INTEGER PRIMARY KEY AUTOINCREMENT, title TEXT, year INT, tconst INT, note TEXT,
    source TEXT, status TEXT DEFAULT 'wanted', added TEXT, UNIQUE(title, year));
CREATE TABLE IF NOT EXISTS fileinfo(path TEXT PRIMARY KEY, raw TEXT, size INT, mtime REAL);
CREATE INDEX IF NOT EXISTS fileinfo_raw ON fileinfo(raw);
CREATE TABLE IF NOT EXISTS collections(name TEXT PRIMARY KEY, tmdb_id INT, parts TEXT);
CREATE TABLE IF NOT EXISTS fa_titles(tconst INTEGER PRIMARY KEY, title TEXT, source TEXT);
CREATE TABLE IF NOT EXISTS persons(nconst INTEGER PRIMARY KEY, tmdb_id INT, data TEXT, photo INT DEFAULT 0, fetched TEXT);
CREATE TABLE IF NOT EXISTS unlisted(path TEXT PRIMARY KEY, raw TEXT, size INT, mtime REAL);
CREATE TABLE IF NOT EXISTS removed(raw TEXT PRIMARY KEY, tconst INT, title TEXT, removed TEXT);
CREATE TABLE IF NOT EXISTS renamed(old TEXT PRIMARY KEY, new TEXT);
CREATE TABLE IF NOT EXISTS novideo(path TEXT PRIMARY KEY, raw TEXT, nfiles INT, size INT, names TEXT);
CREATE TABLE IF NOT EXISTS ai_text(tconst INTEGER, lang TEXT, title TEXT, plot TEXT, tagline TEXT, made TEXT, PRIMARY KEY(tconst, lang));
-- translations sent with a provider's batch API and not collected yet: work = [[request id, 'title' | 'plot', [tconst, ...]], ...]
CREATE TABLE IF NOT EXISTS ai_batch(id TEXT PRIMARY KEY, provider TEXT, model TEXT, lang TEXT, work TEXT, made TEXT,
    state TEXT, done INT DEFAULT 0, total INT DEFAULT 0, note TEXT);
CREATE TABLE IF NOT EXISTS mediainfo(path TEXT PRIMARY KEY, size INT, mtime REAL, ok INT, duration INT, width INT, height INT,
    vcodec TEXT, bitrate INT, audio TEXT, subs TEXT, n_audio INT, n_subs INT);
'''
# columns added after the first release (old databases get them via ALTER TABLE)
NEW_COLUMNS = [('titles', 'rt', 'INT'), ('titles', 'mc', 'INT'), ('titles', 'scores_at', 'TEXT'),
               ('titles', 'omdb_done', 'INT DEFAULT 0'), ('user', 'watched_at', 'TEXT'), ('people', 'birth', 'INT'),
               ('people', 'death', 'INT'), ('people', 'prof', 'TEXT'), ('ai_text', 'title', 'TEXT')]

PARSER_VERSION = 2  # bump when parse.py changes so stored names are re-read
FILE_FIELDS = ['title', 'alt_title', 'year', 'resolution', 'source', 'codec', 'bit10', 'hdr', 'audio',
               'farsi_dubbed', 'dual_audio', 'softsub', 'edition', 'group']


def now():
    return time.strftime('%Y-%m-%d %H:%M:%S')


POSTER_MAX = 15_000_000  # bytes: the biggest poster image accepted by hand


def image_type(data):
    """The media type of a JPEG, PNG, WebP or GIF image from its first bytes, or None for anything else."""
    if data[:3] == b'\xff\xd8\xff':
        return 'image/jpeg'
    if data[:8] == b'\x89PNG\r\n\x1a\n':
        return 'image/png'
    if data[:4] == b'RIFF' and data[8:12] == b'WEBP':
        return 'image/webp'
    if data[:6] in (b'GIF87a', b'GIF89a'):
        return 'image/gif'
    return None


def is_real_video(stem, size):
    """A video that can be the movie itself: not a tiny clip, sample, trailer or extra."""
    return not (size < 30_000_000 or (checker.EXTRA_RE.search(stem) and size < 1_500_000_000))


def folder_contents(d, limit=6):
    """(number of files, total bytes, first few file names) of everything inside a folder."""
    n, total, names = 0, 0, []
    for dp, _, fs in os.walk(d):
        for f in sorted(fs):
            n += 1
            try:
                total += os.path.getsize(os.path.join(dp, f))
            except OSError:
                pass
            if len(names) < limit:
                names.append(os.path.relpath(os.path.join(dp, f), d))
    return n, total, names


LIST_EXT = ('.txt', '.csv', '.tsv')
FOLDER_SRC = '(movie folders)'  # files.list_file of a movie that comes from a movie folder, not from a list


class Cancelled(BaseException):
    """Raised inside a running job when the user presses Stop. A BaseException, so no 'except Exception' swallows it."""


def _move(kind, src, dst):
    """Rename one file or folder without ever overwriting; None, or why it could not be done."""
    try:
        if not (os.path.isdir(src) if kind == 'folder' else os.path.isfile(src)):
            return 'it is not there any more'
        if os.path.exists(dst):
            return 'that name is already taken'
        os.rename(src, dst)
        return None
    except OSError as e:
        return str(e)


class Library:
    def __init__(self, root, shared=None):
        """`root` holds this list's data folder; `shared` is the home folder whose data folder keeps what every list shares
        (the IMDb data, its index and the posters: see lists.py). Without it the list is the home folder itself."""
        self.root = os.path.abspath(root)
        self.data = os.path.join(root, 'data')
        os.makedirs(self.data, exist_ok=True)
        self.shared = os.path.join(os.path.abspath(shared) if shared else self.root, 'data')
        self.imdb_dir = os.path.join(self.shared, 'imdb')
        self.index_path = os.path.join(self.shared, 'imdb_index.db')
        self.poster_dir = os.path.join(self.shared, 'posters')
        os.makedirs(self.poster_dir, exist_ok=True)
        self.home = os.path.dirname(self.shared)
        self.people_dir = os.path.join(self.shared, 'people')  # person photos, shared by every list like the posters
        os.makedirs(self.people_dir, exist_ok=True)
        self.db_path = os.path.join(self.data, 'library.db')
        self.settings_path = os.path.join(self.data, 'settings.json')
        self.lock = threading.RLock()
        self.db = sqlite3.connect(self.db_path, check_same_thread=False)
        self.db.row_factory = sqlite3.Row
        self._ensure_schema()
        self.db.execute('PRAGMA journal_mode=WAL')
        self.job = {'running': False, 'stage': '', 'done': 0, 'total': 0, 'log': [], 'error': None,
                    'stoppable': True, 'stopping': False, 'stopped': False}
        self._stop = threading.Event()  # set by stop_job; progress() and the download workers raise Cancelled
        self.restore_result = None  # what the last full restore did (shown by the Backup window)
        self.issue_rev = 0  # bumped when a problem is ignored or restored
        self.version = 0  # bumped whenever data changes, so the UI knows to reload
        self.queue = []   # jobs asked for while another one was running
        self.matcher = Matcher(self.index_path)
        self._cand_cache = {}  # problem list candidates per (file id, tconst, conf)
        # list check runs beside the main job (read-only), with its own progress
        self.check = {'running': False, 'stage': '', 'done': 0, 'total': 0, 'error': None, 'result': None}
        self.sh = False  # the shared online data (shared.py) is attached
        self._share_open()

    # ---------- online data shared by every list (shared.py) ----------
    def _share_open(self):
        """Attaches data/online.db, copies in lists not seen before and takes what other lists fetched for this one.
        A problem here never stops the library from opening: the list then simply fetches for itself."""
        try:
            with self.lock:
                shared.attach(self.db, self.home)
                self.sh = True
                shared.seed(self.db, self.home, self.db_path, self.people_dir)
        except sqlite3.Error as e:
            self.log(f'The online data of the other lists cannot be read ({e}); this list fetches its own')
            return
        self.share_pull(*shared.PULLS)

    def share_pull(self, *what):
        """Takes what other lists already fetched (what: 'tmdb', 'scores', 'persons', 'collections', 'ai'), before going online."""
        if not self.sh:
            return 0
        n = 0
        with self.lock:
            try:
                for w in what:
                    n += max(shared.PULLS[w](self.db), 0)
                self.db.commit()
            except sqlite3.Error as e:
                self.db.rollback()
                self.log(f'Shared online data not read ({e})')
                return 0
        if n:
            self.version += 1
        return n

    def _share_push(self, fn, *args):
        """Gives what this list just fetched to the other lists. Called inside the save, before its commit; never fails the save."""
        if self.sh:
            try:
                fn(self.db, *args)
            except sqlite3.Error:
                pass

    def share_sync(self):
        """After a full restore: what the backup brought is shared (without replacing newer data), then the rest is taken."""
        if not self.sh:
            return
        with self.lock:
            for fn in (lambda db: shared.push_tmdb(db, keep=True), shared.push_scores, shared.push_persons, shared.push_collections, shared.push_ai):
                self._share_push(fn)
            self.db.commit()
        self.share_pull(*shared.PULLS)

    def close(self):
        """Closes the database when another list is opened. Background threads of this library stop at their next step."""
        self._stop.set()
        try:
            self.db.close()
        except Exception:
            pass

    def _ensure_schema(self):
        """Tables and columns every version needs (also run after a backup from an older version is restored)."""
        self.db.executescript(SCHEMA)
        for table, col, typ in NEW_COLUMNS:
            if col not in {r[1] for r in self.db.execute(f'PRAGMA table_info({table})')}:
                self.db.execute(f'ALTER TABLE {table} ADD COLUMN {col} {typ}')
        self.db.commit()

    # ---------- settings ----------
    def settings(self):
        s = {'list_dir': paths.default_list_dir(), 'tmdb_key': '', 'omdb_key': '',
             'online_posters': True, 'online_fallback': True, 'auto_refresh': True, 'media_dirs': [],
             'probe_media': False, 'ffprobe_path': '', 'people_auto': False, 'people_scope': 'main',
             'rename_pattern': '{title} ({year}) [{res} {src}]',  # = extras.DEFAULT_PATTERN
             # Settings -> AI: provider (anthropic, openai, deepseek, google, ollama or '' for off), its key, model, address, translation language
             'ai_provider': '', 'ai_key': '', 'ai_model': '', 'ai_url': '', 'ai_lang': 'Persian',
             'ai_batch_api': True,  # translate many movies through the provider's batch API when it has one (half price, answers within 24 hours)
             'title_lang': '',  # titles shown in this stored language ('' = the original titles)
             # updates from GitHub (see updater.py) and the first-run intro; the Windows app reads the same keys
             'update_check': True, 'update_auto': False, 'update_last': 0, 'update_latest': '', 'update_url': '', 'update_notes': '',
             'update_applied': '', 'intro_seen': False,
             'imdb_later': False}   # the first-run steps were told not to download the IMDb data yet: updates wait for the Update button
        if os.path.exists(self.settings_path):
            with open(self.settings_path, encoding='utf-8-sig') as f:  # a BOM from an editor or the installer is fine
                s.update(json.load(f))
        return s

    def first_run(self):
        """True until a start was chosen (a backup restored or 'start fresh'): nothing is downloaded or built before that."""
        return not os.path.exists(self.settings_path)

    def imdb_ready(self):
        """The IMDb data is here (downloaded for this list or another one: it is shared)."""
        return os.path.exists(self.index_path) or imdb_index.have_files(self.imdb_dir)

    def net_check(self, tmdb_key='', omdb_key=''):
        """The first-run internet check: can the IMDb data be reached, and do the keys given work?
        {'imdb': bool, 'imdb_error', 'tmdb': True/False/None, 'tmdb_error', 'omdb': ..., 'omdb_error'} (None: no key given)."""
        import urllib.request
        out = {'imdb': False, 'imdb_error': '', 'tmdb': None, 'tmdb_error': '', 'omdb': None, 'omdb_error': ''}
        try:
            req = urllib.request.Request(imdb_index.BASE_URL + 'title.ratings.tsv.gz', method='HEAD', headers={'User-Agent': 'MovieShelf'})
            with urllib.request.urlopen(req, timeout=10) as r:
                out['imdb'] = 200 <= r.status < 400
        except Exception as e:
            out['imdb_error'] = str(getattr(e, 'reason', '') or e)
        if (tmdb_key or '').strip():
            try:
                out['tmdb'] = bool(online.Tmdb(tmdb_key.strip()).check())
            except Exception as e:
                out['tmdb'], out['tmdb_error'] = False, str(e)
        if (omdb_key or '').strip():
            try:
                out['omdb'], out['omdb_error'] = scores.omdb_check(omdb_key.strip())
            except Exception as e:
                out['omdb'], out['omdb_error'] = False, str(e)
        return out

    def start_fresh(self, list_path=None, media_dir=None, download=True, keys=None):
        """First-run choice 'start with the defaults': a movie folder and/or a list file or folder is the source of movies,
        then everything is downloaded and built. One of the two is enough. `download` False (the IMDb data not here yet):
        the library waits for the Update button. `keys`: optional TMDB / OMDb keys from the first-run steps."""
        m = os.path.abspath(str(media_dir).strip().strip('"')) if media_dir and str(media_dir).strip() else None
        lp = str(list_path or '').strip().strip('"')
        if m and not os.path.isdir(m):
            raise ValueError(f'{m} is not a folder.')
        if not m and not lp:
            raise ValueError('Give a movie folder, a list (.txt or .csv), or both: the library is built from them.')
        if lp:
            self.load_list({'path': lp}, 'add', rescan=False)
        later = not download and not self.imdb_ready()
        upd = {'media_dirs': [m] if m else list(self.settings().get('media_dirs') or []), 'imdb_later': later}
        if not later:
            self.download_approved = True  # the first-run step states the size and warns about metered connections
        upd.update({k: str(v).strip() for k, v in (keys or {}).items() if k in ('tmdb_key', 'omdb_key') and str(v or '').strip()})
        self.save_settings(upd)  # also marks the start as chosen
        if later:
            self.log('The IMDb data is not downloaded yet. Press Update when you want to download it and build the library.')
            return False
        return self.start(self.full_update)

    def _list_sources(self, src):
        """[(name, [{'raw', 'tconst'}])] from {'path'}: a list file (.txt .csv .tsv), a folder of such lists, or a folder of
        movies (the names of its video files); or from {'text', 'name'}: a list the page read itself."""
        if src.get('text') is not None:
            name = os.path.basename(str(src.get('name') or 'list.txt'))
            return [(os.path.splitext(name)[0] or 'list', checker.entries_from_text(str(src['text']), name))]
        p = os.path.abspath(str(src.get('path') or '').strip().strip('"'))
        if os.path.isfile(p):
            if not p.lower().endswith(LIST_EXT):
                raise ValueError(f'{p} is not a list. Use a .txt or .csv file, or a folder.')
            return [(os.path.splitext(os.path.basename(p))[0], checker.entries_from_text(checker.read_text(p), p))]
        if os.path.isdir(p):
            files = sorted(f for f in glob.glob(os.path.join(p, '*')) if f.lower().endswith(LIST_EXT) and os.path.isfile(f))
            if files:
                return [(os.path.splitext(os.path.basename(f))[0], checker.entries_from_text(checker.read_text(f), f)) for f in files]
            return [(os.path.basename(p) or 'folder', [e for e in checker.entries_from_folder(p) if not e.get('episode')])]
        raise ValueError(f'{p} was not found.')

    def preview_list(self, src):
        """What loading this list would do, before anything changes: how many names, which ones are repeated inside the list,
        which are already in the library (same name), and which look like a movie the library already has under another
        file name (same title and year)."""
        sources = self._list_sources(src)
        raws, seen, repeated = [], set(), {}
        for _, es in sources:
            for e in es:
                r = (e.get('raw') or '').strip()
                if not r:
                    continue
                if r in seen:
                    repeated[r] = repeated.get(r, 1) + 1
                else:
                    seen.add(r)
                    raws.append(r)
        db = self.reader()
        try:
            mine = {r['raw']: (r['title'], r['year']) for r in db.execute('SELECT raw, title, year FROM files WHERE present=1')}
        finally:
            db.close()
        lower = {k.lower() for k in mine}
        same_name = [r for r in raws if r.lower() in lower]
        movies = {((t or '').lower(), y) for t, y in mine.values() if t}
        other_file = []
        for r in raws:
            if r.lower() in lower:
                continue
            p = parse(r)
            if p.get('title') and (p['title'].lower(), p.get('year')) in movies:
                other_file.append(r)
        if not any(es for _, es in sources):
            raise ValueError('No movie names found there. A list is a .txt file with one name per line, or a .csv with a name, title or IMDb id column.')
        return {'lists': len(sources), 'names': len(raws), 'repeated': list(repeated)[:15], 'repeated_n': len(repeated),
                'existing': same_name[:15], 'existing_n': len(same_name),
                'similar': other_file[:15], 'similar_n': len(other_file), 'new_n': len(raws) - len(same_name)}

    def load_list(self, src, mode='add', rescan=True):
        """The one way to bring a list in ('Load list'). mode 'add': the names join the lists the library already has.
        mode 'new': the lists it has now are put aside (moved to 'previous lists' in the list folder, never deleted) and
        this one replaces them; movies that come from the movie folders stay. Returns {'lists', 'names', 'moved'}."""
        if mode not in ('add', 'new'):
            raise ValueError('Choose whether to add to the current list or start a new one.')
        sources = [(n, [e for e in es if e.get('raw')]) for n, es in self._list_sources(src)]
        sources = [(n, es) for n, es in sources if es]
        if not sources:
            raise ValueError('No movie names found there. A list is a .txt file with one name per line, or a .csv with a name, title or IMDb id column.')
        dest = self.settings()['list_dir']
        os.makedirs(dest, exist_ok=True)
        moved = 0
        if mode == 'new':
            old = glob.glob(os.path.join(dest, '*.txt'))
            if old:
                aside = os.path.join(dest, 'previous lists', time.strftime('%Y-%m-%d %H-%M-%S'))
                os.makedirs(aside, exist_ok=True)
                for f in old:
                    shutil.move(f, os.path.join(aside, os.path.basename(f)))
                moved = len(old)
        have = [{l.strip() for l in checker.read_text(f).splitlines()} for f in glob.glob(os.path.join(dest, '*.txt'))]
        written, names = 0, set()
        for stem, entries in sources:
            raws = list(dict.fromkeys(e['raw'].strip() for e in entries if e['raw'].strip()))
            names.update(raws)
            if any(set(raws) <= h for h in have):
                continue  # every name is already in a list the library reads
            target, n = os.path.join(dest, f'{stem}.txt'), 2
            while os.path.exists(target):
                target, n = os.path.join(dest, f'{stem} ({n}).txt'), n + 1
            with open(target, 'w', encoding='utf-8') as f:
                f.write('\n'.join(raws) + '\n')
            have.append(set(raws))
            written += 1
        with self.lock:
            self.db.executemany('DELETE FROM removed WHERE raw=?', [(r,) for r in names])  # loading a name again undoes its removal
            self.db.executemany('INSERT OR REPLACE INTO forced(raw, tconst) VALUES (?,?)',
                                [(e['raw'].strip(), e['tconst']) for _, es in sources for e in es if e.get('tconst')])
            self.db.commit()
        if rescan:
            self.start(self.rescan, queue=True)
        return {'lists': written, 'names': len(names), 'moved': moved}

    def save_settings(self, upd):
        s = self.settings()
        s.update({k: v for k, v in upd.items() if k in s})
        with open(self.settings_path, 'w', encoding='utf-8') as f:
            json.dump(s, f, indent=2)
        return s

    # ---------- job runner ----------
    def check_stop(self):
        if self._stop.is_set():
            raise Cancelled()

    def stop_job(self):
        """Stop the running job at its next step (a download stops within a second). Queued jobs are dropped.
        A restore cannot be stopped: it replaces the library. Returns True if a stop was asked for."""
        if not self.job['running'] or not self.job.get('stoppable', True):
            return False
        self.queue.clear()
        self._stop.set()
        self.job['stopping'] = True
        self.log('Stopping…')
        return True

    def progress(self, stage, done=0, total=0):
        self.check_stop()
        self.job.update(stage=stage, done=done, total=total)

    def log(self, msg):
        self.job['log'] = (self.job['log'] + [f'{time.strftime("%H:%M:%S")} {msg}'])[-200:]

    def start(self, fn, *args, queue=False):
        if self.job['running']:
            if queue and (fn, args) not in self.queue:  # run it after the current job
                self.queue.append((fn, args))
                self.log('Queued: will run when the current job finishes')
            return False
        self._stop.clear()
        self.job = {'running': True, 'stage': 'Starting', 'done': 0, 'total': 0, 'log': [], 'error': None,
                    'stoppable': fn != self.restore_full_backup, 'stopping': False, 'stopped': False}

        def run():
            try:
                fn(*args)
                self.progress('Finished')
            except Cancelled:
                self.job['stopped'] = True
                self.log('Stopped. What was finished is kept; the next update continues from there.')
            except Exception as e:  # report in UI
                import traceback
                traceback.print_exc()
                if not isinstance(e, (ValueError, OSError)):   # a refused key or an offline network is not a bug; anything else may be
                    crash.record_exception(self.shared, self.app_version)
                self.job['error'] = f'{type(e).__name__}: {e}'
                self.log(f'ERROR {e}')
            finally:
                self.job['running'] = False
                self.version += 1
                if self.queue:
                    nfn, nargs = self.queue.pop(0)
                    self.start(nfn, *nargs)
        threading.Thread(target=run, daemon=True).start()
        return True

    # ---------- large downloads are asked for first: the connection may be metered ----------
    ask_before_download = False  # the running app sets it: the IMDb datasets (about 2 GB) wait for the user's yes
    download_approved = False

    def may_download(self):
        return not self.ask_before_download or self.download_approved

    def needs_download(self):
        """The IMDb datasets are not here, so an update would have to download them."""
        return not imdb_index.have_files(self.imdb_dir)

    # ---------- full update pipeline ----------
    def full_update(self, force_download=False):
        if not force_download and self.settings().get('imdb_later') and not self.imdb_ready():
            self.log('The IMDb data is not downloaded yet. Press Update when you want to download it and build the library.')
            return
        fatitles.apply(self)  # spelling clean-up and the reviewed Persian titles (once per version)
        force_download = force_download and self.may_download()
        if not self.may_download() and self.needs_download() and not os.path.exists(self.index_path):
            self.log('The IMDb data is not on this computer. Press Update and agree to the download (about 2 GB).')
            return
        if self.may_download() and (force_download or self.needs_download()):
            imdb_index.download(self.imdb_dir, self.progress, force=force_download)
            self.log('IMDb datasets downloaded')
        if force_download or not os.path.exists(self.index_path):
            self.log('Building IMDb index (one-time, a few minutes)')
            imdb_index.build_index(self.imdb_dir, self.index_path, self.progress)
            self.matcher.reset()
            self.log('IMDb index built')
            if force_download:
                with self.lock:
                    self.db.execute('UPDATE titles SET enriched=0')
                    self.db.commit()
        elif self.settings().get('auto_refresh') and (imdb_index.file_age_days(self.imdb_dir, 'title.ratings') or 0) > 7:
            try:
                self.refresh_ratings()
            except Exception as e:  # offline: keep going with the ratings we have
                self.log(f'Ratings refresh skipped: {e}')
        self.scan()
        if self.settings().get('media_dirs'):
            self.scan_media()
            if self.settings().get('probe_media') and probe.find_ffprobe(self.settings()):
                self.probe_media()
        self.match_all()
        self.enrich()
        self.fill_people_basics()
        self.share_pull(*shared.PULLS)  # what the other lists already fetched is not asked for again
        self.fetch_posters()
        self.fetch_tmdb()
        self.fetch_scores()
        if self.settings().get('people_auto') and self.settings().get('tmdb_key'):
            self.fetch_people(self.settings().get('people_scope') or 'main')
        self.version += 1
        self.progress('Preparing the problem list')
        with self.lock:
            self.problems()  # warms the candidate cache so the Problems window opens instantly

    def rescan(self):
        """'Check again': read the list files and the movie folders again, match what is new and rebuild the problem
        list. All of it is local and quick. Cast and posters of new titles come afterwards, as a separate job
        (fill_new), so the result does not wait for IMDb's big files or the network."""
        self.scan()
        if self.settings().get('media_dirs'):
            self.scan_media()
        self.match_all()
        self.version += 1
        self.progress('Preparing the problem list')
        with self.lock:
            self.problems()
        self.start(self.fill_new, queue=True)

    def fill_new(self):
        """Cast, crew and posters of titles that were just added. A failure (offline, say) is logged, not fatal."""
        for step in (self.enrich, self.fetch_posters):
            try:
                step()
            except Cancelled:
                raise
            except Exception as e:
                self.log(f'{step.__name__} skipped: {e}')

    # ---------- IMDb ratings refresh (small download, ~8 MB) ----------
    def refresh_ratings(self):
        self.log('Downloading latest IMDb ratings')
        imdb_index.download(self.imdb_dir, self.progress, force=True, names=['title.ratings'])
        self.progress('Updating ratings', 0, 1)
        ratings = imdb_index.read_ratings(self.imdb_dir)
        with self.lock:
            old = {r[0]: (r[1], r[2]) for r in self.db.execute('SELECT tconst, rating, votes FROM titles')}
            upd = [(ratings[t][0], ratings[t][1], now(), t) for t in old if t in ratings and ratings[t] != old[t]]
            self.db.executemany('UPDATE titles SET rating=?, votes=?, updated=? WHERE tconst=?', upd)
            self.db.commit()
        if os.path.exists(self.index_path):  # keep the matching index in step
            ix = sqlite3.connect(self.index_path)
            ix.executemany('UPDATE titles SET rating=?, votes=? WHERE id=?',
                           [(r, v, i) for i, (r, v) in ratings.items()])
            ix.commit()
            ix.close()
        self.version += 1
        self.log(f'IMDb ratings updated: {len(upd)} of your titles changed')

    # ---------- Rotten Tomatoes / Metacritic ----------
    def fetch_scores(self, force=False):
        """Wikidata for everything (refreshed monthly), then OMDb (if a key is set) for titles still missing."""
        self.share_pull('scores')
        q = 'SELECT tconst FROM titles WHERE type IS NOT NULL'
        if not force:
            q += " AND (scores_at IS NULL OR scores_at < datetime('now', '-30 days'))"
        ids = [r[0] for r in self.db.execute(q + ' ORDER BY votes DESC')]
        got = 0
        for n in range(0, len(ids), 250):
            self.progress('Getting Rotten Tomatoes & Metacritic scores (Wikidata)', n, len(ids))
            batch = ids[n:n + 250]
            try:
                res = scores.wikidata_scores(batch)
            except Exception as e:
                self.log(f'Wikidata not reachable ({e}); scores will be retried next update')
                break
            with self.lock:
                self.db.executemany(
                    'UPDATE titles SET rt=coalesce(?, rt), mc=coalesce(?, mc), scores_at=? WHERE tconst=?',
                    [(res.get(t, {}).get('rt'), res.get(t, {}).get('mc'), now(), t) for t in batch])
                self._share_push(shared.push_scores, batch)
                self.db.commit()
            got += len(res)
            self.version += 1
            time.sleep(0.5)
        if ids:
            self.log(f'Critic scores: found for {got} of {len(ids)} titles on Wikidata')
        self.fetch_omdb()

    def fetch_omdb(self):
        key = self.settings().get('omdb_key')
        if not key:
            return
        self.share_pull('scores')
        ids = [r[0] for r in self.db.execute(
            'SELECT tconst FROM titles WHERE type IS NOT NULL AND omdb_done=0 AND (rt IS NULL OR mc IS NULL) '
            'ORDER BY votes DESC')]
        got = 0
        for n, t in enumerate(ids):
            if n % 10 == 0:
                self.progress('Getting missing scores from OMDb', n, len(ids))
            try:
                res = scores.omdb_scores(key, t)
            except scores.LimitReached:
                self.log(f'OMDb daily limit reached after {n} titles; the rest continue on the next update')
                break
            except PermissionError as e:
                self.log(f'OMDb: {e}. Check the key in Settings.')
                break
            except Exception as e:
                self.log(f'OMDb not reachable ({e})')
                break
            with self.lock:
                self.db.execute('UPDATE titles SET rt=coalesce(rt, ?), mc=coalesce(mc, ?), omdb_done=1 WHERE tconst=?',
                                (res.get('rt'), res.get('mc'), t))
                self._share_push(shared.push_scores, [t])
                if n % 20 == 0:
                    self.db.commit()
            got += bool(res)
        self.db.commit()
        self.version += 1
        if ids:
            self.log(f'OMDb added scores for {got} titles')

    # ---------- scan ----------
    def scan(self):
        s = self.settings()
        files = sorted(glob.glob(os.path.join(s['list_dir'], '*.txt')))
        folders_set = any(d for d in s.get('media_dirs') or [])
        if not files and not self.use_folders():
            raise RuntimeError(f'No .txt list found in {s["list_dir"]} and no movie folder can be read. Add a movie folder in '
                               f'Settings → General, or bring a list in with the Load list button.')
        seen = set()
        src_of = {}
        new = 0
        with self.lock:
            existing = {r['raw']: r['id'] for r in self.db.execute('SELECT id, raw FROM files')}
            removed = {r[0] for r in self.db.execute('SELECT raw FROM removed')}  # taken out of the list by the user
            renamed = self._renamed_names()
            for path in files:
                lines = [l.strip() for l in checker.read_text(path).splitlines()]  # UTF-8, UTF-16 (Notepad 'Unicode') or Windows-1256
                for raw in lines:
                    raw = renamed.get(raw, raw)  # renamed by the app: the list file keeps the old name
                    if not raw or raw in seen or raw in removed or checker.is_side_file(raw):
                        continue
                    seen.add(raw)
                    src_of[raw] = os.path.basename(path)
                    if raw in existing:
                        continue
                    p = parse(raw)
                    vals = [p.get(k) for k in FILE_FIELDS]
                    self.db.execute(
                        'INSERT INTO files(raw, list_file, added, title, alt_title, year, resolution, source, codec, '
                        'bit10, hdr, audio, farsi_dubbed, dual_audio, softsub, edition, grp) '
                        'VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)',
                        [raw, os.path.basename(path), now()] + vals)
                    new += 1
            # movies that come from the movie folders are kept or dropped by scan_media, not by the lists
            if folders_set:  # a movie from a movie folder is kept by scan_media, or left alone while the drive is away
                self.db.execute('UPDATE files SET present=0 WHERE list_file IS NOT ?', (FOLDER_SRC,))
            else:
                self.db.execute('UPDATE files SET present=0')
            self.db.executemany('UPDATE files SET present=1, list_file=CASE WHEN list_file=? THEN ? ELSE list_file END WHERE raw=?',
                                [(FOLDER_SRC, src_of[r], r) for r in seen])
            # IMDb choices made in the list check for lines that were just added
            for raw, tc in self.db.execute('SELECT raw, tconst FROM forced').fetchall():
                if raw in seen:
                    self.db.execute('UPDATE files SET tconst=?, conf=?, manual=1, matched=1 WHERE raw=?',
                                    (tc, 'manual' if tc else 'none', raw))
                    self.db.execute('DELETE FROM forced WHERE raw=?', (raw,))
            self.db.commit()
        self._reparse_if_needed()
        gone = self.db.execute('SELECT count(*) FROM files WHERE present=0').fetchone()[0]
        self.log(f'Scanned {len(seen)} entries: {new} new, {gone} no longer in list')

    # ---------- rename on disk ----------
    def _renamed_names(self):
        return dict(self.db.execute('SELECT old, new FROM renamed').fetchall())

    def _rename_journal(self):
        return os.path.join(self.data, 'rename-undo.json')  # the same file and shape as the Windows app

    def can_undo_rename(self):
        return os.path.isfile(self._rename_journal())

    def _save_journal(self, journal):
        with open(self._rename_journal(), 'w', encoding='utf-8') as f:
            json.dump(journal, f)

    def apply_renames(self, rows):
        """Rename the files and folders of a plan on disk. Never overwrites: a taken name, a missing or a locked file is
        reported and left alone. Videos first, then their side files (only if the video worked), then folders, innermost
        first. Every step is written to the journal at once. Returns (done, failed lines)."""
        if self.job['running']:
            raise ValueError('An update is running. Wait for it to finish, then rename.')
        todo = [r for r in rows if not r['same'] and not r['conflict']]
        ordered = ([r for r in todo if r['kind'] == 'file'] + [r for r in todo if r['kind'] == 'side'] +
                   sorted((r for r in todo if r['kind'] == 'folder'), key=lambda r: -len(os.path.normpath(r['path']).split(os.sep))))
        journal, failed, bad = {'Ops': [], 'Names': []}, [], set()
        for r in ordered:
            if r['kind'] == 'side' and (r['k'], r['new_stem']) in bad:
                continue
            why = _move(r['kind'], r['path'], r['target'])
            if why:
                failed.append(f'{r["path"]}: {why}')
                if r['kind'] == 'file':
                    bad.add((r['k'], r['new_stem']))
                continue
            journal['Ops'].append({'Kind': r['kind'], 'From': r['path'], 'To': r['target']})
            self._save_journal(journal)
        if journal['Ops']:
            self._follow_renames(journal['Ops'], journal['Names'])
            self._save_journal(journal)
        return len(journal['Ops']), failed

    def undo_renames(self):
        """Give the last apply's files their old names back, newest first. What cannot go back stays in the journal."""
        if self.job['running']:
            raise ValueError('An update is running. Wait for it to finish, then rename.')
        if not self.can_undo_rename():
            return 0, []
        with open(self._rename_journal(), encoding='utf-8') as f:
            journal = json.load(f)
        back, left, failed = [], [], []
        for op in reversed(journal['Ops']):
            why = _move(op['Kind'], op['To'], op['From'])
            if why:
                failed.append(f'{op["To"]}: {why}')
                left.insert(0, op)
            else:
                back.append({'Kind': op['Kind'], 'From': op['To'], 'To': op['From']})
        if back:
            self._follow_renames(back, None, journal['Names'])
        if left:
            self._save_journal({'Ops': left, 'Names': journal['Names']})
        else:
            os.remove(self._rename_journal())
        return len(back), failed

    def _follow_renames(self, ops, made, revert=None):
        """Move the stored paths to the new places and rename the list entries named after a file or folder. The list
        files are not touched: the 'renamed' table tells a later scan what an old line is called now."""
        def after(path):
            for op in ops:
                src = op['From'].rstrip('\\/')
                if path.lower() == op['From'].lower():
                    path = op['To']
                elif op['Kind'] == 'folder' and path.lower().startswith(src.lower() + os.sep):
                    path = op['To'] + path[len(src):]
            return path

        with self.lock:
            db = self.db
            stored = set()  # files the library had a location for
            for table in ('fileinfo', 'unlisted'):
                for path, raw in db.execute(f'SELECT path, raw FROM {table}').fetchall():
                    now_path = after(path)
                    if now_path == path:
                        continue
                    if table == 'fileinfo':
                        stored.add(path.lower())
                    db.execute(f'UPDATE OR REPLACE {table} SET path=? WHERE path=?', (now_path, path))
                    if table == 'fileinfo':
                        db.execute('UPDATE OR REPLACE mediainfo SET path=? WHERE path=?', (now_path, path))
                        if made is not None:
                            self._rename_entry(path, now_path, raw or '', made)
            if made is not None:  # a chosen folder outside the movie folders: its list entries follow by name
                for op in ops:
                    if op['Kind'] != 'file' or op['From'].lower() in stored:
                        continue
                    names = (os.path.splitext(os.path.basename(op['From']))[0], os.path.basename(os.path.dirname(op['From'])))
                    for name in names:
                        row = db.execute('SELECT raw FROM files WHERE raw=? COLLATE NOCASE', (name,)).fetchone()
                        if row:
                            self._rename_entry(op['From'], after(op['From']), row[0], made)
                            break
            for n in reversed(revert or []):
                db.execute('DELETE FROM renamed WHERE old=?', (n['Old'],))
                if not db.execute('SELECT 1 FROM files WHERE raw=? AND id<>?', (n['Old'], n['Id'])).fetchone():
                    db.execute('UPDATE files SET raw=? WHERE id=?', (n['Old'], n['Id']))
                else:
                    db.execute('UPDATE files SET present=1 WHERE id=?', (n['Id'],))
                db.execute('UPDATE fileinfo SET raw=? WHERE raw=?', (n['Old'], n['New']))
            db.commit()
        self.version += 1

    def _rename_entry(self, old_path, new_path, raw, made):
        def stem(p):
            return os.path.splitext(os.path.basename(p))[0]

        def parent(p):
            return os.path.basename(os.path.dirname(p))

        new = (stem(new_path) if raw.lower() == stem(old_path).lower() else
               parent(new_path) if raw.lower() == parent(old_path).lower() else None) if raw else None
        if new is None or new == raw:
            return
        db = self.db
        row = db.execute('SELECT id FROM files WHERE raw=?', (raw,)).fetchone()
        if row:
            # another entry already has the new name (a second copy): this one steps back, that one holds both files
            if not db.execute('SELECT 1 FROM files WHERE raw=?', (new,)).fetchone():
                db.execute('UPDATE files SET raw=?, matched=1 WHERE id=?', (new, row[0]))
            else:
                db.execute('UPDATE files SET present=0 WHERE id=?', (row[0],))
            made.append({'Old': raw, 'New': new, 'Id': row[0]})
        db.execute('UPDATE OR REPLACE renamed SET new=? WHERE new=?', (new, raw))  # renamed before: the first name leads on
        db.execute('INSERT OR REPLACE INTO renamed(old, new) VALUES (?,?)', (raw, new))
        db.execute('DELETE FROM renamed WHERE old=new')
        db.execute('UPDATE fileinfo SET raw=? WHERE raw=? AND path=?', (new, raw, new_path))

    def use_folders(self):
        """Can the movie folders be read now? They are always a source of movies."""
        return any(d and os.path.isdir(d) for d in self.settings().get('media_dirs') or [])

    def scan_media(self):
        """Find the real video files in the movie folders (settings 'media_dirs'): path and size for every list
        entry, and the videos that are in no list (they become library entries, see _folders_to_library). Read-only."""
        dirs = [d for d in self.settings().get('media_dirs') or [] if d and os.path.isdir(d)]
        if not dirs:  # a drive that is away: the movies from it stay as they are
            self.log('The movie folders cannot be read now (is the drive connected?)')
            return
        wanted = {r['raw'].lower(): r['raw'] for r in self.db.execute('SELECT raw FROM files WHERE present=1')}
        for old, new in self._renamed_names().items():  # a copy that still has the old name belongs to the renamed entry
            if new.lower() in wanted:
                wanted.setdefault(old.lower(), new)
        removed = {r[0].lower() for r in self.db.execute('SELECT raw FROM removed')}
        found, unlisted, n = [], [], 0
        real_raws = set()    # list entries that have a real video file
        real_dirs = set()    # folders that hold a real video, or have one somewhere below
        named_dirs = {}      # folders named like a list entry -> that entry
        for root in dirs:
            rootn = os.path.normpath(root)
            for dirpath, dirnames, names in os.walk(root):
                dirnames[:] = [d for d in dirnames if not d.startswith(('$', '.'))]
                parent = os.path.basename(dirpath)
                dn = os.path.normpath(dirpath)
                if dn != rootn and parent.lower() in wanted:
                    named_dirs[dn] = wanted[parent.lower()]
                for name in names:
                    stem, ext = os.path.splitext(name)
                    if ext.lower() not in checker.VIDEO_EXT:
                        continue
                    n += 1
                    if n % 200 == 0:
                        self.progress(f'Reading movie folders ({n} videos)', n, 0)
                    path = os.path.join(dirpath, name)
                    try:
                        st = os.stat(path)
                    except OSError:
                        continue
                    raw = wanted.get(stem.lower()) or wanted.get(parent.lower())
                    if is_real_video(stem, st.st_size):
                        d = dn
                        while d not in real_dirs:
                            real_dirs.add(d)
                            up = os.path.dirname(d)
                            if d == rootn or up == d:
                                break
                            d = up
                        if raw:
                            real_raws.add(raw)
                    if raw:
                        found.append((path, raw, st.st_size, st.st_mtime))
                        continue
                    if stem.lower() in removed or parent.lower() in removed:
                        continue  # taken out of the list on purpose: not 'on disk but not in your lists'
                    # in no list: skip samples, trailers, extras, episodes and tiny files
                    if st.st_size < 30_000_000 or checker.EPISODE_RE.search(stem) or (
                            checker.EXTRA_RE.search(stem) and st.st_size < 1_500_000_000):
                        continue
                    cand = stem
                    if not checker.YEAR_IN.search(stem) and checker.YEAR_IN.search(parent) and os.path.normpath(dirpath) != os.path.normpath(root):
                        cand = parent  # 'movie.mkv' inside 'Heat (1995) 1080p'
                    unlisted.append((path, cand, st.st_size, st.st_mtime))
        # a folder named like a list entry that holds no real video: only junk (.nfo, .jpg, .url, ...), or empty
        junk = []
        for d, raw in sorted(named_dirs.items()):
            if d in real_dirs or raw in real_raws:
                continue
            cnt, size, sample = folder_contents(d)
            junk.append((d, raw, cnt, size, json.dumps(sample)))
        with self.lock:
            self.db.execute('DELETE FROM novideo')
            self.db.executemany('INSERT OR REPLACE INTO novideo(path, raw, nfiles, size, names) VALUES (?,?,?,?,?)', junk)
            self.db.execute('DELETE FROM fileinfo')
            self.db.executemany('INSERT OR REPLACE INTO fileinfo(path, raw, size, mtime) VALUES (?,?,?,?)', found)
            self.db.execute('DELETE FROM mediainfo WHERE path NOT IN (SELECT path FROM fileinfo)')
            self.db.execute('DELETE FROM unlisted')
            self.db.executemany('INSERT OR REPLACE INTO unlisted(path, raw, size, mtime) VALUES (?,?,?,?)', unlisted)
            self.db.commit()
        taken = self._folders_to_library(found, unlisted)
        with self.lock:  # the movies just taken from the folders: path and size, so Show in folder works at once
            self.db.executemany('INSERT OR REPLACE INTO fileinfo(path, raw, size, mtime) VALUES (?,?,?,?)', unlisted)
            self.db.execute('DELETE FROM mediainfo WHERE path NOT IN (SELECT path FROM fileinfo)')
            self.db.commit()
        self.version += 1
        self.log(f'Movie folders: {len(found)} of {n} videos belong to your list, {len(unlisted) - taken} are in no list, '
                 f'{len(junk)} list folders have no video file' + (f'; {taken} movies taken from the folders themselves' if taken else ''))

    def _folders_to_library(self, found, unlisted):
        """The movie folders are a source of movies: every real video in no list becomes a library entry (list_file
        FOLDER_SRC), and such an entry goes away when its video does. Returns how many entries were added."""
        cands = list(dict.fromkeys(u[1] for u in unlisted))
        keep = set(cands) | {f[1] for f in found}
        added = 0
        with self.lock:
            existing = {r['raw']: r for r in self.db.execute('SELECT id, raw, list_file, present FROM files')}
            for raw in cands:
                if raw in existing:
                    old = existing[raw]
                    if not old['present'] and old['list_file'] != FOLDER_SRC:  # dropped from its list, but the video is here
                        self.db.execute('UPDATE files SET list_file=?, present=1 WHERE id=?', (FOLDER_SRC, old['id']))
                        added += 1
                    continue
                p = parse(raw)
                self.db.execute(
                    'INSERT INTO files(raw, list_file, added, title, alt_title, year, resolution, source, codec, '
                    'bit10, hdr, audio, farsi_dubbed, dual_audio, softsub, edition, grp) '
                    'VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)',
                    [raw, FOLDER_SRC, now()] + [p.get(k) for k in FILE_FIELDS])
                added += 1
            self.db.executemany('UPDATE files SET present=? WHERE id=?',
                                [(1 if r['raw'] in keep else 0, r['id']) for r in existing.values() if r['list_file'] == FOLDER_SRC])
            self.db.execute('DELETE FROM unlisted WHERE raw IN (SELECT raw FROM files WHERE present=1)')
            self.db.commit()
        return added

    def unlisted_items(self):
        db = self.reader()
        try:
            return [dict(r) for r in db.execute('SELECT path, raw, size FROM unlisted ORDER BY raw COLLATE NOCASE')]
        finally:
            db.close()

    def probe_media(self):
        """Read length, picture size, audio languages and subtitles of the files in the movie folders with ffprobe.
        Only new or changed files are read; failures are remembered so they are not retried every time."""
        ff = probe.find_ffprobe(self.settings())
        if not ff:
            raise RuntimeError('ffprobe was not found. Install ffmpeg (winget install Gyan.FFmpeg) or set its path in Settings.')
        todo = self.db.execute('SELECT f.path, f.size, f.mtime FROM fileinfo f LEFT JOIN mediainfo m ON m.path=f.path '
                               'WHERE m.path IS NULL OR m.size IS NOT f.size OR m.mtime IS NOT f.mtime').fetchall()
        self.db.execute('DELETE FROM mediainfo WHERE path NOT IN (SELECT path FROM fileinfo)')
        self.db.commit()

        def one(r):
            self.check_stop()
            return r, probe.probe_file(ff, r['path'])
        done, batch = 0, []
        with ThreadPoolExecutor(4) as ex:
            for r, info in ex.map(one, todo):
                done += 1
                if done % 10 == 0:
                    self.progress('Reading audio and subtitles with ffprobe', done, len(todo))
                i = info or {}
                batch.append((r['path'], r['size'], r['mtime'], 1 if info else 0, i.get('duration'), i.get('width'), i.get('height'),
                              i.get('vcodec'), i.get('bitrate'), json.dumps(i.get('audio') or []), json.dumps(i.get('subs') or []),
                              i.get('n_audio'), i.get('n_subs')))
                if len(batch) >= 100:
                    self._save_probe(batch)
                    batch = []
        self._save_probe(batch)
        self.version += 1
        self.log(f'ffprobe: read {len(todo)} files')

    def _save_probe(self, batch):
        if not batch:
            return
        with self.lock:
            self.db.executemany('INSERT OR REPLACE INTO mediainfo(path, size, mtime, ok, duration, width, height, vcodec, bitrate, '
                                'audio, subs, n_audio, n_subs) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?)', batch)
            self.db.commit()

    def probe_status(self):
        db = self.reader()
        try:
            q = lambda sql: db.execute(sql).fetchone()[0]
            return {'ffprobe': probe.find_ffprobe(self.settings()), 'files': q('SELECT count(*) FROM fileinfo'),
                    'read': q('SELECT count(*) FROM mediainfo WHERE ok=1'), 'failed': q('SELECT count(*) FROM mediainfo WHERE ok=0')}
        finally:
            db.close()

    def _reparse_if_needed(self):
        """Re-parse stored names when the parser improved; changed titles get re-matched."""
        if self.settings().get('parser_version') == PARSER_VERSION:
            return
        changed = 0
        with self.lock:
            for r in self.db.execute('SELECT * FROM files').fetchall():
                p = parse(r['raw'])
                vals = [p.get(k) for k in FILE_FIELDS]
                rematch = not r['manual'] and (p['title'], p['alt_title'], p['year']) != (r['title'], r['alt_title'], r['year'])
                changed += rematch
                self.db.execute(
                    'UPDATE files SET title=?, alt_title=?, year=?, resolution=?, source=?, codec=?, bit10=?, hdr=?, audio=?, '
                    'farsi_dubbed=?, dual_audio=?, softsub=?, edition=?, grp=?' + (', matched=0' if rematch else '') +
                    ' WHERE id=?', vals + [r['id']])
            self.db.commit()
        s = self.settings()
        s['parser_version'] = PARSER_VERSION
        with open(self.settings_path, 'w', encoding='utf-8') as f:
            json.dump(s, f, indent=2)
        self.log(f'Re-read file names with improved parser ({changed} to re-match)')

    # ---------- matching (see matcher.py) ----------
    def match_all(self, only_unmatched=True):
        ix = self.matcher.open()
        rows = self.db.execute('SELECT * FROM files WHERE manual=0' + (' AND matched=0' if only_unmatched else '')).fetchall()
        res = []
        for n, f in enumerate(rows):
            if n % 200 == 0:
                self.progress('Matching titles with IMDb', n, len(rows))
            p = dict(f)
            tc, conf, sc = self.matcher.pick(ix, p)
            res.append((tc, conf, sc, f['id']))
        with self.lock:
            self.db.executemany('UPDATE files SET tconst=?, conf=?, score=?, matched=1 WHERE id=?', res)
            self.db.commit()
        none = [r for r in res if r[0] is None]
        self.log(f'Matched {len(res) - len(none)} of {len(res)} offline')
        if none and self.settings().get('online_fallback'):
            self.online_match([r[3] for r in none])
        self.import_titles(ix)
        ix.close()

    def online_match(self, file_ids):
        found = 0
        for n, fid in enumerate(file_ids):
            self.progress('Searching IMDb online for unmatched titles', n, len(file_ids))
            f = self.db.execute('SELECT * FROM files WHERE id=?', (fid,)).fetchone()
            try:
                best = self.matcher.online_find(f)
            except Exception as e:
                self.log(f'Online search failed: {e}')
                return
            if best:
                found += 1
                with self.lock:
                    self.db.execute("UPDATE files SET tconst=?, conf='online', score=? WHERE id=?",
                                    (best['tconst'], 0, fid))
                    self.db.commit()
        self.log(f'Online search matched {found} of {len(file_ids)} more')

    def import_titles(self, ix, force_ids=None):
        """Copy basic info for matched tconsts from the index into the library."""
        if force_ids:
            ids = list(force_ids)
        else:
            ids = [r[0] for r in self.db.execute(
                'SELECT DISTINCT tconst FROM files WHERE tconst IS NOT NULL AND tconst NOT IN (SELECT tconst FROM titles)')]
        rows = []
        for i in ids:
            r = ix.execute('SELECT * FROM titles WHERE id=?', (i,)).fetchone()
            if not r:
                rows.append((i, None, None, None, None, None, None, None, None, None, None, None, None))
                continue
            akas = ix.execute('SELECT title, region, lang, types FROM akas WHERE id=?', (i,)).fetchall()
            en, fa = self._pick_akas(r, akas)
            alist = sorted({a['title'] for a in akas} - {r['title'], r['orig']})
            rows.append((i, imdb_index.TYPE_NAMES.get(r['type']), r['title'], r['orig'], r['year'], r['endyear'],
                         r['runtime'], r['genres'], r['rating'], r['votes'], en, fa, json.dumps(alist[:25], ensure_ascii=False)))
        with self.lock:
            for row in rows:
                self.db.execute(
                    'INSERT INTO titles(tconst,type,title,orig,year,endyear,runtime,genres,rating,votes,en_title,fa_title,akas,updated) '
                    'VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?) ON CONFLICT(tconst) DO UPDATE SET type=excluded.type, title=excluded.title, '
                    'orig=excluded.orig, year=excluded.year, endyear=excluded.endyear, runtime=excluded.runtime, genres=excluded.genres, '
                    'rating=excluded.rating, votes=excluded.votes, en_title=excluded.en_title, '
                    'fa_title=coalesce(titles.fa_title, excluded.fa_title), akas=excluded.akas, updated=excluded.updated',
                    row + (now(),))
            self.db.commit()

    @staticmethod
    def _pick_akas(r, akas):
        def best(cands):
            cands.sort(key=lambda a: (0 if 'imdbDisplay' in (a['types'] or '') else 1, a['title'] != r['title']))
            return cands[0]['title'] if cands else None
        en = None
        for reg in ('US', 'GB', 'CA', 'AU', 'XWW'):
            # a region also lists what other languages call the film there (the Spanish name in the US): not English
            en = best([a for a in akas if a['region'] == reg and a['lang'] in (None, 'en') and not (a['types'] or '').startswith('working')])
            if en:
                break
        en = en or best([a for a in akas if a['lang'] == 'en']) or r['title']
        fa = best([a for a in akas if a['region'] == 'IR' or a['lang'] == 'fa'])
        return en, fa

    # ---------- cast & crew ----------
    def enrich(self, ids=None):
        if not self.may_download() and self.needs_download():
            return  # the details are read from the datasets
        if ids is None:
            ids = [r[0] for r in self.db.execute('SELECT tconst FROM titles WHERE enriched=0 AND type IS NOT NULL')]
        if not ids:
            return
        self.log(f'Reading cast & crew for {len(ids)} titles')
        credits, names, basics = imdb_index.read_people(self.imdb_dir, ids, self.progress)
        with self.lock:
            self.db.executemany('INSERT OR REPLACE INTO people(nconst, name, birth, death, prof) VALUES (?,?,?,?,?)',
                                [(n, nm, *basics.get(n, (None, None, ''))) for n, nm in names.items()])
            for i, c in credits.items():
                nm = lambda n: names.get(n, f'nm{n:07d}')
                d = json.dumps([[n, nm(n)] for n in c['directors']], ensure_ascii=False)
                w = json.dumps([[n, nm(n)] for n in c['writers']], ensure_ascii=False)
                cast = json.dumps([[n, nm(n), ch] for n, ch in c['cast']], ensure_ascii=False)
                crew = json.dumps([[n, nm(n), job] for n, job in c['crew']], ensure_ascii=False)
                self.db.execute('UPDATE titles SET directors=?, writers=?, cast_=?, crew=?, enriched=1 WHERE tconst=?',
                                (d, w, cast, crew, i))
            self.db.commit()
        self.log('Cast & crew saved')

    def fill_people_basics(self):
        """Birth and death year and professions for people stored before they were kept (one pass over name.basics)."""
        if not os.path.exists(os.path.join(self.imdb_dir, 'name.basics.tsv.gz')):
            return
        ids = [r[0] for r in self.db.execute('SELECT nconst FROM people WHERE prof IS NULL')]
        if not ids:
            return
        self.log(f'Reading birth years and professions for {len(ids)} people')
        basics = imdb_index.read_basics(self.imdb_dir, ids, self.progress)
        with self.lock:
            self.db.executemany('UPDATE people SET birth=?, death=?, prof=? WHERE nconst=?',
                                [(*basics.get(n, (None, None, '')), n) for n in ids])
            self.db.commit()

    # ---------- people profiles ----------
    def _fetch_person(self, tm, nconst):
        """Ask TMDB for one person, keep the photo file and the profile. Returns the cached row (data json, photo flag)."""
        p = tm.person(nconst)
        photo = 0
        if p and p.get('photo_path'):
            data = online.get_bytes(online.TMDB_IMG + 'w342' + p['photo_path'])
            if data:
                with open(self.person_photo_path(nconst), 'wb') as f:
                    f.write(data)
                photo = 1
        data = json.dumps(p, ensure_ascii=False) if p else None
        with self.lock:
            self.db.execute('INSERT OR REPLACE INTO persons(nconst, tmdb_id, data, photo, fetched) VALUES (?,?,?,?,?)',
                            (nconst, p and p['tmdb_id'], data, photo, now()))
            self._share_push(shared.push_persons, [nconst])
            self.db.commit()
        return {'data': data, 'photo': photo}

    def people_to_scan(self, scope):
        """People of the library by scope: 'directors' (directors and writers), 'main' (+ the first five billed actors),
        'all' (everyone with a credit on your movies)."""
        ids = []
        seen = set()
        db = self.reader()
        try:
            for r in db.execute('SELECT directors, writers, cast_, crew FROM titles WHERE tconst IN (SELECT tconst FROM files WHERE present=1)'):
                groups = [json.loads(r['directors'] or '[]'), json.loads(r['writers'] or '[]')]
                if scope in ('main', 'all'):
                    cast = json.loads(r['cast_'] or '[]')
                    groups.append(cast if scope == 'all' else cast[:5])
                if scope == 'all':
                    groups.append(json.loads(r['crew'] or '[]'))
                for g in groups:
                    for p in g:
                        if p[0] not in seen:
                            seen.add(p[0])
                            ids.append(p[0])
            done = {r[0] for r in db.execute('SELECT nconst FROM persons')}
        finally:
            db.close()
        return [i for i in ids if i not in done]

    def fetch_people(self, scope='main'):
        """Job: fetch TMDB profiles and photos for the people of your library, so profile windows open at once. Needs a TMDB key."""
        key = self.settings().get('tmdb_key')
        if not key:
            raise RuntimeError('Add a TMDB key in Settings first.')
        self.share_pull('persons')
        ids = self.people_to_scan(scope)
        if not ids:
            self.log('People: all profiles are already fetched')
            return
        tm = online.Tmdb(key)
        self.log(f'People: fetching {len(ids)} profiles')
        done, errors = [0], [0]

        def one(i):
            self.check_stop()
            try:
                self._fetch_person(tm, i)
            except Exception as e:
                errors[0] += 1
                if errors[0] == 1:
                    self.log(f'TMDB error (people): {e}')
            done[0] += 1
            if done[0] % 10 == 0:
                self.progress('Fetching people profiles from TMDB', done[0], len(ids))
        with ThreadPoolExecutor(24) as ex:  # a person takes two API calls and a photo; Tmdb paces all threads to the 50 a second limit
            list(ex.map(one, ids))
        self.version += 1
        self.log(f'People: {len(ids) - errors[0]} profiles fetched' + (f', {errors[0]} failed' if errors[0] else ''))

    def people_status(self):
        db = self.reader()
        try:
            q = lambda sql: db.execute(sql).fetchone()[0]
            fetched, photos = q('SELECT count(*) FROM persons WHERE data IS NOT NULL'), q('SELECT count(*) FROM persons WHERE photo=1')
        finally:
            db.close()
        s = self.settings()
        return {'tmdb': bool(s.get('tmdb_key')), 'fetched': fetched, 'photos': photos,
                'todo': {sc: len(self.people_to_scan(sc)) for sc in ('directors', 'main', 'all')}}
    def person_photo_path(self, nconst):
        return os.path.join(self.people_dir, f'nm{nconst:07d}.jpg')

    def person_profile(self, nconst, refresh=False):
        """What the profile window shows apart from the person's movies in your library: IMDb facts from the offline data and,
        with a TMDB key, photo, biography, places and the full filmography (fetched once, kept 90 days)."""
        if self.sh and not refresh:
            with self.lock:
                try:
                    shared.pull_persons(self.db, [nconst])
                    self.db.commit()
                except sqlite3.Error:
                    self.db.rollback()
        db = self.reader()
        try:
            base = db.execute('SELECT name, birth, death, prof FROM people WHERE nconst=?', (nconst,)).fetchone()
            cached = db.execute('SELECT data, photo, fetched FROM persons WHERE nconst=?', (nconst,)).fetchone()
        finally:
            db.close()
        key = self.settings().get('tmdb_key')
        out = {'nconst': nconst, 'name': base['name'] if base else None, 'birth': base['birth'] if base else None,
               'death': base['death'] if base else None, 'prof': [p for p in (base['prof'] or '').split(',') if p] if base else [],
               'tmdb': bool(key), 'profile': None, 'photo': False, 'error': None}
        stale = not cached or refresh or (time.time() - time.mktime(time.strptime(cached['fetched'], '%Y-%m-%d %H:%M:%S'))) > 90 * 86400
        if key and stale:
            try:
                cached = self._fetch_person(online.Tmdb(key), nconst)
            except Exception as e:
                out['error'] = f'{type(e).__name__}: {e}'
        if cached and cached['data']:
            out['profile'] = json.loads(cached['data'])
            out['photo'] = bool(cached['photo']) and os.path.exists(self.person_photo_path(nconst))
        return out

    # ---------- posters ----------
    def poster_path(self, tconst):
        return os.path.join(self.poster_dir, f'tt{tconst:07d}.jpg')

    def fetch_posters(self, retry=False):
        s = self.settings()
        if not s.get('online_posters'):
            return
        q = 'SELECT tconst, poster_url FROM titles WHERE poster IS NULL'
        if not retry:
            q += ' AND poster_tried=0'
        ids = self.db.execute(q).fetchall()
        if not ids:
            return
        done = [0]
        ok = [0]

        def one(row):
            self.check_stop()
            i, url = row['tconst'], row['poster_url']
            path = self.poster_path(i)
            try:
                if not url:
                    url = online.imdb_poster_url(i)
                if url:
                    data = online.get_bytes(online.sized_amazon(url, 400))
                    with open(path, 'wb') as f:
                        f.write(data)
                    ok[0] += 1
                    return i, url, os.path.basename(path)
            except Exception:
                pass
            return i, url, None

        results = []
        with ThreadPoolExecutor(10) as ex:
            for r in ex.map(one, ids):
                results.append(r)
                done[0] += 1
                if done[0] % 25 == 0:
                    self.progress(f'Downloading posters ({ok[0]} saved)', done[0], len(ids))
                if len(results) >= 100:
                    self._save_posters(results)
                    results = []
        self._save_posters(results)
        self.log(f'Posters: {ok[0]} downloaded, {len(ids) - ok[0]} not available')

    def _save_posters(self, results):
        with self.lock:
            self.db.executemany('UPDATE titles SET poster_url=coalesce(?, poster_url), poster=?, poster_tried=1 WHERE tconst=?',
                                [(u, p, i) for i, u, p in results])
            self.db.commit()
        self.version += 1

    # ---------- TMDB ----------
    def fetch_tmdb(self, ids=None):
        self.share_pull('tmdb')  # with or without a key: another list may have fetched them
        s = self.settings()
        if not s.get('tmdb_key'):
            return
        tm = online.Tmdb(s['tmdb_key'])
        todo = {r[0] for r in self.db.execute('SELECT tconst FROM titles WHERE tmdb_done=0 AND type IS NOT NULL')}
        ids = sorted(todo) if ids is None else [i for i in ids if i in todo]
        if not ids:
            return
        done = [0]

        def one(i):
            self.check_stop()
            try:
                return i, tm.details(i)
            except Exception as e:
                return i, e

        batch = []
        errors = 0
        with ThreadPoolExecutor(6) as ex:
            for i, d in ex.map(one, ids):
                done[0] += 1
                if done[0] % 20 == 0:
                    self.progress('Fetching plots & details from TMDB', done[0], len(ids))
                if isinstance(d, Exception):
                    errors += 1
                    if errors == 1:
                        self.log(f'TMDB error: {d}')
                    continue
                batch.append((i, d))
                if len(batch) >= 50:
                    self._save_tmdb(batch)
                    batch = []
        self._save_tmdb(batch)
        self.log(f'TMDB details fetched for {len(ids) - errors} titles' + (f' ({errors} errors)' if errors else ''))
        # titles without an IMDb-side poster may have one on TMDB
        self.fetch_posters(retry=True)

    def _save_tmdb(self, batch):
        with self.lock:
            for i, d in batch:
                d = d or {}
                self.db.execute(
                    'UPDATE titles SET tmdb_done=1, tmdb_id=?, plot=?, tagline=?, orig_lang=?, languages=?, countries=?, '
                    'fa_title=coalesce(?, fa_title), poster_url=coalesce(poster_url, ?), backdrop_url=?, tmdb_cast=?, collection=? '
                    'WHERE tconst=?',
                    (d.get('tmdb_id'), d.get('plot'), d.get('tagline'), d.get('orig_lang'),
                     json.dumps(d.get('languages') or [], ensure_ascii=False),
                     json.dumps(d.get('countries') or [], ensure_ascii=False), fatitles.normalize(d.get('fa_title')),
                     d.get('poster_url'), d.get('backdrop_url'),
                     json.dumps(d.get('tmdb_cast') or [], ensure_ascii=False), d.get('collection'), i))
            self._share_push(shared.push_tmdb, [i for i, _ in batch])
            self.db.commit()
        self.version += 1

    # ---------- manual fixes ----------
    def set_match(self, file_id, tconst):
        with self.lock:
            self.db.execute("UPDATE files SET tconst=?, conf=?, manual=1, matched=1 WHERE id=?",
                            (tconst, 'manual' if tconst else 'none', file_id))
            self.db.commit()
        if not tconst:
            self.version += 1
            return
        have = self.db.execute('SELECT enriched FROM titles WHERE tconst=?', (tconst,)).fetchone()
        if have and have[0]:
            self.version += 1
            return
        ix = self.matcher.open()
        self.import_titles(ix, [tconst])
        ix.close()
        self.version += 1
        # people + poster + TMDB in the background
        self.start(lambda: (self.enrich([tconst]), self.fetch_posters(), self.fetch_tmdb([tconst])), queue=True)

    # ---------- updates (GitHub releases) ----------
    app_version = '0'      # run.py sets these from the program folder
    program_dir = None

    def update_info(self, check=False, force=False):
        """What is known about a newer release. check: ask GitHub when the last answer is more than 20 hours old (force: now).
        Without check nothing is downloaded, so the page can ask every few seconds."""
        s = self.settings()
        # not before the first-run steps end: writing settings.json would end the first run behind the user's back
        if (force or (check and s.get('update_check', True) and time.time() - float(s.get('update_last') or 0) > 20 * 3600)) and not self.first_run():
            try:
                rel = updater.latest()
                s = self.save_settings({'update_last': time.time(), 'update_latest': rel['version'], 'update_url': rel['url'],
                                        'update_notes': rel['notes']})
            except updater.UpdateError:
                if force:
                    raise
        latest = s.get('update_latest') or ''
        git = bool(self.program_dir) and updater.is_git(self.program_dir)
        return {'current': self.app_version, 'latest': latest, 'newer': bool(latest) and updater.newer(latest, self.app_version),
                'url': s.get('update_url') or '', 'notes': s.get('update_notes') or '', 'git': git,
                'auto': bool(s.get('update_auto')), 'check': bool(s.get('update_check', True)),
                'applied': s.get('update_applied') or '', 'can_apply': bool(self.program_dir) and not git}

    def update_apply(self):
        """Puts the newest Python release in place of this copy; it runs from the next start."""
        if not self.program_dir:
            raise updater.UpdateError('This copy cannot update itself.')
        v = updater.apply_python(self.program_dir)
        self.save_settings({'update_applied': v})
        self.log(f'MovieShelf {v} is installed; it starts the next time MovieShelf opens')
        return v

    def update_startup(self):
        """At start: check (at most daily) and, when the user chose automatic updates, put a newer version in place quietly."""
        try:
            info = self.update_info(check=True)
            if info['newer'] and info['auto'] and info['can_apply'] and info['applied'] != info['latest']:
                self.update_apply()
        except updater.UpdateError as e:
            print(f'Update skipped: {e}')

    # ---------- AI (Settings -> AI) ----------
    def ai_ready(self):
        s = self.settings()
        p = ai.BY_KEY.get(s.get('ai_provider') or '')
        return bool(p) and (not p[3] or bool(s.get('ai_key'))) and (p[0] not in ai.CUSTOM or bool((s.get('ai_url') or '').strip()))

    def _ai(self):
        s = self.settings()
        return ai.Client(s.get('ai_provider'), s.get('ai_key'), s.get('ai_model'), s.get('ai_url'))

    def ai_test(self, provider, key, model, url):
        """Settings -> AI -> Test: a tiny question with the given choices (not yet saved). (ok, message)."""
        try:
            c = ai.Client(provider, key, model, url)
            a = c.ask('You check that an API connection works.', 'Reply with the single word: OK', 50).strip()
            return (True, f'{c.model}: {a}') if a else (False, 'The model sent an empty answer.')
        except ai.AiError as e:
            return False, str(e)

    def ai_models(self, provider, key, url):
        return ai.Client(provider, key, 'x', url).models()

    def ai_search(self, request):
        db = self.reader()
        try:
            genres = sorted({g for (gs,) in db.execute("SELECT genres FROM titles WHERE genres IS NOT NULL AND genres != ''") for g in gs.split(',')})
        finally:
            db.close()
        return ai.search(self._ai(), request, genres)

    def _lang(self, db, lang):
        """The name a language is stored under, so a new translation finds what an earlier one saved: "persian", "Farsi" or "fa" are
        the "Persian" already in the library (the exact name first, then one with other capitals or another name of the language)."""
        lang = ai.lang_name(lang)
        stored = [l for (l,) in db.execute('SELECT DISTINCT lang FROM ai_text') if l]
        if lang in stored:
            return lang
        key = lang.casefold()
        return next((l for l in stored if ai.lang_name(l).casefold() == key), lang)

    def ai_translate(self, tconst, again=False):
        """{'plot', 'tagline'} in the translation language, from the cache or the AI."""
        db = self.reader()
        try:
            lang = self._lang(db, self.settings().get('ai_lang') or '') or 'Persian'
            if not again and self.sh:
                db.close()
                with self.lock:
                    try:
                        shared.pull_ai(self.db, [tconst])
                        self.db.commit()
                    except sqlite3.Error:
                        self.db.rollback()
                db = self.reader()
            if not again:
                r = db.execute('SELECT plot, tagline FROM ai_text WHERE tconst=? AND lang=? AND (plot IS NOT NULL OR tagline IS NOT NULL)',
                               (tconst, lang)).fetchone()
                if r:
                    return {'plot': r['plot'] or '', 'tagline': r['tagline'] or ''}
            t = db.execute('SELECT plot, tagline FROM titles WHERE tconst=?', (tconst,)).fetchone()
        finally:
            db.close()
        if not t:
            raise ai.AiError('This title is not in the library.')
        if not (t['plot'] or '').strip() and not (t['tagline'] or '').strip():
            raise ai.AiError('This movie has no plot to translate yet (add a TMDB key in Settings → Online data).')
        plot, tag = ai.translate(self._ai(), lang, t['plot'], t['tagline'])
        with self.lock:
            self._save_plots(lang, {tconst: (plot, tag)})
        return {'plot': plot, 'tagline': tag}

    # Stored translations: one row per title and language; the title and the plot are written on their own,
    # so translating one never wipes the other.
    def _save_titles(self, lang, got):
        self.db.executemany('INSERT INTO ai_text(tconst, lang, title, made) VALUES (?,?,?,?) '
                            'ON CONFLICT(tconst, lang) DO UPDATE SET title=excluded.title, made=excluded.made',
                            [(tc, lang, t, now()) for tc, t in got.items()])
        self._share_push(shared.push_ai, list(got), lang)
        self.db.commit()

    def _save_plots(self, lang, got):
        self.db.executemany('INSERT INTO ai_text(tconst, lang, plot, tagline, made) VALUES (?,?,?,?,?) '
                            'ON CONFLICT(tconst, lang) DO UPDATE SET plot=excluded.plot, tagline=excluded.tagline, made=excluded.made',
                            [(tc, lang, p, t, now()) for tc, (p, t) in got.items()])
        self._share_push(shared.push_ai, list(got), lang)
        self.db.commit()

    def ai_texts(self, tconst):
        """{lang: {'title', 'plot', 'tagline'}}: everything stored for one title."""
        db = self.reader()
        try:
            return {r['lang']: {'title': r['title'] or '', 'plot': r['plot'] or '', 'tagline': r['tagline'] or ''}
                    for r in db.execute('SELECT lang, title, plot, tagline FROM ai_text WHERE tconst=? ORDER BY lang', (tconst,))}
        finally:
            db.close()

    def ai_langs(self):
        """[{'lang', 'titles', 'plots'}]: the languages something is stored in, with how many titles and summaries."""
        db = self.reader()
        try:
            return [dict(r) for r in db.execute(
                "SELECT lang, sum(coalesce(title, '') != '') AS titles, sum(coalesce(plot, '') != '' OR coalesce(tagline, '') != '') AS plots "
                'FROM ai_text GROUP BY lang ORDER BY lang')]
        finally:
            db.close()

    def ai_batch_titles(self, scope='all', y1=None, y2=None, keys=()):
        """The tconsts a batch translation is for: every matched movie, a range of years, or the movies the user sees (their keys)."""
        db = self.reader()
        try:
            have = [r[0] for r in db.execute('SELECT DISTINCT f.tconst FROM files f JOIN titles t ON t.tconst = f.tconst '
                                             'WHERE f.present=1 AND f.tconst IS NOT NULL'
                                             + (' AND t.year BETWEEN ? AND ?' if scope == 'years' else '') + ' ORDER BY f.tconst',
                                             (int(y1 or 0), int(y2 or 9999)) if scope == 'years' else ())]
        finally:
            db.close()
        if scope == 'keys':
            want = {int(k[2:]) for k in keys if isinstance(k, str) and re.fullmatch(r'tt\d+', k)}
            have = [tc for tc in have if tc in want]
        return have

    def ai_batch_plan(self, lang, fields, tconsts, again=False):
        """What a batch translation has to do: {'lang' (the name it is stored under), 'work' [(kind, chunk), ...], 'todo' (movies to send),
        'skipped' (movies already translated into that language, left out unless again), 'rows'}. Only what is missing is translated."""
        self.share_pull('ai')  # translations another list already paid for
        db = self.reader()
        try:
            lang = self._lang(db, lang)
            rows = {r['tconst']: r for r in db.execute('SELECT tconst, title, en_title, orig, year, plot, tagline FROM titles')}
            done = {r['tconst']: r for r in db.execute('SELECT tconst, title, plot, tagline FROM ai_text WHERE lang=?', (lang,))}
            waiting = {'title': set(), 'plot': set()}   # sent in a batch that is not back yet: never sent twice
            for (w,) in db.execute('SELECT work FROM ai_batch WHERE lang=?', (lang,)):
                for _, kind, chunk in json.loads(w or '[]'):
                    waiting.setdefault(kind, set()).update(chunk)
        finally:
            db.close()
        want = [tc for tc in dict.fromkeys(tconsts) if tc in rows]
        work, todo = [], set()
        if 'title' in fields:
            t = [tc for tc in want if tc not in waiting['title'] and (again or not (done.get(tc) and ai.is_title_in(lang, done[tc]['title'])))]
            work += [('title', t[i:i + ai.TITLE_CHUNK]) for i in range(0, len(t), ai.TITLE_CHUNK)]
            todo.update(t)
        if 'plot' in fields:
            t = [tc for tc in want if ((rows[tc]['plot'] or '').strip() or (rows[tc]['tagline'] or '').strip()) and tc not in waiting['plot']
                 and (again or not (done.get(tc) and (done[tc]['plot'] or done[tc]['tagline'])))]
            work += [('plot', t[i:i + ai.PLOT_CHUNK]) for i in range(0, len(t), ai.PLOT_CHUNK)]
            todo.update(t)
        wait = {tc for tc in want if any(tc in waiting[k] for k in ('title', 'plot') if k in fields)} - todo
        return {'lang': lang, 'work': work, 'todo': len(todo), 'skipped': len(want) - len(todo) - len(wait), 'waiting': len(wait), 'rows': rows}

    @staticmethod
    def _ai_question(lang, kind, chunk, rows):
        """(system, user, max_tokens) for one chunk of a batch translation."""
        tid = lambda tc: f'tt{tc:07d}'
        if kind == 'title':
            return ai.title_question(lang, [{'id': tid(tc), 'title': rows[tc]['en_title'] or rows[tc]['title'] or '',
                                             'orig': rows[tc]['orig'] or '', 'year': rows[tc]['year']} for tc in chunk])
        return ai.plot_question(lang, [{'id': tid(tc), 'title': rows[tc]['en_title'] or rows[tc]['title'] or '',
                                        'plot': rows[tc]['plot'] or '', 'tagline': rows[tc]['tagline'] or ''} for tc in chunk])

    def _ai_save(self, lang, kind, chunk, answer):
        """Reads one answer and stores it; the number of movies saved."""
        ids = {f'tt{tc:07d}' for tc in chunk}
        got = ai.read_titles(answer, ids) if kind == 'title' else ai.read_plots(answer, ids)
        save = {int(i[2:]): v for i, v in got.items() if kind != 'title' or ai.is_title_in(lang, v)}
        with self.lock:
            (self._save_titles if kind == 'title' else self._save_plots)(lang, save)
        self.version += 1
        return len(save)

    def ai_batch(self, lang, fields, tconsts, again=False, cheap=None):
        """Settings -> AI -> Translate many movies (a job): titles and/or summaries of the given titles into lang, stored for good.
        Only what is not translated yet is sent (unless again). With the provider's batch API (cheap; Anthropic, OpenAI, Google) every
        chunk goes in one batch that the provider answers within 24 hours at half the price, collected by ai_batch_check. Otherwise
        chunks of films per request, saved after each one, so a stopped run keeps its work and the next run continues."""
        if not ai.lang_name(lang):
            raise ai.AiError('Type the language to translate into.')
        client = self._ai()
        plan = self.ai_batch_plan(lang, fields, tconsts, again)
        lang, work, rows = plan['lang'], plan['work'], plan['rows']
        stage = f'AI translation into {lang}'
        total = sum(len(c) for _, c in work)
        if plan['skipped']:
            self.log(f'{stage}: {plan["skipped"]:,} movies already translated, skipped')
        if plan.get('waiting'):
            self.log(f'{stage}: {plan["waiting"]:,} movies are waiting in a batch already, skipped')
        if cheap is None:
            cheap = bool(self.settings().get('ai_batch_api', True))
        if cheap and work and client.can_batch():
            try:
                return self._ai_send_batch(client, lang, work, rows, stage)
            except ai.AiError as e:
                if e.code not in (400, 403, 404, 405, 422):
                    raise
                self.log(f'{stage}: the batch API did not take it ({e}); translating one request at a time instead')
        n = {'title': 0, 'plot': 0}
        fails, count = 0, 0
        self.log(f'{stage}: {total:,} to do')
        for kind, chunk in work:
            self.progress(stage, count, total)
            try:
                n[kind] += self._ai_save(lang, kind, chunk, client.ask(*self._ai_question(lang, kind, chunk, rows)))
                fails = 0
            except ai.AiError as e:
                fails += 1
                self.log(f'{stage}: {len(chunk)} skipped ({e})')
                if fails >= 3:
                    raise ai.AiError(f'The AI failed three times in a row: {e}')
            count += len(chunk)
        self.progress(stage, total, total)
        self.log(f'AI translation: {n["title"]:,} titles and {n["plot"]:,} summaries saved in {lang}')

    # ---------- batch API: sent now, answered by the provider within 24 hours, collected by a check every few minutes ----------
    def _ai_send_batch(self, client, lang, work, rows, stage):
        reqs, meta = [], {}
        for i, (kind, chunk) in enumerate(work):
            cid = f'{kind}-{i:05d}'
            reqs.append((cid, *self._ai_question(lang, kind, chunk, rows)))
            meta[cid] = [cid, kind, chunk]
        self.progress(stage, 0, len(reqs))
        sent = 0
        for group in ai.batch_groups(reqs):
            bid = client.batch_submit(group)
            if not bid:
                raise ai.AiError(f'{client.p[1]} did not say which batch it made.')
            with self.lock:
                self.db.execute('INSERT OR REPLACE INTO ai_batch(id, provider, model, lang, work, made, state, done, total) VALUES (?,?,?,?,?,?,?,?,?)',
                                (bid, client.p[0], client.model, lang, json.dumps([meta[r[0]] for r in group]), now(), 'running', 0, len(group)))
                self.db.commit()
            sent += len(group)
            self.progress(stage, sent, len(reqs))
        movies = len({tc for _, c in work for tc in c})
        self.log(f'{stage}: {movies:,} movies sent to {client.p[1]} as a batch ({len(reqs):,} requests, half the price). '
                 'The answers come within 24 hours, usually much sooner; MovieShelf saves them when they arrive.')
        self.version += 1
        self.ai_watch()

    def ai_batches(self):
        """The batches still waiting: [{'id', 'provider', 'label', 'lang', 'movies', 'done', 'total', 'state', 'made', 'note'}]."""
        db = self.reader()
        try:
            rows = db.execute('SELECT * FROM ai_batch ORDER BY made').fetchall()
        finally:
            db.close()
        out = []
        for r in rows:
            work = json.loads(r['work'] or '[]')
            out.append({'id': r['id'], 'provider': r['provider'], 'label': (ai.BY_KEY.get(r['provider']) or [r['provider']] * 2)[1],
                        'lang': r['lang'], 'movies': len({tc for _, _, c in work for tc in c}), 'done': r['done'] or 0,
                        'total': r['total'] or len(work), 'state': r['state'] or 'running', 'made': r['made'], 'note': r['note'] or ''})
        return out

    def _ai_batch_client(self, provider):
        """The client for a waiting batch: only the provider it was sent to can answer it."""
        s = self.settings()
        if s.get('ai_provider') != provider:
            raise ai.AiError(f'Sent to {(ai.BY_KEY.get(provider) or [provider] * 2)[1]}: choose it again in Settings → AI to collect the answers.')
        return self._ai()

    def ai_batch_check(self):
        """Asks the provider how each waiting batch is doing; a finished one is collected (its answers saved). Returns ai_batches()."""
        db = self.reader()
        try:
            rows = db.execute('SELECT id, provider FROM ai_batch').fetchall()
        finally:
            db.close()
        for r in rows:
            try:
                st = self._ai_batch_client(r['provider']).batch_status(r['id'])
                with self.lock:
                    self.db.execute('UPDATE ai_batch SET state=?, done=?, total=CASE WHEN ?>0 THEN ? ELSE total END, note=? WHERE id=?',
                                    (st['state'], st['done'], st['total'], st['total'], st.get('error') or '', r['id']))
                    self.db.commit()
                if st['state'] == 'ended':
                    self.ai_collect(r['id'])
            except ai.AiError as e:
                with self.lock:
                    self.db.execute('UPDATE ai_batch SET note=? WHERE id=?', (str(e)[:300], r['id']))
                    self.db.commit()
        return self.ai_batches()

    def ai_collect(self, bid):
        """Saves the answers of a finished batch and forgets it. Movies whose answer is missing are translated on the next run."""
        with self.lock:
            r = self.db.execute('SELECT * FROM ai_batch WHERE id=?', (bid,)).fetchone()
        if not r:
            return
        work = json.loads(r['work'] or '[]')
        answers = self._ai_batch_client(r['provider']).batch_results(bid, [w[0] for w in work])
        n, missing = {'title': 0, 'plot': 0}, 0
        for cid, kind, chunk in work:
            try:
                if cid not in answers:
                    raise ai.AiError('no answer')
                n[kind] += self._ai_save(r['lang'], kind, chunk, answers[cid])
            except ai.AiError:
                missing += len(chunk)
        with self.lock:
            self.db.execute('DELETE FROM ai_batch WHERE id=?', (bid,))
            self.db.commit()
        self.version += 1
        self.log(f'AI translation (batch): {n["title"]:,} titles and {n["plot"]:,} summaries saved in {r["lang"]}'
                 + (f'; {missing:,} came back without an answer and are translated on the next run' if missing else ''))

    def ai_batch_cancel(self, bid):
        """Asks the provider to stop a batch; what it already answered is still collected."""
        with self.lock:
            r = self.db.execute('SELECT provider FROM ai_batch WHERE id=?', (bid,)).fetchone()
        if not r:
            return self.ai_batches()
        self._ai_batch_client(r['provider']).batch_cancel(bid)
        with self.lock:
            self.db.execute("UPDATE ai_batch SET state='cancelling' WHERE id=?", (bid,))
            self.db.commit()
        return self.ai_batch_check()

    def ai_watch(self, every=120):
        """While a batch is waiting, check it every few minutes in the background (also after a restart)."""
        if getattr(self, '_ai_watching', False):
            return
        self._ai_watching = True

        def run():
            try:
                while True:
                    time.sleep(every if getattr(self, '_ai_watched', False) else 5)
                    self._ai_watched = True
                    with self.lock:
                        left = self.db.execute('SELECT count(*) FROM ai_batch').fetchone()[0]
                    if not left:
                        return
                    try:
                        self.ai_batch_check()
                    except Exception as e:  # offline or a database being replaced: try again next time
                        print(f'AI batch check skipped: {e}')
            finally:
                self._ai_watching = False
        threading.Thread(target=run, daemon=True).start()

    def ai_image(self, data, name):
        """AI search by picture: Windows OCR reads its text; an AI model that reads pictures names the film(s).
        {'query', 'imdb', 'note', 'ocr'} like ai_search."""
        mt = ai.image_type(name)
        if not mt:
            raise ai.AiError('Choose a picture: JPG, PNG, WebP, GIF or BMP.')
        if not data:
            raise ai.AiError('The picture is empty or could not be read.')
        if len(data) > ai.MAX_IMAGE:
            raise ai.AiError('The picture is too large (8 MB at most).')
        text = ai.ocr(data, os.path.splitext(name)[1].lower())
        s = self.settings()
        if self.ai_ready() and s.get('ai_provider') in ai.VISION:
            db = self.reader()
            try:
                genres = sorted({g for (gs,) in db.execute("SELECT genres FROM titles WHERE genres IS NOT NULL AND genres != ''") for g in gs.split(',')})
            finally:
                db.close()
            return {**ai.search(self._ai(), '', genres, image=(data, mt), ocr=text), 'ocr': text}
        named = self._titles_in(text)
        if named:  # films of the library whose title is written in the picture (a poster, a cover, a photo of a list)
            return {'query': '', 'imdb': named, 'note': f'Films named in the picture: {len(named)}', 'ocr': text}
        words = ai.ocr_words(text)
        if not words:
            raise ai.AiError('No text was found in the picture. Set up an AI model in Settings → AI to recognise posters and scenes.')
        return {'query': words, 'imdb': [], 'note': f'Text read from the picture: {words}', 'ocr': text}

    def _titles_in(self, text):
        """tt ids of the library's movies whose title (any of its names, 4 letters or more) appears as whole words in the text."""
        norm = lambda x: ' '.join(re.findall(r'\w+', (x or '').lower()))
        hay = f' {norm(text)} '
        if len(hay) < 6:
            return []
        db = self.reader()
        try:
            names = db.execute('SELECT DISTINCT t.tconst, t.title, t.en_title, t.orig, t.fa_title FROM titles t '
                               'JOIN files f ON f.tconst = t.tconst WHERE f.present=1 ORDER BY t.tconst').fetchall()
            extra = db.execute("SELECT tconst, title FROM ai_text WHERE coalesce(title, '') != ''").fetchall()
        finally:
            db.close()
        own = {r[0] for r in names}
        found = []
        for tc, *ns in [tuple(r) for r in names] + [(r[0], r[1]) for r in extra if r[0] in own]:
            if tc not in found and any(len(n) >= 4 and f' {n} ' in hay for n in map(norm, ns)):
                found.append(tc)
        return [f'tt{tc:07d}' for tc in found[:40]]

    @staticmethod
    def parse_imdb_id(text):
        """The IMDb number in what the user typed: a link, 'tt0111161' or just '111161'. None when there is none."""
        text = str(text or '').strip()
        m = re.search(r'tt(\d{1,9})', text, re.I) or re.fullmatch(r'(\d{1,9})', text)
        return int(m.group(1)) if m and int(m.group(1)) > 0 else None

    def _resolve_imdb(self, tconst):
        """(title, year) of an IMDb title: from the library, else the offline index, else IMDb's online suggestions."""
        r = self.db.execute('SELECT coalesce(en_title, title), year FROM titles WHERE tconst=? AND title IS NOT NULL', (tconst,)).fetchone()
        if r and r[0]:
            return r[0], r[1]
        if os.path.exists(self.index_path):
            ix = self.matcher.open()
            try:
                r = ix.execute('SELECT title, year FROM titles WHERE id=?', (tconst,)).fetchone()
            finally:
                ix.close()
            if r and r[0]:
                return r[0], r[1]
        try:
            for s in online.imdb_suggest(f'tt{tconst:07d}'):
                if s['tconst'] == tconst and s['title']:
                    return s['title'], s['year']
        except Exception:
            raise ValueError(f'tt{tconst:07d} is not in the offline IMDb index and IMDb could not be reached. Check your internet and try again.')
        return None

    def add_by_imdb(self, tconst):
        """'Add movie': puts one IMDb title in the library by its link or number. Its name goes to added.txt like any
        list name, the IMDb choice is kept as a manual match, and the check that follows fetches details and poster.
        Returns {'tconst', 'raw', 'title', 'year', 'already'}. ValueError when IMDb has no such title."""
        found = self._resolve_imdb(tconst)
        if not found:
            raise ValueError(f'IMDb has no title tt{tconst:07d}. Check the link or number.')
        title, year = found
        name = re.sub(r'[\r\n\t]+', ' ', title).strip()
        raw = f'{name} ({year})' if year else name
        out = {'tconst': tconst, 'raw': raw, 'title': title, 'year': year, 'already': False}
        if self.db.execute('SELECT 1 FROM files WHERE present=1 AND tconst=?', (tconst,)).fetchone():
            return {**out, 'already': True}
        if self.db.execute('SELECT 1 FROM files WHERE present=1 AND raw=?', (raw,)).fetchone():
            raw += f' tt{tconst:07d}'  # another movie already has this exact line: the number keeps them apart
            out['raw'] = raw
        self.add_from_check([{'raw': raw, 'choice': tconst}], update=False)
        self.start(self.rescan, queue=True)
        self.start(lambda: (self.enrich([tconst]), self.fetch_posters(), self.fetch_tmdb([tconst])), queue=True)
        return out

    def revise_movie(self, file_ids, tconst):
        """'Revise': gives every file of a movie another IMDb title and fetches that title's details."""
        for fid in file_ids:
            self.set_match(int(fid), tconst)

    def lookup(self, file_id, query=None):
        f = dict(self.db.execute('SELECT * FROM files WHERE id=?', (file_id,)).fetchone())
        out = []
        seen = set()
        if os.path.exists(self.index_path):
            ix = self.matcher.open()
            p = dict(f)
            if query:
                from .parse import parse as _p
                q = _p(query)
                p['title'], p['alt_title'] = q['title'], q['alt_title']
                p['year'] = q['year'] or None
            for sc, r, how in self.matcher.candidates(ix, p) + self.matcher.fuzzy(ix, p, cutoff=75):
                if r['id'] in seen:
                    continue
                seen.add(r['id'])
                out.append({'tconst': r['id'], 'title': r['title'], 'orig': r['orig'], 'year': r['year'],
                            'type': imdb_index.TYPE_NAMES.get(r['type']), 'votes': r['votes'],
                            'rating': r['rating'], 'how': how})
            ix.close()
        try:
            q = query or (f'{f["title"]} {f["year"]}' if f['year'] else f['title'])
            for r in online.imdb_suggest(q):
                if r['tconst'] not in seen:
                    seen.add(r['tconst'])
                    out.append({'tconst': r['tconst'], 'title': r['title'], 'year': r['year'], 'type': r['kind'],
                                'stars': r['stars'], 'image': r['image'], 'how': 'online'})
        except Exception:
            pass
        return out

    def set_user(self, mkey, data):
        self.set_user_many([mkey], data)

    def set_user_many(self, mkeys, data):
        """Favorite / watched / rating / notes for one or many movies in one transaction.
        Marking a movie watched stamps the date (the Watch next dialog shows the history)."""
        allowed = {k: data[k] for k in ('fav', 'watched', 'myrating', 'notes') if k in data}
        if not allowed or not mkeys:
            return 0
        if 'watched' in allowed:
            allowed['watched_at'] = now() if allowed['watched'] else None
        sets = ', '.join(f'{k}=?' for k in allowed)
        with self.lock:
            for mkey in mkeys:
                self.db.execute('INSERT OR IGNORE INTO user(mkey) VALUES (?)', (mkey,))
                if 'watched' in allowed and allowed['watched']:  # keep the first date when it was already watched
                    self.db.execute('UPDATE user SET watched_at=coalesce(watched_at, ?) WHERE mkey=?', (allowed['watched_at'], mkey))
                    vals = {k: v for k, v in allowed.items() if k != 'watched_at'}
                    self.db.execute(f'UPDATE user SET {", ".join(f"{k}=?" for k in vals)}, updated=? WHERE mkey=?',
                                    list(vals.values()) + [now(), mkey])
                else:
                    self.db.execute(f'UPDATE user SET {sets}, updated=? WHERE mkey=?', list(allowed.values()) + [now(), mkey])
            self.db.commit()
        self.version += 1
        return len(mkeys)

    def accept(self, file_id):
        """'This match is right': keep the current IMDb id as a manual match."""
        with self.lock:
            self.db.execute("UPDATE files SET conf='manual', manual=1 WHERE id=? AND tconst IS NOT NULL", (file_id,))
            self.db.commit()
        self.version += 1

    # ---------- remove from the list ----------
    def remove_from_list(self, file_ids):
        """Take entries out of the library: they are hidden and every later scan skips them. The user's list files
        are not touched, and Settings -> Maintenance can bring an entry back. Returns how many were removed."""
        ids = sorted({int(i) for i in file_ids or []})
        if not ids:
            return 0
        q = ','.join('?' * len(ids))
        with self.lock:
            rows = self.db.execute(
                f'SELECT f.raw, f.tconst, coalesce(t.title, f.title, f.raw) AS name FROM files f '
                f'LEFT JOIN titles t ON t.tconst=f.tconst WHERE f.id IN ({q}) AND f.present=1', ids).fetchall()
            self.db.executemany('INSERT OR REPLACE INTO removed(raw, tconst, title, removed) VALUES (?,?,?,?)',
                                [(r['raw'], r['tconst'], r['name'], now()) for r in rows])
            self.db.execute(f'UPDATE files SET present=0 WHERE id IN ({q})', ids)
            self.db.commit()
        self.version += 1
        self.log(f'Removed {len(rows)} entries from the list')
        return len(rows)

    def removed_items(self):
        db = self.reader()
        try:
            return [dict(r) for r in db.execute('SELECT raw, tconst, title, removed FROM removed ORDER BY removed DESC, raw')]
        finally:
            db.close()

    def restore_removed(self, raws):
        raws = [str(r) for r in raws or []]
        if not raws:
            return 0
        q = ','.join('?' * len(raws))
        with self.lock:
            self.db.execute(f'DELETE FROM removed WHERE raw IN ({q})', raws)
            # the next scan drops it again if its line is no longer in a list file
            n = self.db.execute(f'UPDATE files SET present=1 WHERE raw IN ({q})', raws).rowcount
            self.db.commit()
        self.version += 1
        return n

    # ---------- posters added by hand ----------
    @staticmethod
    def poster_bytes(source):
        """Image bytes from what the user gave: a web address or the path of an image file on this PC."""
        src = str(source or '').strip().strip('"')
        if not src:
            raise ValueError('Choose an image file, or paste a web address or a file path.')
        if src.lower().startswith(('http://', 'https://')):
            try:
                data = online.get_bytes(src)
            except Exception as e:
                raise ValueError(f'The address could not be opened: {e}')
        else:
            if src.lower().startswith('file:///'):
                src = src[8:].replace('/', os.sep)
            if not os.path.isfile(src):
                raise ValueError('That is not a web address (http...) or a file on this PC.')
            if os.path.getsize(src) > POSTER_MAX:
                raise ValueError('The image is larger than 15 MB.')
            with open(src, 'rb') as f:
                data = f.read()
        if not image_type(data):
            raise ValueError('That is not an image (JPEG, PNG, WebP or GIF). For a web picture, copy the image address, not the page address.')
        return data

    def set_poster(self, tconst, data):
        """Use these image bytes as the poster of a movie. A later poster download never replaces it."""
        if not self.db.execute('SELECT 1 FROM titles WHERE tconst=?', (tconst,)).fetchone():
            raise ValueError('This movie has no IMDb match yet, so it cannot have a poster.')
        if not data:
            raise ValueError('The image is empty.')
        if len(data) > POSTER_MAX:
            raise ValueError('The image is larger than 15 MB.')
        if not image_type(data):
            raise ValueError('That is not an image (JPEG, PNG, WebP or GIF).')
        path = self.poster_path(tconst)
        with open(path + '.tmp', 'wb') as f:
            f.write(data)
        os.replace(path + '.tmp', path)
        with self.lock:
            self.db.execute('UPDATE titles SET poster=?, poster_tried=1 WHERE tconst=?', (os.path.basename(path), tconst))
            self.db.commit()
        self.version += 1

    def clear_poster(self, tconst):
        """Remove the poster of a movie (it is fetched again only by 'Retry missing posters')."""
        try:
            os.remove(self.poster_path(tconst))
        except OSError:
            pass
        with self.lock:
            self.db.execute('UPDATE titles SET poster=NULL, poster_tried=1 WHERE tconst=?', (tconst,))
            self.db.commit()
        self.version += 1

    # ---------- problem list ----------
    def problems(self, db=None):
        """Unsure matches with their other candidates. Pass a reader() connection to read without the lock (it is closed here)."""
        own = db is not None
        db = db or self.db
        ix = self.matcher.open() if os.path.exists(self.index_path) else None
        titles = {r['tconst']: r for r in db.execute('SELECT tconst, title, year, votes, rating, type FROM titles')}
        out = []
        where = {}  # list entry -> the places of its video files, for "Show in folder"
        for r in db.execute('SELECT raw, path FROM fileinfo ORDER BY path'):
            where.setdefault(r['raw'], []).append(r['path'])
        q = ','.join('?' * len(UNSURE))
        files = db.execute(f'SELECT * FROM files WHERE present=1 AND manual=0 AND conf IN ({q}) ORDER BY title', UNSURE).fetchall()
        if ix:  # the spelling search reads one bucket of IMDb names per year: load the ones still needed all at once first
            self.matcher.prefetch_fuzzy(y + d for f in files if f['year'] and f['conf'] in ('none', 'fuzzy')
                                        and (f['id'], f['tconst'], f['conf']) not in self._cand_cache for y in (f['year'],) for d in (0, -1, 1))
        for f in files:
            t = titles.get(f['tconst'])
            cur = {'tconst': f['tconst'], 'title': t['title'], 'year': t['year'], 'votes': t['votes'],
                   'rating': t['rating'], 'type': t['type']} if t else None
            ck = (f['id'], f['tconst'], f['conf'])
            if ck not in self._cand_cache and ix:
                self._cand_cache[ck] = self.matcher.all_cands(ix, dict(f), [f['tconst']])
            out.append({'id': f['id'], 'raw': f['raw'], 'title': f['title'], 'alt': f['alt_title'], 'year': f['year'],
                        'conf': f['conf'], 'reason': reason(f['conf'], f['year'], t['year'] if t else None),
                        'current': cur, 'cands': self._cand_cache.get(ck, []), 'paths': where.get(f['raw'], [])})
        if ix:
            ix.close()
        if own:
            db.close()
        order = {c: i for i, c in enumerate(['none', 'review', 'fuzzy', 'noyear', 'online'])}
        out.sort(key=lambda x: order.get(x['conf'], 9))
        return out

    def issues(self):
        """Duplicates, low quality and other library problems (see issues.py)."""
        db = self.reader()
        try:
            return issues.build(self, db)
        finally:
            db.close()

    def dismiss(self, ikey, undo=False):
        self.issue_rev += 1
        with self.lock:
            if undo:
                self.db.execute('DELETE FROM dismissed WHERE ikey=?', (ikey,))
            else:
                self.db.execute('INSERT OR IGNORE INTO dismissed(ikey) VALUES (?)', (ikey,))
            self.db.commit()

    # ---------- saved views, wishlist, backup ----------
    def list_views(self):
        return [{'id': r['id'], 'name': r['name'], 'state': json.loads(r['state'] or '{}')}
                for r in self.reader().execute('SELECT * FROM views ORDER BY name COLLATE NOCASE')]

    def save_view(self, name, state):
        name = (name or '').strip()[:60]
        if not name:
            raise ValueError('Give the view a name.')
        with self.lock:
            self.db.execute('INSERT OR REPLACE INTO views(name, state) VALUES (?,?)', (name, json.dumps(state)))
            self.db.commit()

    def delete_view(self, vid):
        with self.lock:
            self.db.execute('DELETE FROM views WHERE id=?', (vid,))
            self.db.commit()

    def wishlist_items(self):
        return [dict(r) for r in self.reader().execute('SELECT * FROM wishlist ORDER BY status DESC, id DESC')]

    def wish_add(self, items):
        """items: [{title, year, tconst, note, source}]. Returns how many were new."""
        added = 0
        with self.lock:
            for it in items:
                title = (it.get('title') or '').strip()
                if not title:
                    continue
                cur = self.db.execute('INSERT OR IGNORE INTO wishlist(title, year, tconst, note, source, added) VALUES (?,?,?,?,?,?)',
                                      (title, it.get('year'), it.get('tconst'), it.get('note'), it.get('source'), now()))
                added += cur.rowcount
            self.db.commit()
        return added

    def wish_set(self, wid, status=None, delete=False):
        with self.lock:
            if delete:
                self.db.execute('DELETE FROM wishlist WHERE id=?', (wid,))
            elif status in ('wanted', 'found'):
                self.db.execute('UPDATE wishlist SET status=? WHERE id=?', (status, wid))
            self.db.commit()

    def collections(self):
        db = self.reader()
        try:
            return extras.collections_view(db)
        finally:
            db.close()

    def save_full_backup(self, path, opts):
        return fullbackup.save_full(self, path, opts)

    def restore_full_backup(self, path, opts):
        self.restore_result = fullbackup.restore_full(self, path, opts)

    def set_fa_title(self, tconst, title):
        """Your own Persian title for a movie. None removes your edit (the TMDB title shows again); '' hides the Persian title."""
        with self.lock:
            if title is None:
                self.db.execute('DELETE FROM fa_titles WHERE tconst=?', (tconst,))
            else:
                self.db.execute("INSERT OR REPLACE INTO fa_titles(tconst, title, source) VALUES (?,?,'user')", (tconst, fatitles.normalize(title) or ''))
            self.db.commit()
        self.version += 1

    def make_backup(self):
        return backup.snapshot(self)

    def restore_backup(self, data=None, name=None):
        return backup.restore(self, backup.load(self, name) if name else data)

    # ---------- list check: compare another list / folder with the library ----------
    # ---------- copy movie files to another folder ----------
    def copy_sources(self, keys):
        """(title, [video paths]) for each chosen movie, in the order given."""
        db = self.reader()
        try:
            by = {m['k']: m for m in self.movies(db)}
        finally:
            db.close()
        out = []
        for k in keys:
            m = by.get(k)
            if m:
                out.append((m.get('title') or m.get('ptitle') or k, [p for f in m['files'] for p in f.get('paths') or []]))
        return out

    def copy_plan(self, keys, dest):
        movies = self.copy_sources(keys)
        err = copier.check_dest(dest, movies)
        if err:
            return {'error': err}
        p = copier.plan(movies, dest, self.settings().get('media_dirs') or [])
        return {'files': len(p['files']), 'bytes': p['bytes'], 'skip': p['skip'], 'skip_bytes': p['skip_bytes'],
                'missing': p['missing'], 'free': p['free'], 'movies': len(movies)}

    def copy_files(self, keys, dest):
        movies = self.copy_sources(keys)
        err = copier.check_dest(dest, movies)
        if err:
            raise ValueError(err)
        os.makedirs(dest, exist_ok=True)
        self.log(f'Copying the files of {len(movies)} movies to {dest}')
        copied, skipped, failed = copier.copy(movies, dest, self.settings().get('media_dirs') or [], self.progress, self.log)
        self.log(f'Copied {copied} files' + (f', skipped {skipped} already there' if skipped else '')
                 + (f', {len(failed)} could not be copied' if failed else ''))
        if failed:
            raise OSError(f'{len(failed)} files could not be copied. The first: {failed[0]}')

    def start_check(self, src):
        if self.check['running']:
            return False
        if not os.path.exists(self.index_path):
            raise RuntimeError('The IMDb index is not built yet. Run Setup.bat or wait for the first update.')
        self.check = {'running': True, 'stage': 'Reading list', 'done': 0, 'total': 0, 'error': None, 'result': None}

        def run():
            try:
                self.check['result'] = checker.check_list(self, src, self._check_progress)
            except Exception as e:
                import traceback
                traceback.print_exc()
                self.check['error'] = f'{type(e).__name__}: {e}'
            finally:
                self.check['running'] = False
        threading.Thread(target=run, daemon=True).start()
        return True

    def _check_progress(self, stage, done=0, total=0):
        self.check.update(stage=stage, done=done, total=total)

    def add_from_check(self, items, update=True):
        """Append chosen names to '<list folder>/added.txt' and update the library.
        items: [{'raw': ..., 'choice': tconst or None}]; 'choice' is present only when the user
        picked the movie (None = 'not on IMDb')."""
        s = self.settings()
        have = {r[0] for r in self.db.execute('SELECT raw FROM files WHERE present=1')}
        new = [it for it in items if it.get('raw') and it['raw'].strip() not in have]
        if not new:
            return 0
        with self.lock:  # adding a name again undoes its removal
            self.db.executemany('DELETE FROM removed WHERE raw=?', [(it['raw'].strip(),) for it in new])
            self.db.commit()
        os.makedirs(s['list_dir'], exist_ok=True)
        path = os.path.join(s['list_dir'], 'added.txt')
        needs_nl = os.path.exists(path) and os.path.getsize(path) > 0 and not open(path, 'rb').read().endswith(b'\n')
        with open(path, 'a', encoding='utf-8') as f:
            if needs_nl:
                f.write('\n')
            for it in new:
                f.write(it['raw'].strip() + '\n')
        with self.lock:
            self.db.executemany('INSERT OR REPLACE INTO forced(raw, tconst) VALUES (?,?)',
                                [(it['raw'].strip(), int(it['choice']) if it['choice'] else None)
                                 for it in new if 'choice' in it])
            self.db.commit()
        if update:
            self.start(self.full_update, queue=True)
        return len(new)

    # ---------- export for UI ----------
    def reader(self):
        """A separate read-only connection: WAL lets it read while a job writes, so the UI never waits for the lock."""
        db = sqlite3.connect(f'file:{self.db_path}?mode=ro', uri=True)
        db.row_factory = sqlite3.Row
        return db

    def movies(self, db=None):
        """One entry per movie (files grouped by IMDb id); unmatched files stand alone.
        Pass a reader() connection to read while an update holds the lock."""
        db = db or self.db
        users = {r['mkey']: dict(r) for r in db.execute('SELECT * FROM user')}
        titles = {r['tconst']: r for r in db.execute('SELECT * FROM titles')}
        groups = {}
        order = []
        for f in db.execute('SELECT * FROM files WHERE present=1 ORDER BY id'):
            mk = f'tt{f["tconst"]:07d}' if f['tconst'] else f'f{f["id"]}'
            if mk not in groups:
                groups[mk] = []
                order.append(mk)
            groups[mk].append(f)
        fa = {r['tconst']: r['title'] for r in db.execute('SELECT tconst, title FROM fa_titles')}  # reviewed and edited Persian titles win
        trt = {}
        for r in db.execute("SELECT tconst, lang, title FROM ai_text WHERE coalesce(title, '') != ''"):
            trt.setdefault(r['tconst'], {})[r['lang']] = r['title']
        info = {}
        for r in db.execute('SELECT raw, path, size FROM fileinfo ORDER BY path'):
            info.setdefault(r['raw'], []).append((r['path'], r['size']))
        media = {r['path']: r for r in db.execute('SELECT * FROM mediainfo WHERE ok=1')}
        res_rank = {'2160p': 5, '1080p': 4, '720p': 3, '576p': 2, '480p': 1, 'SD': 1}
        out = []
        for mk in order:
            fs = groups[mk]
            f0 = fs[0]
            t = titles.get(f0['tconst']) if f0['tconst'] else None
            files = [{'id': f['id'], 'raw': f['raw'], 'res': f['resolution'], 'src': f['source'], 'codec': f['codec'],
                      'b10': f['bit10'], 'hdr': f['hdr'], 'audio': f['audio'], 'fa': f['farsi_dubbed'],
                      'dual': f['dual_audio'], 'sub': f['softsub'], 'ed': f['edition'], 'grp': f['grp'],
                      'conf': f['conf'], 'list': f['list_file'],
                      'size': max((x[1] for x in info.get(f['raw'], [])), default=None),
                      'paths': [x[0] for x in info.get(f['raw'], [])],
                      **self._media_fields(media, [x[0] for x in info.get(f['raw'], [])])} for f in fs]
            best = max((f['resolution'] for f in fs), key=lambda r: res_rank.get(r, 0))
            confs = [f['conf'] for f in fs]
            conf = 'manual' if 'manual' in confs else min(confs, key=lambda c: ['exact', 'good', 'noyear', 'online', 'review', 'fuzzy', 'none'].index(c) if c in ['exact', 'good', 'noyear', 'online', 'review', 'fuzzy', 'none'] else 9)
            m = {'k': mk, 'files': files, 'res': best, 'conf': conf, 'ptitle': f0['title'], 'palt': f0['alt_title'],
                 'pyear': f0['year']}
            if t:
                j = lambda v: json.loads(v) if v else []
                m.update({
                    'tt': mk, 'type': t['type'], 'title': t['title'] or f0['title'], 'orig': t['orig'],
                    'en': t['en_title'], 'fa_t': (fa.get(t['tconst'], t['fa_title']) or None), 'year': t['year'] or f0['year'], 'endyear': t['endyear'],
                    'runtime': t['runtime'], 'genres': (t['genres'] or '').split(',') if t['genres'] else [],
                    'rating': t['rating'], 'votes': t['votes'], 'akas': j(t['akas']),
                    'dir': j(t['directors']), 'wri': j(t['writers']), 'cast': j(t['cast_']), 'crew': j(t['crew']),
                    'poster': bool(t['poster']), 'plot': t['plot'], 'tagline': t['tagline'],
                    'countries': j(t['countries']), 'langs': j(t['languages']), 'olang': t['orig_lang'],
                    'backdrop': t['backdrop_url'], 'tcast': j(t['tmdb_cast']), 'coll': t['collection'],
                    'rt': t['rt'], 'mc': t['mc'],
                })
                if t['tconst'] in trt:
                    m['trt'] = trt[t['tconst']]
            else:
                m.update({'title': f0['title'] or f0['raw'], 'year': f0['year'], 'genres': []})
            u = users.get(mk)
            if u:
                m.update({'fav': u['fav'], 'watched': u['watched'], 'myrating': u['myrating'], 'notes': u['notes'],
                          'watched_at': u['watched_at']})
            out.append(m)
        return out

    @staticmethod
    def _media_fields(media, paths):
        """ffprobe facts for the first scanned path of a file (empty when it was not read)."""
        m = next((media[p] for p in paths if p in media), None)
        if not m:
            return {}
        return {'dur': m['duration'], 'w': m['width'], 'h': m['height'], 'vc': m['vcodec'], 'br': m['bitrate'],
                'alang': json.loads(m['audio'] or '[]'), 'slang': json.loads(m['subs'] or '[]')}

    def stats(self):
        q = lambda s: self.db.execute(s).fetchone()[0]
        return {
            'files': q('SELECT count(*) FROM files WHERE present=1'),
            'matched': q('SELECT count(*) FROM files WHERE present=1 AND tconst IS NOT NULL'),
            'titles': q('SELECT count(DISTINCT tconst) FROM files WHERE present=1 AND tconst IS NOT NULL'),
            'posters': q('SELECT count(*) FROM titles WHERE poster IS NOT NULL'),
            'enriched': q('SELECT count(*) FROM titles WHERE enriched=1'),
            'tmdb': q('SELECT count(*) FROM titles WHERE tmdb_done=1 AND tmdb_id IS NOT NULL'),
            'scores': q('SELECT count(*) FROM titles WHERE rt IS NOT NULL OR mc IS NOT NULL'),
            'problems': q("SELECT count(*) FROM files WHERE present=1 AND manual=0 AND conf IN ('review','fuzzy','online','noyear','none')"),
            'duplicates': issues.open_duplicates(self),
            'novideo': issues.open_novideo(self),
            'wishlist': q("SELECT count(*) FROM wishlist WHERE status='wanted'"),
            'unlisted': q('SELECT count(*) FROM unlisted'),
            'ratings_age': imdb_index.file_age_days(self.imdb_dir, 'title.ratings'),
            'index': os.path.exists(self.index_path),
            'datasets': imdb_index.have_files(self.imdb_dir),
            'imdb_dir': self.imdb_dir,
        }
