#!/usr/bin/env python3
"""Refresh a pinned program-only installation kit on the owner's Windows build station.

The builder supplies two project binaries and the launcher. No installed game directory or user settings
are accepted as input. The application is assembled in memory from the pinned loader, never recursively
copied from an installed game. Review the resulting digest before updating the pin.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

from private_kit import ROOT, LAUNCHER, check, entries, digest, ordinary
from stage import has_hook_traces, PLUGIN_MARKERS

PLUGIN = 'BepInEx/plugins/SoloStone.Plugin.dll'
ENGINE = 'BepInEx/plugins/SabberStoneCore.dll'
MONOMOD = 'BepInEx/core/MonoMod.Utils.dll'
STOCK_MONOMOD = '9d1495f147ac93c4f81f84538c1a326e8f8a6aefc78d6289d798f3ce1162c5e9'
UNICODE_MONOMOD = '751d0ac33ef4cbd510be4520a82754e7b64135bd64cf1d11c539b7d6555895ac'


def assemble(args):
    base = json.loads((ROOT / '.ci/offline-runtime.json').read_text(encoding='utf-8'))
    check(re.fullmatch(r'[0-9a-f]{40}', args.revision), 'Use the full source revision')
    check(re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9]+(?:\.[A-Za-z0-9]+)*)?', args.version),
          'Use a release version')
    check(digest(args.baseline) == base['sha256'], 'Expected the approved runtime input')
    with ZipFile(args.baseline) as z:
        files = {p: z.read(p) for p in entries(z) if p.startswith('app/')}
    check(files and {f.name for f in args.launcher.iterdir()} == LAUNCHER, 'Invalid launcher folder')
    release = json.loads(files['app/release.json'])
    payload = json.loads(files['app/payload.json'])
    check(release['sourceRevision'] == payload['sourceRevision'] == base['source_revision'] and
          release['version'] == base['version'], 'Invalid source attribution')
    check({p for p in files if p.startswith('app/payload/')} == {'app/payload/' + n for n in payload['files']},
          'Unexpected loader input')
    for name, sha in payload['files'].items():
        check(hashlib.sha256(files['app/payload/' + name]).hexdigest() == sha.lower(), 'Bad loader input')
    original = payload['files'].get(MONOMOD, '').lower()
    check(original in {STOCK_MONOMOD, UNICODE_MONOMOD}, 'Unknown Windows loader base')
    compatible = getattr(args, 'unicode_loader', None)
    if compatible is not None:
        ordinary(compatible)
        data = compatible.read_bytes()
        check(len(data) == 187392 and hashlib.sha256(data).hexdigest() == UNICODE_MONOMOD,
              'The MonoMod compatibility build does not match the reviewed binary')
        files['app/payload/' + MONOMOD] = data
        payload['files'][MONOMOD] = UNICODE_MONOMOD.upper()
    check(payload['files'][MONOMOD].lower() == UNICODE_MONOMOD,
          'Build the Windows compatibility dependency and supply --unicode-loader')
    for name in LAUNCHER:
        path = args.launcher / name
        ordinary(path)
        if name.endswith('.dll'):
            check(files['app/' + name] == path.read_bytes(), 'Framework change needs a fresh loader review')
        files['app/' + name] = path.read_bytes()
    check(not has_hook_traces(args.launcher / 'SoloStone.exe'), 'Launcher built with test control')
    for name, key in ((ENGINE, 'engineSha256'), (PLUGIN, 'pluginSha256')):
        binary = args.components / name.rsplit('/', 1)[-1]
        ordinary(binary)
        data = binary.read_bytes()
        check(data.startswith(b'MZ') and not has_hook_traces(binary, PLUGIN_MARKERS), 'Unsafe component')
        if name == PLUGIN:
            check(b'NativeChallengeLobby' in data and b'ChangePlaySettings' in data, 'Missing direct play plugin')
        payload[key] = payload['files'][name] = hashlib.sha256(data).hexdigest().upper()
        files['app/payload/' + name] = data
    release['sourceRevision'] = payload['sourceRevision'] = args.revision
    release['version'] = args.version
    for name, value in [('release', release), ('payload', payload)]:
        files['app/' + name + '.json'] = (json.dumps(value, indent=2, sort_keys=True) + '\n').encode('ascii')
    for name in ['LICENSE', 'NOTICE', 'LICENSE-ADDITIONAL-PERMISSION.md']:
        files['app/' + name] = (ROOT / name).read_bytes()
    files['app/NOTICE'] += b'\n\n' + (ROOT / 'arena' / 'NOTICES.md').read_bytes()
    source_note = ('Private tester build. The operator retains the corresponding source archive.\n'
                   'The component source revision below identifies the exact local Git tree.\n'
                   if getattr(args, 'local_tree', False) else
                   'Program sources and build instructions are included in the corresponding GitHub release.\n')
    files['app/SOURCE.txt'] = (
        f'FreeHearthstone {args.version} (community fork of SoloStone)\n'
        + source_note +
        'https://github.com/xue-ding-e/FreeHearthstone\n'
        f'Component source revision: {args.revision}\n'
        'Upstream source: https://github.com/KeyStarr/SoloStone\n'
        'See LICENSE, LICENSE-ADDITIONAL-PERMISSION.md, NOTICE, LICENSES and docs/BUILDING.md.\n'
        'The release contains no game client. No ownership of third-party content is claimed.\n').encode('ascii')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(args.output, 'x') as out:
        for name, contents in sorted(files.items()):
            info = ZipInfo(name, (2000, 1, 1, 0, 0, 0))
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            out.writestr(info, contents, compress_type=ZIP_DEFLATED, compresslevel=6)
    print(json.dumps({'tag': 'runtime-v' + args.version, 'version': args.version, 'source_revision': args.revision,
                      'sha256': digest(args.output), 'rules_sha256': payload['engineSha256'].lower(),
                      'monomod_utils_sha256': payload['files'][MONOMOD].lower(),
                      'plugin_sha256': payload['pluginSha256'].lower(),
                      'launcher_sha256': digest(args.launcher / 'SoloStone.exe')}, indent=2))


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--local-tree', action='store_true', help='Use the private Git tree ID with an operator-retained source archive')
    ap.add_argument('--unicode-loader', type=Path, help='Reviewed net35 MonoMod.Utils with display-name assembly import')
    for arg in ('baseline', 'components', 'launcher', 'output'):
        ap.add_argument('--' + arg, type=Path, required=True)
    for arg in ('version', 'revision'):
        ap.add_argument('--' + arg, required=True)
    assemble(ap.parse_args())
