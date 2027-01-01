"""Better Build - two full catalog rows in Buy mode ("raised catalog" design).

EA's bar keeps its original height and artwork. Only the catalog GRID BOX
is D px taller, upwards (like a small expanded catalog). In room / function
mode the bar ends with the box: no oval end; the expand button, the B toggle
and the scrollbar live in a strip inside the box.

    raise_catalog.py buy       Buy.xml                        out.xml
    raise_catalog.py grid      BuyExpandableCatalogGrid.xml   out.xml
    raise_catalog.py gridplain BuildExpandableCatalogGrid.xml out.xml   (-> BuyCollectionExpandableCatalogGrid)
The untouched BuyExpandableCatalogGrid is also shipped as
BuyOneRowExpandableCatalogGrid for the new-and-notable grid. (The family inventory, 0x2103,
is raised by hand in resources/layouts/ea/Buy.xml like the function grid: two rows of the
catalog grid, its own cell HUDInventoryItemWin.xml.)

Anchor bits of SimpleLayout: 1 = top, 2 = bottom, 4 = left, 8 = right.
"""
import sys, io
import xml.etree.ElementTree as ET

mode, src, dst = sys.argv[1], sys.argv[2], sys.argv[3]
D = 36.0              # 2 rows of 78 px (81 px cells, 6 px between the rows) + 5 / 1 px clip padding
                      # + the frame = 162 (EA: 126). Was 51 (rows of 81, padding 11 / 4) up to V4.
                      # The grids' CellArea (81,78), GridPadding (6,4,40,1) and GridClipPadding
                      # (0,5,3,1) are set in resources/layouts/ea/*ExpandableCatalogGrid.xml.
T, B, L, R = 1, 2, 4, 8
BOX_WIDER = 17.0      # collections: box frame widened around the scrollbar
DROP = 4.0            # the box bottom border sits 2 px above the bar's dark bottom line, which then runs unbroken under the categories AND the box
BOX_DOWN = -4.0       # box frame bottom = the bar's own bottom border line (row 148 of the frame image); the bar's shadow stays visible under both
STRIP_IN = 10.0       # strip buttons this far inside the box edge: centred under the save button, clear of the screen edge
STRIP_WIDER = 30.0    # room / function: strip for expand + B + scrollbar
GRID_RIGHT = -35.0    # (8 px more than the box needs: the bar's solid bottom edge then reaches the box corner; its last 11-18 px are only shadow)
# old comment:    # room / function: grid -> right end of the bar (EA: -60 / -70)
BOX_EDGE = GRID_RIGHT - 5.0 + STRIP_WIDER
RIDE_INSET = 14.0     # the box edge is 8 px off screen: the save button ends 6 px before the screen edge
RIDE_UP = D - 13.0 - DROP    # search box / buttons sit 4 px above the box
TABS_UP = D - 9.0 - DROP     # function sub-tabs overlap the box by 8 px, like EA's
TABS_RIGHT = 12.0     # ...and start past the rounded corner of the box

tree = ET.parse(src); root = tree.getroot(); log = []

def P(o, n):
    for p in o.findall('prop'):
        if p.get('name') == n: return p
def val(o, n):
    p = P(o, n); return p.get('value') if p is not None else None
def cid(o):
    v = val(o, 'ControlID'); return int(v, 0) if v else 0
def name(o): return val(o, 'Comment') or ''
def anchor(o):
    wp = P(o, 'WinProcs')
    if wp is not None:
        for w in wp.findall('object'):
            if w.get('cls') == 'SimpleLayout':
                for p in w.findall('prop'):
                    if p.get('name') == 'Anchor': return int(p.get('value'))
    return T | L
def kids(o):
    c = P(o, 'Children'); return c.findall('object') if c is not None else []
def area(o): return [float(x) for x in val(o, 'Area').split(',')]
def fmt(x): return ('%d' % round(x)) if abs(x - round(x)) < 1e-3 else repr(round(x, 4))
def setrect(o, r, why):
    p = P(o, 'Area'); old = p.get('value'); new = ','.join(fmt(x) for x in r); p.set('value', new)
    log.append('%-34s %-10s [%s] -> [%s]  (%s)' % ((name(o) or o.get('cls'))[:34], hex(cid(o)), old, new, why))
def move(o, why, left=0.0, top=0.0, right=0.0, bottom=0.0):
    a = area(o); setrect(o, [a[0] + left, a[1] + top, a[2] + right, a[3] + bottom], why)
def find(o, i):
    for k in o.iter('object'):
        if P(k, 'ControlID') is not None and cid(k) == i: return k
def write():
    b = io.BytesIO(); tree.write(b, encoding='utf-8', xml_declaration=True)
    open(dst, 'wb').write(b'\xef\xbb\xbf' + b.getvalue().replace(b'\r\n', b'\n').replace(b'\n', b'\r\n'))
    print('\n'.join(log))

