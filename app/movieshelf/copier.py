"""Copy the files of chosen movies to another folder or drive (a USB stick, a friend's disk).

A movie with a folder of its own is copied as that whole folder, so its subtitles, extras and poster come along.
A movie whose file shares a folder with other movies is copied as its file plus the files beside it that carry
the same name (Movie.srt, Movie.en.srt, Movie.nfo). The originals are never changed. A file that is already at
the destination is skipped (never overwritten), so a stopped copy continues where it ended.
The same rules as the Windows app (MovieShelf.Core/Copier.cs)."""
import os
import shutil

from . import checker

CHUNK = 4 * 1024 * 1024


def _norm(p):
    return os.path.normcase(os.path.normpath(os.path.abspath(p)))


def items_for(paths, roots=()):
    """What to copy for one movie whose video files are `paths`: a list of (source, name at the destination),
    the source being a folder or a file. `roots` are the movie folders from the settings: a movie lying
    directly in one of them has no folder of its own."""
    paths = [p for p in paths if p and os.path.isfile(p)]
    own = {_norm(p) for p in paths}
    rootset = {_norm(r) for r in roots if r}
    out, seen = [], set()
    for p in paths:
        folder = os.path.dirname(p)
        nf = _norm(folder)
        if nf in seen:
            continue
        try:
            names = os.listdir(folder)
        except OSError:
            names = []
        others = [n for n in names if os.path.splitext(n)[1].lower() in checker.VIDEO_EXT
                  and _norm(os.path.join(folder, n)) not in own]
        if nf not in rootset and not others and os.path.dirname(nf) != nf:
            seen.add(nf)
            out.append((folder, os.path.basename(os.path.normpath(folder))))
            continue
        stem = os.path.splitext(os.path.basename(p))[0].lower()
        for n in sorted(names):
            full = os.path.join(folder, n)
            low = n.lower()
            if os.path.isfile(full) and (low == os.path.basename(p).lower() or
                                         (low.startswith(stem + '.') and os.path.splitext(n)[1].lower() not in checker.VIDEO_EXT)):
                if _norm(full) not in seen:
                    seen.add(_norm(full))
                    out.append((full, n))
    return out


def files_of(src, name):
    """(source file, path relative to the destination, size) for every file one item copies."""
    if os.path.isfile(src):
        return [(src, name, os.path.getsize(src))]
    out = []
    for d, _, names in os.walk(src):
        for n in sorted(names):
            full = os.path.join(d, n)
            try:
                out.append((full, os.path.join(name, os.path.relpath(full, src)), os.path.getsize(full)))
            except OSError:
                pass
    return out


def plan(movies, dest, roots=()):
    """What a copy of these movies to `dest` would do: {files: [(src, dst, size, skip)], bytes, skip_bytes, missing, free}.
    `movies` are (title, [video paths]) pairs."""
    files, missing, done = [], [], set()
    for title, paths in movies:
        items = items_for(paths, roots)
        if not items:
            missing.append(title)
        for src, name in items:
            for f, rel, size in files_of(src, name):
                dst = os.path.join(dest, rel)
                if _norm(dst) in done:
                    continue
                done.add(_norm(dst))
                skip = os.path.exists(dst)   # never overwritten: a file of that name is already there
                files.append((f, dst, size, skip))
    try:
        free = shutil.disk_usage(dest if os.path.isdir(dest) else os.path.dirname(os.path.abspath(dest)) or '.').free
    except OSError:
        free = None
    total = sum(s for *_, s, k in files if not k)
    return {'files': files, 'bytes': total, 'skip_bytes': sum(s for *_, s, k in files if k),
            'skip': sum(1 for *_, k in files if k), 'missing': missing, 'free': free}


def check_dest(dest, movies):
    """An error message for a destination that cannot be used, or ''."""
    if not dest or not os.path.isabs(dest):
        return 'Choose a full folder path, like E:\\Movies.'
    nd = _norm(dest)
    for _, paths in movies:
        for p in paths:
            src = _norm(os.path.dirname(p))
            if nd == src or nd.startswith(src + os.sep):
                return 'The destination is inside a folder being copied. Choose another folder.'
    return ''


def copy(movies, dest, roots, progress, log):
    """Copies, reporting bytes done through progress(stage, done, total), which raises to stop.
    A file stopped half-way is removed, so it is copied again next time. Returns (copied, skipped, failed)."""
    p = plan(movies, dest, roots)
    total, done = p['bytes'], 0
    copied = skipped = 0
    failed = []
    progress('Copying files', 0, total)
    for src, dst, size, skip in p['files']:
        if skip:
            skipped += 1
            continue
        part = dst + '.part'
        try:
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            with open(src, 'rb') as fi, open(part, 'wb') as fo:
                while True:
                    buf = fi.read(CHUNK)
                    if not buf:
                        break
                    fo.write(buf)
                    done += len(buf)
                    progress('Copying files', done, total)
            shutil.copystat(src, part)
            os.replace(part, dst)
            copied += 1
        except OSError as e:
            failed.append(f'{src}: {e.strerror or e}')
            log(f'Could not copy {src}: {e.strerror or e}')
            try:
                os.remove(part)
            except OSError:
                pass
            if getattr(e, 'errno', None) == 28:   # the disk is full: the rest cannot fit either
                break
        except BaseException:
            try:
                os.remove(part)
            except OSError:
                pass
            raise
    return copied, skipped, failed
