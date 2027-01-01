"""Draws Better Build's own icons as white pictures (resources/icons/white).

The game tints an icon with a colour per button state, written in the layout; under an
interface theme Better Build's code tints it in the theme's colour instead. So an icon is
a white shape on nothing: its colour never comes from the picture.

    python3 tools/make_glyphs.py

Each icon is drawn eight times larger and reduced, for smooth edges.
"""
import math
import os

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

S = 8  # drawn S times larger
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'resources', 'icons', 'white')
FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'


def canvas(w, h):
    image = Image.new('L', (w * S, h * S), 0)
    return image, ImageDraw.Draw(image)


def save(name, mask, w, h):
    alpha = mask.resize((w, h), Image.LANCZOS)
    white = Image.new('RGBA', (w, h), (255, 255, 255, 0))
    white.putalpha(alpha)
    white.save(os.path.join(OUT, name + '.png'))


def p(*values):
    return [v * S for v in values]


def pts(points):
    return [(x * S, y * S) for x, y in points]


def move():
    w = h = 16
    image, d = canvas(w, h)
    c = 8.0
    d.rectangle(p(c - 0.9, 3, c + 0.9, 13), fill=255)
    d.rectangle(p(3, c - 0.9, 13, c + 0.9), fill=255)
    for dx, dy in ((0, -1), (0, 1), (-1, 0), (1, 0)):
        tip = (c + dx * 7.6, c + dy * 7.6)
        base = (c + dx * 4.2, c + dy * 4.2)
        a = (base[0] + dy * 3.1, base[1] + dx * 3.1)
        b = (base[0] - dy * 3.1, base[1] - dx * 3.1)
        d.polygon(pts([tip, a, b]), fill=255)
    save('BetterBuild_Move_white', image, w, h)


def funnel():
    w, h = 16, 16
    image, d = canvas(w, h)
    d.polygon(pts([(1, 1.5), (15, 1.5), (9.6, 8), (9.6, 13), (6.4, 15), (6.4, 8)]), fill=255)
    save('BetterBuild_Filter_white', image, w, h)


def grid():
    w = h = 16
    image, d = canvas(w, h)
    for row in range(3):
        for col in range(3):
            x = 0.5 + col * 5.5
            y = 0.5 + row * 5.5
            d.rounded_rectangle(p(x, y, x + 4, y + 4), radius=0.8 * S, fill=255)
    save('BetterBuild_Grid_white', image, w, h)


def floppy():
    w = h = 16
    image, d = canvas(w, h)
    # body with a cut corner
    d.polygon(pts([(1, 1), (11.5, 1), (15, 4.5), (15, 15), (1, 15)]), fill=255)
    # shutter and label: cut out
    d.rectangle(p(4.2, 1, 10.2, 5.2), fill=0)
    d.rectangle(p(8, 1.8, 9.3, 4.4), fill=255)
    d.rounded_rectangle(p(3.4, 8, 12.6, 15), radius=0.6 * S, fill=0)
    d.rectangle(p(4.8, 9.8, 11.2, 10.7), fill=255)
    d.rectangle(p(4.8, 12.1, 11.2, 13), fill=255)
    save('BetterBuild_Save_white', image, w, h)


def floppy_as():
    """Save as: the floppy, smaller, and a pencil across its lower right corner (a clear rim
    round the pencil keeps it apart from the floppy)."""
    w = h = 16
    image, d = canvas(w, h)
    d.polygon(pts([(1, 1), (9.2, 1), (12, 3.8), (12, 12), (1, 12)]), fill=255)
    d.rectangle(p(3.4, 1, 8.2, 4.2), fill=0)
    d.rectangle(p(6.4, 1.6, 7.4, 3.6), fill=255)
    d.rounded_rectangle(p(2.9, 6.4, 10.1, 12), radius=0.5 * S, fill=0)
    d.rectangle(p(4.0, 8.0, 9.0, 8.8), fill=255)
    # the pencil, from the lower right up to the left, its rim first
    a, b = (14.6, 9.4), (9.0, 15.0)
    d.line(p(a[0], a[1], b[0], b[1]), fill=0, width=int(5.4 * S))
    d.polygon(pts([(7.2, 16.4), (7.9, 12.6), (11.0, 15.7)]), fill=0)
    d.line(p(a[0], a[1], b[0] + 0.5, b[1] - 0.5), fill=255, width=int(2.6 * S))
    d.polygon(pts([(8.0, 15.6), (8.5, 13.4), (10.2, 15.1)]), fill=255)
    save('BetterBuild_SaveAs_white', image, w, h)


def letter_b():
    w, h = 10, 12
    image, d = canvas(w, h)
    font = ImageFont.truetype(FONT, 11 * S)
    box = d.textbbox((0, 0), 'B', font=font)
    x = (w * S - (box[2] - box[0])) / 2 - box[0]
    y = (h * S - (box[3] - box[1])) / 2 - box[1]
    d.text((x, y), 'B', font=font, fill=255)
    save('BetterBuild_B_white', image, w, h)


def cross():
    w = h = 12
    image, d = canvas(w, h)
    d.line(p(2.5, 2.5, 9.5, 9.5), fill=255, width=int(2.2 * S))
    d.line(p(9.5, 2.5, 2.5, 9.5), fill=255, width=int(2.2 * S))
    for x, y in ((2.5, 2.5), (9.5, 9.5), (9.5, 2.5), (2.5, 9.5)):
        d.ellipse(p(x - 1.1, y - 1.1, x + 1.1, y + 1.1), fill=255)
    save('BetterBuild_Clear_white', image, w, h)


