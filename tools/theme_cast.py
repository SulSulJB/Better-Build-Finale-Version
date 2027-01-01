"""Draws and lays out Better Build's Create-a-Style panel (CasCompositor), flat, as cards, out
of pieces an interface mod restyles; and gives the Create-a-Bot panel (CABCompositor) one card.

    python3 -I tools/theme_cast.py UI.package   (the game's UI.package: changes resources/layouts/ea in
                                                place, then run ui_delta_build.py)

The design is the one shown to the user (Nov. 2026): a flat rounded panel, cards on it, light
flat buttons, no vertical space lost.

- The panel is no longer the game's Create-a-Style picture (a domed cap, glossy bands, a
  scalloped bottom): it is a rounded box of the panel's own plain colour (a plain band of that
  picture, which every interface mod restyles, cut row by row near the corners) with Better
  Build's edge over it; the same, a shade darker, for the box of the pattern column. The
  window keeps the old picture as its hit mask only.
- On it, Better Build's own pieces (tools/make_glyphs.py), which have no colour of their own:
  white veils with a fine darker edge, so they are the panel's colour made lighter, whatever
  the interface mod. The cards (colours, texture, pattern browser, colour wheel), the flat
  buttons ("Colour", "Texture"), the round buttons (pages, undo, redo, cancel), the category
  list, the bar of the three tabs, the light frames
  (pipette, back, page number, favourites / delete / share / save).
  Under a dark interface (light texts) the code makes the veils faint and gives the buttons
  their dark-interface pictures (BetterBuildCastTheme).
- First screen: a title (the game's own name of the tool, written by the code), the colour
  card (my colours, harmonies, apply to all) and the texture card: the whole card is the
  "Choose a texture" button, with Better Build's palette, a small title, the caption, an arrow.
- Pattern browser: back, category and filter in the header, where the title is on the first
  screen; one card with the 3 x 5 patterns at their own size, "Colour" / "Texture", the page
  buttons and the page number, favourites / delete / share / save on one bar.
- Below: the colour circles on a thin line, the wheel on its card, the three tabs, then undo,
  redo, the eye, cancel and OK (the game's own OK button, smaller).
- The panel is 876 pixels tall (Better Build's was 986, the game's is 686), centred on a 1080
  pixels high screen (it was at 20 from the top); the pattern column follows it. (The code that scales the panel for small screens knows the
  column's place: BetterCASAutoScale.)
- Texts and icons are the game's blues: the code gives them the interface mod's colours.

The controls are found by their ID (or Comment); IDs, tooltips and functions are kept.
Running it again changes nothing.
"""
import copy
import io
import os
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import theme_toolbar as tt

FILES = ['CasCompositor', 'CABCompositor']

# Comment text -> icon
ICON_BUTTONS = [
    ('Retour accueil', 'BetterBuild_Back_white'),
    ('Better CASt - Help', 'BetterBuild_HelpRound_white'),
    ('Better CASt - Pipette', 'BetterBuild_Pipette_white'),
    ('Apercu au survol', 'BetterBuild_Eye_white'),
]
OLD_PICTURES = ('0bc5ca570000000',)
# The eye: blue when the previews are on, grey when off (the code also crosses it out).
EYE_COLORS = ['0xff203d80', '0xff9d9d9d', '0xff4267b6', '0xff193066',
              '0xff808fa9', '0xff9d9d9d', '0xff9d9d9d', '0xff808fa9']

# "Colour" / "Texture" (apply to all), on the first screen and in the browser: ID -> icon.
CAPTION_BUTTONS = {0x0BC5A180: 'BetterBuild_Drop_white', 0x0BC5A181: 'BetterBuild_Pattern_white',
                   0x0BC5A183: 'BetterBuild_Drop_white', 0x0BC5A184: 'BetterBuild_Pattern_white'}
CAPTION_COLOR = '0xff002d74'
TITLE_COLOR = '0xff0b246e'          # the section titles' colour (a blue the code recolours)
TITLE_FONT = '0x062eae0b'
CAPTION_FONT = '0x062eae06'

# Better Build's frames, state by state (normal, disabled, highlighted, pressed, and the same
# four when selected): white veils and fine edges with no colour of their own (make_glyphs.py).
FLAT_FRAMES = ['BetterBuild_Button', 'BetterBuild_ButtonOff', 'BetterBuild_ButtonHover', 'BetterBuild_ButtonPress'] * 2
ROUND_FRAMES = ['BetterBuild_Round', 'BetterBuild_RoundOff', 'BetterBuild_RoundHover', 'BetterBuild_RoundPress'] * 2
CARD_FRAMES = ['', '', 'BetterBuild_Hover_white', 'BetterBuild_Press_dark'] * 2
COMBO_FRAMES = ['BetterBuild_Combo', '', 'BetterBuild_ComboHover', 'BetterBuild_ComboPress'] + ['BetterBuild_ComboPress'] * 4
# Icon colours: blue (the game's icon blues; the code gives them the theme's colours) or none
# (an icon in colour: the swatches, the wheel).
BLUE = ['0xff203d80', '0xff9d9d9d', '0xff4267b6', '0xff193066',
        '0xff203d80', '0xff9d9d9d', '0xff4267b6', '0xff193066']
WHITE = ['0xffffffff', '0x80ffffff', '0xffffffff', '0xffffffff'] * 2
CAST_HALO = '0x3accedff'   # the halo under the mouse of Create-a-Style's icon buttons


def state_images(names):
    return ''.join('<value type="image" key="%s" />' % (tt.icon_key(n) if n else '') for n in names)


