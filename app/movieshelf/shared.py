"""What every list shares from the internet, so a second list never asks TMDB, OMDb, Wikidata or the AI again for a movie
or a person another list already has: data/online.db in the home folder (beside the IMDb data and the posters).

The database is attached to each list's library.db as `sh`. A list pushes what it fetches (save_* call push) and pulls
what other lists fetched before it goes online (the fetch_* jobs call pull), so the per-list tables stay what the rest of
the app reads. The first time a list (or one made by an older version) is seen, everything it holds is copied in (seed).
The Windows app (SharedCache.cs) runs the same SQL on the same file."""
import os
import shutil
import sqlite3

FILE = 'online.db'

SCHEMA = '''
CREATE TABLE IF NOT EXISTS sh.tmdb(tconst INTEGER PRIMARY KEY, tmdb_id INT, plot TEXT, tagline TEXT, orig_lang TEXT, languages TEXT,
    countries TEXT, fa_title TEXT, poster_url TEXT, backdrop_url TEXT, tmdb_cast TEXT, collection TEXT, at TEXT);
CREATE TABLE IF NOT EXISTS sh.scores(tconst INTEGER PRIMARY KEY, rt INT, mc INT, scores_at TEXT, omdb_done INT DEFAULT 0);
CREATE TABLE IF NOT EXISTS sh.persons(nconst INTEGER PRIMARY KEY, tmdb_id INT, data TEXT, photo INT DEFAULT 0, fetched TEXT);
CREATE TABLE IF NOT EXISTS sh.collections(name TEXT PRIMARY KEY, tmdb_id INT, parts TEXT);
CREATE TABLE IF NOT EXISTS sh.ai_text(tconst INTEGER, lang TEXT, title TEXT, plot TEXT, tagline TEXT, made TEXT, PRIMARY KEY(tconst, lang));
CREATE TABLE IF NOT EXISTS sh.seeded(list TEXT PRIMARY KEY, at TEXT);
'''


def _in(col, ids):
    """' AND col IN (1,2,3)' for whole numbers, or '' for everything."""
    if ids is None:
        return ''
    return f' AND {col} IN ({",".join(str(int(i)) for i in ids) or "NULL"})'


# ---------------------------------------------------------------- push: a list's rows into the shared database
# src is 'main' (the open list) or 'src' (another list attached while seeding); ids limit it to the rows just saved.
def push_tmdb(db, ids=None, src='main', keep=False):
    db.execute(f"INSERT OR {'IGNORE' if keep else 'REPLACE'} INTO sh.tmdb SELECT tconst, tmdb_id, plot, tagline, orig_lang, languages, "
               f"countries, fa_title, poster_url, backdrop_url, tmdb_cast, collection, datetime('now') FROM {src}.titles "
               f"WHERE tmdb_done=1{_in('tconst', ids)}")


def push_scores(db, ids=None, src='main'):
    db.execute(f"INSERT INTO sh.scores(tconst, rt, mc, scores_at, omdb_done) SELECT tconst, rt, mc, coalesce(scores_at, ''), "
               f"coalesce(omdb_done, 0) FROM {src}.titles WHERE (scores_at IS NOT NULL OR omdb_done=1){_in('tconst', ids)} "
               "ON CONFLICT(tconst) DO UPDATE SET rt=coalesce(excluded.rt, rt), mc=coalesce(excluded.mc, mc), "
               "scores_at=max(excluded.scores_at, coalesce(scores_at, '')), omdb_done=max(excluded.omdb_done, coalesce(omdb_done, 0))")


def push_persons(db, ids=None, src='main'):
    db.execute(f"INSERT INTO sh.persons(nconst, tmdb_id, data, photo, fetched) SELECT nconst, tmdb_id, data, photo, fetched "
               f"FROM {src}.persons WHERE fetched IS NOT NULL{_in('nconst', ids)} "
               "ON CONFLICT(nconst) DO UPDATE SET tmdb_id=excluded.tmdb_id, data=excluded.data, photo=excluded.photo, "
               "fetched=excluded.fetched WHERE excluded.fetched > coalesce(fetched, '')")


def push_collections(db, names=None, src='main'):
    where = '' if names is None else ' AND name IN (' + ','.join('?' * len(names)) + ')' if names else ' AND 0'
    db.execute(f'INSERT OR REPLACE INTO sh.collections SELECT name, tmdb_id, parts FROM {src}.collections WHERE 1{where}',
               list(names or ()))


def push_ai(db, ids=None, lang=None, src='main'):
    db.execute(f"INSERT INTO sh.ai_text(tconst, lang, title, plot, tagline, made) SELECT tconst, lang, title, plot, tagline, made "
               f"FROM {src}.ai_text WHERE 1{_in('tconst', ids)}{' AND lang=?' if lang else ''} "
               "ON CONFLICT(tconst, lang) DO UPDATE SET title=coalesce(excluded.title, title), "
               "plot=CASE WHEN excluded.plot IS NOT NULL OR excluded.tagline IS NOT NULL THEN excluded.plot ELSE plot END, "
               "tagline=CASE WHEN excluded.plot IS NOT NULL OR excluded.tagline IS NOT NULL THEN excluded.tagline ELSE tagline END, "
               "made=max(coalesce(excluded.made, ''), coalesce(made, ''))", (lang,) if lang else ())