def magnifier():
    w = h = 16
    image, d = canvas(w, h)
    d.ellipse(p(1.5, 1.5, 11, 11), outline=255, width=int(2 * S))
    d.line(p(9.6, 9.6, 14, 14), fill=255, width=int(2.4 * S))
    d.ellipse(p(12.8, 12.8, 15.2, 15.2), fill=255)
    save('BetterBuild_Search_white', image, w, h)


def pipette():
    w = h = 18
    image, d = canvas(w, h)
    # tube from bottom left to top right, a bulb at the top, a collar across
    d.line(p(3, 15, 11, 7), fill=255, width=int(2.6 * S))
    d.polygon(pts([(1.2, 16.8), (2.2, 13.6), (4.4, 15.8)]), fill=255)
    d.line(p(8.2, 5.2, 12.8, 9.8), fill=255, width=int(2.2 * S))
    d.ellipse(p(10.6, 1.4, 16.6, 7.4), fill=255)
    save('BetterBuild_Pipette_white', image, w, h)


def back():
    w, h = 18, 16
    image, d = canvas(w, h)
    d.line(p(3, 8, 16, 8), fill=255, width=int(2.6 * S))
    d.line(p(8.5, 2.5, 3, 8), fill=255, width=int(2.6 * S))
    d.line(p(8.5, 13.5, 3, 8), fill=255, width=int(2.6 * S))
    for x, y in ((16, 8), (8.5, 2.5), (8.5, 13.5), (3, 8)):
        d.ellipse(p(x - 1.3, y - 1.3, x + 1.3, y + 1.3), fill=255)
    save('BetterBuild_Back_white', image, w, h)


def eye(name, off):
    w, h = 18, 14
    image, d = canvas(w, h)
    # the almond: two arcs
    outline = []
    for i in range(0, 41):
        t = i / 40.0
        outline.append((1 + 16 * t, 7 - 5.2 * math.sin(math.pi * t)))
    for i in range(0, 41):
        t = i / 40.0
        outline.append((17 - 16 * t, 7 + 5.2 * math.sin(math.pi * t)))
    d.polygon(pts(outline), fill=255)
    inner = []
    for i in range(0, 41):
        t = i / 40.0
        inner.append((3.2 + 11.6 * t, 7 - 3.4 * math.sin(math.pi * t)))
    for i in range(0, 41):
        t = i / 40.0
        inner.append((14.8 - 11.6 * t, 7 + 3.4 * math.sin(math.pi * t)))
    d.polygon(pts(inner), fill=0)
    d.ellipse(p(6.6, 4.6, 11.4, 9.4), fill=255)
    if off:
        d.line(p(3, 13, 15, 1), fill=0, width=int(3.6 * S))
        d.line(p(3, 13, 15, 1), fill=255, width=int(1.7 * S))
    save(name, image, w, h)


def chevrons(name, count, direction):
    """Page arrows: one or two chevrons, pointing left (-1) or right (1)."""
    w = h = 14
    image, d = canvas(w, h)
    xs = [7.0] if count == 1 else [4.6, 9.4]
    for x in xs:
        tip = x + direction * 2.2
        back = x - direction * 2.2
        d.line(p(back, 2.6, tip, 7), fill=255, width=int(2.3 * S))
        d.line(p(back, 11.4, tip, 7), fill=255, width=int(2.3 * S))
        for px, py in ((back, 2.6), (back, 11.4), (tip, 7)):
            d.ellipse(p(px - 1.15, py - 1.15, px + 1.15, py + 1.15), fill=255)
    save(name, image, w, h)


def help_round():
    """The help button of a section: a question mark in a ring."""
    w = h = 16
    image, d = canvas(w, h)
    d.ellipse(p(0.9, 0.9, 15.1, 15.1), outline=255, width=int(1.4 * S))
    font = ImageFont.truetype(FONT, 10 * S)
    box = d.textbbox((0, 0), '?', font=font)
    x = (w * S - (box[2] - box[0])) / 2 - box[0]
    y = (h * S - (box[3] - box[1])) / 2 - box[1]
    d.text((x, y), '?', font=font, fill=255)
    save('BetterBuild_HelpRound_white', image, w, h)


def drop():
    """"Colour" (apply to all): a drop."""
    w, h = 12, 14
    image, d = canvas(w, h)
    outline = []
    for i in range(0, 61):
        t = math.pi * i / 60.0
        outline.append((6 + 4.6 * math.cos(math.pi + t), 8.6 + 4.6 * math.sin(t)))
    d.polygon(pts([(6, 0.6)] + outline), fill=255)
    save('BetterBuild_Drop_white', image, w, h)


def pattern():
    """"Texture" (apply to all): a square cut in four, with strokes as heavy as the drop's."""
    w = h = 14
    image, d = canvas(w, h)
    d.rounded_rectangle(p(0.9, 0.9, 13.1, 13.1), radius=2.6 * S, outline=255, width=int(1.8 * S))
    d.line(p(7, 1, 7, 13), fill=255, width=int(1.7 * S))
    d.line(p(1, 7, 13, 7), fill=255, width=int(1.7 * S))
    save('BetterBuild_Pattern_white', image, w, h)


