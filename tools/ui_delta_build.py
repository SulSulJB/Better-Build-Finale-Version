"""Turns Better Build's copies of the game's layouts (resources/layouts/ea) into operations
that the code applies to the layout the game really loads (the game's own, or an interface
theme's): docs/ui_compat/README.md.

    python3 tools/ui_delta_build.py "C:/The Sims 3/Game/Bin/UI/UI.package"

Writes:
  - src/Theme/BetterBuildUiDeltaData.cs: the operations, per screen, per catalog grid and per
    catalog cell;
  - resources/layouts/ui_add/BetterBuild_UiAdd_*.xml: the windows Better Build adds (its
    toolbar, its Create-a-Style cards...), packaged like its other layouts;
  - docs/ui_compat/delta_report.md: what each screen gets, and what is left to the game.

Windows are found by their path from the screen: ControlID#n (the n-th child with that
ControlID), never by place. Operations (one string each, fields separated by |):
  A|path|l,t,r,b                      Area, in the frame of the window's own anchoring (a
                                      window Better Build anchored otherwise: converted at the
                                      layout's size, as the anchoring cannot be changed)
  P|path|propid|type|value            a property (u uint32, f float, r rect, v vector2,
                                      s text, t text to localize)
  Q|path|propid|gameValue|value       a colour: set only while the window has the game's own
  D|path|index|propid|type|value      a property of the window's drawing (index: part of a
                                      multi-drawing, -1 the drawing itself)
  I|path|index|state|key              a picture of the drawing (state -1: the icon)
  E|path|property|value               a property of a catalog grid (ExpandableCatalogGrid)
  G|path|grid                         that catalog grid's own windows get the changes of grid
                                      (applied before the screen's other operations)
  N|path|newId                        a new ControlID for a window of the game
  R|path                              a window of the game Better Build does not have
  +|parent|layout|ids|before          windows of Better Build (layout), added under parent:
                                      ids (; separated) found after, before = the windows
                                      that come before them (; separated, +id#n: added;
                                      none: in front of all; *: none after, behind all)
Never applied: the colours a theme sets and the code cannot write (StateColors, CaptionColors),
effects (WinProcs), and Better Build's own pictures on the game's buttons (the theme's stay).
"""
import collections
import copy
import os
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbpf
from ui_delta import (COPIES, LAYO, REPO, area, canon, children, control_id, fnv64, from_parent,
                      game_layouts, layout, norm, own_props, parse, places, to_parent)

