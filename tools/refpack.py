"""RefPack (QFS) compression, the compression The Sims 3 uses inside packages (flag 0xFFFF).

    from refpack import compress

A layout stored compressed is read by the game in one piece; stored raw it is read in
blocks of 32768 bytes and what sits across a block end is mis-read (see layout_blocks.py).
Better Build's layouts are stored compressed, as S3PE stores them. The decompressor is
dbpf.refpack; compress() output is checked against it by tools/test_refpack.py.

Commands (the decoder in dbpf.py reads the same):
  2 bytes  copy 3..10 bytes from 1..1024 back, 0..3 literals first
  3 bytes  copy 4..67 from 1..16384 back
  4 bytes  copy 5..1028 from 1..131072 back
  1 byte   4..112 literals (a multiple of 4)
  1 byte   end, 0..3 literals
"""

MAX_OFFSET = 131072
MAX_COPY = 1028
CHAIN = 48          # candidates looked at for each position (speed against size)


def _literals(out, data, start, count):
    """Writes count literals in blocks of 4..112 (a multiple of 4); returns the 0..3 left."""
    while count >= 4:
        block = min(112, count - count % 4)
        out.append(0xE0 | ((block - 4) >> 2))
        out += data[start:start + block]
        start += block
        count -= block
    return start, count


def compress(data):
    data = bytes(data)
    size = len(data)
    if size >= 1 << 24:
        raise ValueError('too large for a 3-byte size')
    out = bytearray([0x10, 0xFB, (size >> 16) & 0xFF, (size >> 8) & 0xFF, size & 0xFF])
    heads = {}
    previous = [0] * size
    position = 0
    literal_start = 0

    def insert(i):
        if i + 3 <= size:
            key = data[i:i + 3]
            previous[i] = heads.get(key, -1)
            heads[key] = i

    while position < size:
        best_length = 0
        best_offset = 0
        if position + 3 <= size:
            candidate = heads.get(data[position:position + 3], -1)
            looked = 0
            limit = min(MAX_COPY, size - position)
            while candidate >= 0 and looked < CHAIN:
                offset = position - candidate
                if offset > MAX_OFFSET:
                    break
                length = 3
                while length < limit and data[candidate + length] == data[position + length]:
                    length += 1
                usable = length
                if offset > 16384 and usable < 5:
                    usable = 0
                elif offset > 1024 and usable < 4:
                    usable = 0
                if usable > best_length:
                    best_length, best_offset = usable, offset
                    if usable == limit:
                        break
                candidate = previous[candidate]
                looked += 1
        if best_length >= 3:
            literal_start, left = _literals(out, data, literal_start, position - literal_start)
            plain = data[literal_start:literal_start + left]
            offset = best_offset - 1
            length = best_length
            if length <= 10 and best_offset <= 1024:
                out.append(((offset >> 3) & 0x60) | ((length - 3) << 2) | left)
                out.append(offset & 0xFF)
            elif length <= 67 and best_offset <= 16384:
                out.append(0x80 | (length - 4))
                out.append((left << 6) | ((offset >> 8) & 0x3F))
                out.append(offset & 0xFF)
            else:
                out.append(0xC0 | (((offset >> 16) & 1) << 4) | (((length - 5) >> 8) << 2) | left)
                out.append((offset >> 8) & 0xFF)
                out.append(offset & 0xFF)
                out.append((length - 5) & 0xFF)
            out += plain
            for i in range(position, position + length):
                insert(i)
            position += length
            literal_start = position
        else:
            insert(position)
            position += 1
    literal_start, left = _literals(out, data, literal_start, size - literal_start)
    out.append(0xFC | left)
    out += data[literal_start:literal_start + left]
    return bytes(out)