def framed_drawable(frames, borders, scale_type, icon_key=None, icon_scale='1', colors=None):
    """A button's drawable: its frame per state (StdDrawable) and an icon tinted per state."""
    image = '<prop name="Image" propid="0x4f3c4a26" type="image" key="%s" />\n' % icon_key if icon_key else ''
    return ET.fromstring('''<prop name="ButtonDrawable" propid="0xeec1b007" type="object">
<object cls="IconButtonMultiDrawable" clsid="0xb03c197f">
<prop name="Drawables" propid="0x0f3ac75f" type="object" count="3">
<object cls="StdDrawable" clsid="0xb03c196f">
<prop name="Image" propid="0x0f3ac75e" type="image" count="8">%s</prop>
<prop name="DrawMask" propid="0x0f3c000f" type="image" count="8">%s</prop>
<prop name="HitMask" propid="0x0f3c000d" type="hitmask" />
<prop name="ScaleType" propid="0xef3c000a" type="uint32" value="%s" />
<prop name="ScaleFactor" propid="0xef3c000b" type="pointf" value="1,1" />
<prop name="ScaleArea" propid="0xef3c000c" type="struct">
<struct cls="Borders" clsid="Borders">
<prop name="Left" propid="1" type="float" value="%s" />
<prop name="Top" propid="2" type="float" value="%s" />
<prop name="Right" propid="3" type="float" value="%s" />
<prop name="Bottom" propid="4" type="float" value="%s" />
</struct>
</prop>
<prop name="GlowType" propid="0x0f3c0010" type="uint32" value="0" />
</object>
<object cls="IconDrawable" clsid="0xbf7bfe30">
%s<prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />
<prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />
<prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />
<prop name="Scale" propid="0x4f3c4a2a" type="float" value="%s" />
<prop name="StateColors" propid="0x4f3c4a2b" type="uint32" count="8">%s</prop>
</object>
<value type="object" />
</prop>
</object>
</prop>''' % ((state_images(frames), tt.images([''] * 8), scale_type) + tuple(borders) +
                  (image, icon_scale, tt.colors(colors or WHITE))))


# Page buttons: Comment text -> icon. Their frame is the Undo button's (on this layout's sheet).
PAGE_BUTTONS = [
    ('Premiere page', 'BetterBuild_First_white'),
    ('Page precedente', 'BetterBuild_Prev_white'),
    ('Page suivante', 'BetterBuild_Next_white'),
    ('Derniere page', 'BetterBuild_Last_white'),
]
TEXTURE_BUTTON = 0x0012F001
TEXTURE_CAPTION = 0x0012F0C1

PANEL_ID = 0x00012011
PANEL_PICTURE = 'e0ed38c3deccdfcd'  # the game's own panel picture (on this layout's sheet)
OLD_GROUPS = ('0x0bc5a1f0', '0x0bc5a1f1')   # (windows of earlier versions: taken out)
# The panel's picture keeps its top 60 rows and its bottom 546 rows; the 80 between stretch.
PANEL_BORDERS = ('0.3', '0.0874636', '0.6', '0.7959184')
DIVIDER_FILL = '0x33000000'      # the divider lines: a fifth of black (was 0xff78a5d2)
EMPTY_SLOT = '0x66ffffff'        # an empty slot of "My colours": two fifths of white (was 0xff96bee1)
SLOT_FIRST, SLOT_LAST = 0x0BC5A120, 0x0BC5A12F
SLOT_PICTURE = '0bc5ca5700000001'   # the slots' picture: a white rounded square
PALETTE_PICTURE = '3f09f1f9b175bc51'  # Better Build's palette (a picture of its package)
CARD_PICTURE = 'BetterBuild_Card'
CARD_BORDERS = ('0.34375', '0.34375', '0.34375', '0.34375')   # 11 of its 32 pixels kept on each side
THIRDS = ('0.333333343', '0.333333343', '0.333333343', '0.333333343')
PICTURE_W, PICTURE_H = 350.0, 686.0
PIECES_ID = '0x0bc5a1f2'
PIECES_COMMENT = 'Better CASt - the panel drawn: its boxes, the wheel\'s card, the tabs\' bar'

# New windows
COLOUR_CARD, TEXTURE_CARD, BROWSER_GROUP = 0x0BC5A200, 0x0BC5A201, 0x0BC5A202
PIPETTE_FRAME, BACK_FRAME, PAGE_PILL, TOOL_BAR, BROWSER_DIVIDER = 0x0BC5A203, 0x0BC5A204, 0x0BC5A205, 0x0BC5A206, 0x0BC5A207
PALETTE, TEXTURE_TITLE, TEXTURE_ARROW, BROWSER_CARD = 0x0BC5A208, 0x0BC5A209, 0x0BC5A20A, 0x0BC5A20B
TAB_BAR, WHEEL_CARD, CIRCLE_LINE, MAIN_COLUMN_ID, RAIL_BOX_ID = 0x0BC5A20C, 0x0BC5A20D, 0x0BC5A20E, 0x0BC5A20F, 0x0BC5A210
PANEL_TITLE, RAIL_SHADE_ID = 0x0BC5A211, 0x0BC5A212
NEW_IDS = set(range(0x0BC5A200, 0x0BC5A220))

# ---------------------------------------------------------------------------------------
# Geometry, in the panel's coordinates (Create-a-Style's panel: 350 x 936)
# ---------------------------------------------------------------------------------------
PANEL_AREA = (10, 71, 360, 947)                  # 876 tall (the game's: 686, Better Build's before: 986),
                                                 # centred on a 1080 screen: 102 above and below
