"""Read-only PS5 PKG (\x7FFIH) scanner: entropy profile + plaintext markers. Never writes to the input."""
import math, sys, os, collections
path = sys.argv[1]
size = os.path.getsize(path)
def ent(b):
    c = collections.Counter(b); n = len(b)
    return -sum(v/n*math.log2(v/n) for v in c.values()) if n else 0
markers = [b'PPSA01325', b'\x89PNG', b'\x7fELF', b'param.json', b'"titleId"', b'eboot', b'sce_sys', b'PFSC', b'\x4fSCE', b'\x54\x14\xf5\xee']
with open(path, 'rb') as f:
    print(f"size={size} ({size/2**30:.2f} GiB)")
    print("entropy profile (1 MiB samples):")
    for i in range(48):
        off = (size * i) // 48 & ~0xFFFF
        f.seek(off); b = f.read(1 << 20)
        print(f"  {off:#014x} H={ent(b):.3f}")
    f.seek(0); head = f.read(64 << 20)
    for m in markers:
        idx = head.find(m); hits = []
        while idx != -1 and len(hits) < 5:
            hits.append(hex(idx)); idx = head.find(m, idx + 1)
        print(f"marker {m!r}: {hits}")
