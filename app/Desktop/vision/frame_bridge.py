"""Private stdin/stdout for BlackFlow. One request at a time, no files or socket.
Integer fields are little endian. Failure to frame the stream ends the worker;
the parent discards the observation instead of reusing a preceding response.
"""
import json
from pathlib import Path
import struct
import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from read_map import scan_frame, base, np

HEADER = struct.Struct('<4sIiiiII')  # magic, id, w, h, floor, number of OCR bytes, options
REPLY = struct.Struct('<4sIi')      # magic, id, positive batch count or negative JSON byte count
INTEGER = struct.Struct('<i')
BATCH = 24
MARGIN = 0.02
MAX_PIXELS = 4096 * 8192

def exact(src, size):
    b = src.read(size)
    if len(b) != size:
        raise EOFError()
    return b

def predict(patches, submit):
    """Preserve the stock classifier on either decision boundary.
    A missing, malformed or nonfinite engine output never becomes a road.
    Each forwarded tensor has identical RGB sampling and normalization.
    """
    scores = []
    for off in range(0, len(patches), BATCH):
        part = patches[off:off+BATCH]
        data = base.corridor_input(part)
        result = submit(data)
        if result is None or len(result) != len(part) or not np.isfinite(result).all():
            return None
        scores.extend(float(s) for s in result)
    # Threshold 0 is used by the second look at dim corridors. The raw
    # classifier threshold is used for both horizontal and vertical edges.
    borderline = [i for i,value in enumerate(scores)
                  if min(abs(value), abs(value-base.NET_THRESHOLD)) <= MARGIN]
    if borderline:
        check = base.local_scores([patches[i] for i in borderline])
        for index, value in zip(borderline, check, strict=True):
            scores[index] = value
    return scores

def frame(head, src, dst):
    magic, serial, width, height, hint, text_size, fast = HEADER.unpack(head)
    if (magic != b'BMF1' or serial == 0 or fast not in (0, 1)
            or min(width,height) < 1 or width*height > MAX_PIXELS
            or text_size < 2 or text_size > 4*1024**2):
        raise ValueError()
    words = json.loads(exact(src, text_size).decode('utf8'))
    if not isinstance(words, list) or len(words) > 1024:
        raise ValueError()
    bgr = np.frombuffer(exact(src, width*height*3), dtype=np.uint8).reshape(height, width, 3)
    def submit(tensor):
        nonlocal fast
        if not fast:
            return None
        size = len(tensor)
        dst.write(REPLY.pack(b'BMR1', serial, size))
        dst.write(memoryview(tensor).cast('B'))
        dst.flush()
        (n,) = INTEGER.unpack(exact(src, 4))
        if n == 0:
            fast = 0
            return None
        if n != size:
            raise ValueError()
        return np.frombuffer(exact(src, n*4), dtype='<f4')
    def native(patches):
        return predict(patches, submit)
    board = scan_frame(bgr, hint, words, native if fast else None)
    payload = json.dumps(board, allow_nan=False, ensure_ascii=False, separators=(',',':')).encode('utf8')
    if not 0 < len(payload) <= 1024**2:
        raise ValueError()
    dst.write(REPLY.pack(b'BMR1', serial, -len(payload)))
    dst.write(payload)
    dst.flush()

def serve(src, dst):
    while True:
        head = src.read(HEADER.size)
        if not head:
            break
        frame(head, src, dst)

if __name__ == '__main__':
    try:
        serve(sys.stdin.buffer, sys.stdout.buffer)
    except (BrokenPipeError, EOFError, ValueError, TypeError, KeyError, OverflowError, struct.error):
        sys.exit(2)
