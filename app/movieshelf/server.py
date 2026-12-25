"""Local HTTP API + static UI. Bound to 127.0.0.1 only."""
import base64
import csv
import io
import json
import mimetypes
import os
import re
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs

from . import ai, backup, crash, exporter, extras, fullbackup, lists
from .library import Library, image_type


class LibHolder:
    """The open list's library. Switching lists points it at another library; the handlers keep using it as the library."""

    def __init__(self, lib, home):
        object.__setattr__(self, '_lib', lib)
        object.__setattr__(self, 'home', home)

    def __getattr__(self, k):
        return getattr(object.__getattribute__(self, '_lib'), k)

    def __setattr__(self, k, v):
        setattr(object.__getattribute__(self, '_lib'), k, v)


def make_handler(lib: Library, web_dir):
    cache = {'version': -1, 'body': None}
    home = getattr(lib, 'home', None) or os.path.dirname(lib.shared)

    closing = []   # libraries of lists just left, closed a few seconds later

    def close_old():
        while closing:
            closing.pop().close()

    def switch_list(lid):
        """Opens another list in place: its own library, the shared IMDb data and posters. The page reloads after it."""
        cur = object.__getattribute__(lib, '_lib') if isinstance(lib, LibHolder) else lib
        reg = lists.load(home)
        if lid not in {x['id'] for x in reg['lists']}:
            return {'error': 'No such list.'}
        root = lists.root_of(home, lid)
        if os.path.normcase(os.path.abspath(root)) == os.path.normcase(cur.root):
            lists.set_current(home, lid)
            return {'ok': True}
        if cur.job['running'] or cur.check['running']:
            return {'error': 'A job is running. Stop it or let it finish, then open the other list.', 'busy': True}
        new = Library(root, shared=home)
        new.program_dir, new.app_version = cur.program_dir, cur.app_version
        new.ask_before_download, new.download_approved = cur.ask_before_download, cur.download_approved
        lists.set_current(home, lid)
        object.__setattr__(lib, '_lib', new)
        cache['body'] = None
        closing.append(cur)
        threading.Timer(5, close_old).start()   # a request still reading the old list finishes first
        if not new.first_run():
            try:
                backup.auto(new)
            except Exception as e:
                print(f'Automatic backup skipped: {e}')
            new.start(new.full_update)
        new.ai_watch()
        return {'ok': True}

    def movies_json():
        if cache['version'] != lib.version or cache['body'] is None:
            v = lib.version
            db = lib.reader()  # no lock: a running update does not hold the list back
            try:
                data = lib.movies(db)
            finally:
                db.close()
            cache['body'] = json.dumps({'version': v, 'movies': data}, ensure_ascii=False,
                                       separators=(',', ':')).encode('utf-8')
            cache['version'] = v
        return cache['body']

    class H(BaseHTTPRequestHandler):
        protocol_version = 'HTTP/1.1'

        def log_message(self, *a):
            pass

        def send(self, code, body, ctype='application/json; charset=utf-8', headers=None):
            if isinstance(body, (dict, list)):
                body = json.dumps(body, ensure_ascii=False).encode('utf-8')
            elif isinstance(body, str):
                body = body.encode('utf-8')
            self.send_response(code)
            self.send_header('Content-Type', ctype)
            self.send_header('Content-Length', str(len(body)))
            for k, v in (headers or {}).items():
                self.send_header(k, v)
            self.end_headers()
            self.wfile.write(body)

        def plan_rows(self, b, pattern):
            """The rename plan for the page's choice: all movies, one folder ('folder') or chosen movies ('keys')."""
            movies = library = self.read_movies()
            if b.get('keys') is not None:
                only = set(b.get('keys') or [])
                movies = [m for m in movies if m['k'] in only]
            roots = list(lib.settings().get('media_dirs') or [])
            folder, unknown = str(b.get('folder') or '').strip(), 0
            if folder and os.path.isdir(folder):  # any folder can be renamed, not only the movie folders
                extra, unknown = extras.folder_movies(lib, folder, library)
                movies = movies + extra
                roots.append(folder)  # the chosen folder itself keeps its name
            return extras.rename_plan(movies, roots, pattern, folder), unknown

        def read_movies(self):
            db = lib.reader()
            try:
                return lib.movies(db)
            finally:
                db.close()

        def body(self):
            n = int(self.headers.get('Content-Length') or 0)
            return json.loads(self.rfile.read(n) or b'{}') if n else {}

        def do_GET(self):
            u = urlparse(self.path)
            path, qs = u.path, parse_qs(u.query)
            if path == '/' or path == '/index.html':
                return self.static('index.html')
            if path.startswith('/static/'):
                return self.static(path[len('/static/'):])
            m = re.fullmatch(r'/poster/tt(\d+)\.jpg', path)
            if m:
                p = lib.poster_path(int(m.group(1)))
                if os.path.exists(p):
                    # revalidated each time (a cheap 304), so a poster added by hand shows at once
                    st = os.stat(p)
                    etag = f'"{st.st_mtime_ns:x}-{st.st_size:x}"'
                    head = {'Cache-Control': 'no-cache', 'ETag': etag}
                    if self.headers.get('If-None-Match') == etag:
                        return self.send(304, b'', 'image/jpeg', head)
                    with open(p, 'rb') as f:
                        data = f.read()
                    return self.send(200, data, image_type(data) or 'image/jpeg', head)
                return self.send(404, b'', 'image/jpeg')
            m = re.fullmatch(r'/person/nm(\d+)\.jpg', path)
            if m:
                p = lib.person_photo_path(int(m.group(1)))
                if os.path.exists(p):
                    with open(p, 'rb') as f:
                        return self.send(200, f.read(), 'image/jpeg', {'Cache-Control': 'max-age=604800'})
                return self.send(404, b'', 'image/jpeg')
            if path == '/api/update':
                try:
                    return self.send(200, lib.update_info(check=True, force=bool(qs.get('force'))))
                except ValueError as e:
                    return self.send(200, {**lib.update_info(), 'error': str(e)})
            m = re.fullmatch(r'/api/ai/text/(\d+)', path)
            if m:
                return self.send(200, lib.ai_texts(int(m.group(1))))
            if path == '/api/ai/langs':
                return self.send(200, lib.ai_langs())
            if path == '/api/ai/batches':
                return self.send(200, lib.ai_batches())
            if path == '/api/firstrun/info':   # for the first-run steps: is the IMDb data already here (from another list), and this list's name
                reg = lists.load(home)
                return self.send(200, {'imdb': lib.imdb_ready(), 'name': next((x['name'] for x in reg['lists'] if x['id'] == reg['current']), ''),
                                       'lists': len(reg['lists']),
                                       'others': [x for x in reg['lists'] if x['id'] != reg['current']]})
            if path == '/api/lists':   # the separate libraries and which one is open
                return self.send(200, lists.load(home))
            if path == '/api/crash':   # an error kept from this or an earlier session: the page offers to report it on GitHub
                r = crash.pending(lib.shared)
                return self.send(200, {'crash': r, 'url': crash.issue_url(r) if r else ''})
            m = re.fullmatch(r'/api/person/(\d+)', path)
            if m:
                return self.send(200, lib.person_profile(int(m.group(1)), refresh=bool(qs.get('refresh'))))
            if path == '/api/movies':
                return self.send(200, movies_json())
            if path == '/api/status':
                s = lib.settings()
                return self.send(200, {'job': {**lib.job, 'queued': len(lib.queue)}, 'version': lib.version, 'stats': lib.stats(),
                                   'needs_download': lib.ask_before_download and not lib.download_approved and lib.needs_download() and not os.path.exists(lib.index_path),
                                       'first_run': lib.first_run(),
                                       'ai_ready': lib.ai_ready(), 'update': lib.update_info(),
                                       'settings': {**s, 'tmdb_key': bool(s.get('tmdb_key')), 'omdb_key': bool(s.get('omdb_key')), 'ai_key': bool(s.get('ai_key'))}})
            if path == '/api/problems':
                return self.send(200, lib.problems(lib.reader()))
            if path == '/api/removed':
                return self.send(200, lib.removed_items())
            if path == '/api/probe':
                return self.send(200, lib.probe_status())
            if path == '/api/people/status':
                return self.send(200, lib.people_status())
            if path == '/api/views':
                return self.send(200, lib.list_views())
            if path == '/api/wishlist':
                return self.send(200, lib.wishlist_items())
            if path == '/api/collections':
                return self.send(200, {'collections': lib.collections(), 'tmdb': bool(lib.settings().get('tmdb_key'))})
            if path == '/api/backup/full/info':
                return self.send(200, fullbackup.info(lib))
            if path == '/api/backup/full/result':
                return self.send(200, lib.restore_result or {})
            if path == '/api/backups':
                return self.send(200, backup.listing(lib))
            if path == '/api/issues':
                return self.send(200, lib.issues())
            if path == '/api/check':
                c = lib.check
                return self.send(200, {k: v for k, v in c.items() if k != 'result'} | {'has_result': c['result'] is not None})
            if path == '/api/check/result':
                return self.send(200, lib.check['result'] or {})
            if path == '/api/check.csv':
                return self.check_csv()
            if path == '/api/problems.csv':
                return self.problems_csv()
            if path == '/api/issues.csv':
                return self.issues_csv(qs.get('kind', ['dupes'])[0], qs.get('sub', ['all'])[0])
            m = re.fullmatch(r'/api/lookup/(\d+)', path)
            if m:
                return self.send(200, lib.lookup(int(m.group(1)), (qs.get('q') or [None])[0]))
            if path == '/api/export.csv':
                return self.export()
            if path == '/api/export/columns':
                return self.send(200, exporter.columns_info())
            m = re.fullmatch(r'/api/export/file/([\w-]+)', path)
            if m:
                item = exporter.STORE.get(m.group(1))
                if not item:
                    return self.send(404, {'error': 'This export has expired. Export again.'})
                return self.send(200, item[2], item[1], {'Content-Disposition': f'attachment; filename="{item[0]}"'})
            return self.send(404, {'error': 'not found'})

        def do_POST(self):
            origin = self.headers.get('Origin')
            if origin and urlparse(origin).netloc != self.headers.get('Host'):  # a page from another site must not drive the app
                return self.send(403, {'error': 'forbidden'})
            path = urlparse(self.path).path
            b = self.body()
            if path == '/api/views':
                try:
                    lib.save_view(b.get('name'), b.get('state') or {})
                    return self.send(200, {'ok': True})
                except ValueError as e:
                    return self.send(200, {'error': str(e)})
            if path == '/api/remove':
                return self.send(200, {'removed': lib.remove_from_list(b.get('ids') or [])})
            if path == '/api/removed/restore':
                return self.send(200, {'restored': lib.restore_removed(b.get('raws') or [])})
            m = re.fullmatch(r'/api/poster/(\d+)', path)
            if m:
                tc = int(m.group(1))
                try:
                    if b.get('clear'):
                        lib.clear_poster(tc)
                    else:
                        data = b.get('data')  # an image chosen in the page: a data: URL
                        if data:
                            head, _, payload = str(data).partition(',')
                            data = base64.b64decode(payload, validate=False) if ';base64' in head else None
                        lib.set_poster(tc, data or lib.poster_bytes(b.get('source')))
                    return self.send(200, {'ok': True})
                except ValueError as e:
                    return self.send(200, {'error': str(e)})
            if path == '/api/fatitle':
                title = b.get('title')
                lib.set_fa_title(int(b.get('tconst') or 0), None if title is None else str(title).strip())
                return self.send(200, {'ok': True})
            if path == '/api/views/delete':
                lib.delete_view(int(b.get('id') or 0))
                return self.send(200, {'ok': True})
            if path == '/api/wishlist/add':
                return self.send(200, {'added': lib.wish_add(b.get('items') or [])})
            if path == '/api/wishlist/set':
                lib.wish_set(int(b.get('id') or 0), b.get('status'), bool(b.get('delete')))
                return self.send(200, {'ok': True})
            if path == '/api/collections/fetch':
                return self.send(200, {'started': lib.start(extras.fetch_collections, lib, queue=True)})
            if path == '/api/people/scan':
                scope = b.get('scope') if b.get('scope') in ('directors', 'main', 'all') else 'main'
                lib.save_settings({'people_scope': scope})
                return self.send(200, {'started': lib.start(lib.fetch_people, scope, queue=True)})
            if path == '/api/probe/start':
                return self.send(200, {'started': lib.start(lib.probe_media, queue=True)})
            if path == '/api/job/stop':
                return self.send(200, {'stopping': lib.stop_job()})
            if path in ('/api/lists/preview', '/api/lists/load'):
                src = {'text': b['text'], 'name': b.get('name')} if b.get('text') is not None else {'path': b.get('path')}
                try:
                    if path == '/api/lists/preview':
                        return self.send(200, lib.preview_list(src))
                    return self.send(200, lib.load_list(src, str(b.get('mode') or '')))
                except (ValueError, OSError) as e:
                    return self.send(200, {'error': str(e)})
            if path in ('/api/rescan', '/api/media/scan'):
                if b.get('now'):  # the user chose to stop the running job (a long people scan, say) and check right away
                    lib.stop_job()
                started = lib.start(lib.rescan, queue=True)
                return self.send(200, {'started': started, 'stopping': bool(lib.job.get('stopping'))})
            if path == '/api/reveal':
                try:
                    return self.send(200, {'ok': extras.reveal(lib, str(b.get('path') or ''))})
                except Exception as e:
                    return self.send(200, {'error': str(e)})
            if path == '/api/firstrun/check':
                return self.send(200, lib.net_check(str(b.get('tmdb_key') or ''), str(b.get('omdb_key') or '')))
            if path == '/api/firstrun/fresh':
                if not lib.first_run():
                    return self.send(200, {'error': 'MovieShelf is already set up.'})
                try:
                    if str(b.get('name') or '').strip():
                        reg = lists.load(home)
                        lists.rename(home, reg['current'], b.get('name'))
                    return self.send(200, {'started': lib.start_fresh(b.get('list_path'), b.get('media_dir'), b.get('download', True) is not False,
                                                                      {'tmdb_key': b.get('tmdb_key'), 'omdb_key': b.get('omdb_key')})})
                except (ValueError, OSError) as e:
                    return self.send(200, {'error': str(e)})
            if path == '/api/backup/full/save':
                dest = str(b.get('path') or '') or fullbackup.default_path(lib)
                if not dest.lower().endswith('.zip') or not os.path.isdir(os.path.dirname(os.path.abspath(dest))):
                    return self.send(200, {'error': 'Choose a file name ending in .zip in a folder that exists.'})
                return self.send(200, {'started': lib.start(lib.save_full_backup, dest, b.get('options') or {}), 'path': dest})
            if path == '/api/backup/full/inspect':
                try:
                    return self.send(200, fullbackup.inspect(str(b.get('path') or '').strip().strip('"')))
                except ValueError as e:
                    return self.send(200, {'error': str(e)})
            if path == '/api/backup/full/restore':
                src = str(b.get('path') or '').strip().strip('"')
                try:
                    fullbackup.inspect(src)
                except ValueError as e:
                    return self.send(200, {'error': str(e)})
                lib.restore_result = None
                started = lib.start(lib.restore_full_backup, src, b.get('options') or {})
                if started and b.get('update'):
                    lib.start(lib.full_update, queue=True)  # first run: fetch whatever the backup did not hold (IMDb data, new posters)
                return self.send(200, {'started': started})
            if path == '/api/backup/make':
                data = json.dumps(lib.make_backup(), ensure_ascii=False, indent=1).encode('utf-8')
                name = f'MovieShelf backup {time.strftime("%Y-%m-%d")}.json'
                return self.send(200, {'token': exporter.keep(name, 'application/json', data), 'name': name, 'rows': 0})
            if path == '/api/backup/import':
                try:
                    return self.send(200, {'restored': lib.restore_backup(b.get('data'), b.get('name'))})
                except Exception as e:
                    return self.send(200, {'error': f'{type(e).__name__}: {e}'})
            if path == '/api/stash':  # the page made a file (wishlist text, ...): offer it as a download / Save as
                data = str(b.get('text') or '').encode('utf-8')
                if b.get('bom'):
                    data = b'\xef\xbb\xbf' + data
                name = os.path.basename(str(b.get('name') or 'export.txt'))
                return self.send(200, {'token': exporter.keep(name, b.get('type') or 'text/plain; charset=utf-8', data), 'name': name, 'rows': int(b.get('rows') or 0)})
            if path in ('/api/rename-plan', '/api/rename-plan/apply'):
                pattern = str(b.get('pattern') or lib.settings().get('rename_pattern') or extras.DEFAULT_PATTERN).strip()
                bad = extras.pattern_problem(pattern)
                if bad:
                    return self.send(200, {'pattern': pattern, 'error': bad, 'fields': extras.PATTERN_FIELDS, 'canUndo': lib.can_undo_rename()})
                if b.get('pattern') and pattern != lib.settings().get('rename_pattern'):
                    lib.save_settings({'rename_pattern': pattern})  # the pattern the user typed is kept
                rows, unknown = self.plan_rows(b, pattern)
                todo = [r for r in rows if not r['same'] and not r['conflict']]
                if path == '/api/rename-plan/apply':
                    if len(todo) != b.get('expect'):  # never rename something the page did not show
                        return self.send(200, {'error': 'The files changed since the preview. Look at the new list first.'})
                    try:
                        done, failed = lib.apply_renames(rows)
                    except ValueError as e:
                        return self.send(200, {'error': str(e)})
                    return self.send(200, {'done': done, 'failed': failed})
                return self.send(200, {'pattern': pattern, 'fields': extras.PATTERN_FIELDS, 'total': len(rows), 'todo': len(todo), 'unknown': unknown,
                                       'conflicts': sum(r['conflict'] for r in rows), 'same': sum(r['same'] for r in rows),
                                       'folders': sum(r['kind'] == 'folder' for r in todo), 'sample': todo[:300],
                                       'canUndo': lib.can_undo_rename()})
            if path == '/api/rename-plan/undo':
                try:
                    done, failed = lib.undo_renames()
                except (ValueError, OSError, KeyError) as e:
                    return self.send(200, {'error': str(e)})
                return self.send(200, {'done': done, 'failed': failed})
            if path == '/api/rename-plan/file':
                pattern = (b.get('pattern') or lib.settings().get('rename_pattern') or extras.DEFAULT_PATTERN).strip()
                if extras.pattern_problem(pattern):
                    return self.send(400, {'error': extras.pattern_problem(pattern)})
                rows, _ = self.plan_rows(b, pattern)
                kind = b.get('kind')
                data, name, ctype = {
                    'bat': (extras.plan_bat, 'MovieShelf rename plan.bat', 'application/octet-stream'),
                    'csv': (extras.plan_csv, 'MovieShelf rename plan.csv', 'text/csv; charset=utf-8'),
                    'list': (extras.plan_list, 'MovieShelf new names.txt', 'text/plain; charset=utf-8'),
                }.get(kind, (None, None, None))
                if not data:
                    return self.send(404, {'error': 'unknown file'})
                return self.send(200, {'token': exporter.keep(name, ctype, data(rows)), 'name': name, 'rows': len(rows)})
            if path == '/api/issue/dismiss':
                lib.dismiss(str(b.get('ikey') or ''), bool(b.get('undo')))
                return self.send(200, {'ok': True})
            if path == '/api/export':
                try:
                    db = lib.reader()
                    try:
                        movies = lib.movies(db)
                    finally:
                        db.close()
                    name, ctype, data, n = exporter.build(movies, b)
                    return self.send(200, {'token': exporter.keep(name, ctype, data), 'name': name, 'rows': n, 'size': len(data)})
                except Exception as e:
                    return self.send(200, {'error': f'{type(e).__name__}: {e}'})
            if path == '/api/update':
                if lib.settings().get('imdb_later'):   # the IMDb data was put off at the first start: Update downloads it now
                    lib.save_settings({'imdb_later': False})
                force = bool(b.get('force_download'))
                if b.get('allow_download'):
                    lib.download_approved = True
                elif lib.ask_before_download and (force or lib.needs_download()) and not b.get('offline'):
                    return self.send(200, {'need_download': True, 'index': os.path.exists(lib.index_path)})
                ok = lib.start(lib.full_update, force, queue=True)
                return self.send(200, {'started': ok})
            if path == '/api/posters':
                ok = lib.start(lib.fetch_posters, True, queue=True)
                return self.send(200, {'started': ok})
            if path == '/api/rematch':
                def rematch():
                    lib.match_all(only_unmatched=False)
                    lib.enrich()
                    lib.fetch_posters()
                    lib.fetch_tmdb()
                return self.send(200, {'started': lib.start(rematch)})
            if path == '/api/ratings':
                return self.send(200, {'started': lib.start(lib.refresh_ratings, queue=True)})
            if path == '/api/scores':
                return self.send(200, {'started': lib.start(lib.fetch_scores, True, queue=True)})
            if path == '/api/check':
                try:
                    return self.send(200, {'started': lib.start_check(b)})
                except Exception as e:
                    return self.send(200, {'started': False, 'error': str(e)})
            if path == '/api/check/add':
                return self.send(200, {'added': lib.add_from_check(b.get('items') or [])})
            m = re.fullmatch(r'/api/accept/(\d+)', path)
            if m:
                lib.accept(int(m.group(1)))
                return self.send(200, {'ok': True})
            if path == '/api/omdb/test':
                from .scores import omdb_check
                try:
                    ok, err = omdb_check(b.get('key', '').strip())
                    return self.send(200, {'ok': ok, 'error': err})
                except Exception as e:
                    return self.send(200, {'ok': False, 'error': str(e)})
            if path == '/api/settings':
                s = lib.save_settings(b)
                return self.send(200, {**s, 'tmdb_key': bool(s.get('tmdb_key')), 'omdb_key': bool(s.get('omdb_key')), 'ai_key': bool(s.get('ai_key'))})
            if path == '/api/tmdb/test':
                from .online import Tmdb
                try:
                    return self.send(200, {'ok': Tmdb(b.get('key', '')).check()})
                except Exception as e:
                    return self.send(200, {'ok': False, 'error': str(e)})
            m = re.fullmatch(r'/api/match/(\d+)', path)
            if m:
                tt = str(b.get('imdb') or '').strip()
                mm = re.search(r'tt(\d+)', tt) or re.fullmatch(r'(\d+)', tt)
                tconst = int(mm.group(1)) if mm else None
                threading.Thread(target=lib.set_match, args=(int(m.group(1)), tconst), daemon=True).start()
                return self.send(200, {'ok': True, 'tconst': tconst})
            if path in ('/api/ai/test', '/api/ai/models'):
                s = lib.settings()
                prov = str(b.get('provider') or '')
                key = str(b.get('key') or '').strip() or (s.get('ai_key') if prov == s.get('ai_provider') else '')  # the saved key, unless a new one is typed
                try:
                    if path == '/api/ai/models':
                        return self.send(200, {'models': lib.ai_models(prov, key, b.get('url') or '')})
                    ok, msg = lib.ai_test(prov, key, b.get('model') or '', b.get('url') or '')
                    if ok:
                        lib.save_settings({'ai_provider': prov, 'ai_key': key, 'ai_model': str(b.get('model') or '').strip(),
                                           'ai_url': str(b.get('url') or '').strip(), 'ai_lang': str(b.get('lang') or '').strip() or 'Persian'})
                    return self.send(200, {'ok': ok, 'message': msg})
                except ValueError as e:
                    return self.send(200, {'ok': False, 'message': str(e)})
            if path == '/api/update/apply':
                try:
                    return self.send(200, {'ok': True, 'version': lib.update_apply()})
                except (ValueError, OSError) as e:
                    return self.send(400, {'error': str(e)})
            if path == '/api/restart':   # after an update: start again from the new files, then leave
                import subprocess
                argv = [sys.executable] + sys.argv
                flags = getattr(subprocess, 'DETACHED_PROCESS', 0) | getattr(subprocess, 'CREATE_NEW_PROCESS_GROUP', 0)
                subprocess.Popen([sys.executable, '-c', 'import subprocess, sys, time; time.sleep(2.5); subprocess.Popen(sys.argv[1:])', *argv],
                                 creationflags=flags, close_fds=True)
                threading.Timer(0.8, lambda: os._exit(0)).start()
                return self.send(200, {'ok': True})
            if path == '/api/ai/batch':
                if not lib.ai_ready():
                    return self.send(400, {'error': 'Connect an AI model first: Settings → AI.'})
                fields = [f for f in b.get('fields') or [] if f in ('title', 'plot')]
                lang = str(b.get('lang') or '').strip()
                if not fields or not lang:
                    return self.send(400, {'error': 'Choose titles or summaries, and a language.'})
                tcs = lib.ai_batch_titles(str(b.get('scope') or 'all'), b.get('y1'), b.get('y2'), b.get('keys') or [])
                if not tcs:
                    return self.send(400, {'error': 'No matched movies in that choice.'})
                plan = lib.ai_batch_plan(lang, fields, tcs, bool(b.get('again')))
                if not plan['work']:   # everything chosen is translated already (or waiting in a batch): nothing is sent
                    return self.send(200, {'ok': True, 'nothing': True, 'lang': plan['lang'], 'skipped': plan['skipped'], 'waiting': plan['waiting']})
                cheap = bool(b.get('cheap', lib.settings().get('ai_batch_api', True)))
                lib.save_settings({'ai_batch_api': cheap})
                started = lib.start(lib.ai_batch, lang, fields, tcs, bool(b.get('again')), cheap, queue=True)
                return self.send(200, {'ok': True, 'started': started, 'movies': plan['todo'], 'skipped': plan['skipped'],
                                       'waiting': plan['waiting'], 'lang': plan['lang'],
                                       'batch': cheap and lib.settings().get('ai_provider') in ai.BATCH})
            if path in ('/api/lists/create', '/api/lists/rename', '/api/lists/remove', '/api/lists/switch'):
                try:
                    if path == '/api/lists/create':
                        lid = lists.create(home, b.get('name'))
                        return self.send(200, switch_list(lid) if b.get('open') else {'ok': True, 'id': lid})
                    if path == '/api/lists/rename':
                        lists.rename(home, str(b.get('id') or ''), b.get('name'))
                        return self.send(200, {'ok': True})
                    if path == '/api/lists/remove':
                        close_old()   # its database may still be open from a moment ago
                        lists.remove(home, str(b.get('id') or ''))
                        return self.send(200, {'ok': True})
                    return self.send(200, switch_list(str(b.get('id') or '')))
                except (ValueError, OSError) as e:
                    return self.send(200, {'error': str(e)})
            if path == '/api/copy/plan':   # what copying these movies' files would do: sizes, what is already there, free space
                return self.send(200, lib.copy_plan([str(k) for k in b.get('keys') or []], str(b.get('dest') or '').strip()))
            if path == '/api/copy':
                keys, dest = [str(k) for k in b.get('keys') or []], str(b.get('dest') or '').strip()
                err = lib.copy_plan(keys, dest).get('error')
                if err:
                    return self.send(200, {'error': err})
                return self.send(200, {'started': lib.start(lib.copy_files, keys, dest)})
            if path == '/api/crash/dismiss':
                crash.dismiss(lib.shared)
                return self.send(200, {'ok': True})
            if path in ('/api/ai/batches/check', '/api/ai/batches/cancel'):
                try:
                    return self.send(200, lib.ai_batch_cancel(str(b.get('id') or '')) if path.endswith('cancel') else lib.ai_batch_check())
                except ValueError as e:
                    return self.send(400, {'error': str(e)})
            if path == '/api/ai/image':
                try:
                    data = base64.b64decode(str(b.get('data') or ''), validate=False)
                    return self.send(200, lib.ai_image(data, str(b.get('name') or '')))
                except ValueError as e:
                    return self.send(400, {'error': str(e)})
            if path == '/api/ai/search':
                try:
                    return self.send(200, lib.ai_search(str(b.get('text') or '')))
                except ValueError as e:
                    return self.send(400, {'error': str(e)})
            m = re.fullmatch(r'/api/ai/translate/(\d+)', path)
            if m:
                try:
                    return self.send(200, lib.ai_translate(int(m.group(1)), bool(b.get('again'))))
                except ValueError as e:
                    return self.send(400, {'error': str(e)})
            if path == '/api/movies/add':
                tconst = lib.parse_imdb_id(b.get('imdb'))
                if not tconst:
                    return self.send(400, {'error': 'That is not an IMDb link or number.'})
                try:
                    return self.send(200, lib.add_by_imdb(tconst))
                except (ValueError, OSError) as e:
                    return self.send(400, {'error': str(e)})
            if path == '/api/revise':
                ids = [int(i) for i in b.get('ids') or []]
                tconst = lib.parse_imdb_id(b.get('imdb'))
                if not ids or (not tconst and not b.get('none')):
                    return self.send(400, {'error': 'Give an IMDb link or number.'})
                threading.Thread(target=lib.revise_movie, args=(ids, tconst or None), daemon=True).start()
                return self.send(200, {'ok': True, 'tconst': tconst})
            if path == '/api/user/bulk':
                n = lib.set_user_many([str(k) for k in b.get('keys') or []], b.get('data') or {})
                return self.send(200, {'ok': True, 'n': n})
            m = re.fullmatch(r'/api/user/([\w]+)', path)
            if m:
                lib.set_user(m.group(1), b)
                return self.send(200, {'ok': True})
            return self.send(404, {'error': 'not found'})

        def static(self, rel):
            p = os.path.normpath(os.path.join(web_dir, rel))
            if not p.startswith(os.path.normpath(web_dir)) or not os.path.isfile(p):
                return self.send(404, b'', 'text/plain')
            ctype = mimetypes.guess_type(p)[0] or 'application/octet-stream'
            if ctype.startswith('text/') or ctype.endswith('javascript'):
                ctype += '; charset=utf-8'
            with open(p, 'rb') as f:
                self.send(200, f.read(), ctype, {'Cache-Control': 'no-cache'})

        def export(self):
            out = io.StringIO()
            w = csv.writer(out)
            w.writerow(['IMDb', 'Title', 'English title', 'Original title', 'Persian title', 'Year', 'Type', 'Rating',
                        'Votes', 'Rotten Tomatoes %', 'Metacritic', 'Runtime', 'Genres', 'Directors', 'Cast', 'Countries', 'Languages', 'Resolution',
                        'Files', 'Favorite', 'Watched', 'My rating', 'Notes', 'Match'])
            for m in lib.movies():
                w.writerow([m.get('tt', ''), m.get('title'), m.get('en'), m.get('orig'), ai.persian_title(m), m.get('year'),
                            m.get('type'), m.get('rating'), m.get('votes'), m.get('rt'), m.get('mc'), m.get('runtime'),
                            ', '.join(m.get('genres') or []), ', '.join(d[1] for d in m.get('dir') or []),
                            ', '.join(c[1] for c in (m.get('cast') or [])[:8]), ', '.join(m.get('countries') or []),
                            ', '.join(m.get('langs') or []), m.get('res'),
                            ' | '.join(f['raw'] for f in m['files']), m.get('fav', 0), m.get('watched', 0),
                            m.get('myrating'), m.get('notes'), m.get('conf')])
            self.csv_out(out, 'movies.csv')

        def csv_out(self, out, name):
            # utf-8 BOM so Excel shows Persian / accented titles correctly
            self.send(200, '﻿' + out.getvalue(), 'text/csv; charset=utf-8',
                      {'Content-Disposition': f'attachment; filename="{name}"'})

        def check_csv(self):
            r = lib.check['result'] or {'items': [], 'missing': []}
            out = io.StringIO()
            w = csv.writer(out)
            w.writerow(['Status', 'Name', 'Quality', 'IMDb', 'IMDb title', 'IMDb year', 'Match', 'Problem',
                        'In library', 'Also in this list', 'Path', 'Size GB'])
            for it in r['items']:
                im = it.get('imdb') or {}
                w.writerow([it['status'], it['raw'], it['quality'], f"tt{it['tconst']:07d}" if it['tconst'] else '',
                            im.get('title'), im.get('year'), it['conf'], it.get('reason', ''),
                            ' | '.join(f"{f['raw']} ({f['quality']})" for f in it.get('lib') or []),
                            ' | '.join(it.get('twins') or []), it.get('path') or '',
                            round(it['size'] / 1e9, 2) if it.get('size') else ''])
            for m in r['missing']:
                w.writerow(['only in library', ' | '.join(m['files']), '', f"tt{m['tconst']:07d}", m['title'], m['year'],
                            '', '', '', '', '', ''])
            self.csv_out(out, 'list-check.csv')

        def issues_csv(self, kind, sub):
            rows = lib.issues().get(kind) or []
            if sub != 'all':
                rows = [r for r in rows if r.get('sub') == sub]
            out = io.StringIO()
            w = csv.writer(out)
            w.writerow(['Title', 'Year', 'IMDb', 'Rating', 'Votes', 'Problem', 'Files', 'Ignored'])
            for r in rows:
                w.writerow([r['title'], r['year'], r['tt'] or '', r['rating'], r['votes'], r['note'],
                            ' | '.join(f"{f['raw']} [{f['quality']}{', ' + f['verdict'] if f['verdict'] else ''}]" for f in r['files']),
                            'yes' if r['ignored'] else ''])
            self.csv_out(out, f'problems-{kind}.csv')

        def problems_csv(self):
            out = io.StringIO()
            w = csv.writer(out)
            w.writerow(['Name', 'Problem', 'Current IMDb', 'Current title', 'Year', 'Other candidates'])
            with lib.lock:
                rows = lib.problems()
            for p in rows:
                c = p['current'] or {}
                w.writerow([p['raw'], p['reason'], f"tt{c['tconst']:07d}" if c else '', c.get('title'), c.get('year'),
                            ' | '.join(f"tt{x['tconst']:07d} {x['title']} ({x['year']})" for x in p['cands'])])
            self.csv_out(out, 'problems.csv')

    return H


class _Server(ThreadingHTTPServer):
    daemon_threads = True

    def handle_error(self, request, client_address):
        # the window closing a connection mid-request is normal: keep it out of the log so real errors stand out
        if isinstance(sys.exc_info()[1], (ConnectionError, TimeoutError)):
            return
        lib = getattr(self, 'lib', None)
        if lib is not None:
            crash.record_exception(lib.shared, lib.app_version)
        super().handle_error(request, client_address)


def serve(lib, web_dir, port=0, home=None):
    lib = LibHolder(lib, home or os.path.dirname(lib.shared))
    httpd = _Server(('127.0.0.1', port), make_handler(lib, web_dir))
    httpd.lib = lib   # handle_error keeps a request that failed unexpectedly as a crash report
    t = threading.Thread(target=httpd.serve_forever, daemon=True)
    t.start()

    def warm():
        """The other candidates of unsure matches take a while the first time (a spelling search in the IMDb index); look
        them up in the background now, so the Problems window finds them ready. Read-only, on its own connection."""
        try:
            lib.problems(lib.reader())
            lib.issues()
        except Exception:
            pass
    threading.Thread(target=warm, daemon=True).start()
    lib.ai_watch()   # translations sent in a batch before the last close are collected when they are ready
    return httpd