SATELLITE_AREA = (-320, 474, -259, 718)          # the pattern column and the transfer dialog
FILL_SOURCE = (104, 20, 329, 36)                 # a plain band of the game's panel picture
# The panel and the box of the pattern column: rounded boxes (corners of 12 pixels) of the
# panel's own plain colour (the band above, which the interface mod restyles), cut row by row
# near the corners, with Better Build's edge over them. 12 pixels of panel on each side of the
# cards. (Not the game's dialog panel: in the game it is domed, with a gradient and a gloss that
# its stretching turned into bands, and its soft edges left the cards touching the edge: seen.)
PANEL_RADIUS = 12
MAIN_COLUMN = (92, 4, 340, 874)
RAIL_BOX = (0, 372, 112, 700)                    # the grip's dots, the squares, the minus; under the panel's edge
COLOUR_CARD_AREA = (104, 40, 328, 411)
TEXTURE_CARD_AREA = (104, 418, 328, 490)
DECORS_AREA = (104, 10, 328, 490)                # the first screen's window: the title, both cards
TITLE_AREA = (113, 12, 317, 38)
BROWSER_AREA = (104, 10, 329, 492)               # the browser panel
BROWSER_CARD_AREA = (104, 40, 328, 490)
WHEEL_CARD_AREA = (104, 566, 328, 786)
TAB_BAR_AREA = (108, 790, 324, 818)
CIRCLE_LINE_AREA = (150, 522, 311, 524)          # behind the colour circles, through their middles


def slot_x(i):
    """The pipette (0) and the six slots of "My colours", across the card's 204 columns."""
    return 113 + i * (25 + (204 - 7 * 25) / 6.0)


DECORS_ORIGIN = DECORS_AREA[:2]
DECORS = {                                       # the colour card's contents (window 0x0012F020)
    0x0BC5A130: (113, 52, 297, 68), 0x0BC5A150: (301, 52, 317, 68),
    0x0BC5A110: (slot_x(0), 77, slot_x(0) + 25, 104),
    0x0BC5A131: (113, 144, 297, 160), 0x0BC5A151: (301, 144, 317, 160),
    0x0BC5A182: (113, 325, 317, 326),
    0x0BC5A132: (113, 345, 297, 361), 0x0BC5A152: (301, 345, 317, 361),
    0x0BC5A180: (113, 370, 212, 399), 0x0BC5A181: (218, 370, 317, 399),
}
for _i in range(6):
    DECORS[0x0BC5A120 + _i] = (slot_x(_i + 1), 77, slot_x(_i + 1) + 25, 104)
for _i in range(5):
    DECORS[0x0BC5A100 + _i] = (113 + 42 * _i, 169, 149 + 42 * _i, 273)
    DECORS[0x0BC5A105 + _i] = (113 + 42 * _i, 279, 149 + 42 * _i, 305)
DIVIDER_ONE = (113, 124, 317, 125)               # the first divider (no ID: found by its Comment)

BROWSER_ORIGIN = BROWSER_AREA[:2]
BROWSER = {                                      # the browser panel's contents
    # the grid: 3 x 5 cells of 70 from row 43 (its padding). The game draws a pattern 62 pixels
    # wide from 1 pixel into its cell (seen in game): 4.5 more to the right centres them in the card.
    0x00012001: (114.5, 40, 324.5, 390),
    0x00012008: (113, 46, 317, 390),
    0x0BC5A183: (113, 398, 212, 422), 0x0BC5A184: (218, 398, 317, 422),
    0x0012F006: (127, 433, 151, 457), 0x0012F003: (155, 433, 179, 457),
    0x0012F005: (185, 433, 249, 457),
    0x0012F004: (255, 433, 279, 457), 0x0012F007: (283, 433, 307, 457),
    0x00120010: (128, 463, 149, 483), 0x00012002: (182.5, 463.5, 196.5, 482.5),
    0x00012003: (233, 463.5, 248, 482.5), 0x00012014: (281, 463, 302, 483),
}
BROWSER_NEW = {
    BACK_FRAME: (113, 13, 137, 37),
    BROWSER_DIVIDER: (113, 428, 317, 429),
    PAGE_PILL: (185, 433, 249, 457),
    TOOL_BAR: (113, 462, 317, 484),
}
UNANCHORED = (0x00120010, 0x00012002, 0x00012003, 0x00012014)

PANEL_CHILDREN = {                               # direct children of the panel
    0x0BC5A160: (113, 13, 137, 37),              # back
    0x00012004: (141, 12, 285, 38),              # category
    0x00012009: (289, 11, 317, 39),              # filter
    0x0012F020: DECORS_AREA,                     # the first screen: the title, the colour card, the texture card
    TEXTURE_BUTTON: TEXTURE_CARD_AREA,
    0x0001200C: (124, 830, 152, 858),            # undo
    0x0001200D: (156, 830, 184, 858),            # redo
    0x0BC5A190: (207, 835, 225, 853),            # the eye
    0x00012015: (241, 831, 267, 857),            # cancel
    0x0001200A: (272, 822, 316, 866),            # OK
}
PANEL_COMMENTS = {
    'Color Popup Window': (124, 502, 374, 565),
    'Tab panel Color stuff': (105, 564, 329, 794),
}
# The three tabs under the wheel, filling their bar (TAB_BAR_AREA), a little apart: anchored to
# the panel's bottom (their Area counts from it). 'colour': an icon with colours of its own (the
# palette, the wheel), 'blue': a white icon the code tints as the toolbar's.
TABS = {
    0x00012006: ((108, 790, 180, 818), 'BetterBuild_Swatches', 'colour'),
    0x00012007: ((180, 790, 252, 818), 'BetterBuild_Wheel', 'colour'),
    0x0001200F: ((252, 790, 324, 818), 'BetterBuild_Hash_white', 'blue'),
}
TAB_CORNERS = '1,1'   # the frame's corners, as the toolbar's buttons
ROUND_BUTTONS = {0x0001200C: '0.52', 0x0001200D: '0.52', 0x00012015: '0.76'}   # icon scale at their new size
OK_BUTTON, OK_ICON_SCALE = 0x0001200A, '0.7'
COMBO = 0x00012004
TEXTURE_ORIGIN = TEXTURE_CARD_AREA[:2]
TEXTURE_PARTS = {
    PALETTE: (113, 428, 165, 480),
    TEXTURE_TITLE: (175, 441, 300, 453),
    TEXTURE_CAPTION: (175, 453, 302, 469),
    TEXTURE_ARROW: (305, 447, 317, 461),
}

# The Create-a-Bot panel keeps the game's picture, its size and places: its grid gets one card.
CAB_CARD_AREA = (104, 40, 328, 540)
CAB_FILL_AREA = (104, 40, 329, 558)


