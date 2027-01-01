"""Writes resources/layouts/BetterBuildSaveMenu.xml: the small menu the save button opens
(SaveMenu.cs), Save above Save as.

    python3 tools/make_save_menu_layout.py

One shape: a panel drawn with the game's text field, the picture of Better Build's search
box (the code gives it the interface mod's own field, as it does for the search box).
Inside it, as its children, two flat rows and a fine line between them. A row has no box
of its own: an icon and a caption on the panel, and a veil over the row under the mouse
(tools/panel_parts.py, flat_button). Texts, icons, the veil and the line are white
pictures or texts in the game's blue, in a theme's colours by code.

(Rows drawn as boxes on the panel, white on white, did not look clean; a row made of the
game's captioned button showed no caption in game: the caption is a text inside the row.)

The sizes are those of what is seen (the field's picture has a soft edge: panel_parts).
"""
import os

import panel_parts as parts

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = os.path.join(ROOT, 'resources', 'layouts', 'BetterBuildSaveMenu.xml')

ROOT_ID, PANEL_ID, RULE_ID = 0x0BC50070, 0x0BC50073, 0x0BC50078
WIDTH, ROW, PAD = 164, 24, 3            # a row: 24 pixels, its 16-pixel icon centred to the pixel
ICON = 16
ICON_LEFT, TEXT_LEFT = 7, 31            # in the row: the icon at 10 and the text at 34 of the panel
RULE_INSET = 10
# A row: its button, its caption's text, its icon's window, its icon, its comment.
ENTRIES = [(0x0BC50071, 0x0BC50074, 0x0BC50076, 'BetterBuild_Save_white', 'Better Build - Save menu - Save'),
           (0x0BC50072, 0x0BC50075, 0x0BC50077, 'BetterBuild_SaveAs_white', 'Better Build - Save menu - Save as')]


def main():
    height = 2 * PAD + len(ENTRIES) * ROW + (len(ENTRIES) - 1)
    inside = []
    top = PAD
    for index, (button, text, icon, picture, comment) in enumerate(ENTRIES):
        if index:
            rule = WIDTH - 2 * RULE_INSET
            assert os.path.exists(os.path.join(ROOT, 'resources', 'icons', 'white', 'BetterBuild_Rule%d_white.png' % rule))
            inside.append(parts.picture(RULE_ID, parts.inside((RULE_INSET, top, WIDTH - RULE_INSET, top + 1)),
                                        'Better Build - Save menu - line', 'BetterBuild_Rule%d_white' % rule))
            top += 1
        width = WIDTH - 2 * PAD
        icon_top = (ROW - ICON) // 2
        assert (ROW - ICON) % 2 == 0, 'the icon is not centred to the pixel'
        row = parts.flat_button(button, parts.inside((PAD, top, PAD + width, top + ROW)), comment, [
            parts.text(text, (TEXT_LEFT, 0, width - 6, ROW), comment + ' (its caption)'),
            parts.picture(icon, (ICON_LEFT, icon_top, ICON_LEFT + ICON, icon_top + ICON), comment + ' (its icon)', picture)])
        inside.append(row)
        top += ROW
    assert top + PAD == height
    window_box = parts.seen((0, 0, WIDTH, height))
    width_of_window = window_box[2] - window_box[0]
    height_of_window = window_box[3] - window_box[1]
    panel = parts.field(PANEL_ID, (0, 0, width_of_window, height_of_window), 'Better Build - Save menu - panel', inside)
    window = parts.root(ROOT_ID, width_of_window, height_of_window, "Better Build: the save button's menu (Save, Save as)", [panel])
    out = parts.layout(window)
    with open(OUT, 'w', newline='') as f:
        f.write('\n'.join(out))
    print('written', os.path.relpath(OUT, ROOT), len(out), 'lines')


if __name__ == '__main__':
    main()
