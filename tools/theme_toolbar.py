"""Makes Better Build's catalog toolbar out of the game's own pieces, in every layout that
has it (Buy, Build and the four expandable grids).

    python3 -I tools/theme_toolbar.py UI.package    (the game's UI.package: changes
                                                     resources/layouts/ea in place, then run
                                                     ui_delta_build.py)

Every button of Better Build's toolbar has a native twin: the game's Filter button of the
same screen (ControlID 0x426 of the game's Buy or Build layout), an icon button of the same
place. Its style is copied from the game's layout, never written here:

- the icon: a white picture tinted by the twin's 8 state colours (normal, disabled, under
  the mouse, pressed, and the same four when selected);
- the halo under the mouse: the twin's GlowModulate colours.

An interface theme changes these values in its own copy of the game's layout: the code
reads them there and gives them to our buttons (src/Theme/BetterBuildToolbar.cs). What is
written here are the game's own values, what the buttons show if the code could not.

Better Build's own buttons (MoveObjects, All catalog, Save, the B, the manipulation and
shortcut toggles) are framed with the game's text field (the search box's material: the
code puts the theme's field picture on it), in every state, and have two parts inside
them, hidden until the code uses them, laid over the whole button as the game lays a
caption over its own buttons (Area 0,0,0,0 anchored to the four edges, the mouse let
through):
  - the chip: a neutral white box the code shows when the button is on, shaded with the
    theme's title colour (borrowed from a game dialog);
  - the icon: the button's picture drawn by the code in the twin's colour of the state, over
    the chip.
The clear cross is an icon alone, as the twin is (no frame, no chip).

The game's own Filter buttons get Better Build's filter picture and nothing else: no frame
(their "filter on" state is the game's, told by the theme's own colours).

The search box: the text field's picture, a white magnifier tinted with the twin's icon
colour, the text white tinted by the field's shade.

The controls are found by their Comment; their place, size, IDs, tooltips and behaviour are
kept. The file is written one tag per line. Running it again changes nothing.
"""
import copy
import io
import os
import sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ui_delta  # noqa: E402  (the game's layouts read from UI.package)

LAYOUTS = os.path.join(HERE, '..', 'resources', 'layouts', 'ea')
FILES = ['Buy', 'Build', 'BuyExpandableCatalogGrid', 'BuildExpandableCatalogGrid',
         'BuyCollectionExpandableCatalogGrid', 'BuyOneRowExpandableCatalogGrid']

IMAGE = '2f7d0004:00000000:%s'

# The native twin of the toolbar's buttons: the game's Filter button of the screen.
TWIN_ID = 0x426

# The parts laid inside our own buttons (src/Theme/BetterBuildToolbar.cs finds them by ID).
CHIP_ID = '0x0bc5e201'
ICON_PART_ID = '0x0bc5e202'
FRAME_PART_ID = '0x0bc5e203'   # the frame of the game's Filter buttons (they have no frame drawing)
ICON_OWN_ID = '0x0bc5e204'     # an icon part drawn in its own colours (Create-a-Style's palette and wheel)
CHIP_IMAGE = 'BetterBuild_ChipOn_white'

# The game's text field (StringInputDialog, "Input text bg").
FIELD_IMAGE = '8abe699c619ffe39'
FIELD_TEXT = '0xff222b4d'      # the game's colour of a typed text: the field's shade

SIMS3_ICON_BUTTON = ('Sims3IconButton', '0x062569a8')