def rounded_layer(w, h, radius, inset=0.0):
    image, d = canvas(w, h)
    d.rounded_rectangle(p(inset, inset, w - inset, h - inset), radius=radius * S, fill=255)
    return image


def tinted(name, w, h, layers):
    """A picture made of layers: (mask, colour, opacity), the first one at the back."""
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    for mask, color, opacity in layers:
        alpha = mask.resize((w, h), Image.LANCZOS).point(lambda v: int(round(v * opacity)))
        layer = Image.new('RGBA', (w, h), color + (0,))
        layer.putalpha(alpha)
        out = Image.alpha_composite(out, layer)
    out.save(os.path.join(OUT, name + '.png'))


def card():
    """Better Build's card (Create-a-Style): no colour of its own. A white veil that makes any
    panel lighter, edged by a fine line a little darker than the panel. Drawn with its
    middle stretched (corners of 11 pixels)."""
    w = h = 32
    outer = rounded_layer(w, h, 9.0)
    inner = rounded_layer(w, h, 8.0, 1.0)
    ring = ImageChops.subtract(outer, inner)
    tinted('BetterBuild_Card', w, h, [(ring, (0, 0, 0), 0.17), (inner, (255, 255, 255), 0.45)])


def hover():
    """The card under the mouse: lighter. Pressed: a little darker. Same shape as the card."""
    w = h = 32
    tinted('BetterBuild_Hover_white', w, h, [(rounded_layer(w, h, 9.0), (255, 255, 255), 0.30)])
    tinted('BetterBuild_Press_dark', w, h, [(rounded_layer(w, h, 9.0), (0, 0, 0), 0.10)])


def round_frames():
    """The round buttons at the bottom (undo, redo, cancel): a light disc like the card,
    lighter under the mouse, darker held down, faint when the button cannot be used."""
    w = h = 32
    disc = canvas(w, h)
    disc[1].ellipse(p(0.5, 0.5, w - 0.5, h - 0.5), fill=255)
    inner = canvas(w, h)
    inner[1].ellipse(p(1.5, 1.5, w - 1.5, h - 1.5), fill=255)
    ring = ImageChops.subtract(disc[0], inner[0])
    tinted('BetterBuild_Round', w, h, [(ring, (0, 0, 0), 0.20), (inner[0], (255, 255, 255), 0.62)])
    tinted('BetterBuild_RoundHover', w, h, [(ring, (0, 0, 0), 0.20), (inner[0], (255, 255, 255), 0.85)])
    tinted('BetterBuild_RoundPress', w, h, [(ring, (0, 0, 0), 0.26), (inner[0], (0, 0, 0), 0.08)])
    tinted('BetterBuild_RoundOff', w, h, [(ring, (0, 0, 0), 0.08), (inner[0], (255, 255, 255), 0.30)])


def tab_icons():
    """The three tabs under the colour wheel: the swatches (in colour), the wheel (in colour),
    the number (white, tinted)."""
    w = h = 16
    colours = [(192, 57, 43), (230, 126, 34), (39, 174, 96), (41, 128, 185), (142, 68, 173),
               (22, 160, 133), (127, 140, 141), (44, 62, 80), (211, 84, 0)]
    big = Image.new('RGBA', (w * S, h * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    for i, colour in enumerate(colours):
        x = 0.4 + (i % 3) * 5.4
        y = 0.4 + (i // 3) * 5.4
        d.rounded_rectangle(p(x, y, x + 4.6, y + 4.6), radius=1.0 * S, fill=colour + (255,))
    big.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, 'BetterBuild_Swatches.png'))
    big = Image.new('RGBA', (w * S, h * S), (0, 0, 0, 0))
    c = (w * S - 1) / 2.0
    r = 7.4 * S
    for y in range(h * S):
        for x in range(w * S):
            dx, dy = x - c, y - c
            dist = math.hypot(dx, dy)
            if dist > r:
                continue
            hue = (math.degrees(math.atan2(-dy, dx)) % 360) / 360.0
            sat = min(1.0, dist / (r * 0.95))
            import colorsys
            rr, gg, bb = colorsys.hsv_to_rgb(hue, sat, 1.0)
            edge = dist > r - 1.4 * S
            big.putpixel((x, y), (255, 255, 255, 255) if edge else (int(rr * 255), int(gg * 255), int(bb * 255), 255))
    big.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, 'BetterBuild_Wheel.png'))
    image, d = canvas(w, h)
    for x in (5.6, 10.4):
        d.line(p(x + 0.9, 1.5, x - 0.9, 14.5), fill=255, width=int(1.9 * S))
    for y in (5.6, 10.4):
        d.line(p(1.5, y, 14.5, y), fill=255, width=int(1.9 * S))
    save('BetterBuild_Hash_white', image, w, h)