if mode in ('grid', 'gridplain'):
    if mode == 'grid':
        top = -(126.0 + D)                                   # top of the closed box, from its bottom
        setrect(find(root, 0x0a6520dd), [-5 - STRIP_IN, top + 6, 17 - STRIP_IN, top + 34], 'expand button in the strip')
        t = find(root, 0x209); h = area(t)[3] - area(t)[1]
        setrect(t, [-2 - STRIP_IN, top + 38, 14 - STRIP_IN, top + 38 + h], 'expanded-mode B under it')
        setrect(find(root, 0x06000002), [-3 - STRIP_IN, top + 60, 14 - STRIP_IN, -4], 'scrollbar under the buttons')
        # Expanded mode has its own search box / toggles / save button in this
        # sub-layout: same placement as the normal ones (save centred over
        # the strip, the rest of the row moved with it).
        save = find(root, 0x207)
        shift = (-5.0 + STRIP_WIDER - RIDE_INSET) - area(save)[2]
        for i in (0x203, 0x205, 0x206, 0x207):
            w = find(root, i)
            if w is not None:
                move(w, 'expanded row aligned with the strip', left=shift, right=shift)
        for i in (0x302, 0x301, 0x202, 0x201):               # closed AND expanded frames
            # ...and reach the bottom of the bar: no dark line left under the
            # catalog, so nothing is cut off at the right end.
            move(find(root, i), 'box encloses the strip, down to the bar bottom', right=STRIP_WIDER, bottom=BOX_DOWN)
    else:
        move(find(root, 0x06000002), 'scrollbar as tall as the box', top=-D)
        for i in (0x302, 0x301):
            move(find(root, i), 'box encloses the scrollbar', right=BOX_WIDER)
    P(find(root, 0x0bc5fa10), 'WindowFlags').set('value', '0x00002002'); log.append('fade hidden')
    write(); sys.exit(0)

mid = None
PANELS = {0x2000: 0x2101, 0x2001: 0x2102, 0x0420: 0x0423}

BACKGROUNDS = ('Store Gold Border', 'Left left', 'Left middle', 'Middle', 'Right middle', 'Left slice', 'Bridge',
               'bk- left cap', 'bk- left fill', 'bk- middle separator', 'bk- right fill')


def raise_grid(panel, grid_id, width_win=None, keep_right=False):
    """width_win: the window whose width is reduced (default: the panel itself).
    keep_right: the grid keeps its right offset (the caller narrows an outer window)."""
    closing = True                                           # the bar ends with the box (collections too)
    grid = [c for c in kids(panel) if cid(c) == grid_id][0]
    g = area(grid)
    target_right = g[2] if keep_right else GRID_RIGHT
    trim = target_right - g[2]
    if grid_id == 0x2101:
        # Room: 3 real columns (79 px) + the same 20 px slack the function grid has.
        trim -= (g[0] - GRID_RIGHT + 3 * 79.0 + 20.0) - (area(panel)[2] - trim)
    box_edge = target_right - 5.0 + STRIP_WIDER
    save = [c for c in kids(panel) if cid(c) == 0x0bc50020][0]
    ride_x = box_edge - RIDE_INSET - area(save)[2]           # save button ends a little inside the box edge
    if trim:
        move(width_win if width_win is not None else panel, 'bar ends with the grid box', right=-trim)
    for c in kids(panel):
        a = anchor(c); ar = area(c)
        if cid(c) == grid_id:
            move(c, 'grid box taller', top=-D + DROP, bottom=DROP, right=target_right - g[2])
        elif closing and cid(c) == 0x0bc50040:
            h = ar[3] - ar[1]; x = target_right - 2.0 - STRIP_IN; y = g[1] - D + DROP + 38.0
            setrect(c, [x, y, x + 16.0, y + h], 'B toggle in the strip')
        elif (a & B) or name(c) in BACKGROUNDS:
            continue
        elif c.get('cls') == 'TabContainer':
            # Tabs end 9 px below the top of the grid, wherever EA had put them.
            # Keep each tab strip's own overlap: EA's Buy tabs dip 8 px into the
            # box area, Build tabs stop flush on it.
            y_off = area(panel)[1] if keep_right else 0.0
            up = (g[1] - D + DROP + 1.0 + max(0.0, ar[3] + y_off - 4.0)) - ar[3]
            move(c, 'sub-tabs attached to the box', left=TABS_RIGHT, right=TABS_RIGHT, top=up, bottom=up)
        elif -1000 < ar[1] < 0:
            # The three toggles were 3 px higher than the search box and the
            # save button: put all five on the same line.
            nudge = area(save)[1] - ar[1] if 0 < area(save)[1] - ar[1] <= 4 else 0.0
            move(c, 'sits on the box', left=ride_x, right=ride_x, top=-RIDE_UP + nudge, bottom=-RIDE_UP + nudge)