def fnv64(text):
    value = 0xCBF29CE484222325
    for char in text.lower().encode():
        value = (value * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF
        value ^= char
    return value


def icon_key(name):
    return IMAGE % ('%016x' % fnv64(name))


# Comment text -> (icon, kind, scale of the frame's corners). Kind: 'framed' (ours, with a
# frame, a chip and an icon part), 'bare' (ours, an icon part only), 'game' (the game's own
# Filter button: the same look as ours, by parts laid over it, as it has no frame drawing).
BUTTONS = [
    ('Manipuler', 'BetterBuild_Manipulate_white', 'framed', '1,1'),
    ('MoveObjects', 'BetterBuild_Move_white', 'framed', '1,1'),
    ('Filtrer par DLC et CC', 'BetterBuild_Filter_white', 'game', '1,1'),
    ('Tout le catalogue', 'BetterBuild_Grid_white', 'framed', '1,1'),
    ('Sauvegarder', 'BetterBuild_Save_white', 'framed', '1,1'),
    ('Raccourcis', 'BetterBuild_Shortcuts_white', 'framed', '1,1'),
    ('Interface Toggle', 'BetterBuild_B_white', 'framed', '0.5,0.5'),   # a small button: smaller corners
    ('Clear Search', 'BetterBuild_Clear_white', 'bare', '1,1'),
]

GLOW = '''<object cls="GlowModulate" clsid="0xa03be1de">
<prop name="EffectGroupID" propid="0x4f2b000a" type="uint32" value="0" />
<prop name="Time" propid="0x4f2b0000" type="float" value="0.2" />
<prop name="Delay" propid="0x4f2b0008" type="float" value="0" />
<prop name="EndDelay" propid="0x4f2b0009" type="float" value="0" />
<prop name="Trigger" propid="0x4f2b0001" type="uint32" value="4" />
<prop name="InterpolationType" propid="0x4f2b0002" type="uint32" value="1" />
<prop name="Ease-In" propid="0x4f2b0003" type="float" value="0.8" />
<prop name="Ease-Out" propid="0x4f2b0004" type="float" value="0" />
<prop name="Damping" propid="0x4f2b0005" type="float" value="0.1" />
<prop name="Autoloop" propid="0x4f2b0006" type="bool" value="False" />
<prop name="LoopType" propid="0x4f2b0007" type="uint32" value="0" />
<prop name="Color1" propid="0xa03be100" type="uint32" value="0x00000000" />
<prop name="Color2" propid="0xa03be101" type="uint32" value="0x00000000" />
</object>'''


class Twin(object):
    """The style of the game's Filter button of a screen, as the game's layout writes it."""

    def __init__(self, layout):
        found = None
        for node in layout.iter('object'):
            control = props(node).get('ControlID')
            if control is not None and ui_delta.number(control.get('value')) == TWIN_ID and node.get('cls') in (
                    'Button', 'Sims3IconButton'):
                found = node
                break
        if found is None:
            raise SystemExit('the game\'s Filter button (0x%x) is not in the layout' % TWIN_ID)
        self.state_colors = None
        drawing = props(found).get('ButtonDrawable')
        for prop in drawing.iter('prop'):
            if prop.get('name') == 'StateColors':
                self.state_colors = [v.text.strip() for v in prop.findall('value')]
        if not self.state_colors or len(self.state_colors) != 8:
            raise SystemExit('the game\'s Filter button has no 8 state colours')
        self.glow = None
        procs = props(found).get('WinProcs')
        for proc in (procs.findall('object') if procs is not None else []):
            if proc.get('cls') == 'GlowModulate':
                self.glow = (value(proc, 'Color1'), value(proc, 'Color2'))
        if self.glow is None:
            raise SystemExit('the game\'s Filter button has no halo')


def read_twins(ui_package):
    layouts = ui_delta.game_layouts(ui_package)
    twins = {}
    for screen in ('Buy', 'Build'):
        data = layouts.get(ui_delta.fnv64(screen))
        if data is None:
            raise SystemExit('%s is not in %s' % (screen, ui_package))
        twins[screen] = Twin(ui_delta.parse(data))
    return twins


def images(keys):
    return ''.join('<value type="image" key="%s" />' % (IMAGE % key if key else '') for key in keys)


def colors(values):
    return ''.join('<value>%s</value>' % value for value in values)


def std_drawable(keys, corner_scale='1,1'):
    """A frame drawn with the text field's picture: a third kept on each side."""
    return '''<object cls="StdDrawable" clsid="0xb03c196f">
<prop name="Image" propid="0x0f3ac75e" type="image" count="8">%s</prop>
<prop name="DrawMask" propid="0x0f3c000f" type="image" count="8">%s</prop>
<prop name="HitMask" propid="0x0f3c000d" type="hitmask" />
<prop name="ScaleType" propid="0xef3c000a" type="uint32" value="2" />
<prop name="ScaleFactor" propid="0xef3c000b" type="pointf" value="%s" />
<prop name="ScaleArea" propid="0xef3c000c" type="struct">
<struct cls="Borders" clsid="Borders">
<prop name="Left" propid="1" type="float" value="0.333333343" />
<prop name="Top" propid="2" type="float" value="0.333333343" />
<prop name="Right" propid="3" type="float" value="0.333333343" />
<prop name="Bottom" propid="4" type="float" value="0.333333343" />
</struct>
</prop>
<prop name="GlowType" propid="0x0f3c0010" type="uint32" value="2" />
<prop name="GlowScale" propid="0x0f3c0012" type="pointf" value="1.33333,1.33333" />
<prop name="GlowColor" propid="0x0f3c0013" type="uint32" value="0xffffffff" />
</object>''' % (images(keys), images([''] * 8), corner_scale)


def icon_drawable(key, state_colors):
    return '''<object cls="IconDrawable" clsid="0xbf7bfe30">
<prop name="Image" propid="0x4f3c4a26" type="image" key="%s" />
<prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />
<prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />
<prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />
<prop name="Scale" propid="0x4f3c4a2a" type="float" value="1" />
<prop name="StateColors" propid="0x4f3c4a2b" type="uint32" count="8">%s</prop>
</object>''' % (key, colors(state_colors))


def button_drawable(key, kind, twin, corner_scale):
    # Our framed buttons: the text field in every state (the code puts the theme's field on
    # it); their "on" is the chip part, not a picture of the frame.
    first = std_drawable([FIELD_IMAGE] * 8, corner_scale) if kind == 'framed' else '<value type="object" />'
    return ET.fromstring('''<prop name="ButtonDrawable" propid="0xeec1b007" type="object">
<object cls="IconButtonMultiDrawable" clsid="0xb03c197f">
<prop name="Drawables" propid="0x0f3ac75f" type="object" count="3">
%s
%s
<value type="object" />
</prop>
</object>
</prop>''' % (first, icon_drawable(key, twin.state_colors)))


def props(node):
    return dict((p.get('name'), p) for p in node.findall('prop'))


def value(node, name, default=''):
    found = props(node).get(name)
    return found.get('value', default) if found is not None else default


def own_text(node):
    """The node's own properties as text (its children left out)."""
    return ''.join(ET.tostring(p, encoding='unicode') for p in node.findall('prop') if p.get('name') != 'Children')


def replace_prop(node, name, new):
    for index, p in enumerate(list(node)):
        if p.tag == 'prop' and p.get('name') == name:
            node.remove(p)
            node.insert(index, new)
            return
    node.append(new)


def current_icon(node):
    """The key of the button's own icon picture, if it has one."""
    drawing = props(node).get('ButtonDrawable')
    for obj in (drawing.iter('object') if drawing is not None else []):
        if obj.get('cls') == 'IconDrawable':
            image = props(obj).get('Image')
            if image is not None and image.get('key'):
                return image.get('key')
    return None


def set_glow(node, twin):
    """The halo under the mouse: the twin's colours (our buttons; the game's keep theirs)."""
    procs = props(node).get('WinProcs')
    if procs is None:
        procs = ET.fromstring('<prop name="WinProcs" propid="0xeec1b00c" type="object" count="0"></prop>')
        node.append(procs)
    glows = [child for child in procs.findall('object') if child.get('cls') == 'GlowModulate']
    if not glows:
        glows = [ET.fromstring(GLOW)]
        procs.append(glows[0])
    for glow in glows:
        props(glow)['Color1'].set('value', twin.glow[0])
        props(glow)['Color2'].set('value', twin.glow[1])
    procs.set('count', str(len(procs.findall('object'))))


def part(control, comment, drawing):
    """A part laid over the whole button (as the game lays a caption over its buttons): hidden,
    the mouse let through, anchored to the button's four edges."""
    return ET.fromstring('''<object cls="Window" clsid="0x4ec1b8d8">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002012" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="%s" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="0,0,0,0" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="FillDrawable" propid="0xeec1b007" type="object">
%s
</prop>
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="%s" />
<prop name="WinProcs" propid="0xeec1b00c" type="object" count="1">
<object cls="SimpleLayout" clsid="0x2f418d72">
<prop name="Anchor" propid="0x0f3d0000" type="uint8" value="15" />
</object>
</prop>
</object>''' % (control, drawing, comment))


def chip_part(corner_scale):
    keys = ['%016x' % fnv64(CHIP_IMAGE)] + [''] * 7
    return part(CHIP_ID, 'Better Build - toolbar chip: shown when the button is on (code)',
                std_drawable(keys, corner_scale))


def frame_part(corner_scale):
    return part(FRAME_PART_ID, 'Better Build - toolbar frame: the text field, shown by the code',
                std_drawable([FIELD_IMAGE] * 8, corner_scale))


def icon_part(key, own_colours=False):
    """The icon: white, drawn by the code in the twin's colour of the state; or, own_colours, a
    picture with colours of its own (a palette, a colour wheel) that the code leaves as it is."""
    if own_colours:
        control, comment = ICON_OWN_ID, 'Better Build - toolbar icon: drawn in its own colours'
    else:
        control, comment = ICON_PART_ID, 'Better Build - toolbar icon: drawn by the code in the twin\'s colours'
    return part(control, comment, '''<object cls="ImageDrawable" clsid="0xcf3c4eae">
<prop name="Image" propid="0x4f3c4a26" type="image" key="%s" />
<prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />
<prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />
<prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />
<prop name="Tiling" propid="0x4f3c4a2a" type="uint32" value="0" />
<prop name="Scale" propid="0x4f3c4a2b" type="float" value="1" />
</object>''' % key)


def set_parts(node, parts):
    """The button's children: our parts first, once. The game draws a window's first child
    in front of the others: the icon, then the chip under it, then the frame."""
    children = props(node).get('Children')
    if children is None:
        children = ET.fromstring('<prop name="Children" propid="0xeec1b00b" type="object" count="0"></prop>')
        # where the game writes it: after the comment and the window procedures
        names = [p.get('name') for p in node.findall('prop')]
        after = 'WinProcs' if 'WinProcs' in names else 'Comment'
        index = list(node).index(props(node)[after]) + 1
        node.insert(index, children)
    ours = (CHIP_ID, ICON_PART_ID, FRAME_PART_ID, ICON_OWN_ID)
    for child in children.findall('object'):
        control = props(child).get('ControlID')
        if control is not None and control.get('value').lower() in ours:
            children.remove(child)
    for index, new in enumerate(parts):
        children.insert(index, new)
    children.set('count', str(len(children.findall('object'))))
    if not children.findall('object'):
        node.remove(children)


def convert_button(node, icon, kind, twin, corner_scale='1,1'):
    key = current_icon(node) or icon_key(icon)
    node.set('cls', SIMS3_ICON_BUTTON[0])
    node.set('clsid', SIMS3_ICON_BUTTON[1])
    replace_prop(node, 'ButtonDrawable', button_drawable(key, kind, twin, corner_scale))
    if kind == 'game':
        # the game's button keeps its own drawing and halo; the code hides its icon
        set_parts(node, [icon_part(key), chip_part(corner_scale), frame_part(corner_scale)])
        return
    set_glow(node, twin)
    set_parts(node, [icon_part(key)] + ([chip_part(corner_scale)] if kind == 'framed' else []))


def set_text_colors(edit):
    wanted = ET.fromstring('<prop name="Text Colors" propid="0x0ff11731" type="uint32" count="8">%s</prop>' % colors(
        ['0xffffffff', '0x00000000', '0xffb3b3b3', '0x00000000', '0xffffffff', '0xff000000', '0xff00ff00', '0xff000000']))
    if 'Text Colors' in props(edit):
        replace_prop(edit, 'Text Colors', wanted)
    else:
        edit.append(wanted)
    props(edit)['ShadeColor'].set('value', FIELD_TEXT)


MAGNIFIER_COMMENT = 'Better Build - Search magnifier'


def magnifier(twin):
    return ET.fromstring('''<object cls="Window" clsid="0x4ec1b8d8">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002013" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x0bc50050" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="10,7,26,23" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="FillDrawable" propid="0xeec1b007" type="object">
<object cls="ImageDrawable" clsid="0xcf3c4eae">
<prop name="Image" propid="0x4f3c4a26" type="image" key="%s" />
<prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />
<prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />
<prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />
<prop name="Tiling" propid="0x4f3c4a2a" type="uint32" value="0" />
<prop name="Scale" propid="0x4f3c4a2b" type="float" value="1" />
</object>
</prop>
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="%s" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="%s" />
</object>''' % (icon_key('BetterBuild_Search_white'), twin.state_colors[0], MAGNIFIER_COMMENT))


def convert_search_box(box, twin):
    fill = props(box).get('FillDrawable')
    drawable = fill.find('object') if fill is not None else None
    if drawable is None or drawable.get('cls') != 'StdDrawable':
        raise SystemExit('search box: no picture to replace')
    new_fill = ET.fromstring('<prop name="FillDrawable" propid="0xeec1b007" type="object">%s</prop>'
                             % std_drawable([FIELD_IMAGE] + [''] * 7))
    replace_prop(box, 'FillDrawable', new_fill)
    children = props(box).get('Children')
    if children is None:
        raise SystemExit('search box: no children')
    for child in children.findall('object'):
        if value(child, 'Comment') == MAGNIFIER_COMMENT:
            children.remove(child)
    children.insert(0, magnifier(twin))
    children.set('count', str(len(children.findall('object'))))


def convert(root, twin):
    counts = {}

    def note(what):
        counts[what] = counts.get(what, 0) + 1

    for node in root.iter('object'):
        comment = value(node, 'Comment')
        if not comment or comment == MAGNIFIER_COMMENT:
            continue
        cls = node.get('cls')
        # (the game's own Filter buttons of the Build catalogs, "Filter", were given Better
        # Build's Filter picture: they are the same toggle)
        if cls in ('Button', 'Sims3IconButton') and (comment.startswith('Better Build') or comment == 'Filter'):
            for text, icon, kind, corner_scale in BUTTONS:
                if text not in comment and not (comment == 'Filter' and kind == 'game'):
                    continue
                # only a button that draws Better Build's picture: the game's hidden Filter
                # placeholders keep theirs
                key = current_icon(node)
                if kind != 'game' or key == icon_key(icon):
                    convert_button(node, icon, kind, twin, corner_scale)
                    note(text)
                break
        elif cls == 'Window' and 'Search Box' in comment:
            convert_search_box(node, twin)
            note('search box')
        elif cls == 'TextEdit' and 'Search Text' in comment:
            set_text_colors(node)
            note('search text')
    return counts


def main(argv):
    if len(argv) != 2:
        raise SystemExit(__doc__)
    twins = read_twins(argv[1])
    for name in FILES:
        twin = twins['Buy' if name.startswith('Buy') else 'Build']
        path = os.path.join(LAYOUTS, name + '.xml')
        tree = ET.parse(path)
        counts = convert(tree.getroot(), twin)
        # One tag per line, as the game's own layouts are written: the pieces put in above
        # come without line breaks, and a line of several hundred characters is not what
        # the game's reader is known to cope with (test 1 and 2: Buy and Build did not open;
        # the longest line of the layouts before was 202 characters, after 573).
        ET.indent(tree, space='  ')
        out = io.BytesIO()
        tree.write(out, encoding='utf-8', xml_declaration=True)
        data = out.getvalue().replace(b'\r\n', b'\n').replace(b'\n', b'\r\n')
        open(path, 'wb').write(b'\xef\xbb\xbf' + data)
        print('%-40s %s' % (name, ', '.join('%s x%d' % (k, v) for k, v in sorted(counts.items()))))


if __name__ == '__main__':
    sys.exit(main(sys.argv))
