r"""Several separate libraries ("lists"), switched from the top bar: a home collection, a children's one, a friend's disk.

Each list is a library of its own, with its own database, settings, list files, movie folders, keys and backups.
Only what is the same for every list is shared: the downloaded IMDb data (and the index built from it), the posters,
the person photos and online.db (what TMDB, OMDb, Wikidata and the AI gave: see shared.py), which stay in the home folder's data folder. The first list is the home folder itself, so an existing library is
simply the first list; the others live in lists\<id> below it. lists.json in the home folder names them and says which
one is open. The Windows app reads and writes the same file (MovieShelf.Core/Lists.cs)."""
import json
import os
import re
import shutil
import time

FILE = 'lists.json'
MAIN = 'main'
DEFAULT_NAME = 'My movies'


def _path(home):
    return os.path.join(home, FILE)


def load(home):
    """{'current': id, 'lists': [{'id', 'name'}]}; the first list is always there, and the current one exists."""
    reg = {}
    try:
        with open(_path(home), encoding='utf-8-sig') as f:
            reg = json.load(f)
    except (OSError, ValueError):
        pass
    items = [x for x in reg.get('lists') or [] if isinstance(x, dict) and re.fullmatch(r'[a-z0-9-]{1,40}', str(x.get('id', '')))]
    seen, out = set(), []
    for x in items:
        if x['id'] in seen or (x['id'] != MAIN and not os.path.isdir(root_of(home, x['id']))):
            continue
        seen.add(x['id'])
        out.append({'id': x['id'], 'name': str(x.get('name') or '').strip()[:60] or DEFAULT_NAME})
    if MAIN not in seen:
        out.insert(0, {'id': MAIN, 'name': DEFAULT_NAME})
    cur = reg.get('current')
    if cur not in {x['id'] for x in out}:
        cur = MAIN
    return {'current': cur, 'lists': out}


def save(home, reg):
    os.makedirs(home, exist_ok=True)
    tmp = _path(home) + '.tmp'
    with open(tmp, 'w', encoding='utf-8') as f:
        json.dump({'current': reg['current'], 'lists': reg['lists']}, f, indent=2, ensure_ascii=False)
    os.replace(tmp, _path(home))


def root_of(home, lid):
    """The folder a list's library lives in (its data folder is data below it)."""
    return home if lid == MAIN else os.path.join(home, 'lists', lid)


def clean_name(name):
    name = re.sub(r'\s+', ' ', str(name or '')).strip()[:60]
    if not name:
        raise ValueError('Give the list a name.')
    return name


def create(home, name):
    """Makes a new, empty list and returns its id. It opens with the first-run steps, since it has no settings yet."""
    name = clean_name(name)
    reg = load(home)
    if any(x['name'].lower() == name.lower() for x in reg['lists']):
        raise ValueError('There is already a list with that name.')
    base = re.sub(r'[^a-z0-9]+', '-', name.lower()).strip('-')[:24] or 'list'
    lid, n = base, 2
    while lid in (MAIN, 'removed') or lid in {x['id'] for x in reg['lists']} or os.path.exists(root_of(home, lid)):
        lid, n = f'{base}-{n}', n + 1
    os.makedirs(os.path.join(root_of(home, lid), 'data'), exist_ok=True)
    reg['lists'].append({'id': lid, 'name': name})
    save(home, reg)
    return lid


def rename(home, lid, name):
    name = clean_name(name)
    reg = load(home)
    if any(x['name'].lower() == name.lower() and x['id'] != lid for x in reg['lists']):
        raise ValueError('There is already a list with that name.')
    for x in reg['lists']:
        if x['id'] == lid:
            x['name'] = name
            save(home, reg)
            return
    raise ValueError('No such list.')


def set_current(home, lid):
    reg = load(home)
    if lid not in {x['id'] for x in reg['lists']}:
        raise ValueError('No such list.')
    reg['current'] = lid
    save(home, reg)


def remove(home, lid):
    """Takes a list away. Its folder is not deleted: it is moved to lists\removed, from where it can be brought back by hand.
    The first list and the open one cannot be removed."""
    reg = load(home)
    if lid == MAIN:
        raise ValueError('The first list cannot be removed.')
    if lid == reg['current']:
        raise ValueError('Open another list first.')
    if lid not in {x['id'] for x in reg['lists']}:
        raise ValueError('No such list.')
    src = root_of(home, lid)
    if os.path.isdir(src):
        dst = os.path.join(home, 'lists', 'removed', f'{lid}-{time.strftime("%Y%m%d-%H%M%S")}')
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.move(src, dst)
    reg['lists'] = [x for x in reg['lists'] if x['id'] != lid]
    save(home, reg)