# (key, the game's layout, Better Build's copy). A screen is changed by the code that loads
# it (BetterBuildUiDelta); a grid's changes go to each catalog grid of Buy and Build; a cell's
# to each catalog cell drawn from that layout (found by its windows: Cell.Print).
SCREENS = [
    ('Buy', 'Buy', 'Buy'),
    ('Build', 'Build', 'Build'),
    ('CASCompositor', 'CASCompositor', 'CasCompositor'),
    ('CABCompositor', 'CABCompositor', 'CABCompositor'),
    ('EditTownNeighborhoodPloppablesPanel', 'EditTownNeighborhoodPloppablesPanel', 'EditTownNeighborhoodPloppablesPanel'),
]
GRIDS = [
    ('BuyExpandableCatalogGrid', 'BuyExpandableCatalogGrid', 'BuyExpandableCatalogGrid'),
    ('BuildExpandableCatalogGrid', 'BuildExpandableCatalogGrid', 'BuildExpandableCatalogGrid'),
    # Buy's collections (EA: the Build grid) and its one-row grid (new items)
    ('BuyCollectionExpandableCatalogGrid', 'BuildExpandableCatalogGrid', 'BuyCollectionExpandableCatalogGrid'),
    ('BuyOneRowExpandableCatalogGrid', 'BuyExpandableCatalogGrid', 'BuyOneRowExpandableCatalogGrid'),
]
CELLS = [
    ('BuyCatalogItem', 'BuyCatalogItem', 'BuyCatalogItem'),
    ('BuildCatalogItem', 'BuildCatalogItem', 'BuildCatalogItem'),
    # the terrain paints' cell has the same windows: it gets the pattern cell's changes
    ('BuildCatalogPatternItem', 'BuildCatalogPatternItem', 'BuildCatalogPatternItem'),
    ('MaterialsGridItem', 'MaterialsGridItem', 'MaterialsGridItem'),
    # the household inventory's cell (Buy's family inventory and the Sims' inventories: the
    # changes go only to the catalog grids' cells, Buy's)
    ('HUDInventoryItemWin', 'HUDInventoryItemWin', 'HUDInventoryItemWin'),
]
# Windows of the copies no code shows: not added (the catalog's hidden fade).
UNUSED = {0x0BC5FA10}
# Better Build's own windows added to a screen as they are (their layouts are in
# resources/layouts, not made from the copies), after the screen's other operations:
# Create-a-Style's strip under its three colour tabs (BetterBuildVisualStates).
EXTRA = {
    'CASCompositor': ['+|12000#0/0#0/12011#0|BetterBuild_UiAdd_CAStColorStrip|0xbc5e205|*'],
}
SKIP = {'Comment', 'StateColors', 'CaptionColors', 'HitMask', 'DrawMask', 'GlowMask'}
TYPES = {'uint32': 'u', 'float': 'f', 'rectf': 'r', 'pointf': 'v', 'vector2': 'v', 'int32': 'u', 'uint8': 'u'}
GRID_PROPS = {'VisibleCols': 'VisibleColumns', 'VisibleRows': 'VisibleRows', 'ClosedNumRows': 'ClosedNumRows',
              'MinColsToExpand': 'MinColumnsToExpand'}
ADD_DIR = os.path.join(REPO, 'resources', 'layouts', 'ui_add')
DATA = os.path.join(REPO, 'src', 'Theme', 'BetterBuildUiDeltaData.cs')
REPORT = os.path.join(REPO, 'docs', 'ui_compat', 'delta_report.md')


def own_pictures():
    """the instances of Better Build's own pictures (its icons and its veils)"""
    icons, veils = set(), set()
    folder = os.path.join(REPO, 'resources', 'icons', 'white')
    for name in os.listdir(folder):
        if name.endswith('.png'):
            stem = name[:-4]
            (icons if stem.lower().endswith('_white') else veils).add(fnv64(stem))
    return icons, veils


def colour_name(name):
    return name.endswith('Color') or name.endswith('Colour')


