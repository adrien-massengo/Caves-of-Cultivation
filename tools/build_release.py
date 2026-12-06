#!/usr/bin/env python3
"""Build installable ZIP archives of the Caves of Cultivation mods from this repository.

Each folder under mods/ that holds a manifest.json becomes one archive whose single root is the mod folder, ready to
be extracted into the game's Mods folder:

    dist/<Folder>-<Version>.zip      (root entry: <Folder>/manifest.json)
    dist/SHA256SUMS.txt              (one line per archive)

The archives are deterministic: entries sorted by their path text, fixed timestamps (1980-01-01), regular-file mode
0644, DEFLATE level 9, no directory entries, no file outside the mod folder. This is the same layout the project uses
for its release archives, so on the same Python/zlib a build from an unchanged checkout reproduces the published
archive bytes (only the file name differs unless --suffix/--stem are used; SHA256SUMS.txt lists the archives in
folder order). Files that a mod does not need at run time are left
out (see EXCLUDE). Nothing is installed.

usage:
  python tools/build_release.py [--repo DIR] [--out DIR] [--only FOLDER[,FOLDER...]] [--suffix TEXT]
                                [--stem FOLDER=STEM ...]
    --repo    repository root (default: the folder above this script)
    --out     output folder (default: <repo>/dist; created if missing; existing archives of the same name are replaced)
    --only    build only these mod folders (default: every folder under mods/ with a manifest.json)
    --suffix  text appended to the archive stem (default: none); write it with "=" when it starts with a dash,
              e.g. --suffix=-rc1
    --stem    archive name stem for one folder instead of the folder name, e.g.
              --stem QudEvolutionBenchmark=CavesOfCultivation (the archive root stays the folder name)
Python 3.8+, standard library only.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import stat
import sys
import zipfile
from pathlib import Path, PurePosixPath

EXCLUDE = [r'(^|/)\.gitkeep$', r'\.plan\.md$', r'\.meta$', r'(^|/)__pycache__/', r'\.pyc$', r'(^|/)\.DS_Store$',
           r'(^|/)Thumbs\.db$']


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def build_one(mod: Path, out: Path, suffix: str, stem: str | None = None) -> tuple[Path, int, str]:
    man = json.loads(mod.joinpath('manifest.json').read_text(encoding='utf-8-sig'))
    version = str(man.get('Version', '0'))
    if not re.fullmatch(r'[0-9A-Za-z.+-]+', version):
        raise SystemExit('unsafe version string in %s/manifest.json: %r' % (mod.name, version))
    files = []
    for f in mod.rglob('*'):
        if not f.is_file():
            continue
        rel = f.relative_to(mod).as_posix()
        if any(re.search(x, rel) for x in EXCLUDE):
            continue
        files.append((rel, f))
    files.sort(key=lambda rf: rf[0])          # plain text order of the relative path (platform independent)
    target = out / ('%s-%s%s.zip' % (stem or mod.name, version, suffix))
    tmp = target.with_suffix('.zip.tmp')
    with zipfile.ZipFile(tmp, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for rel, f in files:
            info = zipfile.ZipInfo(str(PurePosixPath(mod.name) / rel), (1980, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = (stat.S_IFREG | 0o644) << 16
            info.create_system = 3
            z.writestr(info, f.read_bytes(), compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    tmp.replace(target)
    return target, len(files), sha256(target.read_bytes())


def main(argv=None) -> int:
    here = Path(__file__).resolve().parent
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('--repo', default=str(here.parent))
    ap.add_argument('--out')
    ap.add_argument('--only')
    ap.add_argument('--suffix', default='')
    ap.add_argument('--stem', action='append', default=[], metavar='FOLDER=STEM')
    a = ap.parse_args(argv)
    stems = {}
    for s in a.stem:
        folder, sep, name = s.partition('=')
        if not sep or not re.fullmatch(r'[0-9A-Za-z._+-]+', name):
            print('bad --stem %r (expected FOLDER=STEM)' % s, file=sys.stderr)
            return 2
        stems[folder] = name
    repo = Path(a.repo).resolve()
    out = Path(a.out).resolve() if a.out else repo / 'dist'
    mods = sorted(p.parent for p in (repo / 'mods').glob('*/manifest.json'))
    if a.only:
        wanted = set(a.only.split(','))
        mods = [m for m in mods if m.name in wanted]
        missing = wanted - {m.name for m in mods}
        if missing:
            print('unknown mod folder(s): %s' % ', '.join(sorted(missing)), file=sys.stderr)
            return 2
    if not mods:
        print('no mod folders with a manifest.json under %s' % (repo / 'mods'), file=sys.stderr)
        return 2
    out.mkdir(parents=True, exist_ok=True)
    lines = []
    for m in mods:
        target, n, digest = build_one(m, out, a.suffix, stems.get(m.name))
        print('%s  %d files  %d bytes  sha256 %s' % (target.name, n, target.stat().st_size, digest))
        lines.append('%s  %s\n' % (digest, target.name))
    (out / 'SHA256SUMS.txt').write_text(''.join(lines), encoding='utf-8', newline='\n')
    print('wrote %s' % (out / 'SHA256SUMS.txt'))
    return 0


if __name__ == '__main__':
    sys.exit(main())