# ---------------------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------------------
def control_id(node):
    found = tt.props(node).get('ControlID')
    try:
        return int(found.get('value'), 16) if found is not None else 0
    except ValueError:
        return 0


def number(value):
    return ('%.4f' % value).rstrip('0').rstrip('.')


def rect(values, origin=(0, 0)):
    left, top, right, bottom = values
    return ','.join(number(v) for v in (left - origin[0], top - origin[1], right - origin[0], bottom - origin[1]))


def set_area(node, values, origin=(0, 0)):
    tt.props(node)['Area'].set('value', rect(values, origin))


def children_of(node):
    found = tt.props(node).get('Children')
    if found is None:
        found = ET.SubElement(node, 'prop', {'name': 'Children', 'propid': '0xeec1b00b', 'type': 'object', 'count': '0'})
    return found


def recount(children):
    children.set('count', str(len(children.findall('object'))))


def find(root, cid):
    for node in root.iter('object'):
        if control_id(node) == cid:
            return node
    return None


def find_comment(root, comment):
    for node in root.iter('object'):
        if tt.value(node, 'Comment') == comment:
            return node
    return None


def parent_of(root, child):
    for node in root.iter('object'):
        children = tt.props(node).get('Children')
        if children is not None and child in children.findall('object'):
            return node
    return None


def drop_new(children):
    """Takes out the windows this tool added (run again: nothing doubles)."""
    for child in children.findall('object'):
        if control_id(child) in NEW_IDS:
            children.remove(child)


def insert_after(children, anchor, node):
    """Puts node just after anchor: drawn under it (the first child is drawn on top)."""
    items = list(children)
    children.insert(items.index(anchor) + 1, node)


def label_id(button_id):
    return (button_id & 0xFFFFFF00) | 0xC0 | (button_id & 0x0F)


def outline_id(button_id):
    return (button_id & 0xFFFFFF00) | 0xD0 | (button_id & 0x0F)


def icon_id(button_id):
    return (button_id & 0xFFFFFF00) | 0xB0 | (button_id & 0x0F)


def picture_window(control, comment, key, flags, area, shade, borders, scale_type='2'):
    """A window drawing one picture (StdDrawable): stretched whole (1) or by its middle (2)."""
    return ET.fromstring('''<object cls="Window" clsid="0x4ec1b8d8">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="%s" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="%s" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="FillDrawable" propid="0xeec1b007" type="object">
<object cls="StdDrawable" clsid="0xb03c196f">
<prop name="Image" propid="0x0f3ac75e" type="image" count="8">%s</prop>
<prop name="DrawMask" propid="0x0f3c000f" type="image" count="8">%s</prop>
<prop name="HitMask" propid="0x0f3c000d" type="hitmask" />
<prop name="ScaleType" propid="0xef3c000a" type="uint32" value="%s" />
<prop name="ScaleFactor" propid="0xef3c000b" type="pointf" value="1,1" />
<prop name="ScaleArea" propid="0xef3c000c" type="struct">
<struct cls="Borders" clsid="Borders">
<prop name="Left" propid="1" type="float" value="%s" />
<prop name="Top" propid="2" type="float" value="%s" />
<prop name="Right" propid="3" type="float" value="%s" />
<prop name="Bottom" propid="4" type="float" value="%s" />
</struct>
</prop>
<prop name="GlowType" propid="0x0f3c0010" type="uint32" value="2" />
<prop name="GlowScale" propid="0x0f3c0012" type="pointf" value="1.33333,1.33333" />
<prop name="GlowColor" propid="0x0f3c0013" type="uint32" value="0xffffffff" />
</object>
</prop>
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="%s" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="%s" />
</object>''' % ((flags, control, area, tt.images([key] + [''] * 7).replace(tt.IMAGE % key, key if ':' in key else tt.IMAGE % key),
                tt.images([''] * 8), scale_type) + tuple(borders) + (shade, comment)))


def icon_window(control, comment, key, area, shade, scale='1'):
    """A window drawing one icon at its own size (times 'scale'), centred, tinted by its shade
    (a blue: the code gives it the theme's text colour, BetterBuildThemeText.Picture)."""
    return ET.fromstring('''<object cls="Window" clsid="0x4ec1b8d8">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002013" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x%08x" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="FillDrawable" propid="0xeec1b007" type="object">
<object cls="ImageDrawable" clsid="0xcf3c4eae">
<prop name="Image" propid="0x4f3c4a26" type="image" key="%s" />
<prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />
<prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />
<prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />
<prop name="Tiling" propid="0x4f3c4a2a" type="uint32" value="0" />
<prop name="Scale" propid="0x4f3c4a2b" type="float" value="%s" />
</object>
</prop>
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="%s" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="%s" />
</object>''' % (control, area, key if ':' in key else tt.IMAGE % key, scale, shade, comment))


def text_window(control, comment, caption, area, font, color, halign='0', wrap='0', overflow='2'):
    """A text that ignores the mouse (the button under it gets the clicks)."""
    return ET.fromstring('''<object cls="Text" clsid="0x6f15f51b">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002013" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x%08x" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />
<prop name="Caption" propid="0xeec1b00a" type="string" value="%s" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="%s" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="%s" />
<prop name="TextBorder" propid="0x6f43fcce" type="struct">
<struct cls="Borders" clsid="Borders">
<prop name="Left" propid="1" type="float" value="0" />
<prop name="Top" propid="2" type="float" value="0" />
<prop name="Right" propid="3" type="float" value="0" />
<prop name="Bottom" propid="4" type="float" value="0" />
</struct>
</prop>
<prop name="TextColor" propid="0x6f43fccd" type="uint32" value="%s" />
<prop name="HorizontalAlign" propid="0x6f43fccf" type="uint32" value="%s" />
<prop name="VerticalAlign" propid="0x6f43fcd0" type="uint32" value="1" />
<prop name="WordWrap" propid="0x6f43fcd1" type="uint32" value="%s" />
<prop name="Overflow" propid="0x6f43fcd2" type="uint32" value="%s" />
</object>''' % (control, area, caption, font, comment, color, halign, wrap, overflow))


