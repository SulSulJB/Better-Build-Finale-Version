"""What Better Build's copies of the game's layouts change, window by window (docs/ui_compat).

    python3 tools/ui_delta.py "C:/The Sims 3/Game/Bin/UI/UI.package" [--detail NAME]

Compares each copy kept in resources/layouts/ea (the game's layouts as Better Build changed
them, listed in tools/ui_delta_build.py) with the game's own layout, ignoring spacing and the case of hex numbers:
  - windows are matched by their class and ControlID (the n-th of that pair under the same
    parent), never by their comment;
  - for a matched window: every property whose value differs (drawings property by
    property);
  - windows only in Better Build's copy (added) and only in the game's (removed).
Reads only. The helpers are used by tools/ui_delta_build.py.
(The same method as BetterCAS's tools/ui_delta.py.)
"""
import collections
import os
import re
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbpf

LAYO = 0x025C95B6
REPO = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
COPIES = os.path.join(REPO, 'resources', 'layouts', 'ea')


def fnv64(text):
    value = 0xCBF29CE484222325
    for char in text.lower().encode():
        value = ((value * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF) ^ char
    return value


def parse(data):
    return ET.fromstring(data.lstrip(b'\xef\xbb\xbf'))


def number(text):
    try:
        return int(text, 0)
    except (TypeError, ValueError):
        return 0


def control_id(window):
    for prop in window.findall('prop'):
        if prop.get('name') == 'ControlID':
            return number(prop.get('value'))
    return 0


def children(window):
    if window.tag == 'graph':
        return window.findall('object')
    for prop in window.findall('prop'):
        if prop.get('name') == 'Children':
            return prop.findall('object')
    return []


def norm(text):
    text = re.sub(r'\s+', ' ', (text or '').strip())
    return re.sub(r'0x[0-9a-fA-F]+', lambda m: m.group(0).lower(), text)


def canon(element):
    """a property, as one comparable text"""
    if element is None:
        return None
    attrs = ' '.join('%s=%s' % (k, norm(v)) for k, v in sorted(element.attrib.items()))
    inner = ' '.join(canon(child) for child in element)
    return '<%s %s>%s%s</>' % (element.tag, attrs, norm(element.text), inner)


def own_props(window):
    return {p.get('name'): p for p in window.findall('prop') if p.get('name') != 'Children'}


def anchor(window):
    """SimpleLayout's anchor (bits: 1 top, 2 bottom, 4 left, 8 right; 0 none)"""
    found = layout(window)
    return found if found is not None else 0


def layout(window):
    """SimpleLayout's anchor bits, None when the window has no SimpleLayout"""
    for prop in window.findall('prop'):
        if prop.get('name') == 'WinProcs':
            for proc in prop.findall('object'):
                if proc.get('cls') == 'SimpleLayout':
                    for p in proc.findall('prop'):
                        if p.get('name') == 'Anchor':
                            return number(p.get('value'))
                    return 0
    return None


def area(window):
    prop = own_props(window).get('Area')
    if prop is None:
        return None
    return [float(x) for x in prop.get('value').split(',')]


# How the game reads an Area (measured in game, RC38, and true of the game's own layouts):
#   - no SimpleLayout: in the parent's own frame;
#   - an anchored edge: counted from that edge of the parent (right: from its width, bottom:
#     from its height);
#   - with a SimpleLayout, an axis with no anchor on it (neither left nor right, or neither
#     top nor bottom): counted from the parent's own place in its parent. Create-a-Style's
#     Favorites..Save (anchor bottom) sit at x 209..300 in a panel 192 wide placed at x 109:
#     100..191 in the panel.
# origin: the parent's top-left corner in its own parent (its place on screen at run time).

def to_parent(rect, anch, width, height, origin=(0, 0)):
    """an Area as written -> in the parent's own frame (anch: layout(window))"""
    l, t, r, b = rect
    if anch is None:
        return [l, t, r, b]
    left, right, top, bottom = anch & 4, anch & 8, anch & 1, anch & 2
    if right and not left:
        l, r = l + width, r + width
    elif right and left:
        r = r + width
    elif not left:
        l, r = l - origin[0], r - origin[0]
    if bottom and not top:
        t, b = t + height, b + height
    elif bottom and top:
        b = b + height
    elif not top:
        t, b = t - origin[1], b - origin[1]
    return [l, t, r, b]


def from_parent(rect, anch, width, height, origin=(0, 0)):
    """the inverse of to_parent"""
    l, t, r, b = rect
    if anch is None:
        return [l, t, r, b]
    left, right, top, bottom = anch & 4, anch & 8, anch & 1, anch & 2
    if right and not left:
        l, r = l - width, r - width
    elif right and left:
        r = r - width
    elif not left:
        l, r = l + origin[0], r + origin[0]
    if bottom and not top:
        t, b = t - height, b - height
    elif bottom and top:
        b = b - height
    elif not top:
        t, b = t + origin[1], b + origin[1]
    return [l, t, r, b]


def sizes(root, width=None, height=None):
    """window -> (width, height) at the layout's own size, every window of the tree"""
    return dict((window, (rect[2] - rect[0], rect[3] - rect[1])) for window, rect in places(root, width, height).items())


def places(root, width=None, height=None):
    """window -> its rectangle in its parent's own frame, at the layout's own size"""
    out = {}

    def walk(window, pw, ph, origin):
        rect = area(window)
        if rect is None:
            rect = [0, 0, pw or 0, ph or 0]
        else:
            rect = to_parent(rect, layout(window), pw or 0, ph or 0, origin)
        out[window] = rect
        for child in children(window):
            walk(child, rect[2] - rect[0], rect[3] - rect[1], (rect[0], rect[1]))
    if root.tag == 'graph':
        for top in children(root):
            walk(top, width, height, (0, 0))
    else:
        walk(root, width, height, (0, 0))
    return out


def flat(prop, prefix=''):
    """a drawing (nested objects) -> {sub-path: leaf property}"""
    out = {}
    objects = [c for c in prop if c.tag == 'object']
    for i, child in enumerate(objects):
        for sub_prop in child.findall('prop'):
            name = '%s/%s[%d]/%s' % (prefix, child.get('cls'), i, sub_prop.get('name'))
            if any(c.tag == 'object' for c in sub_prop):
                out.update(flat(sub_prop, name))
            else:
                out[name] = sub_prop
    return out


def tree(root):
    """path -> window; a path is a tuple of (class, ControlID, n-th such sibling)"""
    out = {}

    def walk(window, path):
        out[path] = window
        seen = collections.Counter()
        for child in children(window):
            sig = (child.get('cls'), control_id(child))
            walk(child, path + ((sig[0], sig[1], seen[sig]),))
            seen[sig] += 1
    walk(root, ((root.get('cls'), control_id(root), 0),))
    return out


def diff(ea_root, ours_root):
    E, B = tree(ea_root), tree(ours_root)
    changes, added, removed = [], [], []
    for path in sorted(set(E) & set(B), key=len):
        pe, pb = own_props(E[path]), own_props(B[path])
        for name in sorted(set(pe) | set(pb)):
            a, b = pe.get(name), pb.get(name)
            if canon(a) == canon(b):
                continue
            if a is not None and b is not None and any(c.tag == 'object' for c in a) and any(c.tag == 'object' for c in b):
                fa, fb = flat(a, name), flat(b, name)
                for sub in sorted(set(fa) | set(fb)):
                    if canon(fa.get(sub)) != canon(fb.get(sub)):
                        changes.append((path, sub, fa.get(sub), fb.get(sub)))
            else:
                changes.append((path, name, a, b))
    for path in sorted(set(B) - set(E), key=len):
        if path[:-1] in E:
            added.append(path)
    for path in sorted(set(E) - set(B), key=len):
        if path[:-1] in B:
            removed.append(path)
    return E, B, changes, added, removed


def describe(prop):
    if prop is None:
        return '-'
    if prop.get('value') is not None:
        return '%s %s' % (prop.get('type'), norm(prop.get('value')))
    values = [norm(v.get('value') or v.text or v.get('key')) for v in prop if v.tag in ('value', 'item')]
    return '%s[%d] %s' % (prop.get('type'), len(values), ' '.join(values)[:80])


def game_layouts(package):
    return {i: d for t, g, i, d in dbpf.read(package) if t == LAYO}


def main():
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument('ea_package')
    parser.add_argument('--detail', help='print every change of this layout')
    args = parser.parse_args()
    ea = game_layouts(args.ea_package)
    from ui_delta_build import SCREENS, GRIDS, CELLS
    for key, source, stem in SCREENS + GRIDS + CELLS:
        E, B, changes, added, removed = diff(parse(ea[fnv64(source)]), parse(open(os.path.join(COPIES, stem + '.xml'), 'rb').read()))
        names = collections.Counter(re.sub(r'\[\d+\]', '', n) for _, n, _, _ in changes)
        print('\n## %s (the game layout %s): %d changes, %d windows added, %d removed' % (stem, source, len(changes), len(added), len(removed)))
        print('   ' + ', '.join('%s %d' % kv for kv in names.most_common()))
        if args.detail == stem:
            for path, n, a, b in changes:
                print('  %-60s %-40s %s  ->  %s' % ('/'.join('%s:%x' % (c, i) for c, i, k in path[1:])[-60:], n[-40:], describe(a)[:50], describe(b)[:50]))
            for path in added:
                print('  + %s' % '/'.join('%s:%x#%d' % p for p in path[1:]))
            for path in removed:
                print('  - %s' % '/'.join('%s:%x#%d' % p for p in path[1:]))

if __name__ == '__main__':
    main()
