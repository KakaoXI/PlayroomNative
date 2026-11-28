"""Read-only: parse the \x7FCNT metadata container embedded in a PS5 \x7FFIH package and
export ONLY entries stored in plaintext (encrypted-entry flag clear). Never decrypts anything.
Usage: python -I Tools/cnt_meta.py <pkg> <cnt_offset_hex> [out_dir]"""
import os, struct, sys
pkg, base = sys.argv[1], int(sys.argv[2], 16)
out = sys.argv[3] if len(sys.argv) > 3 else None
with open(pkg, 'rb') as f:
    f.seek(base); h = f.read(0x40)
    assert h[:4] == b'\x7fCNT', 'not a CNT'
    n = struct.unpack_from('>I', h, 0x10)[0]
    tbl = struct.unpack_from('>I', h, 0x18)[0]
    f.seek(base + tbl); t = f.read(n * 32)
    ents = [struct.unpack_from('>IIIIII', t, i * 32) for i in range(n)]
    names = b''
    for e in ents:
        if e[0] == 0x0200:  # entry_names
            f.seek(base + e[4]); names = f.read(e[5])
    for eid, noff, fl1, fl2, off, sz in ents:
        nm = names[noff:names.find(b'\0', noff)].decode(errors='replace') if noff and names else ''
        enc = bool(fl1 & 0x80000000)
        print(f'{eid:#06x} {nm or "-":34} off={off:#010x} size={sz:>9} {"ENCRYPTED" if enc else "plain"}')
        if out and not enc and nm and sz:
            p = os.path.join(out, nm.replace('/', os.sep))
            os.makedirs(os.path.dirname(p) or out, exist_ok=True)
            f.seek(base + off)
            with open(p, 'wb') as w: w.write(f.read(sz))
