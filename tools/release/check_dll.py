"""Fail if a built DLL holds the current username or a home folder, including in its compressed debug data.

python3 -I tools/release/check_dll.py <dll> [<dll> ...]
"""
import getpass, struct, sys, zlib

bad = False
for path in sys.argv[1:]:
    data = open(path, 'rb').read()
    start = data.find(b'MPDB')
    debug = b''
    if start >= 0:
        size = struct.unpack('<I', data[start + 4:start + 8])[0]
        debug = zlib.decompressobj(-15).decompress(data[start + 8:], size)
    found = [name for name, part in (('file', data), ('debug data', debug))
             for word in (getpass.getuser(), '/Users/', '\\Users\\')
             if word.encode() in part or word.encode('utf-16le') in part]
    print(f'{"FOUND in " + ", ".join(sorted(set(found))) if found else "clean"} · {len(debug)} debug bytes · {path}')
    bad |= bool(found)
sys.exit(bad)