def flat_buttons():
    """The flat buttons of Create-a-Style ("Colour", "Texture"): a light rounded box like the
    card, a little more white, lighter under the mouse, darker held down, faint when off.
    Drawn with their middle stretched (corners of 8 pixels)."""
    w = h = 24
    outer = rounded_layer(w, h, 6.0)
    inner = rounded_layer(w, h, 5.0, 1.0)
    ring = ImageChops.subtract(outer, inner)
    tinted('BetterBuild_Button', w, h, [(ring, (0, 0, 0), 0.22), (inner, (255, 255, 255), 0.62)])
    tinted('BetterBuild_ButtonHover', w, h, [(ring, (0, 0, 0), 0.22), (inner, (255, 255, 255), 0.85)])
    tinted('BetterBuild_ButtonPress', w, h, [(ring, (0, 0, 0), 0.28), (inner, (0, 0, 0), 0.07)])
    tinted('BetterBuild_ButtonOff', w, h, [(ring, (0, 0, 0), 0.10), (inner, (255, 255, 255), 0.30)])


def combo():
    """The category list of the pattern browser: a flat button with its arrow, the arrow a
    shade darker than what is under it. 60 x 24: its right 21 columns (the arrow) are kept,
    its left 18 too (ScaleArea 0.3 and 0.65, as the game's list)."""
    w, h = 60, 24
    outer = rounded_layer(w, h, 6.0)
    inner = rounded_layer(w, h, 5.0, 1.0)
    ring = ImageChops.subtract(outer, inner)
    arrow, d = canvas(w, h)
    d.line(p(45.2, 9.6, 49, 13.6), fill=255, width=int(2.0 * S))
    d.line(p(49, 13.6, 52.8, 9.6), fill=255, width=int(2.0 * S))
    for x, y in ((45.2, 9.6), (49, 13.6), (52.8, 9.6)):
        d.ellipse(p(x - 1.0, y - 1.0, x + 1.0, y + 1.0), fill=255)
    tinted('BetterBuild_Combo', w, h, [(ring, (0, 0, 0), 0.22), (inner, (255, 255, 255), 0.62), (arrow, (0, 0, 0), 0.55)])
    tinted('BetterBuild_ComboHover', w, h, [(ring, (0, 0, 0), 0.22), (inner, (255, 255, 255), 0.85), (arrow, (0, 0, 0), 0.55)])
    tinted('BetterBuild_ComboPress', w, h, [(ring, (0, 0, 0), 0.28), (inner, (0, 0, 0), 0.07), (arrow, (0, 0, 0), 0.6)])


def night():
    """The same buttons for a dark interface (light texts): the white veil of the day pictures
    would make light boxes under light texts. A fainter veil and a light edge instead. The
    code puts them on the buttons when the interface's text colour is light
    (BetterBuildCastTheme)."""
    w = h = 24
    outer = rounded_layer(w, h, 6.0)
    inner = rounded_layer(w, h, 5.0, 1.0)
    ring = ImageChops.subtract(outer, inner)
    tinted('BetterBuild_ButtonN', w, h, [(ring, (255, 255, 255), 0.22), (inner, (255, 255, 255), 0.13)])
    tinted('BetterBuild_ButtonHoverN', w, h, [(ring, (255, 255, 255), 0.32), (inner, (255, 255, 255), 0.24)])
    tinted('BetterBuild_ButtonPressN', w, h, [(ring, (255, 255, 255), 0.22), (inner, (0, 0, 0), 0.22)])
    tinted('BetterBuild_ButtonOffN', w, h, [(ring, (255, 255, 255), 0.10), (inner, (255, 255, 255), 0.05)])
    w = h = 32
    disc = canvas(w, h)
    disc[1].ellipse(p(0.5, 0.5, w - 0.5, h - 0.5), fill=255)
    inner = canvas(w, h)
    inner[1].ellipse(p(1.5, 1.5, w - 1.5, h - 1.5), fill=255)
    ring = ImageChops.subtract(disc[0], inner[0])
    tinted('BetterBuild_RoundN', w, h, [(ring, (255, 255, 255), 0.22), (inner[0], (255, 255, 255), 0.13)])
    tinted('BetterBuild_RoundHoverN', w, h, [(ring, (255, 255, 255), 0.32), (inner[0], (255, 255, 255), 0.24)])
    tinted('BetterBuild_RoundPressN', w, h, [(ring, (255, 255, 255), 0.22), (inner[0], (0, 0, 0), 0.22)])
    tinted('BetterBuild_RoundOffN', w, h, [(ring, (255, 255, 255), 0.10), (inner[0], (255, 255, 255), 0.05)])


def chip_on():
    """A toolbar toggle that is on: a filled box, white, with no colour of its own. The layout
    shades it with the game's title blue, and the code with the theme's title colour
    (BetterBuildToolbar)."""
    w = h = 24
    box = rounded_layer(w, h, 5.0, 0.5)
    tinted('BetterBuild_ChipOn_white', w, h, [(box, (255, 255, 255), 1.0)])


def panel_rim():
    """The edge of Create-a-Style's panel: a fine dark line along a rounded box (corners of 12
    pixels) and a faint light line inside it, nothing else. Drawn over the panel's own plain
    colour, cut to the same rounded box (tools/theme_cast.py), it is the panel's edge in that
    colour, darker. And a black veil of the same shape: the box of the pattern column, a shade
    darker than the panel. Drawn with their middle stretched (corners of 16 pixels)."""
    w = h = 48
    outer = rounded_layer(w, h, 12.0)
    inner = rounded_layer(w, h, 10.6, 1.4)
    ring = ImageChops.subtract(outer, inner)
    inner2 = rounded_layer(w, h, 9.6, 2.4)
    light = ImageChops.subtract(inner, inner2)
    tinted('BetterBuild_PanelRim', w, h, [(ring, (0, 0, 0), 0.55), (light, (255, 255, 255), 0.30)])
    tinted('BetterBuild_PanelShade', w, h, [(outer, (0, 0, 0), 0.10)])