class Delta:
    def __init__(self, kind, key, ea_root, ours_root, pictures):
        self.kind, self.key = kind, key
        self.ops, self.layouts, self.notes = [], [], collections.Counter()
        self.icons, self.veils = pictures
        self.ea_ids = set(control_id(o) for o in ea_root.iter('object'))
        self.ours_ids = set(control_id(o) for o in ours_root.iter('object'))
        self.ours_places = places(ours_root)

    @staticmethod
    def keyed(window):
        out, seen = [], collections.Counter()
        for child in children(window):
            cid = control_id(child)
            out.append(('%x#%d' % (cid, seen[cid]), child))
            seen[cid] += 1
        return out

    # ------------------------------------------------------------------ properties

    def props(self, path, e, b, parent_b):
        pe, pb = own_props(e), own_props(b)
        if e.get('cls') == 'ExpandableCatalogGrid' and 'LayoutName' in pb:
            # every catalog grid of the screen gets the changes of the grid it has in Better
            # Build's copy (a grid of the game's name, or one of its variants)
            self.ops.append('G|%s|%s' % (path, pb['LayoutName'].get('value')))
        for name in sorted(set(pe) | set(pb)):
            a, c = pe.get(name), pb.get(name)
            if canon(a) == canon(c) or name in ('ControlID',) or name in SKIP:
                continue
            if name == 'WinProcs':
                if layout(e) != layout(b):
                    self.notes['anchoring kept (the Area converted at the layout size)'] += 1
                    if canon(pe.get('Area')) == canon(pb.get('Area')):
                        self.area(path, e, b, parent_b)
                rest_a = [o for o in (a.findall('object') if a is not None else []) if o.get('cls') != 'SimpleLayout']
                rest_c = [o for o in (c.findall('object') if c is not None else []) if o.get('cls') != 'SimpleLayout']
                if [canon(o) for o in rest_a] != [canon(o) for o in rest_c]:
                    self.notes['effects (WinProcs) left to the game'] += 1
                continue
            if c is None:
                self.notes['%s taken out by Better Build: left to the game' % name] += 1
                continue
            if name == 'Area':
                self.area(path, e, b, parent_b)
            elif name == 'LayoutName' and e.get('cls') == 'ExpandableCatalogGrid':
                continue   # the G operation names the grid's changes
            elif e.get('cls') == 'ExpandableCatalogGrid' and name in GRID_PROPS:
                self.ops.append('E|%s|%s|%s' % (path, GRID_PROPS[name], norm(c.get('value'))))
            elif self.kind == 'grid' and e.get('cls') == 'ItemGrid' and name in ('VisibleCols', 'VisibleRows'):
                self.notes['grid rows / columns: set by the catalog grid'] += 1
            elif any(x.tag == 'object' for x in c) and norm(c.get('propid')) != '0xeec1b007':
                self.notes['%s (a drawing other than the window\'s own) left to the game' % name] += 1
            elif any(x.tag == 'object' for x in c):
                self.drawing(path, a, c)
            elif c.get('type') == 'object':
                self.notes['%s (object) left to the game' % name] += 1
            else:
                self.scalar(path, name, a, c)

    def area(self, path, e, b, parent_b):
        rect_b = area(b)
        if rect_b is None:
            return
        le, lb = layout(e), layout(b)
        if le != lb:
            # the place in the parent Better Build's copy gives, written as the game's anchoring
            # reads it (the parent at its place in the copy: the operations put it there)
            parent = self.ours_places.get(parent_b) if parent_b is not None else None
            pw, ph = (parent[2] - parent[0], parent[3] - parent[1]) if parent else (0, 0)
            origin = (parent[0], parent[1]) if parent else (0, 0)
            rect_b = from_parent(to_parent(rect_b, lb, pw, ph, origin), le, pw, ph, origin)
        self.ops.append('A|%s|%s' % (path, ','.join(('%g' % round(v, 3)) for v in rect_b)))

    def scalar(self, path, name, a, c):
        kind, value = c.get('type'), c.get('value')
        propid = norm(c.get('propid'))
        if value is None:
            self.notes['%s (%s list) left to the game' % (name, kind)] += 1
        elif kind == 'string':
            localized = ':' in value and '/' in value and ' ' not in value
            self.ops.append('P|%s|%s|%s|%s' % (path, propid, 't' if localized else 's', value.replace('|', '/')))
        elif colour_name(name) and kind == 'uint32':
            game = norm(a.get('value')) if a is not None and a.get('value') is not None else ''
            self.ops.append('Q|%s|%s|%s|%s' % (path, propid, game, norm(value)))
        elif kind in TYPES:
            self.ops.append('P|%s|%s|%s|%s' % (path, propid, TYPES[kind], norm(value)))
        elif kind == 'bool':
            self.ops.append('P|%s|%s|u|%d' % (path, propid, 1 if value.lower() == 'true' else 0))
        else:
            self.notes['%s (%s) left to the game' % (name, kind)] += 1

    # ------------------------------------------------------------------ drawings

    @staticmethod
    def parts(drawing):
        """a multi-drawing's slots, as the game numbers them: an empty slot (<value/>) is None"""
        for prop in drawing.findall('prop'):
            if prop.get('name') == 'Drawables':
                return [child if child.tag == 'object' else None for child in prop if child.tag in ('object', 'value')]
        return None

    def drawing(self, path, a, c):
        top_a = a.find('object') if a is not None else None
        top_c = c.find('object')
        if top_a is None or top_c is None or top_a.get('cls') != top_c.get('cls'):
            self.notes['a drawing of another kind: the game\'s kept'] += 1
            return
        parts_a, parts_c = self.parts(top_a), self.parts(top_c)
        if parts_c is None:
            self.drawing_props(path, -1, top_a, top_c)
            return
        if parts_a is None:
            self.notes['a multi-drawing instead of a drawing: the game\'s kept'] += 1
            return
        if len(parts_a) != len(parts_c):
            self.notes['a multi-drawing with other parts: the game\'s kept'] += 1
            return
        for index, (pa, pc) in enumerate(zip(parts_a, parts_c)):
            if pc is None:
                continue
            if pa is None:
                # Better Build put a frame where the game's button has none (its toolbar): the
                # frame is the toolbar's business (BetterBuildToolbar)
                self.notes['a frame under a game button: drawn by the toolbar'] += 1
            elif pa.get('cls') != pc.get('cls'):
                self.notes['a drawing part of another kind: the game\'s kept'] += 1
            else:
                self.drawing_props(path, index, pa, pc)

    def picture_allowed(self, cls, key):
        """Better Build's pictures go on the game's windows only as an icon tinted by the
        button's own colours (a white icon); its veils never replace the theme's pictures"""
        instance = int(key.split(':')[2], 16) if key else 0
        if instance in self.veils:
            return False
        if instance in self.icons and cls != 'IconDrawable':
            return False
        return True

    def drawing_props(self, path, index, a, c):
        pa = {p.get('name'): p for p in a.findall('prop')}
        pc = {p.get('name'): p for p in c.findall('prop')}
        for name in sorted(set(pa) | set(pc)):
            x, y = pa.get(name), pc.get(name)
            if canon(x) == canon(y) or name in SKIP or y is None:
                continue
            kind = y.get('type')
            if kind == 'image':
                values = [v.get('key') or '' for v in y.findall('value')]
                if not values and y.get('key') is not None:
                    values = [y.get('key')]
                old = [v.get('key') or '' for v in x.findall('value')] if x is not None else []
                if c.get('cls') == 'IconDrawable':
                    key = values[0] if values else ''
                    if self.picture_allowed('IconDrawable', key):
                        self.ops.append('I|%s|%d|-1|%s' % (path, index, key))
                    else:
                        self.notes['Better Build\'s picture on a game button: the theme\'s kept'] += 1
                else:
                    for state, key in enumerate(values):
                        if state < len(old) and old[state] == key:
                            continue
                        if self.picture_allowed(c.get('cls'), key):
                            self.ops.append('I|%s|%d|%d|%s' % (path, index, state, key))
                        else:
                            self.notes['Better Build\'s picture on a game button: the theme\'s kept'] += 1
            elif kind == 'struct':
                fields = {p.get('name'): p.get('value') for p in y.iter('prop') if p.get('value') is not None}
                if set(fields) >= {'Left', 'Top', 'Right', 'Bottom'}:
                    self.ops.append('D|%s|%d|%s|r|%s,%s,%s,%s' % (path, index, norm(y.get('propid')),
                                    fields['Left'], fields['Top'], fields['Right'], fields['Bottom']))
                else:
                    self.notes['drawing %s (struct) left to the game' % name] += 1
            elif colour_name(name) or name in ('GlowType', 'GlowScale'):
                self.notes['drawing %s left to the game' % name] += 1
            elif kind in TYPES and y.get('value') is not None:
                self.ops.append('D|%s|%d|%s|%s|%s' % (path, index, norm(y.get('propid')), TYPES[kind], norm(y.get('value'))))
            else:
                self.notes['drawing %s (%s) left to the game' % (name, kind)] += 1

    # ------------------------------------------------------------------ windows

    def walk(self, path, e, b, parent_b=None):
        self.props(path, e, b, parent_b)
        ke, kb = self.keyed(e), self.keyed(b)
        de, db = collections.OrderedDict(ke), collections.OrderedDict(kb)
        matched = [k for k in db if k in de]
        lone_e = [k for k in de if k not in db]
        lone_b = [k for k in db if k not in de]
        pairs = {}
        for kb_ in list(lone_b):
            wb = db[kb_]
            for ke_ in lone_e:
                we = de[ke_]
                if (we.get('cls') == wb.get('cls') and control_id(we) not in self.ours_ids
                        and control_id(wb) not in self.ea_ids and len(children(we)) == len(children(wb))):
                    pairs[kb_] = ke_
                    lone_e.remove(ke_)
                    lone_b.remove(kb_)
                    break
        for key, _ in kb:
            sub = path + '/' + key if path else key
            if key in matched:
                self.walk(sub, de[key], db[key], b)
            elif key in pairs:
                ea_path = path + '/' + pairs[key] if path else pairs[key]
                self.ops.append('N|%s|0x%x' % (ea_path, control_id(db[key])))
                self.walk(ea_path, de[pairs[key]], db[key], b)
        for key in lone_e:
            self.ops.append('R|%s' % (path + '/' + key if path else key))
        # Better Build's windows: each run of brothers in one small layout.
        order = [k for k, _ in kb]
        i = 0
        while i < len(order):
            if order[i] not in lone_b:
                i += 1
                continue
            run = []
            while i < len(order) and order[i] in lone_b:
                if control_id(db[order[i]]) not in UNUSED:
                    run.append(order[i])
                i += 1
            if not run:
                continue
            first = order.index(run[0])
            before = []
            for prev in order[:first]:
                if prev in matched:
                    before.append(prev)
                elif prev in pairs:
                    before.append(pairs[prev])
                elif control_id(db[prev]) not in UNUSED:
                    before.append('+' + prev)
            after = any(k in matched or k in pairs for k in order[i:])
            # no brother after them: '*', behind all; none before them: '', in front of all
            self.add(path, [db[k] for k in run], ';'.join(before) if after else '*')

    def add(self, parent, windows, before):
        graph = ET.Element('graph', {'class': 'Layout', 'type': 'Layout'})
        for n, window in enumerate(windows):
            top = copy.deepcopy(window)
            top.set('id', '0x%08x' % (n + 1))
            graph.append(top)
        self.layouts.append(graph)
        ids = ';'.join('0x%x' % control_id(w) for w in windows)
        self.ops.append('+|%s|%%LAYOUT%d%%|%s|%s' % (parent, len(self.layouts) - 1, ids, before))