def frame(control, comment, values, origin):
    """A light frame under a control: the slots' picture, as an empty slot is."""
    return picture_window('0x%08x' % control, comment, SLOT_PICTURE, '0x00002013', rect(values, origin),
                          EMPTY_SLOT, THIRDS)


def card(control, comment, values, origin=(0, 0)):
    return picture_window('0x%08x' % control, comment, tt.icon_key(CARD_PICTURE), '0x00002013',
                          rect(values, origin), '0xffffffff', CARD_BORDERS)


def fill_clip(values, origin=(0, 0)):
    """The panel's plain fill over 'values': a clip window showing a plain band of the game's
    panel picture (FILL_SOURCE), the whole picture sized so that the band fills the window."""
    left, top, right, bottom = [v - o for v, o in zip(values, origin * 2)]
    from_left, from_top, from_right, from_bottom = FILL_SOURCE
    scale_x = (right - left) / float(from_right - from_left)
    scale_y = (bottom - top) / float(from_bottom - from_top)
    clip = ET.fromstring('''<object cls="Window" clsid="0x4ec1b8d8">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002413" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="0" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="clip: the panel's plain fill (columns %d-%d, rows %d-%d of the game's panel picture)" />
<prop name="Children" propid="0xeec1b00b" type="object" count="1" />
</object>''' % (rect((left, top, right, bottom)), from_left, from_right, from_top, from_bottom))
    # the whole picture, sized so that the wanted part fills the clip window
    x = -from_left * scale_x
    y = -from_top * scale_y
    area = '%s,%s,%s,%s' % (number(x), number(y), number(x + PICTURE_W * scale_x), number(y + PICTURE_H * scale_y))
    picture = picture_window('0', 'the game\'s panel picture', PANEL_PICTURE, '0x00002013', area,
                             '0xffffffff', THIRDS, scale_type='1')
    tt.props(clip)['Children'].append(picture)
    return clip


def group(control, comment, values, parts):
    node = ET.fromstring('''<object cls="Window" clsid="0x4ec1b8d8">
<prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002013" />
<prop name="ControlID" propid="0xeec1b001" type="uint32" value="%s" />
<prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />
<prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />
<prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />
<prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff" />
<prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />
<prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />
<prop name="Comment" propid="Comment" type="string" value="%s" />
<prop name="Children" propid="0xeec1b00b" type="object" count="%d" />
</object>''' % (control, rect(values), comment, len(parts)))
    children = tt.props(node)['Children']
    for part in parts:      # the first is drawn on top
        children.append(part)
    return node


# ---------------------------------------------------------------------------------------
# Controls
# ---------------------------------------------------------------------------------------
def convert_page_button(node, icon):
    """A page button: a light round with a chevron."""
    no_fill(node)
    tt.replace_prop(node, 'ButtonDrawable', framed_drawable(ROUND_FRAMES, THIRDS, '1', tt.icon_key(icon), '1', BLUE))
    p = tt.props(node)
    if 'Caption' in p:
        p['Caption'].set('value', '')


def icon_of(node):
    """The key of the icon a button's drawable shows (the game's undo arrow...)."""
    for drawable in node.iter('object'):
        if drawable.get('cls') == 'IconDrawable':
            image = tt.props(drawable).get('Image')
            if image is not None and image.get('key'):
                return image.get('key')
    return None


def convert_round(node, icon_scale):
    """Undo, redo, cancel: a light round, the game's icon in blue."""
    no_fill(node)
    tt.replace_prop(node, 'ButtonDrawable', framed_drawable(ROUND_FRAMES, THIRDS, '1', icon_of(node), icon_scale, BLUE))


def no_fill(node):
    """No fill colour: the game's buttons have a grey one, shown where a state has no picture
    (seen in game: grey tabs)."""
    fill = tt.props(node).get('FillColor')
    if fill is not None:
        fill.set('value', '0x00000000')


def convert_tab(node, icon, kind, game_drawing):
    """A tab under the wheel: a toggle of Better Build's toolbar (src/Theme/BetterBuildToolbar.cs).
    It keeps the game's own drawing (its pictures hold its icon: they are what is seen if the
    code does not run) and gets the toolbar's parts over it: the theme's text field as its frame,
    the chip shown when it is the tab chosen, and its icon (the palette and the wheel in their
    own colours, the "#" tinted as the toolbar's icons). The code hides the game's pictures."""
    no_fill(node)
    tt.replace_prop(node, 'ButtonDrawable', copy.deepcopy(game_drawing))
    tt.set_parts(node, [tt.icon_part(tt.icon_key(icon), own_colours=(kind == 'colour')),
                        tt.chip_part(TAB_CORNERS), tt.frame_part(TAB_CORNERS)])


def convert_combo(node):
    """The category list: Better Build's flat button with its arrow (the game's list is drawn
    with its left 30 % and its right 35 % kept: the arrow is in the right part)."""
    box = tt.props(node).get('ComboBoxDrawable')
    drawable = box.find('.//object[@cls="StdDrawable"]') if box is not None else None
    if drawable is None:
        raise SystemExit('category list: no picture to replace')
    for value, name in zip(tt.props(drawable)['Image'].findall('value'), COMBO_FRAMES):
        value.set('key', tt.icon_key(name) if name else '')


def own_caption(node, children):
    """The caption the layout gives a button: its own, or the text over it of an earlier run."""
    p = tt.props(node)
    caption = p['Caption'].get('value', '') if 'Caption' in p else ''
    for child in children.findall('object'):
        if control_id(child) == label_id(control_id(node)) and not caption:
            caption = tt.value(child, 'Caption')
    return caption


