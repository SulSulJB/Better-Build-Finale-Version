"""Makes a new package from an existing one: adds or replaces layouts and icons,
adds texts to the string tables, and sets the package stamp.

    python3 tools/package_update.py IN.package OUT.package --stamp "package 26" \
        --layout BetterBuildSaveMenu=resources/layouts/BetterBuildSaveMenu.xml \
        --icon BetterBuild_Save_white=resources/icons/white/BetterBuild_Save_white.png \
        --compress-layouts

- Every resource of IN is copied as it is stored (compressed ones stay compressed), in the
  same order. The script (the DLL) is only changed with --script FILE.dll.
- A layout or an icon is stored under fnv64(name). With --compress-layouts the layouts are
  stored RefPack-compressed (tools/refpack.py), read by the game in one piece; stored raw, a
  layout must have no block end inside a tag (tools/layout_blocks.py).
- A strings file is {"English": {key: text}, "French": {...}}. Each key goes into the
  tables of the 23 languages (the high byte of a table's instance: 0x00 English .. 0x16
  Thai, 0x14 being Mexican Spanish); a language the file does not have gets the English text.
"""
import argparse
import json
import struct

import dbpf

LAYO = 0x025C95B6
PNG = 0x2F7D0004
STBL = 0x220557DA
S3SA = 0x073FAA07
NMAP = 0x0166038C     # the package's list of names (what S3PE shows next to each resource)

LANGUAGES = {
    'English': 0x00, 'ChineseSimplified': 0x01, 'ChineseTraditional': 0x02, 'Czech': 0x03,
    'Danish': 0x04, 'Dutch': 0x05, 'Finnish': 0x06, 'French': 0x07, 'German': 0x08,
    'Greek': 0x09, 'Hungarian': 0x0A, 'Italian': 0x0B, 'Japanese': 0x0C, 'Korean': 0x0D,
    'Norwegian': 0x0E, 'Polish': 0x0F, 'PortuguesePortugal': 0x10, 'PortugueseBrazil': 0x11,
    'Russian': 0x12, 'Spanish': 0x13, 'SpanishMexico': 0x14, 'Swedish': 0x15, 'Thai': 0x16,
}

# A string table's name ends with its language, as S3PE shows it.
LANGUAGE_NAMES = {
    0x00: 'English', 0x01: 'Chinese_Simplified', 0x02: 'Chinese_Traditional', 0x03: 'Czech',
    0x04: 'Danish', 0x05: 'Dutch', 0x06: 'Finnish', 0x07: 'French', 0x08: 'German',
    0x09: 'Greek', 0x0A: 'Hungarian', 0x0B: 'Italian', 0x0C: 'Japanese', 0x0D: 'Korean',
    0x0E: 'Norwegian', 0x0F: 'Polish', 0x10: 'Portuguese', 0x11: 'Brazilian_Portuguese',
    0x12: 'Russian', 0x13: 'Spanish', 0x14: 'Mexican_Spanish', 0x15: 'Swedish', 0x16: 'Thai',
}


def check_counts(name, payload):
    """A layout's lists (children, procs, pictures...) say how many items they hold: the game
    reads that many. A list whose number is wrong makes the whole layout unreadable (the
    screen that uses it never opens): the package is not written."""
    import xml.parsers.expat
    stack, wrong = [], []
    parser = xml.parsers.expat.ParserCreate()

    def start(tag, attrs):
        if stack:
            stack[-1][2][0] += 1
        stack.append((attrs, parser.CurrentLineNumber, [0]))

    def end(tag):
        attrs, line, items = stack.pop()
        if 'count' in attrs and int(attrs['count']) != items[0]:
            wrong.append('line %d: %s says %s, holds %d' % (line, attrs.get('name'), attrs['count'], items[0]))

    parser.StartElementHandler = start
    parser.EndElementHandler = end
    parser.Parse(payload, True)
    if wrong:
        raise SystemExit('%s: list counts wrong\n  %s' % (name, '\n  '.join(wrong)))


