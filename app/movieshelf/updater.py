"""Updates from GitHub releases: is there a newer MovieShelf, and (for the Python app) put it in place.

The check asks GitHub's public API for the latest release of hamednikseresht/MovieShelf; nothing about the user or the
library is sent. An update downloads the release's Python zip, checks it against the release's SHA256SUMS.txt, and copies
the program files over this copy; the library, settings and Python environment live elsewhere and are not touched.
A copy that is a git clone is not changed: git pull is the way there."""
import hashlib
import io
import json
import os
import re
import shutil
import tempfile
import urllib.request
import zipfile

from .online import UA

REPO = 'hamednikseresht/MovieShelf'
LATEST = f'https://api.github.com/repos/{REPO}/releases/latest'
# what an update replaces: the program, never the user's files
PROGRAM = ('app', 'tests', 'tools', 'docs', 'run.sh', 'Setup.bat', 'MovieShelf.bat', 'requirements.txt', 'VERSION', 'LICENSE',
           'README.md', 'CHANGELOG.md')


class UpdateError(ValueError):
    pass


def version_tuple(v):
    return tuple(int(x) for x in re.findall(r'\d+', str(v or ''))[:4]) or (0,)


def newer(latest, current):
    return version_tuple(latest) > version_tuple(current)


def _get(url, timeout=20, opener=None):
    req = urllib.request.Request(url, headers={'User-Agent': UA, 'Accept': 'application/vnd.github+json'})
    try:
        with (opener or urllib.request.urlopen)(req, timeout=timeout) as r:
            return r.read()
    except OSError as e:
        raise UpdateError(f'GitHub could not be reached: {getattr(e, "reason", e)}')


def latest(opener=None):
    """{'version', 'url' (release page), 'notes', 'assets': {name: download url}} of the newest release."""
    try:
        d = json.loads(_get(LATEST, 15, opener).decode('utf-8'))
    except ValueError:
        raise UpdateError('GitHub sent an answer that could not be read.')
    return {'version': str(d.get('tag_name') or '').lstrip('v'), 'url': d.get('html_url') or f'https://github.com/{REPO}/releases/latest',
            'notes': (d.get('body') or '')[:4000],
            'assets': {a.get('name'): a.get('browser_download_url') for a in d.get('assets') or [] if a.get('name')}}


def sums(text):
    """SHA256SUMS.txt -> {file name: sha256}."""
    out = {}
    for line in text.splitlines():
        m = re.match(r'^([0-9a-fA-F]{64})\s+\*?(.+?)\s*$', line)
        if m:
            out[m.group(2)] = m.group(1).lower()
    return out


def is_git(program_dir):
    return os.path.exists(os.path.join(program_dir, '.git'))


def apply_python(program_dir, rel=None, opener=None):
    """Downloads the release's Python zip, checks its SHA-256 and copies the program files over program_dir.
    Returns the version put in place."""
    if is_git(program_dir):
        raise UpdateError('This copy of MovieShelf is a git clone: run git pull in its folder to update it.')
    rel = rel or latest(opener)
    v = rel['version']
    name = f'MovieShelf-Python-{v}.zip'
    if name not in rel['assets'] or 'SHA256SUMS.txt' not in rel['assets']:
        raise UpdateError(f'Release {v} has no Python download.')
    want = sums(_get(rel['assets']['SHA256SUMS.txt'], 30, opener).decode('utf-8', 'replace')).get(name)
    if not want:
        raise UpdateError(f'Release {v} lists no checksum for {name}.')
    data = _get(rel['assets'][name], 300, opener)
    if hashlib.sha256(data).hexdigest() != want:
        raise UpdateError('The download does not match its checksum, so nothing was changed. Try again later.')
    with tempfile.TemporaryDirectory() as tmp:
        with zipfile.ZipFile(io.BytesIO(data)) as z:
            for n in z.namelist():   # nothing may land outside the folder
                if n.startswith('/') or '..' in n.replace('\\', '/').split('/'):
                    raise UpdateError('The download has an unsafe file name, so nothing was changed.')
            z.extractall(tmp)
        tops = [os.path.join(tmp, d) for d in os.listdir(tmp)]
        src = tops[0] if len(tops) == 1 and os.path.isdir(tops[0]) else tmp
        if not os.path.isdir(os.path.join(src, 'app', 'movieshelf')):
            raise UpdateError('The download is not a MovieShelf program, so nothing was changed.')
        for item in PROGRAM:
            s, d = os.path.join(src, item), os.path.join(program_dir, item)
            if not os.path.exists(s):
                continue
            if os.path.isdir(s):
                shutil.copytree(s, d, dirs_exist_ok=True)
            else:
                shutil.copy2(s, d)
    return v