# The plates behind the catalog toolbar row (BetterBuildToolbarPlate), written by hand in
# resources/layouts/ui_add (not in the copies): one behind each row Better Build adds (the
# search box's), one in each opened catalog behind its row; kept by every regeneration.
PLATES = ('BetterBuild_UiAdd_Plate', 'BetterBuild_UiAdd_GridPlate')
ROW_MARK = '0xbc50000'
GRID_ROW = '0x206;0x205;0x207;0x203'


def with_plates(ops):
    out = []
    for op in ops:
        out.append(op)
        f = op.split('|')
        if f[0] != '+' or len(f) < 5 or f[2] in PLATES:
            continue
        if ROW_MARK in f[3].split(';'):
            out.append('+|%s|%s|0xbc5e210|*' % (f[1], PLATES[0]))
        elif f[3] == GRID_ROW:
            out.append('+|%s|%s|0x20a|*' % (f[1], PLATES[1]))
    return out


def screen_root(graph):
    return graph.findall('object')[0]


def cell_print(root):
    """a catalog cell's layout, by its windows: count, first and last ControlID"""
    ids = [control_id(c) for c in children(root)]
    return '%d:%x:%x' % (len(ids), ids[0] if ids else 0, ids[-1] if ids else 0)


def main(ea_package):
    ea = game_layouts(ea_package)
    pictures = own_pictures()
    os.makedirs(ADD_DIR, exist_ok=True)
    for old in os.listdir(ADD_DIR):
        if old.startswith('BetterBuild_UiAdd_') and old[:-4] not in PLATES:
            os.remove(os.path.join(ADD_DIR, old))
    written = {}          # canonical text -> layout name (the same windows twice: one layout)
    sections = collections.OrderedDict((('Screens', []), ('Grids', []), ('Cells', [])))
    report = []
    prints = {}

    def run(section, kind, key, game_name, copy_name):
        theirs = parse(ea[fnv64(game_name)])
        ours = parse(open(os.path.join(COPIES, copy_name + '.xml'), 'rb').read())
        if kind == 'grid':
            # paths from the catalog grid: its first window is the layout's top window
            e, b = theirs, ours
        else:
            e, b = screen_root(theirs), screen_root(ours)
        delta = Delta(kind, key, e, b, pictures)
        delta.walk('', e, b)
        ops = []
        for op in delta.ops:
            if op.startswith('+|'):
                n = int(op.split('%LAYOUT')[1].split('%')[0])
                graph = delta.layouts[n]
                ET.indent(graph, space='  ')
                text = ET.tostring(graph, encoding='unicode')
                name = written.get(text)
                if name is None:
                    name = 'BetterBuild_UiAdd_%s_%d' % (key, len([v for v in written.values() if v.startswith('BetterBuild_UiAdd_%s_' % key)]))
                    written[text] = name
                    with open(os.path.join(ADD_DIR, name + '.xml'), 'w', encoding='utf-8', newline='\n') as out:
                        out.write("<?xml version='1.0' encoding='utf-8'?>\n" + text + '\n')
                op = op.replace('%%LAYOUT%d%%' % n, name)
            ops.append(op)
        ops = with_plates(ops)
        if kind == 'screen':
            ops.extend(EXTRA.get(key, []))
        if kind == 'cell':
            key = cell_print(e)
            if cell_print(b) != key:
                sys.exit('%s: Better Build\'s cell has other windows than the game\'s' % copy_name)
            if key in prints:
                sys.exit('%s and %s: the same windows' % (prints[key], copy_name))
            prints[key] = copy_name
        sections[section].append((key, ops))
        kinds = collections.Counter(op[0] for op in ops)
        print('%-40s %s' % (copy_name, dict(kinds)))
        report.append('## %s (%s)\n' % (copy_name, game_name))
        report.append('Operations: ' + (', '.join('%s %d' % kv for kv in sorted(kinds.items())) or 'none') + '\n')
        if delta.notes:
            report.append('Left to the game:\n')
            for note, count in sorted(delta.notes.items()):
                report.append('- %s: %d' % (note, count))
            report.append('')
        report.append('')

    for key, game_name, copy_name in SCREENS:
        run('Screens', 'screen', key, game_name, copy_name)
    for key, game_name, copy_name in GRIDS:
        run('Grids', 'grid', key, game_name, copy_name)
    for key, game_name, copy_name in CELLS:
        run('Cells', 'cell', key, game_name, copy_name)

    lines = []
    for section, entries in sections.items():
        lines.append('        internal static readonly Dictionary<string, string[]> %s = new Dictionary<string, string[]>' % section)
        lines.append('        {')
        for key, ops in entries:
            lines.append('            { "%s", new string[] {' % key)
            for op in ops:
                lines.append('                "%s",' % op.replace('\\', '\\\\').replace('"', '\\"'))
            lines.append('            } },')
        lines.append('        };')
        lines.append('')
    with open(DATA, 'w', encoding='utf-8', newline='\r\n') as out:
        out.write('''// GENERATED by tools/ui_delta_build.py from resources/layouts/ea and the game's UI.package:
// do not edit by hand. What Better Build changes in the game's screens, applied by
// BetterBuildUiDelta to the layout the game really loads (docs/ui_compat/README.md).
using System.Collections.Generic;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildUiDeltaData
    {
''' + '\n'.join(lines).rstrip() + '''
    }
}
''')
    with open(REPORT, 'w', encoding='utf-8', newline='\n') as out:
        out.write('# What each screen gets (generated by tools/ui_delta_build.py)\n\n' + '\n'.join(report))
    import subprocess
    subprocess.check_call([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'layout_blocks.py'), 'fix']
                          + sorted(os.path.join(ADD_DIR, f) for f in os.listdir(ADD_DIR)))
    print('written %s, %d layouts in %s, %s' % (DATA, len(written), ADD_DIR, REPORT))


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
