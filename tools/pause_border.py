"""Adds a copy of the bottom and right strips of EA's red pause border to a
Buy / Build layout, as the first children of the root (= drawn on top of the
catalog). Hidden by default; PauseBorderOverlay.cs shows them while the real
border is visible. Same EA images, so UI recolours still apply.
    pause_border.py HUDBorderTreatments.layout in.xml out.xml"""
import sys, io, copy
import xml.etree.ElementTree as ET
src, inp, out = sys.argv[1:4]
def P(o, n):
    for p in o.findall('prop'):
        if p.get('name') == n: return p
def val(o, n):
    p = P(o, n); return p.get('value') if p is not None else None
border = ET.parse(src).getroot()
pause = [o for o in border.iter('object') if val(o, 'ControlID') == '0x06d3d002'][0]
tree = ET.parse(inp); root = tree.getroot().find('object')
children = P(root, 'Children')
if any(val(c, 'ControlID') == '0x0bc5b0d1' for c in children.findall('object')):
    print('already there'); sys.exit(0)
n = 0
for comment, cid in (('right', '0x0bc5b0d2'), ('bottom', '0x0bc5b0d1')):
    w = copy.deepcopy([c for c in P(pause, 'Children').findall('object') if val(c, 'Comment') == comment][0])
    P(w, 'ControlID').set('value', cid)
    P(w, 'WindowFlags').set('value', '0x%08x' % (int(val(w, 'WindowFlags'), 0) & ~1))   # hidden
    P(w, 'Comment').set('value', 'Better Build - pause border on top (%s)' % comment)
    children.insert(0, w); n += 1
children.set('count', str(int(children.get('count')) + n))
b = io.BytesIO(); tree.write(b, encoding='utf-8', xml_declaration=True)
open(out, 'wb').write(b'\xef\xbb\xbf' + b.getvalue().replace(b'\r\n', b'\n').replace(b'\n', b'\r\n'))
print(inp.split('/')[-1], '+', n, 'border strips')