if mode == 'build':
    # Build mode: the same design on every standard catalog panel.
    parent = {}
    for o in root.iter('object'):
        for k in kids(o):
            parent[k] = o
    done = skipped = 0
    for g in [o for o in root.iter('object') if o.get('cls') == 'ExpandableCatalogGrid']:
        pan = parent[g]; a = area(g)
        standard = (anchor(g) == 15 and 11 <= a[1] <= 14 and a[3] == -21
                    and any(cid(c) == 0x0bc50020 for c in kids(pan)))
        if cid(g) == 0x383:
            # Terrain paint: the grid lives in an inner "Paint" window that is
            # anchored to the right of its panel; narrowing the panel by 30
            # brings the grid to the same 27 px from the end of the bar.
            outer = parent[pan]
            move(outer, 'bar ends with the grid box', right=(-57.0 - GRID_RIGHT))
            raise_grid(pan, cid(g), keep_right=True)
            # ...and the box edge must end 10 px before the end of the bar, like the other catalogs.
            move(pan, 'box reaches the end of the bar', right=12.0)
        elif cid(g) == 0x423 and anchor(pan) == 15:
            # Collections: the contents panel fills its parent, so the parent
            # is the window that gets narrower.
            raise_grid(pan, cid(g), width_win=parent[pan])
            tg = [c for c in kids(pan) if cid(c) == 0x0bc50010][0]
            left = area(tg)[0]; mid_y = (area(tg)[1] + area(tg)[3]) / 2.0
            x = left - 3.0                                   # same 30 px rhythm as the toggles
            for i in (0x427, 0x428):
                bt = [c for c in kids(pan) if cid(c) == i][0]
                setrect(bt, [x - 28.0, mid_y - 14.0, x, mid_y + 14.0], 'on top of the box')
                x -= 30.0
        elif not standard:
            skipped += 1
            log.append('SKIPPED grid %s in "%s" area %s' % (hex(cid(g)), name(pan), val(g, 'Area')))
            continue
        else:
            raise_grid(pan, cid(g))
        fills = [c for c in kids(pan) if name(c) == 'Left middle']
        seps = [c for c in kids(pan) if name(c) in ('Middle', 'Bridge')]
        if fills and seps:
            fa = area(fills[0]); setrect(fills[0], [fa[0], fa[1], area(seps[0])[2], fa[3]], 'plain fill replaces the separator')
            P(seps[0], 'WindowFlags').set('value', '0x%08x' % (int(val(seps[0], 'WindowFlags'), 0) & ~1))
        done += 1
    log.append('build: %d catalogs done, %d skipped' % (done, skipped))
    write(); sys.exit(0)

mid = find(root, 0x05ac1607)
for pid, gid in PANELS.items():
    raise_grid(find(mid, pid), gid)

# Collections: the oval end also held "organize" and "delete". They join the
# row on top of the box, left of the Better Build toggles.
col = find(mid, 0x420)
tg = [c for c in kids(col) if cid(c) == 0x0bc50010][0]
left = area(tg)[0]; mid_y = (area(tg)[1] + area(tg)[3]) / 2.0
x = left - 3.0                                               # same 30 px rhythm as the toggles
for i in (0x427, 0x428):                                     # delete, then organize to its left
    b = [c for c in kids(col) if cid(c) == i][0]
    setrect(b, [x - 28.0, mid_y - 14.0, x, mid_y + 14.0], 'on top of the box')
    x -= 30.0
# The separator between the category box and the grid is a picture with three
# decorative slits; next to the raised box its bottom slit reads as a spike.
# Replace it by the plain fill on its left, widened over the separator.
for pid, fill, sep in ((0x2001, 'bk- left fill', 'bk- middle separator'), (0x420, 'Left middle', 'Bridge')):
    pan = find(mid, pid)
    f = [c for c in kids(pan) if name(c) == fill][0]
    sp = [c for c in kids(pan) if name(c) == sep][0]
    a = area(f); setrect(f, [a[0], a[1], area(sp)[2], a[3]], 'plain fill replaces the separator')
    P(sp, 'WindowFlags').set('value', '0x%08x' % (int(val(sp, 'WindowFlags'), 0) & ~1))
    log.append('%s hidden' % sep)

P(find(mid, 0x423), 'LayoutName').set('value', 'BuyCollectionExpandableCatalogGrid')
for gid in (0x2104,):
    P(find(mid, gid), 'LayoutName').set('value', 'BuyOneRowExpandableCatalogGrid')
log.append('layout names: collection -> BuyCollection..., notable -> BuyOneRow...')
move(find(mid, 0x05ee0408), 'mouse trap covers the taller grid', top=-D)
write()
