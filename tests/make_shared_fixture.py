import struct as s
from pathlib import Path

root = Path(__file__).parent / 'bin'
root.mkdir(exist_ok=True)
b = bytearray(0xc00)
b[:2] = b'MZ'
s.pack_into('<I', b, 60, 0x80)
b[0x80:0x84] = b'PE\0\0'
s.pack_into('<HHIIIHH', b, 0x84, 0x14c, 4, 0, 0, 0, 0xe0, 0x2102)
o = 0x98
s.pack_into('<H', b, o, 0x10b)
s.pack_into('<III', b, o+4, 0x200, 0x600, 0)
s.pack_into('<III', b, o+16, 0, 0x1000, 0x2000)
s.pack_into('<III', b, o+28, 0x10000000, 0x1000, 0x200)
s.pack_into('<HHHHHH', b, o+40, 4, 0, 0, 0, 4, 0)
s.pack_into('<II', b, o+56, 0x5000, 0x400)
s.pack_into('<HH', b, o+68, 2, 0)
s.pack_into('<IIIIII', b, o+72, 0x100000, 0x1000, 0x100000, 0x1000, 0, 16)
s.pack_into('<II', b, o+96, 0x3000, 0x160)
s.pack_into('<II', b, o+136, 0x4000, 24)
for i, (name, va, raw, size, flags) in enumerate([
    (b'.text', 0x1000, 0x400, 0x200, 0x60000020),
    (b'.data', 0x2000, 0x600, 8, 0xd0000040),
    (b'.edata', 0x3000, 0x800, 0x200, 0x40000040),
    (b'.reloc', 0x4000, 0xa00, 24, 0x42000040),
]):
    p = 0x178 + i*40
    s.pack_into('<8sIIIIIIHHI', b, p, name, size, va, 0x200, raw, 0, 0, 0, 0, flags)
b[0x400:0x408] = b'\xa1'+s.pack('<I', 0x10002004)+b'\x8b\x00\xc3'
code = b'\x8b\x44\x24\x04\xa3'+s.pack('<I', 0x10002000)+b'\xc2\x04\x00'
b[0x410:0x410+len(code)] = code
s.pack_into('<II', b, 0x600, 7, 0x10002000)
s.pack_into('<IIHHIIIIIII', b, 0x800, 0, 0, 0, 0, 0x3100, 1, 2, 2, 0x3040, 0x3048, 0x3050)
s.pack_into('<IIIIHH', b, 0x840, 0x1000, 0x1010, 0x3120, 0x3128, 0, 1)
b[0x900:0x912] = b'SharedFixture.dll\0\0'
b[0x920:0x924] = b'Get\0'
b[0x928:0x92c] = b'Set\0'
s.pack_into('<IIHHIIHH', b, 0xa00, 0x1000, 12, 0x3001, 0x3015, 0x2000, 12, 0x3004, 0)
for name in ['SharedFixture.dll', 'ReserveFixture.dll']:
    (root / name).write_bytes(b)