def convert_caption_button(node, values, icon):
    """ "Colour" / "Texture": Better Build's flat button, an icon and the caption as a text, left
    to right from where the pair is centred for a caption of the usual length."""
    width = values[2] - values[0]
    height = values[3] - values[1]
    node.set('cls', tt.SIMS3_ICON_BUTTON[0])
    node.set('clsid', tt.SIMS3_ICON_BUTTON[1])
    no_fill(node)
    tt.replace_prop(node, 'ButtonDrawable', framed_drawable(FLAT_FRAMES, THIRDS, '2'))
    add_glow(node)
    children = children_of(node)
    caption = own_caption(node, children)
    font = tt.value(node, 'TextFont') or CAPTION_FONT
    cid = control_id(node)
    for child in children.findall('object'):
        if control_id(child) in (label_id(cid), outline_id(cid), icon_id(cid)):
            children.remove(child)
    # The game draws a caption 2 pixels above the middle of its box (measured in game: the
    # letters from 8 to 16 of a 28 pixels button, the icon from 10 to 19): the caption's box
    # goes 2 lower, so that the word sits on the button's middle like the icon.
    icon_top = (height - 14) / 2.0
    children.append(text_window(label_id(cid), 'Better CASt - caption of the button (a text: it takes the theme\'s colour)',
                                caption, rect((35, 2, width - 3, height + 2)), font, CAPTION_COLOR))
    children.append(icon_window(icon_id(cid), 'Better CASt - icon of the button (tinted blue: it takes the theme\'s colour)',
                                tt.icon_key(icon), rect((18, icon_top, 32, icon_top + 14)), CAPTION_COLOR))
    recount(children)
    p = tt.props(node)
    if 'Caption' in p:
        p['Caption'].set('value', '')


def convert_texture_button(node, values):
    """ "Choose a texture": the whole second card. The card is drawn under it by the panel; the
    button only lightens it under the mouse. On it: the palette, a small title, the caption
    and an arrow, all letting the mouse through."""
    node.set('cls', tt.SIMS3_ICON_BUTTON[0])
    node.set('clsid', tt.SIMS3_ICON_BUTTON[1])
    no_fill(node)
    tt.replace_prop(node, 'ButtonDrawable', framed_drawable(CARD_FRAMES, CARD_BORDERS, '2'))
    children = children_of(node)
    caption = own_caption(node, children) or 'Choisir une texture'
    for child in children.findall('object'):
        if control_id(child) in (TEXTURE_CAPTION, outline_id(TEXTURE_BUTTON)) or control_id(child) in NEW_IDS:
            children.remove(child)
    origin = TEXTURE_ORIGIN
    children.append(text_window(TEXTURE_CAPTION, 'Better CASt - caption of the button (a text: it takes the theme\'s colour)',
                                caption, rect(TEXTURE_PARTS[TEXTURE_CAPTION], origin), CAPTION_FONT, CAPTION_COLOR))
    children.append(text_window(TEXTURE_TITLE, 'Better CASt - small title of the texture card (takes the theme\'s colour)',
                                'TEXTURE', rect(TEXTURE_PARTS[TEXTURE_TITLE], origin), TITLE_FONT, TITLE_COLOR))
    children.append(icon_window(TEXTURE_ARROW, 'Better CASt - arrow of the texture card (tinted blue: it takes the theme\'s colour)',
                                tt.icon_key('BetterBuild_Next_white'), rect(TEXTURE_PARTS[TEXTURE_ARROW], origin), CAPTION_COLOR))
    # the palette: 256 pixels, the drawing in its middle 151 x 140; shown about 50 pixels wide
    children.append(icon_window(PALETTE, 'Better CASt - the palette of the texture card',
                                PALETTE_PICTURE, rect(TEXTURE_PARTS[PALETTE], origin), '0xffffffff', scale='0.33'))
    recount(children)
    p = tt.props(node)
    if 'Caption' in p:
        p['Caption'].set('value', '')


def unanchor(node):
    """Takes out the button's SimpleLayout: its Area counts from its panel's top left."""
    procs = tt.props(node).get('WinProcs')
    if procs is None:
        return
    for proc in procs.findall('object'):
        if proc.get('cls') == 'SimpleLayout':
            procs.remove(proc)
    if not procs.findall('object'):
        node.remove(procs)
    else:
        recount(procs)


def bare_icon_button(node, icon):
    """An icon alone, tinted per state (BLUE), with the halo under the mouse: Create-a-Style's
    icon buttons as they were made with the toolbar's old pieces (their own style is the
    later phase: docs/ui_compat)."""
    node.set('cls', tt.SIMS3_ICON_BUTTON[0])
    node.set('clsid', tt.SIMS3_ICON_BUTTON[1])
    tt.replace_prop(node, 'ButtonDrawable', ET.fromstring('''<prop name="ButtonDrawable" propid="0xeec1b007" type="object">
<object cls="IconButtonMultiDrawable" clsid="0xb03c197f">
<prop name="Drawables" propid="0x0f3ac75f" type="object" count="3">
<value type="object" />
%s
<value type="object" />
</prop>
</object>
</prop>''' % tt.icon_drawable(tt.icon_key(icon), BLUE)))
    add_glow(node)


def add_glow(node):
    """The halo under the mouse, if the button has none."""
    procs = tt.props(node).get('WinProcs')
    if procs is None or any(child.get('cls') == 'GlowModulate' for child in procs.findall('object')):
        return
    glow = ET.fromstring(tt.GLOW)
    tt.props(glow)['Color2'].set('value', CAST_HALO)
    procs.append(glow)
    procs.set('count', str(len(procs.findall('object'))))