def fnv64(text):
    value = 0xCBF29CE484222325
    for char in text.lower().encode():
        value = (value * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF
        value ^= char
    return value


def read_raw(path):
    """[(type, group, instance, stored bytes, memory size, compressed flag, unknown)]"""
    data = open(path, 'rb').read()
    assert data[:4] == b'DBPF'
    count = struct.unpack_from('<I', data, 36)[0]
    position = struct.unpack_from('<I', data, 64)[0]
    index_type = struct.unpack_from('<I', data, position)[0]
    position += 4
    constant = []
    for bit in range(7):
        if index_type & (1 << bit):
            constant.append(struct.unpack_from('<I', data, position)[0])
            position += 4
        else:
            constant.append(None)
    entries = []
    for _ in range(count):
        fields = []
        for bit in range(7):
            if constant[bit] is None:
                fields.append(struct.unpack_from('<I', data, position)[0])
                position += 4
            else:
                fields.append(constant[bit])
        compressed, unknown = struct.unpack_from('<HH', data, position)
        position += 4
        kind, group, high, low, offset, size, memory = fields
        size &= 0x7FFFFFFF
        entries.append([kind, group, (high << 32) | low, data[offset:offset + size], memory, compressed, unknown])
    return entries


def write(path, entries):
    out = bytearray(96)
    index = bytearray(struct.pack('<I', 0))
    for kind, group, instance, stored, memory, compressed, unknown in entries:
        offset = len(out)
        out += stored
        index += struct.pack('<IIIIIII', kind, group, instance >> 32, instance & 0xFFFFFFFF,
                             offset, len(stored) | 0x80000000, memory)
        index += struct.pack('<HH', compressed, unknown)
    index_position = len(out)
    out += index
    out[0:4] = b'DBPF'
    struct.pack_into('<II', out, 4, 2, 0)
    struct.pack_into('<I', out, 36, len(entries))
    struct.pack_into('<I', out, 44, len(index))
    struct.pack_into('<I', out, 60, 3)
    struct.pack_into('<I', out, 64, index_position)
    open(path, 'wb').write(out)


def put(entries, kind, instance, payload, compressed=False, group=0):
    """Stores payload under (kind, instance); compressed: RefPack (flag 0xFFFF), the way the
    game reads a layout in one piece. A resource that already holds the same content is
    left as it is stored ('kept'): what the source package had stays byte for byte."""
    for entry in entries:
        if entry[0] == kind and entry[1] == group and entry[2] == instance:
            held = dbpf.refpack(entry[3]) if entry[5] == 0xFFFF else entry[3]
            if held == payload:
                return 'kept'
    stored, flag = payload, 0
    if compressed:
        import refpack
        stored, flag = refpack.compress(payload), 0xFFFF
    for entry in entries:
        if entry[0] == kind and entry[1] == group and entry[2] == instance:
            entry[3], entry[4], entry[5] = stored, len(payload), flag
            return 'replaced'
    entries.append([kind, group, instance, stored, len(payload), flag, 1])
    return 'added'


def stbl_read(payload):
    assert payload[:4] == b'STBL'
    count = struct.unpack_from('<I', payload, 7)[0]
    position = 17
    texts = []
    for _ in range(count):
        key, length = struct.unpack_from('<QI', payload, position)
        position += 12
        texts.append((key, payload[position:position + 2 * length].decode('utf-16-le')))
        position += 2 * length
    assert position == len(payload)
    return payload[:17], texts


def stbl_write(header, texts):
    out = bytearray(header)
    struct.pack_into('<I', out, 7, len(texts))
    for key, text in texts:
        encoded = text.encode('utf-16-le')
        out += struct.pack('<QI', key, len(encoded) // 2) + encoded
    return bytes(out)


def names_update(entries, added, given=None):
    """The list of names without the resources that are gone, with the names given: added
    (names stored under fnv64(name)) and given ({instance: name}). Each string table is
    named after its English one, with its own language (the high byte of its instance).
    Every resource but the list itself must end up with a name."""
    maps = [entry for entry in entries if entry[0] == NMAP]
    if len(maps) != 1:
        return 'no single list of names: left alone'
    entry = maps[0]
    payload = dbpf.refpack(entry[3]) if entry[5] == 0xFFFF else entry[3]
    version, count = struct.unpack_from('<II', payload, 0)
    position = 8
    names = {}
    for _ in range(count):
        instance, length = struct.unpack_from('<QI', payload, position)
        position += 12
        names[instance] = payload[position:position + length]
        position += length
    present = set(e[2] for e in entries)
    kept = dict((instance, name) for instance, name in names.items() if instance in present)
    for name in added:
        kept[fnv64(name)] = name.encode('ascii')
    for instance, name in (given or {}).items():
        kept[instance] = name.encode('ascii')
    for e in entries:
        if e[0] != STBL:
            continue
        english = kept.get(e[2] & 0x00FFFFFFFFFFFFFF, b'').decode('ascii')
        language = LANGUAGE_NAMES.get(e[2] >> 56)
        if english.endswith('_English') and language:
            kept[e[2]] = (english[:-len('English')] + language).encode('ascii')
    unnamed = ['%08X:%016X' % (e[0], e[2]) for e in entries if e[0] != NMAP and e[2] not in kept]
    if unnamed:
        raise SystemExit('resources without a name (give one with --name):\n  ' + '\n  '.join(unnamed))
    out = bytearray(struct.pack('<II', version, len(kept)))
    for instance in sorted(kept):
        out += struct.pack('<QI', instance, len(kept[instance])) + kept[instance]
    entry[3], entry[4], entry[5] = bytes(out), len(out), 0
    return '%d names (%d of resources that are gone taken out)' % (len(kept), len(names) - len([i for i in names if i in present]))


# A script resource with no DLL yet: version 1, its type mark, 64 bytes, no block.
EMPTY_SCRIPT = bytes([1]) + bytes.fromhex('9ff7c42b') + bytes(64) + bytes(2)


def script_resource(old, dll):
    """The package's script resource with another DLL: one version byte, 4 + 64 bytes kept
    as they are, the number of 512-byte blocks, 8 bytes per block (zero: not encrypted),
    then the DLL in whole blocks."""
    if old[0] != 1 or any(old[71:71 + 8 * struct.unpack_from('<H', old, 69)[0]]):
        raise SystemExit('script resource: a format this tool does not know')
    blocks = (len(dll) + 511) // 512
    padded = dll + bytes(blocks * 512 - len(dll))
    return old[:69] + struct.pack('<H', blocks) + bytes(8 * blocks) + padded


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('source')
    parser.add_argument('target')
    parser.add_argument('--layout', action='append', default=[], metavar='NAME=FILE')
    parser.add_argument('--raw-layout', action='append', default=[], metavar='NAME=FILE',
                        help='a layout stored uncompressed, its lines moved so that no block end of the '
                             'game (32768 bytes) falls inside a tag (layout_blocks.py), whatever --compress-layouts says')
    parser.add_argument('--icon', action='append', default=[], metavar='NAME=FILE')
    parser.add_argument('--icon-instance', action='append', default=[], metavar='HEX=FILE',
                        help='replaces the icon stored under this instance (icons older than the name rule)')
    parser.add_argument('--strings', action='append', default=[], metavar='FILE.json')
    parser.add_argument('--alias', action='append', default=[], metavar='NAME=NEWNAME',
                        help='copies the layout stored under fnv64(NAME) under fnv64(NEWNAME) too (same bytes)')
    parser.add_argument('--remove-icon', action='append', default=[], metavar='HEX',
                        help='takes out the picture stored under this instance (no longer used)')
    parser.add_argument('--remove-layout', action='append', default=[], metavar='HEX',
                        help='takes out the layout stored under this instance (no longer used)')
    parser.add_argument('--remove-layout-name', action='append', default=[], metavar='NAME',
                        help='takes out the layout stored under fnv64(NAME): a copy of a game layout the '
                             'package must no longer hold (docs/ui_compat/README.md)')
    parser.add_argument('--compress-layouts', action='store_true',
                        help='stores the layouts given with --layout compressed (no block limit)')
    parser.add_argument('--stamp', help='new text of the package stamp (--stamp-key)')
    parser.add_argument('--stamp-key', default='Jojobou/BetterBuild/Package:Stamp', help='the string key of the stamp')
    parser.add_argument('--names', action='store_true',
                        help='brings the package\'s list of names up to date: the names of resources that are gone leave it, '
                             'the layouts and icons given here enter it')
    parser.add_argument('--name', action='append', default=[], metavar='INSTANCE=NAME',
                        help='with --names: the name of the resource stored under this instance (hexadecimal), '
                             'for one not stored under the hash of its name')
    parser.add_argument('--script', action='append', default=[], metavar='[INSTANCE=]FILE.dll',
                        help='replaces the DLL of the package; with INSTANCE (hexadecimal), the DLL of that '
                             'script resource, made if it is not there')
    parser.add_argument('--remove', action='append', default=[], metavar='TYPE:GROUP:INSTANCE',
                        help='takes out any resource (hexadecimal key)')
    parser.add_argument('--resource', action='append', default=[], metavar='TYPE:GROUP:INSTANCE=FILE',
                        help='adds or replaces any resource (hexadecimal key), stored as it is')
    args = parser.parse_args()

    entries = read_raw(args.source)
    for kind, items in ((LAYO, args.layout), (PNG, args.icon)):
        for item in items:
            name, path = item.split('=', 1)
            payload = open(path, 'rb').read()
            if kind == LAYO:
                check_counts(name, payload)
            packed = kind == LAYO and args.compress_layouts
            if kind == LAYO and len(payload) > 32768 and not packed:
                print('  note: %s is over one block; check it with layout_blocks.py' % name)
            print('%-9s %s %016X (%d bytes)' % (put(entries, kind, fnv64(name), payload, packed), name, fnv64(name), len(payload)))

    for item in args.raw_layout:
        import layout_blocks
        name, path = item.split('=', 1)
        payload = layout_blocks.fix(open(path, 'rb').read())
        check_counts(name, payload)
        if layout_blocks.cuts(payload, layout_blocks.GAME_BLOCK):
            raise SystemExit('%s: a block end still falls inside a tag' % name)
        print('%-9s %s %016X (%d bytes, stored raw)' % (put(entries, LAYO, fnv64(name), payload, False), name, fnv64(name), len(payload)))

    for item in args.alias:
        name, new_name = item.split('=', 1)
        source = [entry for entry in entries if entry[0] == LAYO and entry[2] == fnv64(name)]
        if len(source) != 1:
            raise SystemExit('alias %s: %d layout(s) stored under that name' % (name, len(source)))
        kind, group, instance, stored, memory, compressed, unknown = source[0]
        copied = False
        for entry in entries:
            if entry[0] == LAYO and entry[2] == fnv64(new_name):
                entry[3], entry[4], entry[5] = stored, memory, compressed
                copied = True
        if not copied:
            entries.append([LAYO, group, fnv64(new_name), stored, memory, compressed, unknown])
        print('%-9s %s -> %s %016X (%d bytes)' % ('aliased', name, new_name, fnv64(new_name), len(stored)))

    for item in args.script:
        # FILE.dll: the package's only script; INSTANCE=FILE.dll: the script stored under that
        # instance (made if it is not there yet).
        instance, path = item.split('=', 1) if '=' in item else (None, item)
        dll = open(path, 'rb').read()
        scripts = [entry for entry in entries if entry[0] == S3SA]
        if instance is None:
            if len(scripts) != 1:
                raise SystemExit('%d script resources: say which one (--script INSTANCE=FILE.dll)' % len(scripts))
            entry = scripts[0]
        else:
            found = [entry for entry in scripts if entry[2] == int(instance, 16)]
            if not found:
                entries.append([S3SA, 0, int(instance, 16), EMPTY_SCRIPT, len(EMPTY_SCRIPT), 0, 1])
                found = [entries[-1]]
            entry = found[0]
        if entry[5] == 0xFFFF:
            entry[3] = dbpf.refpack(entry[3])
        entry[3] = script_resource(entry[3], dll)
        entry[4], entry[5] = len(entry[3]), 0
        print('script    %016X %s (%d bytes)' % (entry[2], path, len(dll)))

    for key in args.remove:
        kind, group, instance = (int(part, 16) for part in key.split(':'))
        before = len(entries)
        entries[:] = [entry for entry in entries if (entry[0], entry[1], entry[2]) != (kind, group, instance)]
        print('%-9s %s' % ('removed' if len(entries) < before else 'absent', key))

    for item in args.resource:
        key, path = item.split('=', 1)
        kind, group, instance = (int(x, 16) for x in key.split(':'))
        payload = open(path, 'rb').read()
        print('%-9s %08X:%08X:%016X (%d bytes)' % (put(entries, kind, instance, payload, group=group), kind, group, instance, len(payload)))

    for item in args.icon_instance:
        instance, path = item.split('=', 1)
        payload = open(path, 'rb').read()
        print('%-9s icon %016X (%d bytes)' % (put(entries, PNG, int(instance, 16), payload), int(instance, 16), len(payload)))

    for item in args.remove_layout + ['%X' % fnv64(name) for name in args.remove_layout_name]:
        instance = int(item, 16)
        before = len(entries)
        entries[:] = [entry for entry in entries if not (entry[0] == LAYO and entry[2] == instance)]
        print('%-9s layout %016X' % ('removed' if len(entries) < before else 'absent', instance))

    for item in args.remove_icon:
        instance = int(item, 16)
        before = len(entries)
        entries[:] = [entry for entry in entries if not (entry[0] == PNG and entry[2] == instance)]
        print('%-9s icon %016X' % ('removed' if len(entries) < before else 'absent', instance))

    new_texts = {}
    for path in args.strings:
        for language, texts in json.load(open(path, encoding='utf-8')).items():
            new_texts.setdefault(LANGUAGES[language], {}).update(texts)
    english = new_texts.get(0, {})
    if args.stamp:
        english = dict(english)
        english[args.stamp_key] = args.stamp
    if english:
        tables = 0
        for entry in entries:
            if entry[0] != STBL:
                continue
            if entry[5] == 0xFFFF:
                # Stored compressed: read, and stored raw from now on.
                entry[3] = dbpf.refpack(entry[3])
                entry[5] = 0
            language = entry[2] >> 56
            header, texts = stbl_read(entry[3])
            wanted = dict(english)
            wanted.update(new_texts.get(language, {}))
            if args.stamp:
                wanted[args.stamp_key] = args.stamp
            by_key = dict((fnv64(name), text) for name, text in wanted.items())
            texts = [(key, by_key.pop(key)) if key in by_key else (key, text) for key, text in texts]
            texts += sorted(by_key.items())
            entry[3] = stbl_write(header, texts)
            entry[4] = len(entry[3])
            tables += 1
        print('texts     %d keys in %d string tables' % (len(english), tables))

    if args.names:
        import os
        added = [item.split('=', 1)[0] for item in args.layout + args.raw_layout + args.icon]
        given = dict((int(item.split('=', 1)[0], 16), item.split('=', 1)[1]) for item in args.name)
        for item in args.icon_instance:
            instance, path = item.split('=', 1)
            given.setdefault(int(instance, 16), os.path.splitext(os.path.basename(path))[0])
        print('names     %s' % names_update(entries, added, given))

    write(args.target, entries)
    print('written   %s (%d resources)' % (args.target, len(entries)))


if __name__ == '__main__':
    main()
