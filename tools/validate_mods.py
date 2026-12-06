#!/usr/bin/env python3
"""Static checks for the Caves of Cultivation mods in this repository (no game, no Unity).

Checks:
  1. every mods/<Folder>/manifest.json parses and has ID, Title and Version; mod IDs are unique;
  2. every .xml file under mods/ is well-formed;
  3. every texture path the gameplay mod's XML files reference (attribute values like "QEB/....png") exists under
     mods/QudEvolutionBenchmark/Textures/, and every <asset> row of EvolutionCatalog.xml matches its SHA-256;
  4. the evolution graph of EvolutionCatalog.xml: one incoming edge per non-starter form, edges join forms that
     exist, every starter has at least two primary branches and every path has at least four transformations
     after its starter (rank 1-5 inclusive of ascension routes branching at rank 2);
  5. every mod folder carries its LICENSE.md; the effects mod's shader bundle is reported (present / missing);
  6. no file of the repository's mods/ folder is a game binary (*.dll, *.exe, *.pdb).

It prints the catalogue counts (starters, primary branches, Holy / Demonic ascension routes, forms, evolutions).
A PASS here is static evidence only; it is not a game test.

usage:  python tools/validate_mods.py [--repo DIR] [--json OUT]
exit:   0 all checks pass, 1 a check failed, 2 the repository layout was not found
Python 3.8+, standard library only.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

GAMEPLAY = 'QudEvolutionBenchmark'
EFFECTS = 'QebCelestialFx'
TEX_REF = re.compile(r'^QEB/[^"<>|]+\.png$')


def catalog_counts(cat: Path):
    root = ET.parse(cat).getroot()
    forms = {f.get('Id'): f for f in root.iter('form')}
    edges = list(root.iter('edge'))
    starters = [f for f in forms.values() if f.get('Rank') == '0']
    paths = collections.defaultdict(list)
    for f in forms.values():
        if f.get('Path') not in (None, '', 'none'):
            paths[f.get('Path')].append(f)
    primary = {p for p, fs in paths.items() if min(int(f.get('Rank')) for f in fs) == 1}
    routes = {p for p in paths if p not in primary}
    align = collections.Counter()
    for p in routes:
        a = {f.get('Alignment') for f in paths[p]}
        align['/'.join(sorted(x for x in a if x))] += 1
    return dict(root=root, forms=forms, edges=edges, starters=starters, paths=paths, primary=primary, routes=routes,
                route_alignment=dict(align))


def main(argv=None) -> int:
    here = Path(__file__).resolve().parent
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('--repo', default=str(here.parent))
    ap.add_argument('--json')
    a = ap.parse_args(argv)
    repo = Path(a.repo).resolve()
    mods_dir = repo / 'mods'
    if not (mods_dir / GAMEPLAY / 'manifest.json').exists():
        print('layout not found: %s' % (mods_dir / GAMEPLAY / 'manifest.json'), file=sys.stderr)
        return 2
    fails, notes = [], []

    ids = {}
    for man in sorted(mods_dir.glob('*/manifest.json')):
        try:
            m = json.loads(man.read_text(encoding='utf-8-sig'))
        except ValueError as e:
            fails.append('manifest does not parse: %s (%s)' % (man.parent.name, e))
            continue
        for k in ('ID', 'Title', 'Version'):
            if not m.get(k):
                fails.append('%s/manifest.json has no %s' % (man.parent.name, k))
        if m.get('ID') in ids:
            fails.append('duplicate mod ID %s' % m.get('ID'))
        ids[m.get('ID')] = (man.parent.name, m.get('Version'))
        if not (man.parent / 'LICENSE.md').exists():
            fails.append('%s has no LICENSE.md' % man.parent.name)
    notes.append('mods: ' + ', '.join('%s %s (%s)' % (v[0], v[1], k) for k, v in sorted(ids.items(), key=lambda x: x[1])))

    n_xml = 0
    for x in sorted(mods_dir.rglob('*.xml')):
        n_xml += 1
        try:
            ET.parse(x)
        except ET.ParseError as e:
            fails.append('XML not well-formed: %s (%s)' % (x.relative_to(repo).as_posix(), e))
    notes.append('%d XML files parsed' % n_xml)

    gp = mods_dir / GAMEPLAY
    tex = gp / 'Textures'
    refs = set()
    for x in sorted(gp.glob('*.xml')):
        try:
            for el in ET.parse(x).getroot().iter():
                for v in el.attrib.values():
                    if TEX_REF.match(v):
                        refs.add(v)
        except ET.ParseError:
            pass
    missing = sorted(r for r in refs if not (tex / r).is_file())
    if missing:
        fails.append('%d referenced textures missing, e.g. %s' % (len(missing), ', '.join(missing[:5])))
    notes.append('%d distinct texture references, %d missing' % (len(refs), len(missing)))

    cat = gp / 'EvolutionCatalog.xml'
    counts = {}
    if cat.exists():
        c = catalog_counts(cat)
        bad_sha = 0
        for asset in c['root'].iter('asset'):
            p = tex / asset.get('Tile', '')
            if p.is_file() and asset.get('SHA256') and hashlib.sha256(p.read_bytes()).hexdigest() != asset.get('SHA256'):
                bad_sha += 1
        if bad_sha:
            fails.append('%d <asset> rows do not match their PNG SHA-256' % bad_sha)
        incoming = collections.Counter(e.get('To') for e in c['edges'])
        for e in c['edges']:
            if e.get('From') not in c['forms'] or e.get('To') not in c['forms']:
                fails.append('edge %s joins unknown forms' % e.get('Id'))
        for fid, f in c['forms'].items():
            want = 0 if f.get('Rank') == '0' else 1
            if incoming[fid] != want:
                fails.append('form %s has %d incoming edges (expected %d)' % (fid, incoming[fid], want))
        per_starter = collections.Counter()
        for p in c['primary']:
            per_starter[c['paths'][p][0].get('Starter')] += 1
        for s in c['starters']:
            if per_starter[s.get('Id')] < 2:
                fails.append('starter %s has %d primary branches (< 2)' % (s.get('Id'), per_starter[s.get('Id')]))
        for p in c['primary']:
            if len(c['paths'][p]) < 4:
                fails.append('primary path %s has %d forms (< 4)' % (p, len(c['paths'][p])))
        levels = collections.Counter((e.get('Level')) for e in c['edges'])
        counts = dict(starters=len(c['starters']), primary_branches=len(c['primary']),
                      ascension_routes=len(c['routes']), route_alignment=c['route_alignment'],
                      forms=len(c['forms']), evolutions=len(c['edges']),
                      edge_levels=dict(sorted(levels.items(), key=lambda kv: int(kv[0]) if kv[0] and kv[0].isdigit() else 0)))
        notes.append('catalogue: %(starters)d starters, %(primary_branches)d primary branches, %(ascension_routes)d '
                     'ascension routes, %(forms)d forms, %(evolutions)d evolutions' % counts)
    else:
        fails.append('EvolutionCatalog.xml not found')

    bundle = mods_dir / EFFECTS / 'Bundles' / 'windows' / 'qebfx_windows'
    if (mods_dir / EFFECTS).exists():
        notes.append('effects shader bundle: %s' % ('present (%d bytes)' % bundle.stat().st_size if bundle.exists()
                                                    else 'MISSING (build it, see docs/BUILDING.md)'))
    bins = [p.relative_to(repo).as_posix() for p in mods_dir.rglob('*') if p.suffix.lower() in ('.dll', '.exe', '.pdb')]
    if bins:
        fails.append('binaries under mods/: %s' % ', '.join(bins[:5]))

    for n in notes:
        print('  ' + n)
    for f in fails[:50]:
        print('FAIL ' + f)
    print('VALIDATE %s (%d failures)' % ('PASS' if not fails else 'FAIL', len(fails)))
    if a.json:
        Path(a.json).write_text(json.dumps(dict(ok=not fails, failures=fails, notes=notes, counts=counts), indent=1),
                                encoding='utf-8')
    return 0 if not fails else 1


if __name__ == '__main__':
    sys.exit(main())