def convert_icons(root):
    """The icon buttons, the page buttons, the dividers and the slots (both layouts)."""
    counts = {}

    def note(what):
        counts[what] = counts.get(what, 0) + 1

    for node in list(root.iter('object')):
        comment = tt.value(node, 'Comment')
        cid = control_id(node)
        cls = node.get('cls')
        if cls == 'Window' and comment.startswith('Better CASt') and 'ivider' in comment:
            tt.props(node)['FillColor'].set('value', DIVIDER_FILL)
            note('divider')
        elif cls in ('Button', 'Sims3IconButton') and SLOT_FIRST <= cid <= SLOT_LAST and 'Saved color' in comment:
            tt.props(node)['ShadeColor'].set('value', EMPTY_SLOT)
            note('colour slot')
        elif cls in ('Button', 'Sims3IconButton') and comment.startswith('Better Build V2'):
            for text, icon in PAGE_BUTTONS:
                if text in comment:
                    convert_page_button(node, icon)
                    note('page button')
                    break
        elif cls in ('Button', 'Sims3IconButton') and comment.startswith('Better CASt'):
            for text, icon in ICON_BUTTONS:
                if text not in comment:
                    continue
                own = tt.own_text(node)
                if any(key in own for key in OLD_PICTURES) or 'IconDrawable' in own:
                    bare_icon_button(node, icon)
                    if icon == 'BetterBuild_Eye_white':
                        for q in node.iter('prop'):
                            if q.get('name') == 'StateColors':
                                for old in list(q):
                                    q.remove(old)
                                for color in EYE_COLORS:
                                    ET.SubElement(q, 'value').text = color
                    note(icon.replace('BetterBuild_', '').replace('_white', ''))
                break
    return counts


# ---------------------------------------------------------------------------------------
# Layout
# ---------------------------------------------------------------------------------------
def divider_window(control, comment, values, origin=(0, 0)):
    """A thin line: a translucent black fill (the code gives it the theme's text colour)."""
    node = picture_window('0x%08x' % control, comment, SLOT_PICTURE, '0x00002013', rect(values, origin), '0xffffffff', THIRDS)
    node.remove(tt.props(node)['FillDrawable'])
    tt.props(node)['FillColor'].set('value', DIVIDER_FILL)
    return node


def rounded_box(values, radius=PANEL_RADIUS):
    """A rounded box of the panel's plain colour: plain fills, the rows near the corners each
    a little narrower (the edge drawn over them hides the steps)."""
    left, top, right, bottom = values
    strips = []
    for row in range(radius):
        dy = radius - row - 0.5
        inset = radius - (radius * radius - dy * dy) ** 0.5
        if inset < 0.25:
            break
        strips.append((row, inset))
    pieces = [fill_clip((left, top + len(strips), right, bottom - len(strips)))]
    for row, inset in strips:
        pieces.append(fill_clip((left + inset, top + row, right - inset, top + row + 1)))
        pieces.append(fill_clip((left + inset, bottom - row - 1, right - inset, bottom - row)))
    return pieces


def panel_edge(control, comment, values, picture='BetterBuild_PanelRim'):
    return picture_window('0x%08x' % control, comment, tt.icon_key(picture), '0x00002013', rect(values),
                          '0xffffffff', THIRDS)


def convert_panel(panel, parts, picture=True):
    """The panel's own picture (the game's, its middle rows stretched; none: the parts draw the
    panel), and behind everything of the panel (its last child) the parts."""
    p = tt.props(panel)
    fill = p.get('FillDrawable')
    drawable = fill.find('object') if fill is not None else None
    if drawable is None or drawable.get('cls') != 'StdDrawable':
        raise SystemExit('panel: no picture to replace')
    d = tt.props(drawable)
    d['Image'].findall('value')[0].set('key', tt.IMAGE % PANEL_PICTURE if picture else '')
    d['ScaleType'].set('value', '2')
    for q, border in zip(d['ScaleArea'].find('struct').findall('prop'), PANEL_BORDERS):
        q.set('value', border)
    children = children_of(panel)
    for child in children.findall('object'):
        if tt.value(child, 'ControlID').lower() in OLD_GROUPS + (PIECES_ID,):
            children.remove(child)
    # The last child is drawn first: the pieces are behind everything else of the panel.
    area = [float(v) for v in p['Area'].get('value').split(',')]
    children.append(group(PIECES_ID, PIECES_COMMENT, (0, 0, area[2] - area[0], area[3] - area[1]), parts))
    recount(children)


