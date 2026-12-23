# SPDX-License-Identifier: AGPL-3.0-only
# Copyright (C) 2026 时夜
# Offline. Reads a ZIP without executing or extracting its contents.
import hashlib
import json
import sys
import zipfile
from pathlib import Path

def require(test, detail):
    if not test:
        raise ValueError(detail)

def verify(path, ref):
    h = hashlib.sha256()
    with path.open('rb') as f:
        for block in iter(lambda: f.read(1024 * 1024), b''):
            h.update(block)
        digest = h.hexdigest()
        require(digest in (ref['sourceSha256'], ref['windowsSha256']), 'ZIP mismatch')
        game = 'Ceobe-Bento-v' + ref['version']
        folder = game + ('-source/Desktop/' if digest == ref['sourceSha256'] else '/')
        with zipfile.ZipFile(f) as z:
            require(len(z.namelist()) == len(set(z.namelist())), 'Duplicate paths')
            for name, expected in ref['required'].items():
                require(hashlib.sha256(z.read(folder + name)).hexdigest() == expected, name)
            for theme, file, key in (('sami', 'year-study.json', 'parts'), ('sarkaz', 'replays.json', 'videos')):
                pages = json.loads(z.read(folder + 'data/' + theme + '/' + file))[key]
                for field, count in ref['caseCounts'][theme].items():
                    require(sum(len(page[field]) for page in pages) == count, theme + '/' + field)
    return {'version': ref['version'], 'sha256': digest, 'checked': len(ref['required']), 'counts': ref['caseCounts']}

if __name__ == '__main__':
    if len(sys.argv) != 2:
        raise SystemExit('python check_casebook.py <path-to-original-zip>')
    reference = json.loads(Path(__file__).with_name('reference.json').read_text('utf-8'))
    try:
        print(json.dumps(verify(Path(sys.argv[1]), reference), ensure_ascii=False, indent=2))
    except (ValueError, OSError, KeyError, zipfile.BadZipFile) as e:
        raise SystemExit('Check failed: ' + str(e))