# ---------------------------------------------------------------- pull: what other lists fetched, for this list's titles and people
def pull_tmdb(db):
    return db.execute(
        'UPDATE titles SET tmdb_done=1, tmdb_id=s.tmdb_id, plot=s.plot, tagline=s.tagline, orig_lang=s.orig_lang, languages=s.languages, '
        'countries=s.countries, fa_title=coalesce(s.fa_title, titles.fa_title), poster_url=coalesce(titles.poster_url, s.poster_url), '
        'backdrop_url=s.backdrop_url, tmdb_cast=s.tmdb_cast, collection=s.collection '
        'FROM sh.tmdb s WHERE s.tconst=titles.tconst AND titles.tmdb_done=0').rowcount


def pull_scores(db):
    return db.execute(
        "UPDATE titles SET rt=coalesce(s.rt, titles.rt), mc=coalesce(s.mc, titles.mc), "
        "scores_at=nullif(max(coalesce(titles.scores_at, ''), s.scores_at), ''), omdb_done=max(coalesce(titles.omdb_done, 0), s.omdb_done) "
        "FROM sh.scores s WHERE s.tconst=titles.tconst "
        "AND (s.scores_at > coalesce(titles.scores_at, '') OR s.omdb_done > coalesce(titles.omdb_done, 0))").rowcount


def pull_persons(db, ids=None):
    return db.execute(
        f'INSERT INTO main.persons(nconst, tmdb_id, data, photo, fetched) SELECT nconst, tmdb_id, data, photo, fetched FROM sh.persons '
        f'WHERE nconst IN (SELECT nconst FROM main.people){_in("nconst", ids)} '
        "ON CONFLICT(nconst) DO UPDATE SET tmdb_id=excluded.tmdb_id, data=excluded.data, photo=excluded.photo, fetched=excluded.fetched "
        "WHERE excluded.fetched > coalesce(fetched, '')").rowcount


def pull_collections(db):
    return db.execute('INSERT OR IGNORE INTO main.collections SELECT name, tmdb_id, parts FROM sh.collections '
                      'WHERE name IN (SELECT collection FROM titles WHERE collection IS NOT NULL)').rowcount


def pull_ai(db, ids=None):
    return db.execute(
        f'INSERT INTO main.ai_text(tconst, lang, title, plot, tagline, made) SELECT tconst, lang, title, plot, tagline, made FROM sh.ai_text '
        f'WHERE tconst IN (SELECT tconst FROM titles){_in("tconst", ids)} '
        'ON CONFLICT(tconst, lang) DO UPDATE SET title=coalesce(title, excluded.title), '
        'plot=CASE WHEN plot IS NULL AND tagline IS NULL THEN excluded.plot ELSE plot END, '
        'tagline=CASE WHEN plot IS NULL AND tagline IS NULL THEN excluded.tagline ELSE tagline END').rowcount


PULLS = {'tmdb': pull_tmdb, 'scores': pull_scores, 'persons': pull_persons, 'collections': pull_collections, 'ai': pull_ai}


# ---------------------------------------------------------------- open and seed
def attach(db, home):
    """Attaches data/online.db as sh and makes its tables. Called right after the list's database is opened."""
    db.execute('ATTACH DATABASE ? AS sh', (os.path.join(home, 'data', FILE),))
    db.execute('PRAGMA sh.journal_mode=WAL')
    db.executescript(SCHEMA)


def list_dbs(home):
    """(name, library.db path, people folder) of every list in the home folder; the name is the path from home, with / slashes."""
    from . import lists
    out = []
    for x in lists.load(home)['lists']:
        root = lists.root_of(home, x['id'])
        rel = os.path.relpath(os.path.join(root, 'data', 'library.db'), home).replace('\\', '/')
        out.append((rel, os.path.join(root, 'data', 'library.db'), os.path.join(root, 'data', 'people')))
    return out


def move_photos(src_dir, people_dir):
    """Person photos used to be kept per list: moved into the shared folder (one already there is kept, the copy left)."""
    if os.path.abspath(src_dir) == os.path.abspath(people_dir) or not os.path.isdir(src_dir):
        return
    for f in os.listdir(src_dir):
        dst = os.path.join(people_dir, f)
        if f.endswith('.jpg') and not os.path.exists(dst):
            try:
                shutil.move(os.path.join(src_dir, f), dst)
            except OSError:
                pass


def seed(db, home, this_db, people_dir):
    """Copies in what lists not seen before hold (once per list), so lists made before this version share their data too."""
    done = {r[0] for r in db.execute('SELECT list FROM sh.seeded')}
    for rel, path, photos in list_dbs(home):
        if rel in done or not os.path.exists(path):
            continue
        mine = os.path.abspath(path) == os.path.abspath(this_db)
        if not mine:
            db.execute('ATTACH DATABASE ? AS src', (path,))
        try:
            src = 'main' if mine else 'src'
            have = {r[0] for r in db.execute(f"SELECT name FROM {src}.sqlite_master WHERE type='table'")}
            if 'titles' in have:
                cols = {r[1] for r in db.execute(f'PRAGMA {src}.table_info(titles)')}
                if 'tmdb_done' in cols:
                    push_tmdb(db, src=src, keep=True)
                if {'rt', 'scores_at', 'omdb_done'} <= cols:
                    push_scores(db, src=src)
            if 'persons' in have:
                push_persons(db, src=src)
            if 'collections' in have:
                push_collections(db, src=src)
            if 'ai_text' in have and 'title' in {r[1] for r in db.execute(f'PRAGMA {src}.table_info(ai_text)')}:
                push_ai(db, src=src)
            db.execute("INSERT OR REPLACE INTO sh.seeded(list, at) VALUES (?, datetime('now'))", (rel,))
            db.commit()
        except sqlite3.Error:
            db.rollback()
        finally:
            if not mine:
                db.execute('DETACH DATABASE src')
        move_photos(photos, people_dir)