def layout_cas(root, counts, game):
    panel = find(root, PANEL_ID)
    set_area(panel, PANEL_AREA)
    # The panel drawn as the plan: the game's dialog panel for the panel and for the box of the
    # pattern column, the wheel's card, the tabs' bar and the line through the circles on it.
    convert_panel(panel, [
        divider_window(CIRCLE_LINE, 'Better CASt - Divider: the line through the colour circles', CIRCLE_LINE_AREA),
        frame(TAB_BAR, 'Better CASt - bar of the three tabs', TAB_BAR_AREA, (0, 0)),
        card(WHEEL_CARD, 'Better CASt - the card of the wheel', WHEEL_CARD_AREA),
        panel_edge(MAIN_COLUMN_ID, 'Better CASt - the edge of the panel', MAIN_COLUMN),
    ] + rounded_box(MAIN_COLUMN) + [
        panel_edge(RAIL_BOX_ID, 'Better CASt - the edge of the box of the pattern column', RAIL_BOX),
        panel_edge(RAIL_SHADE_ID, 'Better CASt - the box of the pattern column, a shade darker', RAIL_BOX,
                   'BetterBuild_PanelShade'),
    ] + rounded_box(RAIL_BOX), picture=False)
    for cid, values in PANEL_CHILDREN.items():
        set_area(find(panel, cid), values)
    for comment, values in PANEL_COMMENTS.items():
        set_area(find_comment(panel, comment), values)
    for cid in (0x00013000, 0x00014000):        # the pattern column and the transfer dialog
        set_area(find(root, cid), SATELLITE_AREA)
    height = PANEL_AREA[3] - PANEL_AREA[1]
    for cid, (values, icon, kind) in TABS.items():
        node = find(panel, cid)
        left, top, right, bottom = values
        tt.props(node)['Area'].set('value', rect((left, top - height, right, bottom - height)))
        convert_tab(node, icon, kind, tt.props(find(game, cid))['ButtonDrawable'])
    for cid, icon_scale in ROUND_BUTTONS.items():
        convert_round(find(panel, cid), icon_scale)
    for drawable in find(panel, OK_BUTTON).iter('object'):
        if drawable.get('cls') == 'IconDrawable':
            tt.props(drawable)['Scale'].set('value', OK_ICON_SCALE)
    convert_combo(find(panel, COMBO))

    # the first screen: the colour card, the texture card (its button over it)
    decors = find(panel, 0x0012F020)
    children = children_of(decors)
    drop_new(children)
    for cid, values in DECORS.items():
        node = find(decors, cid)
        set_area(node, values, DECORS_ORIGIN)
        if cid in (0x0BC5A130, 0x0BC5A131, 0x0BC5A132):
            tt.props(node)['HorizontalAlign'].set('value', '0')
        if cid in CAPTION_BUTTONS:
            convert_caption_button(node, values, CAPTION_BUTTONS[cid])
            counts['caption button'] = counts.get('caption button', 0) + 1
    set_area(find_comment(decors, 'Better CASt - Divider'), DIVIDER_ONE, DECORS_ORIGIN)
    pipette = find(decors, 0x0BC5A110)
    insert_after(children, pipette, frame(PIPETTE_FRAME, 'Better CASt - frame of the pipette',
                                          DECORS[0x0BC5A110], DECORS_ORIGIN))
    children.append(text_window(PANEL_TITLE, 'Better CASt - title of the first screen (the code writes the game\'s own name of the tool)',
                                'Create a Style', rect(TITLE_AREA, DECORS_ORIGIN), CAPTION_FONT, TITLE_COLOR))
    children.append(card(TEXTURE_CARD, 'Better CASt - the texture card', TEXTURE_CARD_AREA, DECORS_ORIGIN))
    children.append(card(COLOUR_CARD, 'Better CASt - the colour card', COLOUR_CARD_AREA, DECORS_ORIGIN))
    recount(children)
    texture = find(panel, TEXTURE_BUTTON)
    convert_texture_button(texture, TEXTURE_CARD_AREA)
    # The texture button over the first screen's window (drawn after it: listed before it).
    panel_children = children_of(panel)
    panel_children.remove(texture)
    panel_children.insert(list(panel_children).index(decors), texture)

    # the browser: its card, the header in it
    grid = find(panel, 0x00012001)
    browser = parent_of(panel, grid)
    set_area(browser, BROWSER_AREA)
    children = children_of(browser)
    drop_new(children)
    for cid, values in BROWSER.items():
        node = find(browser, cid)
        set_area(node, values, BROWSER_ORIGIN)
        if cid in UNANCHORED:
            unanchor(node)
        if cid in CAPTION_BUTTONS:
            convert_caption_button(node, values, CAPTION_BUTTONS[cid])
            counts['caption button'] = counts.get('caption button', 0) + 1
    # frames under their controls, the divider, then the card behind all
    insert_after(children, find(browser, 0x0012F005), frame(PAGE_PILL, 'Better CASt - pill of the page number',
                                                           BROWSER_NEW[PAGE_PILL], BROWSER_ORIGIN))
    children.append(frame(BACK_FRAME, 'Better CASt - frame of the back button', BROWSER_NEW[BACK_FRAME], BROWSER_ORIGIN))
    children.append(divider_window(BROWSER_DIVIDER, 'Better CASt - Divider of the browser', BROWSER_NEW[BROWSER_DIVIDER], BROWSER_ORIGIN))
    children.append(frame(TOOL_BAR, 'Better CASt - bar of favourites, delete, share and save',
                          BROWSER_NEW[TOOL_BAR], BROWSER_ORIGIN))
    children.append(card(BROWSER_CARD, 'Better CASt - the browser card', BROWSER_CARD_AREA, BROWSER_ORIGIN))
    recount(children)
    counts['layout'] = 1


def layout_cab(root, counts):
    panel = find(root, PANEL_ID)
    convert_panel(panel, [
        card(BROWSER_CARD, 'Better CASt - the pattern card', CAB_CARD_AREA),
        fill_clip(CAB_FILL_AREA),
    ])
    counts['panel'] = 1


def game_cas(ui_package):
    """The game's own Create-a-Style panel (the tabs keep its drawing)."""
    data = tt.ui_delta.game_layouts(ui_package).get(tt.ui_delta.fnv64('CASCompositor'))
    if data is None:
        raise SystemExit('CASCompositor is not in %s' % ui_package)
    return tt.ui_delta.parse(data)


def main(argv):
    if len(argv) != 2:
        raise SystemExit(__doc__)
    game = game_cas(argv[1])
    for name in FILES:
        path = os.path.join(tt.LAYOUTS, name + '.xml')
        raw = open(path, 'rb').read()
        tree = ET.parse(path)
        root = tree.getroot()
        counts = convert_icons(root)
        if name == 'CasCompositor':
            layout_cas(root, counts, game)
        else:
            layout_cab(root, counts)
        # One tag per line, as the game's own layouts are written: the pieces put in above
        # come without line breaks, and a line of several hundred characters is not what
        # the game's reader is known to cope with (test 1 and 2: Buy and Build did not open;
        # the longest line of the layouts before was 202 characters, after 573).
        ET.indent(tree, space='  ')
        out = io.BytesIO()
        tree.write(out, encoding='utf-8', xml_declaration=True)
        data = out.getvalue().replace(b'\r\n', b'\n')
        if b'\r\n' in raw:
            data = data.replace(b'\n', b'\r\n')
        open(path, 'wb').write((b'\xef\xbb\xbf' if raw.startswith(b'\xef\xbb\xbf') else b'') + data)
        print('%-20s %s' % (name, ', '.join('%s x%d' % item for item in sorted(counts.items()))))


if __name__ == '__main__':
    sys.exit(main(sys.argv))
