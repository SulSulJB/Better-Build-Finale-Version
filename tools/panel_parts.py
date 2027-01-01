"""The pieces Better Build's own small panels are made of (the save button's menu, the guides):
make_save_menu_layout.py and make_guide_layouts.py write their layouts with them.

Each piece is written as it is seen to work in game:

- field: a window drawn with the game's text field, the picture of the search box and of
  the toolbar's buttons (stretched, a third kept on each side). The code gives it the
  interface mod's own field (BetterBuildPictures.Frame);
- text: a text of the game, one line, cut with an ellipsis if it is too long;
- picture: a window showing one white picture of Better Build (tools/make_glyphs.py),
  tinted by its shade colour: the layout's (the game's blue), or the theme's by code;
- flat_button: a button with no box of its own. Its frames are white pictures tinted by
  its shade colour: nothing at rest, a veil under the mouse, a stronger one held down. So
  a row is flat on its panel and only the row under the mouse is tinted.

Areas are in the pixels of their parent, left, top, right, bottom.

The field's picture has a soft edge: what is seen of a field starts a little inside its
window (measured in game on a 190 x 66 panel: 3 pixels at the left, 2 at the top, right and
bottom; a 26-pixel-wide toolbar button, whose sides are squeezed, loses 1 pixel a side).
A panel is designed by what is seen of it: seen() gives the window of a field to be seen
at a box, and the panel's children are placed from SEEN_LEFT, SEEN_TOP.
"""

FIELD_PICTURE = 0x8ABE699C619FFE39          # the game's text field (the search box's)
INK = 0xFF002D74                            # the game's blue of Better Build's icons and texts
SOFT_INK = 0xFF405C8E                       # the same, lighter: second lines
FONT = 0x062EAE06                           # the game's bold text of small buttons

SEEN_LEFT, SEEN_TOP, SEEN_RIGHT, SEEN_BOTTOM = 3, 2, 2, 2


def seen(box, narrow=False):
    """The window of a field seen at that box. narrow: a box no wider than a toolbar button,
    whose sides are squeezed."""
    x0, y0, x1, y1 = box
    if narrow:
        return (x0 - 1, y0 - SEEN_TOP, x1 + 1, y1 + SEEN_BOTTOM)
    return (x0 - SEEN_LEFT, y0 - SEEN_TOP, x1 + SEEN_RIGHT, y1 + SEEN_BOTTOM)


def inside(box):
    """A box given from the seen corner of a panel, in the pixels of the panel's window."""
    x0, y0, x1, y1 = box
    return (x0 + SEEN_LEFT, y0 + SEEN_TOP, x1 + SEEN_LEFT, y1 + SEEN_TOP)


SHOWN = 0x00002003                          # a window that takes the mouse
SHOWN_UNDER_MOUSE = 0x00002013              # a window the mouse goes through
BUTTON = 0x0000200B