def keyboard():
    """Toolbar toggle of the placement shortcuts: a keyboard (keys and a space bar in a
    rounded frame)."""
    w = h = 16
    image, d = canvas(w, h)
    d.rounded_rectangle(p(0.5, 2.6, 15.5, 13.4), radius=2.2 * S, outline=255, width=int(1.2 * S))
    for y in (4.8, 7.4):
        for x in (2.7, 5.7, 8.7, 11.7):
            d.rectangle(p(x, y, x + 1.6, y + 1.6), fill=255)
    d.rectangle(p(4.4, 10.0, 11.6, 11.4), fill=255)
    save('BetterBuild_Keyboard_white', image, w, h)


# ---- Better Build's small panels (the save button's menu, the keys guide)

RULES = (144, 359, 395)  # the widths of the fine lines the panels use (tools/panel_parts.py)


def panel_pieces():
    """A flat row's frames: nothing at rest, a veil under the mouse, a stronger one held
    down. White: the row's shade colour tints them (the game's blue, or a theme's text
    colour). Drawn with their middle stretched (corners of 6 pixels). And the fine lines
    between rows and sections, a pixel high, each at the width it is shown at."""
    w = h = 24
    band = rounded_layer(w, h, 6.0)
    tinted('BetterBuild_RowIdle_white', w, h, [(band, (255, 255, 255), 0.0)])
    tinted('BetterBuild_RowHover_white', w, h, [(band, (255, 255, 255), 0.135)])
    tinted('BetterBuild_RowPress_white', w, h, [(band, (255, 255, 255), 0.22)])
    for width in RULES:
        Image.new('RGBA', (width, 1), (255, 255, 255, 44)).save(
            os.path.join(OUT, 'BetterBuild_Rule%d_white.png' % width))


def key_mouse(name, four_ways):
    """The keys guide: a mouse and, beside it, the way to move it (up and down, or the four
    ways). 32 x 22, the height of a key."""
    w, h = 32, 22
    image, d = canvas(w, h)
    cy = h / 2.0
    d.rounded_rectangle(p(1.0, cy - 9, 13.0, cy + 9), radius=6 * S, outline=255, width=int(1.5 * S))
    d.line(p(7.0, cy - 6, 7.0, cy - 2.5), fill=255, width=int(1.6 * S))
    ax, r, s = 25.0, 5.0, 3.0

    def head(cx, cyy, ux, uy):
        d.polygon(pts([(cx + ux * s, cyy + uy * s), (cx - uy * s, cyy + ux * s), (cx + uy * s, cyy - ux * s)]), fill=255)
    d.line(p(ax, cy - r, ax, cy + r), fill=255, width=int(1.5 * S))
    head(ax, cy - r, 0, -1)
    head(ax, cy + r, 0, 1)
    if four_ways:
        d.line(p(ax - r, cy, ax + r, cy), fill=255, width=int(1.5 * S))
        head(ax - r, cy, -1, 0)
        head(ax + r, cy, 1, 0)
    save(name, image, w, h)


def guide_pictures():
    """The handles guide: a small drawing of each handle (32 x 22), in their own colours (not
    tinted): the arrows' red, blue and green a shade deeper than in the scene, to be read on a
    light panel; what is white in the scene is white with a fine edge in the game's blue."""
    ink = (0, 45, 116)
    red, green, blue = (226, 74, 74), (34, 168, 108), (44, 130, 232)

    def flat(w, h):
        return Image.new('RGBA', (w * S, h * S), (0, 0, 0, 0))

    def done(name, image, w, h):
        image.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, name + '.png'))

    def arrow(d, a, b, colour, width=1.8, head=3.2):
        d.line(p(a[0], a[1], b[0], b[1]), fill=colour + (255,), width=int(width * S))
        for tip, other in ((a, b), (b, a)):
            ang = math.atan2(tip[1] - other[1], tip[0] - other[0])
            ux, uy = math.cos(ang), math.sin(ang)
            base = (tip[0] - ux * 0.6, tip[1] - uy * 0.6)
            d.polygon(pts([(tip[0] + ux * head * 0.75, tip[1] + uy * head * 0.75),
                           (base[0] - uy * head, base[1] + ux * head),
                           (base[0] + uy * head, base[1] - ux * head)]), fill=colour + (255,))

    w, h = 32, 22
    # the two arrows along the object's sides
    image = flat(w, h)
    d = ImageDraw.Draw(image)
    arrow(d, (5.0, 15.5), (27.0, 15.5), red)
    arrow(d, (10.0, 18.0), (22.0, 4.5), blue)
    done('BetterBuild_GuideArrows', image, w, h)
    # the arrow up and down
    image = flat(w, h)
    arrow(ImageDraw.Draw(image), (16.0, 4.0), (16.0, 18.0), green)
    done('BetterBuild_GuideLift', image, w, h)
    # the centre disc
    image = flat(w, h)
    d = ImageDraw.Draw(image)
    d.ellipse(p(8.0, 3.0, 24.0, 19.0), fill=ink + (255,))
    d.ellipse(p(9.3, 4.3, 22.7, 17.7), fill=(255, 255, 255, 255))
    d.ellipse(p(13.6, 8.6, 18.4, 13.4), fill=ink + (255,))
    done('BetterBuild_GuideDisc', image, w, h)
    # the white ring
    image = flat(w, h)
    d = ImageDraw.Draw(image)
    d.ellipse(p(6.5, 1.5, 25.5, 20.5), fill=ink + (255,))
    d.ellipse(p(7.7, 2.7, 24.3, 19.3), fill=(255, 255, 255, 255))
    d.ellipse(p(10.3, 5.3, 21.7, 16.7), fill=ink + (255,))
    d.ellipse(p(11.5, 6.5, 20.5, 15.5), fill=(0, 0, 0, 0))
    done('BetterBuild_GuideRing', image, w, h)
    # (the toolbar's buttons: the guide shows their icons, BetterBuild_GizmoIcon*_white)


