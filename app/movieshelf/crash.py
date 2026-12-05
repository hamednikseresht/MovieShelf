"""Crash reports: an unexpected error is kept in data/crash.json, and the page offers to report it as a GitHub issue that opens
filled in, in the browser; the user reads it and submits it with their own account. Nothing is sent by the app itself.
The same file, fields and issue text as the Windows app (MovieShelf.Core/CrashReport.cs)."""
import json
import os
import platform
import re
import sys
import time
import traceback
import urllib.parse

REPO = 'hamednikseresht/MovieShelf'
MAX_URL = 7000   # browsers and GitHub take longer addresses, but not much: the error is shortened to fit


def _path(data_dir):
    return os.path.join(data_dir, 'crash.json')


def private(text):
    """The error without the user's name: their home folder becomes ~ (paths in a traceback carry it)."""
    home = os.path.expanduser('~')
    if home and home != '~':
        text = re.sub(re.escape(home), '~', text, flags=re.I)
    return re.sub(r'(?i)([A-Z]:\\Users\\)[^\\\s"]+', r'\1~', text)


def record(data_dir, app, version, error):
    """Keeps the latest crash (one file: a crash loop does not fill the disk). Never raises."""
    try:
        os.makedirs(data_dir, exist_ok=True)
        with open(_path(data_dir), 'w', encoding='utf-8') as f:
            json.dump({'time': time.strftime('%Y-%m-%d %H:%M:%S'), 'app': app, 'version': version or '?',
                       'os': f'{platform.system()} {platform.release()} ({platform.version()})', 'error': private(str(error))[-20000:]},
                      f, ensure_ascii=False, indent=1)
    except Exception:
        pass


def record_exception(data_dir, version, exc=None):
    record(data_dir, f'Python app (Python {sys.version.split()[0]})', version,
           ''.join(traceback.format_exception(*(exc or sys.exc_info()))))


def pending(data_dir):
    """The crash not reported or dismissed yet, or None."""
    try:
        with open(_path(data_dir), encoding='utf-8') as f:
            r = json.load(f)
        return r if isinstance(r, dict) and r.get('error') else None
    except (OSError, ValueError):
        return None


def dismiss(data_dir):
    try:
        os.remove(_path(data_dir))
    except OSError:
        pass


def issue_url(r):
    """The address of a new GitHub issue filled in with the crash."""
    first = next((l.strip() for l in reversed(r['error'].strip().splitlines()) if l.strip()), 'error')
    title = f'Crash: {first}'[:120]

    def url(err):
        body = ('**What were you doing when it happened?**\n(please write a sentence or two)\n\n'
                f'- App: {r.get("app")} {r.get("version")}\n- Windows/OS: {r.get("os")}\n- When: {r.get("time")}\n\n'
                f'```\n{err}\n```\n')
        return f'https://github.com/{REPO}/issues/new?' + urllib.parse.urlencode({'title': title, 'body': body})
    err = r['error'].strip()
    u = url(err)
    while len(u) > MAX_URL and len(err) > 200:   # the end of a traceback says the most: keep it
        err = '…\n' + err[-int(len(err) * 0.8):]
        u = url(err)
    return u


def install(data_dir, version_of):
    """Records errors nothing else caught: in the main thread and in background threads. version_of() gives the version."""
    old = sys.excepthook

    def hook(*exc):
        record_exception(data_dir, version_of(), exc)
        old(*exc)
    sys.excepthook = hook
    import threading
    old_t = threading.excepthook

    def thook(a):
        if a.exc_type is not SystemExit:
            record_exception(data_dir, version_of(), (a.exc_type, a.exc_value, a.exc_traceback))
        old_t(a)
    threading.excepthook = thook
