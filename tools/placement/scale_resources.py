"""Minimal FACE -> VPXY -> BOND for the placement module's size resources (resizing without deforming).

Generated from the documented TS3 formats (not copied from a slider).
The single delta scales the root bone uniformly. Its floating-point weight is
chosen at runtime; these resources are not a list of sizes or slots.
"""
import struct

FACE = (0x0358B08A, 0, 0xD89F455343414C01)
VPXY = (0x736884F1, 0, 0xD89F455343414C02)
BOND = (0x0355E0A6, 0, 0xD89F455343414C03)
RSLT = (0xD3044521, 0, 0xD89F455343414C04)
TRANSLATIONS = [tuple((kind, 0, 0xD89F455343414C05 + axis * 3 + index)
                      for index, kind in enumerate((0x0358B08A, 0x736884F1, 0x0355E0A6)))
                for axis in range(3)]


def fnv32(text):
    value = 0x811C9DC5
    for byte in text.lower().encode('ascii'):
        value = ((value * 0x01000193) ^ byte) & 0xFFFFFFFF
    return value


def tgi(key):
    kind, group, instance = key
    return struct.pack('<IIQ', kind, group, instance)


def rcol(key, chunk):
    kind, group, instance = key
    # RCOL uses ITG, unlike the TGI tables inside FACE and VPXY.
    return (struct.pack('<5I', 3, 1, 0, 0, 1)
            + struct.pack('<QII', instance, kind, group)
            + struct.pack('<II', 44, len(chunk)) + chunk)


def blend_resources(face_key, vpxy_key, bond_key, translation, scale):
    # Fixed root, not the animated Head.
    bone = fnv32('b__ROOT__')
    # B19's native report gives 0 at weight 0, then exactly 2*weight for
    # its 2/2/2 BOND. Use a unit delta, rather than confuse it with a final size.
    bond = struct.pack('<III10f', 1, 1, bone, *translation,
                       *scale, 0, 0, 0, 1)
    # One type-1 VPXY entry points at the only BOND, followed by empty bounds.
    vpxy = bytearray(b'VPXY' + struct.pack('<III', 4, 0, 20))
    vpxy += struct.pack('<BBiB6fIB', 1, 1, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0)
    struct.pack_into('<I', vpxy, 8, len(vpxy) - 12)
    vpxy += struct.pack('<I', 1) + tgi(bond_key)
    # Empty name is a valid 7-bit-length Unicode string; this is not a CAS UI slider.
    face = bytearray(struct.pack('<III', 7, 0, 20) + b'\0')
    face += struct.pack('<IIIIIIfi', 2, 1, 0x80, 0, 1, 0x1120, 1.0, 0)
    struct.pack_into('<I', face, 4, len(face) - 8)
    face += struct.pack('<I', 1) + tgi(vpxy_key)
    return [(face_key, bytes(face)), (vpxy_key, rcol(vpxy_key, bytes(vpxy))),
            (bond_key, rcol(bond_key, bond))]


def resources():
    result = blend_resources(FACE, VPXY, BOND, (0, 0, 0), (1, 1, 1))
    for axis, keys in enumerate(TRANSLATIONS):
        result += blend_resources(*keys, tuple(int(axis == i) for i in range(3)), (0, 0, 0))
    bone = fnv32('b__ROOT__')
    # One declared containment slot follows the same animated ROOT. Its matrix
    # stays identity: ALL resizing still comes from the floating BOND weight.
    # Private key: never override the slot table shared by actual Sims.
    # RSLT v4 layout: https://modthesims.info/wiki.php?title=Sims_3:0xD3044521
    slot = b'RSLT' + struct.pack('<6I', 4, 0, 1, 0, 0, 0)
    slot += struct.pack('<III', fnv32('deco_continuous_root'), bone, 0x200C7E38)
    slot += struct.pack('<12fI', 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0)
    return result + [(RSLT, rcol(RSLT, slot))]


def verify():
    # Round-trip structural checks. Native loading and inherited scale require
    # the in-game probe; successful packing alone is not proof of that behavior.
    data = dict(resources())
    assert len(data) == 13
    for axis, (face_key, vpxy_key, bond_key) in enumerate(TRANSLATIONS):
        face = data[face_key]
        table = 8 + struct.unpack_from('<I', face, 4)[0]
        assert table + 20 == len(face) and face[table + 4:] == tgi(vpxy_key)
        vpxy = data[vpxy_key][44:]
        table = 12 + struct.unpack_from('<I', vpxy, 8)[0]
        assert table + 20 == len(vpxy) and vpxy[table + 4:] == tgi(bond_key)
        delta = struct.unpack('<III10f', data[bond_key][44:])
        assert delta[:3] == (1, 1, fnv32('b__ROOT__'))
        assert delta[3:6] == tuple(int(i == axis) for i in range(3))
        assert delta[6:] == (0, 0, 0, 0, 0, 0, 1)
    face = data[FACE]
    table = 8 + struct.unpack_from('<I', face, 4)[0]
    assert table + 20 == len(face)
    assert face[table + 4:] == tgi(VPXY)
    for key in (VPXY, BOND, RSLT):
        raw = data[key]
        assert struct.unpack_from('<5I', raw) == (3, 1, 0, 0, 1)
        offset, length = struct.unpack_from('<II', raw, 36)
        assert offset == 44 and offset + length == len(raw)
    vpxy = data[VPXY][44:]
    table = 12 + struct.unpack_from('<I', vpxy, 8)[0]
    assert table + 20 == len(vpxy) and vpxy[table + 4:] == tgi(BOND)
    values = struct.unpack('<III10f', data[BOND][44:])
    assert values[0:2] == (1, 1)
    assert values[2] == fnv32('b__ROOT__') == 0xFEAE6981
    assert values[3:6] == (0, 0, 0) and values[9:13] == (0, 0, 0, 1)
    assert values[6:9] == (1, 1, 1)
    slot = data[RSLT][44:]
    assert slot[:4] == b'RSLT' and len(slot) == 92
    assert struct.unpack_from('<6I', slot, 4) == (4, 0, 1, 0, 0, 0)
    assert struct.unpack_from('<III', slot, 28) == (fnv32('deco_continuous_root'), values[2], 0x200C7E38)
    assert struct.unpack_from('<12fI', slot, 40) == (1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0)
    print('FACE/VPXY/BOND + private RSLT OK; bone hash %08X' % values[2])


if __name__ == '__main__':
    verify()