# ---- the manipulation mode (Buy): its toolbar icon and the handles drawn over an object

def manipulate():
    """Toolbar toggle: a vertical double arrow (height) in an orbit with an arrowhead
    (rotation)."""
    w = h = 16
    image, d = canvas(w, h)
    c = 8.0
    d.rectangle(p(c - 0.85, 3.2, c + 0.85, 12.8), fill=255)
    d.polygon(pts([(c, 0.4), (c - 3.0, 4.0), (c + 3.0, 4.0)]), fill=255)
    d.polygon(pts([(c, 15.6), (c - 3.0, 12.0), (c + 3.0, 12.0)]), fill=255)
    # the orbit: an ellipse ring, open where the arrow crosses it
    d.ellipse(p(0.6, 5.2, 15.4, 10.8), outline=255, width=int(1.5 * S))
    d.rectangle(p(c - 2.2, 4.6, c + 2.2, 6.6), fill=0)
    d.rectangle(p(c - 0.85, 4.6, c + 0.85, 6.6), fill=255)
    d.polygon(pts([(15.6, 8.0), (12.6, 5.4), (12.4, 9.6)]), fill=255)
    save('BetterBuild_Manipulate_white', image, w, h)


def _handle(name, w, h, draw):
    """A piece drawn over the scene: white (tinted by the code) on a soft shadow, so it reads
    on a light floor as on a dark one. The shadow is blurred, a little below the piece, with
    a faint outline for very light floors."""
    shape, d = canvas(w, h)
    draw(d)
    fill = shape.resize((w, h), Image.LANCZOS)
    blur = fill.filter(ImageFilter.GaussianBlur(1.6))
    shadow = Image.new('L', (w, h), 0)
    shadow.paste(blur, (0, 1))
    outline = shape.filter(ImageFilter.MaxFilter(int(1.2 * S) | 1)).resize((w, h), Image.LANCZOS)
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    soft = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    soft.putalpha(shadow.point(lambda v: int(v * 0.42)))
    edge = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    edge.putalpha(outline.point(lambda v: int(v * 0.22)))
    white = Image.new('RGBA', (w, h), (255, 255, 255, 0))
    white.putalpha(fill)
    for layer in (soft, edge, white):
        out = Image.alpha_composite(out, layer)
    out.save(os.path.join(OUT, name + '.png'))


# The rings and arrows of the manipulation mode follow the object in 3D: the code draws
# them as chains of short pieces put one after another along the curve seen on screen (the
# game cannot turn a picture, so each piece is drawn in many directions). A stroke is white
# with a thin dark edge along its sides; the code tints the white in the handle's colour.
# The edge is opaque so that pieces laid over each other join without a mark.
STROKE = 10.0        # the whole stroke, edge included (pixels at the usual interface size)
EDGE = 1.6           # its dark edge, on each side
EDGE_INK = (28, 32, 46, 255)
SEGMENT = 12.0       # the distance between two pieces along a curve (the code's too)
SEG_STEPS = 32       # directions of a piece: n x 180 / 32 degrees
HEAD_STEPS = 64      # directions of an arrowhead: n x 360 / 64 degrees


def _stroke_piece(name, w, h, body, edge):
    """body / edge: functions drawing the white part and the white part with its edge (each
    on a mask drawn S times larger)."""
    edge_mask, d = canvas(w, h)
    edge(d)
    body_mask, d = canvas(w, h)
    body(d)
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ink = Image.new('RGBA', (w, h), EDGE_INK)
    ink.putalpha(edge_mask.resize((w, h), Image.LANCZOS))
    out = Image.alpha_composite(out, ink)
    white = Image.new('RGBA', (w, h), (255, 255, 255, 0))
    white.putalpha(body_mask.resize((w, h), Image.LANCZOS))
    out = Image.alpha_composite(out, white)
    out.save(os.path.join(OUT, name + '.png'))


def _rotated(c, angle):
    ux, uy = math.cos(angle), math.sin(angle)
    def at(t, s):
        return (c + ux * t - uy * s, c + uy * t + ux * s)
    return at


