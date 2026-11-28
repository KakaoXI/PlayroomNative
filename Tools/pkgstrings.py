"""Read-only: print printable ASCII strings from a byte range of a file."""
import re, sys
path, off, size = sys.argv[1], int(sys.argv[2], 0), int(sys.argv[3], 0)
minlen = int(sys.argv[4]) if len(sys.argv) > 4 else 6
with open(path, 'rb') as f:
    f.seek(off); data = f.read(size)
for m in re.finditer(rb'[\x20-\x7e]{%d,}' % minlen, data):
    print(hex(off + m.start()), m.group().decode()[:160])
