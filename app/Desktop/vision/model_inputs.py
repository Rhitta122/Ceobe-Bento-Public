"""Vision workers pin one model generation. No code is loaded from the data store."""
import hashlib
import io
import json
import os
from pathlib import Path
import re
import zipfile

_ROOT = Path(__file__).resolve().parent
_LIMIT = 32 * 1024 * 1024
_ALLOWED = {'vision/corridor.onnx', 'vision/detectors.npz'}
_ALLOWED.update('vision/sarkaz/' + name + '.npz'
                for name in ('bank', 'duo', 'meter', 'selection', 'verbs'))
_ALLOWED.update('vision/sui/' + name + '.npz'
                for name in ('bank', 'cloud', 'extra', 'extra2', 'north', 'resource', 'resource2'))


def _unique(items):
    result = dict(items)
    if len(result) != len(items):
        raise ValueError('duplicate vision model field')
    return result


def _read_manifest():
    raw = os.environ.get('TIDE_VISION_MODELS') or '{}'
    records = json.loads(raw, object_pairs_hook=_unique)
    if not isinstance(records, dict) or not records.keys() <= _ALLOWED:
        raise ValueError('invalid vision model index')
    for record in records.values():
        if (not isinstance(record, dict) or record.keys() != {'path', 'sha256'}
                or not isinstance(record['path'], str) or not Path(record['path']).is_absolute()
                or record['path'].startswith(('\\\\', '//')) or '\x00' in record['path']
                or not isinstance(record['sha256'], str) or not re.fullmatch('[a-f0-9]{64}', record['sha256'])):
            raise ValueError('invalid vision model reference')
    return records


_MODELS = _read_manifest()


def _source(path):
    if not _MODELS:
        return None
    # Both regions have a bank.npz. Resolve the packaged name, never its leaf alone.
    try:
        name = Path(path).relative_to(_ROOT).as_posix()
    except ValueError:
        return None
    return _MODELS.get('vision/' + name)


def available(path):
    return _source(path) is not None or Path(path).is_file()


def payload(path):
    record = _source(path)
    if record is None:
        return Path(path).read_bytes()
    # No fallback after a match: a corrupt update must not mix model generations.
    with open(record['path'], 'rb') as stream:
        size = os.fstat(stream.fileno()).st_size
        if not 0 < size <= _LIMIT:
            raise ValueError('invalid vision model size')
        blob = stream.read(size + 1)
    if len(blob) != size or hashlib.sha256(blob).hexdigest() != record['sha256']:
        raise ValueError('invalid vision model digest')
    return blob


def decode(blob):
    import numpy as np
    data = io.BytesIO(blob)
    if _MODELS:
        with zipfile.ZipFile(data) as archive:
            entries = archive.infolist()
            if (not 0 < len(entries) <= 1024 or sum(z.file_size for z in entries) > _LIMIT
                    or len({z.filename for z in entries}) != len(entries)
                    or any(not z.filename.endswith('.npy') or '/' in z.filename or '\\' in z.filename
                           or z.flag_bits & 1 or z.file_size < 1 for z in entries)):
                raise ValueError('invalid vision template archive')
        data.seek(0)
    return np.load(data, allow_pickle=False)


def bank(path):
    return decode(payload(path))