def gizmo_segments():
    """A piece of a ring or of an arrow's shaft: a short band, edged on its long sides only
    (its ends join the next piece). Its edge is 2 pixels longer than the distance between two
    pieces, so the edges of two pieces meet; its white goes 1 pixel further at each end, so
    where two pieces overlap the soft end of one is laid on white, never on the other's white
    a grey line across (like the arrowheads' stub)."""
    w = h = 24
    edge_half = (SEGMENT + 2.0) / 2.0
    body_half = edge_half + 1.0
    for n in range(SEG_STEPS):
        at = _rotated(w / 2.0, math.radians(n * 180.0 / SEG_STEPS))
        def band(d, width, half):
            s = width / 2.0
            d.polygon(pts([at(-half, -s), at(half, -s), at(half, s), at(-half, s)]), fill=255)
        _stroke_piece('BetterBuild_GizmoSeg%02d_white' % n, w, h,
                      lambda d: band(d, STROKE - 2 * EDGE, body_half),
                      lambda d: band(d, STROKE, edge_half))


def gizmo_heads():
    """An arrowhead with rounded corners. The middle of the picture is where the shaft ends;
    a short piece of shaft behind it (edged on its sides only) joins it to the shaft without a
    line across."""
    w = h = 44
    c = w / 2.0
    tip, back, wing = 17.0, -1.5, 10.5
    for n in range(HEAD_STEPS):
        at = _rotated(c, math.radians(n * 360.0 / HEAD_STEPS))
        def head(d, grow):
            corners = [at(tip, 0), at(back, -wing), at(back, wing)]
            d.polygon(pts(corners), fill=255)
            # rounded corners: a disc on each, and the edges between them thickened
            r = 2.2 + grow
            for x, y in corners:
                d.ellipse(p(x - r, y - r, x + r, y + r), fill=255)
            for i in range(3):
                x0, y0 = corners[i]
                x1, y1 = corners[(i + 1) % 3]
                d.line(p(x0, y0, x1, y1), fill=255, width=int(2 * r * S))
        def stub(d, width, start):
            s = width / 2.0
            d.polygon(pts([at(start, -s), at(back + 1, -s), at(back + 1, s), at(start, s)]), fill=255)
        def body(d):
            head(d, 0.0)
            stub(d, STROKE - 2 * EDGE, -11.0)
        def edge(d):
            head(d, EDGE)
            stub(d, STROKE, -10.0)
        _stroke_piece('BetterBuild_GizmoHead%02d_white' % n, w, h, body, edge)


def gizmo_knob():
    """A round end for a stroke: drawn under the stroke's last piece, so only its outer half
    shows."""
    w = h = 16
    c = w / 2.0
    def disc(d, r):
        d.ellipse(p(c - r, c - r, c + r, c + r), fill=255)
    _stroke_piece('BetterBuild_GizmoKnob_white', w, h,
                  lambda d: disc(d, STROKE / 2.0 - EDGE), lambda d: disc(d, STROKE / 2.0))


def gizmo_dot():
    """Moving freely on the floor, in the middle of the object's base: a disc (tinted) inside a
    white edge, with a small four-way arrow, tinted like the toolbar's marks (white on a dark
    colour, dark on a light one). Three pieces of the same size laid over each other."""
    w = h = 44
    def edge(d):
        d.ellipse(p(4, 4, 40, 40), fill=255)
        d.ellipse(p(7.5, 7.5, 36.5, 36.5), fill=0)
    _handle('BetterBuild_GizmoDotEdge_white', w, h, edge)
    disc, d = canvas(w, h)
    d.ellipse(p(7.0, 7.0, 37.0, 37.0), fill=255)
    save('BetterBuild_GizmoDotFill_white', disc, w, h)
    mark, d = canvas(w, h)
    c = 22.0
    d.rectangle(p(c - 0.9, c - 7.5, c + 0.9, c + 7.5), fill=255)
    d.rectangle(p(c - 7.5, c - 0.9, c + 7.5, c + 0.9), fill=255)
    for ux, uy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        vx, vy = -uy, ux
        tip = (c + ux * 10.5, c + uy * 10.5)
        base = (c + ux * 6.0, c + uy * 6.0)
        d.polygon(pts([tip, (base[0] + vx * 3.6, base[1] + vy * 3.6),
                       (base[0] - vx * 3.6, base[1] - vy * 3.6)]), fill=255)
    save('BetterBuild_GizmoDotMark_white', mark, w, h)