def fnv64(text):
    value = 0xCBF29CE484222325
    for char in text.lower().encode():
        value = (value * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF
        value ^= char
    return value


def key(picture):
    """The resource key of a picture: Better Build's by its name, or a number as it is."""
    instance = picture if isinstance(picture, int) else fnv64(picture)
    return '2f7d0004:00000000:%016x' % instance


def area(box):
    return ','.join('%g' % v for v in box)


def escape(text):
    return text.replace('&', '&amp;').replace('"', '&quot;').replace('<', '&lt;').replace('>', '&gt;')


def children(parts):
    """The property holding the child windows (each a list of lines), or nothing."""
    if not parts:
        return []
    out = ['  <prop name="Children" propid="0xeec1b00b" type="object" count="%d">' % len(parts)]
    for part in parts:
        out += ['    ' + line for line in part]
    out.append('  </prop>')
    return out


def _states(name, propid, keys):
    out = ['<prop name="%s" propid="%s" type="image" count="8">' % (name, propid)]
    out += ['  <value type="image" key="%s" />' % k for k in keys]
    out.append('</prop>')
    return out


def _stretched(keys, glow):
    """A StdDrawable: one picture per state, stretched with a third kept on each side."""
    out = ['<object cls="StdDrawable" clsid="0xb03c196f">']
    out += ['  ' + l for l in _states('Image', '0x0f3ac75e', keys)]
    out += ['  ' + l for l in _states('DrawMask', '0x0f3c000f', [''] * 8)]
    out += ['  <prop name="HitMask" propid="0x0f3c000d" type="hitmask" />',
            '  <prop name="ScaleType" propid="0xef3c000a" type="uint32" value="2" />',
            '  <prop name="ScaleFactor" propid="0xef3c000b" type="pointf" value="1,1" />',
            '  <prop name="ScaleArea" propid="0xef3c000c" type="struct">',
            '    <struct cls="Borders" clsid="Borders">',
            '      <prop name="Left" propid="1" type="float" value="0.333333343" />',
            '      <prop name="Top" propid="2" type="float" value="0.333333343" />',
            '      <prop name="Right" propid="3" type="float" value="0.333333343" />',
            '      <prop name="Bottom" propid="4" type="float" value="0.333333343" />',
            '    </struct>',
            '  </prop>']
    if glow:
        out += ['  <prop name="GlowType" propid="0x0f3c0010" type="uint32" value="2" />',
                '  <prop name="GlowScale" propid="0x0f3c0012" type="pointf" value="1.33333,1.33333" />',
                '  <prop name="GlowColor" propid="0x0f3c0013" type="uint32" value="0xffffffff" />']
    else:
        out += ['  <prop name="GlowType" propid="0x0f3c0010" type="uint32" value="0" />']
    out.append('</object>')
    return out


def _window(control, box, flags, comment, drawable, shade, inside, export=None):
    head = '<object cls="Window" clsid="0x4ec1b8d8"%s>' % (' id="0x%08x"' % export if export else '')
    out = [head,
           '  <prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x%08x" />' % flags,
           '  <prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x%08x" />' % control,
           '  <prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />',
           '  <prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />' % area(box),
           '  <prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />']
    if drawable:
        out.append('  <prop name="FillDrawable" propid="0xeec1b007" type="object">')
        out += ['    ' + l for l in drawable]
        out.append('  </prop>')
    out += ['  <prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0x%08x" />' % shade,
            '  <prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0" />',
            '  <prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />',
            '  <prop name="Comment" propid="Comment" type="string" value="%s" />' % escape(comment)]
    out += children(inside)
    out.append('</object>')
    return out


def root(control, width, height, comment, inside):
    """The layout's window (export ID 1): nothing drawn, it holds the panel."""
    return _window(control, (0, 0, width, height), SHOWN, comment, None, 0xFFFFFFFF, inside, export=1)


def field(control, box, comment, inside=(), mouse=True):
    return _window(control, box, SHOWN if mouse else SHOWN_UNDER_MOUSE, comment,
                   _stretched([key(FIELD_PICTURE)] + [''] * 7, True), 0xFFFFFFFF, list(inside))


def picture(control, box, comment, name, shade=INK):
    drawable = ['<object cls="ImageDrawable" clsid="0xcf3c4eae">',
                '  <prop name="Image" propid="0x4f3c4a26" type="image" key="%s" />' % key(name),
                '  <prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />',
                '  <prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />',
                '  <prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />',
                '  <prop name="Tiling" propid="0x4f3c4a2a" type="uint32" value="0" />',
                '  <prop name="Scale" propid="0x4f3c4a2b" type="float" value="1" />',
                '</object>']
    return _window(control, box, SHOWN_UNDER_MOUSE, comment, drawable, shade, [])


def text(control, box, comment, colour=INK, align=0, font=FONT):
    """A line of text: align 0 left, 1 centred. Its caption is set by the code."""
    return ['<object cls="Text" clsid="0x6f15f51b">',
            '  <prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x%08x" />' % SHOWN_UNDER_MOUSE,
            '  <prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x%08x" />' % control,
            '  <prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />',
            '  <prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />' % area(box),
            '  <prop name="Caption" propid="0xeec1b00a" type="string" value="" />',
            '  <prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />',
            '  <prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff" />',
            '  <prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0x%08x" />' % font,
            '  <prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1" />',
            '  <prop name="Comment" propid="Comment" type="string" value="%s" />' % escape(comment),
            '  <prop name="TextBorder" propid="0x6f43fcce" type="struct">',
            '    <struct cls="Borders" clsid="Borders">',
            '      <prop name="Left" propid="1" type="float" value="0" />',
            '      <prop name="Top" propid="2" type="float" value="0" />',
            '      <prop name="Right" propid="3" type="float" value="0" />',
            '      <prop name="Bottom" propid="4" type="float" value="0" />',
            '    </struct>',
            '  </prop>',
            '  <prop name="TextColor" propid="0x6f43fccd" type="uint32" value="0x%08x" />' % colour,
            '  <prop name="HorizontalAlign" propid="0x6f43fccf" type="uint32" value="%d" />' % align,
            '  <prop name="VerticalAlign" propid="0x6f43fcd0" type="uint32" value="1" />',
            '  <prop name="WordWrap" propid="0x6f43fcd1" type="uint32" value="0" />',
            '  <prop name="Overflow" propid="0x6f43fcd2" type="uint32" value="2" />',
            '</object>']


ROW_FRAMES = ('BetterBuild_RowIdle_white', 'BetterBuild_RowIdle_white',
              'BetterBuild_RowHover_white', 'BetterBuild_RowPress_white')


def flat_button(control, box, comment, inside=(), shade=INK):
    frames = [key(name) for name in ROW_FRAMES] * 2
    out = ['<object cls="Sims3IconButton" clsid="0x062569a8">',
           '  <prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x%08x" />' % BUTTON,
           '  <prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x%08x" />' % control,
           '  <prop name="CommandID" propid="0xeec1b002" type="uint32" value="0" />',
           '  <prop name="Area" propid="0xeec1b005" type="rectf" value="%s" />' % area(box),
           '  <prop name="Caption" propid="0xeec1b00a" type="string" value="" />',
           '  <prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000" />',
           '  <prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0x%08x" />' % shade,
           '  <prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0x%08x" />' % FONT,
           '  <prop name="TooltipText" propid="0xeec1b00f" type="string" value="" />',
           '  <prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="2" />',
           '  <prop name="Comment" propid="Comment" type="string" value="%s" />' % escape(comment),
           '  <prop name="ButtonFlags" propid="0xeec1d002" type="uint32" value="0x00000000" />',
           '  <prop name="ButtonStateFlags" propid="0xeec1d001" type="uint32" value="0x00000000" />',
           '  <prop name="ButtonDrawable" propid="0xeec1b007" type="object">',
           '    <object cls="IconButtonMultiDrawable" clsid="0xb03c197f">',
           '      <prop name="Drawables" propid="0x0f3ac75f" type="object" count="3">']
    out += ['        ' + l for l in _stretched(frames, False)]
    out += ['        <object cls="IconDrawable" clsid="0xbf7bfe30">',
            '          <prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3" />',
            '          <prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3" />',
            '          <prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003" />',
            '          <prop name="Scale" propid="0x4f3c4a2a" type="float" value="1" />',
            '          <prop name="StateColors" propid="0x4f3c4a2b" type="uint32" count="8">']
    out += ['            <value>0xffffffff</value>'] * 8
    out += ['          </prop>',
            '        </object>',
            '        <value type="object" />',
            '      </prop>',
            '    </object>',
            '  </prop>',
            '  <prop name="Alignment" propid="0xeec1d004" type="uint32" value="1" />',
            '  <prop name="CaptionBorder" propid="0xeec1d006" type="struct">',
            '    <struct cls="Borders" clsid="Borders">',
            '      <prop name="Left" propid="1" type="float" value="3" />',
            '      <prop name="Top" propid="2" type="float" value="1" />',
            '      <prop name="Right" propid="3" type="float" value="3" />',
            '      <prop name="Bottom" propid="4" type="float" value="1" />',
            '    </struct>',
            '  </prop>',
            '  <prop name="CaptionOffset" propid="0xeec1d00a" type="pointf" value="0,0" />',
            '  <prop name="CaptionColors" propid="0xeec1d00b" type="uint32" count="8">']
    out += ['    <value>0x%08x</value>' % INK] * 8
    out += ['  </prop>',
            '  <prop name="CaptionHAlign" propid="0xeec1d00c" type="uint32" value="1" />',
            '  <prop name="CaptionVAlign" propid="0xeec1d00d" type="uint32" value="1" />',
            '  <prop name="CaptionWrap" propid="0xeec1d00e" type="uint32" value="0" />',
            '  <prop name="CaptionOverflow" propid="0xeec1d00f" type="uint32" value="2" />',
            '  <prop name="ButtonType" propid="0xeec1d003" type="uint32" value="1" />',
            '  <prop name="ButtonGroupID" propid="0xeec1d005" type="uint32" value="0" />']
    out += children(list(inside))
    out.append('</object>')
    return out


def layout(window):
    return ['<?xml version=\'1.0\' encoding=\'utf-8\'?>', '<graph class="Layout" type="Layout">'] \
        + ['  ' + line for line in window] + ['</graph>', '']