def gizmo_toolbar():
    """The marks of the toolbar's buttons next to the object, white (tinted by the code with
    the theme's icon colours), each 34 x 34; the frame under them is the theme's text field."""
    w = h = 34
    c = 17.0

    def icon(name, draw):
        mark, d = canvas(w, h)
        draw(d)
        save(name, mark, w, h)

    def move(d):
        d.rectangle(p(c - 0.9, c - 6.5, c + 0.9, c + 6.5), fill=255)
        d.rectangle(p(c - 6.5, c - 0.9, c + 6.5, c + 0.9), fill=255)
        for ux, uy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            vx, vy = -uy, ux
            tip = (c + ux * 9.5, c + uy * 9.5)
            base = (c + ux * 5.0, c + uy * 5.0)
            d.polygon(pts([tip, (base[0] + vx * 3.6, base[1] + vy * 3.6),
                           (base[0] - vx * 3.6, base[1] - vy * 3.6)]), fill=255)
    icon('BetterBuild_GizmoIconMove_white', move)

    def turn(d):
        # a round arrow, open at the top right, with its head there
        r = 7.6
        d.arc(p(c - r, c - r, c + r, c + r), -20, 268, fill=255, width=int(2.4 * S))
        a = math.radians(-20)
        x, y = c + (r - 1.2) * math.cos(a), c + (r - 1.2) * math.sin(a)
        tx, ty = math.sin(a), -math.cos(a)          # towards the gap (anticlockwise)
        nx, ny = math.cos(a), math.sin(a)
        d.polygon(pts([(x + tx * 5.6, y + ty * 5.6), (x + nx * 4.4 - tx * 0.6, y + ny * 4.4 - ty * 0.6),
                       (x - nx * 4.4 - tx * 0.6, y - ny * 4.4 - ty * 0.6)]), fill=255)
    icon('BetterBuild_GizmoIconTurn_white', turn)

    def level(d):
        # an object standing straight on the floor, and the floor
        d.rounded_rectangle(p(c - 3.6, c - 8.0, c + 3.6, c + 5.0), radius=1.4 * S, fill=255)
        d.rounded_rectangle(p(c - 9.0, c + 6.6, c + 9.0, c + 8.4), radius=0.9 * S, fill=255)
        d.line(p(c - 8.0, c - 6.0, c - 6.0, c - 8.0), fill=255, width=int(1.5 * S))
        d.line(p(c + 6.0, c - 8.0, c + 8.0, c - 6.0), fill=255, width=int(1.5 * S))
    icon('BetterBuild_GizmoIconLevel_white', level)

    def ok(d):
        d.line(p(c - 6.5, c + 0.2, c - 2.2, c + 4.6), fill=255, width=int(2.6 * S))
        d.line(p(c - 2.9, c + 4.6, c + 6.8, c - 5.0), fill=255, width=int(2.6 * S))
        for x, y in ((c - 6.5, c + 0.2), (c - 2.4, c + 4.4), (c + 6.8, c - 5.0)):
            d.ellipse(p(x - 1.3, y - 1.3, x + 1.3, y + 1.3), fill=255)
    icon('BetterBuild_GizmoIconOk_white', ok)

    def cancel(d):
        for a, b in (((c - 5.5, c - 5.5), (c + 5.5, c + 5.5)), ((c + 5.5, c - 5.5), (c - 5.5, c + 5.5))):
            d.line(p(a[0], a[1], b[0], b[1]), fill=255, width=int(2.5 * S))
            for x, y in (a, b):
                d.ellipse(p(x - 1.25, y - 1.25, x + 1.25, y + 1.25), fill=255)
    icon('BetterBuild_GizmoIconCancel_white', cancel)

    def delete(d):
        # a bin: its lid and handle, its body narrower at the foot, three slits cut in it
        d.rounded_rectangle(p(c - 7.4, c - 6.6, c + 7.4, c - 4.6), radius=1.0 * S, fill=255)
        d.rounded_rectangle(p(c - 2.6, c - 8.6, c + 2.6, c - 6.0), radius=1.0 * S, fill=255)
        d.rectangle(p(c - 1.3, c - 7.5, c + 1.3, c - 6.4), fill=0)
        d.polygon(pts([(c - 5.9, c - 3.4), (c + 5.9, c - 3.4), (c + 4.9, c + 7.2), (c - 4.9, c + 7.2)]), fill=255)
        d.rounded_rectangle(p(c - 5.3, c + 5.0, c + 5.3, c + 8.4), radius=1.6 * S, fill=255)
        for x in (-2.6, 0.0, 2.6):
            d.rounded_rectangle(p(c + x - 0.65, c - 1.4, c + x + 0.65, c + 5.4), radius=0.6 * S, fill=0)
    icon('BetterBuild_GizmoIconDelete_white', delete)

    def size(d):
        # the size handle (the same on every side, the object keeps its proportions): the
        # "resize" sign, a diagonal double arrow; drawn in a frame like the toolbar's buttons
        a, b = c - 7.0, c + 7.0
        d.line(p(a + 2.4, b - 2.4, b - 2.4, a + 2.4), fill=255, width=int(2.4 * S))
        d.polygon(pts([(b, a), (b - 7.0, a), (b, a + 7.0)]), fill=255)
        d.polygon(pts([(a, b), (a + 7.0, b), (a, b - 7.0)]), fill=255)
    icon('BetterBuild_GizmoIconSize_white', size)


def gizmo():
    manipulate()
    keyboard()
    gizmo_segments()
    gizmo_heads()
    gizmo_knob()
    gizmo_dot()
    gizmo_toolbar()


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    move()
    funnel()
    grid()
    floppy()
    floppy_as()
    letter_b()
    cross()
    magnifier()
    pipette()
    back()
    eye('BetterBuild_Eye_white', False)
    eye('BetterBuild_EyeOff_white', True)
    chevrons('BetterBuild_Prev_white', 1, -1)
    chevrons('BetterBuild_Next_white', 1, 1)
    chevrons('BetterBuild_First_white', 2, -1)
    chevrons('BetterBuild_Last_white', 2, 1)
    help_round()
    drop()
    pattern()
    card()
    hover()
    round_frames()
    tab_icons()
    flat_buttons()
    combo()
    night()
    chip_on()
    panel_rim()
    panel_pieces()
    key_mouse('BetterBuild_KeyMouseV_white', False)
    key_mouse('BetterBuild_KeyMouseX_white', True)
    gizmo()
    guide_pictures()
    print('written', sorted(os.listdir(OUT)))
