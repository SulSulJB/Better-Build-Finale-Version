"""Writes the guides of Better Build: resources/layouts/BetterBuildKeysGuide.xml and
BetterBuildGizmoGuide.xml, and src/Buy/GuideTables.cs (GuidePanel.cs shows them).

    python3 tools/make_guide_layouts.py

A guide is the panel a right click on a toolbar button opens over the toolbar: the keys
guide on the placement shortcuts' button, the handles guide on the manipulation mode's.
It is drawn with the game's text field, like the search box. A header (an icon, the
title, a close button), then two sections of rows. A row: at the left what is used, drawn
(keys like the toolbar's buttons with their name in them, a plus sign, a small mouse; or
a handle, a round button of the object's toolbar); at the right, what it does, in two
short lines. Every text is set by the code from the strings (resources/strings/
KeysGuide.json, GizmoGuide.json), in the game's language; the tables tell the code which
text goes where, and which windows take a theme's colours and field.

The sizes are those of what is seen (the field's picture has a soft edge: panel_parts).
"""
import os

import panel_parts as parts

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
LAYOUTS = os.path.join(ROOT, 'resources', 'layouts')
TABLES = os.path.join(ROOT, 'src', 'Buy', 'GuideTables.cs')

# Seen from the left side of the first toolbar button (the shortcuts') to the right end of
# the search box: 379 pixels in the toolbar of Buy and Build (the button's window starts 444
# before the catalog's right edge and the search box's ends 60 before it; less their soft
# edges).
WIDTH = 379
# The keys guide is wider by what Ctrl + Shift + mouse (the tilt) takes more than one key
# + mouse: its texts keep their width.
KEYS_WIDTH = 415
HEAD, CAPTION, ROW, PAD = 30, 22, 32, 8
KEY_H, KEY_WIDE, KEY_ONE, KEY_GAP = 22, 44, 26, 3      # a named key (Ctrl, Shift, Alt), a one-sign key
COL_KEYS, COL_PLUS, COL_SECOND = 14, 67, 76
MOUSE_W = 32
HANDLE_W, BUTTON_W, PICTURE_GAP = 32, 22, 4            # a handle's drawing, a round button's
RULE_INSET = 10
TITLE, TEXT = 0, 1                          # a text's colour: the theme's title colour, or its text colour

# A guide: its sections, each a caption (a key of the strings) and rows: what is used, and
# the name of the row's two texts (<name> and <name>Detail in the strings). What is used:
# @Name, a key whose name is in the strings; another text, a key with that sign; + (the
# first one in its column, a second one right after the key before it);
# mouse:V and mouse:X, the mouse moved up and down, and the four ways; handle:Name, the
# picture BetterBuild_Guide<Name>; button:Name, the icon of that button of the manipulation
# toolbar (BetterBuild_GizmoIcon<Name>_white), tinted like the texts as the toolbar tints it.
GUIDES = [
    {
        'name': 'Keys',
        'layout': 'BetterBuildKeysGuide',
        'strings': 'Jojobou/BetterBuild/KeysGuide:',
        'ids': 0x0BC50080,                  # root, panel, title icon, title, close, its icon
        'rows': 0x0BC50100,                 # the rows' windows, numbered from here
        'icon': 'BetterBuild_Keyboard_white',
        'width': KEYS_WIDTH,
        'text': 182,
        'sections': [
            ('CaptionOn', [
                (('@KeyCtrl', '+', 'mouse:V'), 'Height'),
                (('@KeyCtrl', '+', '@KeyShift', '+', 'mouse:X'), 'Tilt'),
                (('[', ']'), 'Step'),
                (('@KeyCtrl', '+', 'A'), 'CopyHeight'),
            ]),
            ('CaptionAlways', [
                (('@KeyAlt',), 'Free'),
                (('@KeyAlt',), 'Lock'),
                (('@KeyCtrl', '+', 'Z', 'Y'), 'Undo'),
            ]),
        ],
    },
    {
        'name': 'Gizmo',
        'layout': 'BetterBuildGizmoGuide',
        'strings': 'Jojobou/BetterBuild/GizmoGuide:',
        'ids': 0x0BC50090,
        'rows': 0x0BC50180,
        'icon': 'BetterBuild_Manipulate_white',
        'text': 76,
        'sections': [
            ('CaptionOn', [
                (('handle:Arrows',), 'Arrows'),
                (('handle:Lift',), 'Lift'),
                (('handle:Disc',), 'Disc'),
                (('handle:Ring',), 'Ring'),
                (('button:Size',), 'Square'),
            ]),
            ('CaptionButtons', [                 # the toolbar's order, left to right
                (('button:Delete',), 'Bin'),
                (('button:Move', 'button:Turn'), 'Modes'),
                (('button:Level',), 'Level'),
                (('button:Cancel', 'button:Ok'), 'Confirm'),
            ]),
        ],
    },
]


class Guide:
    def __init__(self, spec):
        self.spec = spec
        base = spec['ids']
        self.root_id, self.panel_id, self.title_icon_id, self.title_id, self.close_id, self.close_icon_id = range(base, base + 6)
        self.next = spec['rows']
        self.col_text = spec['text']
        self.width = spec.get('width', WIDTH)
        self.windows = []                   # the panel's children
        self.texts = []                     # (control, colour, caption)
        self.tinted = []                    # the pictures and the flat buttons tinted like the texts
        self.keys = []                      # the keys: fields

    def new(self):
        self.next += 1
        return self.next - 1

    def comment(self, what):
        return 'Better Build - %s guide - %s' % (self.spec['name'], what)

    def text(self, control, box, comment, caption, colour, align=0):
        self.texts.append((control, colour, caption))
        return parts.text(control, box, comment, parts.INK if colour == TITLE else parts.SOFT_INK, align)

    def picture(self, control, box, comment, name):
        """A white picture, tinted like the texts."""
        self.exists(name)
        self.tinted.append(control)
        return parts.picture(control, box, comment, name)

    def drawing(self, box, comment, name):
        """A picture in its own colours."""
        self.exists(name)
        return parts.picture(self.new(), box, comment, name, shade=0xFFFFFFFF)

    @staticmethod
    def exists(name):
        assert os.path.exists(os.path.join(ROOT, 'resources', 'icons', 'white', name + '.png')), name

    def rule(self, top, comment):
        width = self.width - 2 * RULE_INSET
        self.windows.append(self.picture(self.new(), parts.inside((RULE_INSET, top, self.width - RULE_INSET, top + 1)),
                                         comment, 'BetterBuild_Rule%d_white' % width))

    def key(self, left, top, caption, comment):
        """A key seen at left, top: a field with its name in it. Returns its right."""
        one = len(caption) == 1
        width = KEY_ONE if one else KEY_WIDE
        box = parts.seen((left, top, left + width, top + KEY_H), narrow=one)
        window = parts.inside(box)
        inner = (0, 0, window[2] - window[0], window[3] - window[1])
        control = self.new()
        self.keys.append(control)
        name = self.text(self.new(), inner, comment + ' (its name)', caption, TITLE, align=1)
        self.windows.append(parts.field(control, window, comment, [name], mouse=False))
        return left + width

    def used(self, left, top, part, comment):
        """One thing used, seen at left, top. Returns its right and the gap after it."""
        kind, _, name = part.partition(':')
        if kind == 'mouse' and name:
            self.windows.append(self.picture(self.new(), parts.inside((left, top, left + MOUSE_W, top + KEY_H)),
                                             comment + ' - mouse', 'BetterBuild_KeyMouse%s_white' % name))
            return left + MOUSE_W, KEY_GAP
        if kind == 'handle' and name:
            self.windows.append(self.drawing(parts.inside((left, top, left + HANDLE_W, top + KEY_H)),
                                             comment + ' - handle', 'BetterBuild_Guide' + name))
            return left + HANDLE_W, PICTURE_GAP
        if kind == 'button' and name:
            self.windows.append(self.picture(self.new(), parts.inside((left, top, left + BUTTON_W, top + KEY_H)),
                                             comment + ' - button', 'BetterBuild_GizmoIcon%s_white' % name))
            return left + BUTTON_W, PICTURE_GAP
        return self.key(left, top, part, comment + ' - key'), KEY_GAP

    def row(self, top, keys, name):
        comment = self.comment(name)
        key_top = top + (ROW - KEY_H) // 2
        assert (ROW - KEY_H) % 2 == 0
        left = COL_KEYS
        gap = 0
        if '+' in keys:
            assert keys[1] == '+' and len(keys) >= 3
            right, gap = self.used(left, key_top, keys[0], comment)
            assert right <= COL_PLUS - 6, keys
            self.windows.append(self.text(self.new(), parts.inside((COL_PLUS - 7, key_top, COL_PLUS + 7, key_top + KEY_H)),
                                          comment + ' - plus', '+', TEXT, align=1))
            left = COL_SECOND
            keys = keys[2:]
        for part in keys:
            if part == '+':
                # Spaced like the first one: 2 pixels from the key before it and the next.
                plus = left - gap + 2
                self.windows.append(self.text(self.new(), parts.inside((plus, key_top, plus + 14, key_top + KEY_H)),
                                              comment + ' - plus', '+', TEXT, align=1))
                left, gap = plus + 16, 2
                continue
            right, gap = self.used(left, key_top, part, comment)
            left = right + gap
        assert left - gap <= self.col_text - 12, (keys, left)
        self.windows.append(self.text(self.new(), parts.inside((self.col_text, top + 1, self.width - 12, top + 17)),
                                      comment + ' - what it does', '@' + name, TITLE))
        self.windows.append(self.text(self.new(), parts.inside((self.col_text, top + 15, self.width - 12, top + 31)),
                                      comment + ' - how', '@' + name + 'Detail', TEXT))

    def build(self):
        # The header: the icon, the title, the close button (a flat button, its cross inside).
        mid = HEAD // 2 + 1
        self.windows.append(self.picture(self.title_icon_id, parts.inside((14, mid - 8, 30, mid + 8)),
                                         self.comment('icon'), self.spec['icon']))
        self.windows.append(self.text(self.title_id, parts.inside((38, 2, self.width - 44, HEAD)),
                                      self.comment('title'), '@Title', TITLE))
        self.tinted.append(self.close_id)
        cross = self.picture(self.close_icon_id, (5, 5, 17, 17), self.comment('close (its icon)'), 'BetterBuild_Clear_white')
        self.windows.append(parts.flat_button(self.close_id, parts.inside((self.width - 30, mid - 11, self.width - 8, mid + 11)),
                                              self.comment('close'), [cross]))
        top = HEAD
        self.rule(top, self.comment('line under the header'))
        top += 3
        for index, (caption, rows) in enumerate(self.spec['sections']):
            if index:
                top += 2
                self.rule(top, self.comment('line between the sections'))
                top += 3
            self.windows.append(self.text(self.new(), parts.inside((14, top, self.width - 14, top + CAPTION)),
                                          self.comment(caption), '@' + caption, TEXT))
            top += CAPTION
            for keys, name in rows:
                self.row(top, keys, name)
                top += ROW
        self.height = top + PAD
        box = parts.seen((0, 0, self.width, self.height))
        size = (box[2] - box[0], box[3] - box[1])
        panel = parts.field(self.panel_id, (0, 0) + size, self.comment('panel'), self.windows)
        window = parts.root(self.root_id, size[0], size[1],
                            'Better Build: the %s guide (a right click on its toolbar button)' % self.spec['name'].lower(), [panel])
        controls = [c for c, _, _ in self.texts] + self.tinted + self.keys
        assert len(set(controls)) == len(controls), 'a control ID is used twice'
        return parts.layout(window)

    def names(self):
        return sorted(set(caption[1:] for _, _, caption in self.texts if caption.startswith('@')))

    def table(self):
        def ids(values):
            return ['                ' + ', '.join('0x%08XU' % v for v in values[i:i + 6]) + ',' for i in range(0, len(values), 6)]
        flags = ['true' if colour == TITLE else 'false' for control, colour, caption in self.texts]
        out = ['        internal static readonly GuideTable %s = new GuideTable' % self.spec['name'],
               '        {',
               '            Layout = "%s",' % self.spec['layout'],
               '            Strings = "%s",' % self.spec['strings'],
               '            PanelID = 0x%08XU,' % self.panel_id,
               '            CloseID = 0x%08XU,' % self.close_id,
               '            TextIds = new uint[]',
               '            {']
        out += ids([control for control, colour, caption in self.texts])
        out += ['            },',
                '            TextCaptions = new string[]',
                '            {']
        out += ['                "%s",' % caption for control, colour, caption in self.texts]
        out += ['            },',
                '            TextTitles = new bool[]',
                '            {']
        out += ['                ' + ', '.join(flags[i:i + 8]) + ',' for i in range(0, len(flags), 8)]
        out += ['            },',
                '            Tinted = new uint[]',
                '            {']
        out += ids(self.tinted)
        out += ['            },',
                '            Keys = new uint[]',
                '            {']
        out += ids(self.keys) if self.keys else []
        out += ['            },',
                '        };']
        return out


def tables(guides):
    out = ['/*',
           ' * Generated by tools/make_guide_layouts.py with the guides\' layouts: do not edit by hand.',
           ' * What the code needs to know of a guide\'s windows.',
           ' */',
           'using Sims3.UI;',
           '',
           'namespace BetterBuildByJojobou',
           '{',
           '    internal sealed class GuideTable',
           '    {',
           '        internal string Layout;',
           '        // The start of its strings\' keys.',
           '        internal string Strings;',
           '        internal uint PanelID;',
           '        internal uint CloseID;',
           '        // The texts: their control ID, then their caption, the end of a key of the strings',
           '        // when it starts with @, else as written.',
           '        internal uint[] TextIds;',
           '        internal string[] TextCaptions;',
           '        // Their colour under an interface theme: true, its title colour (what a row does,',
           '        // the keys\' names); false, its text colour (second lines, captions).',
           '        internal bool[] TextTitles;',
           '        // The white pictures and the flat buttons: tinted like the texts under a theme.',
           '        internal uint[] Tinted;',
           '        // The keys: fields, which take the theme\'s field like the panel.',
           '        internal uint[] Keys;',
           '        // The layout once loaded (GuidePanel).',
           '        internal Layout Loaded;',
           '        internal WindowBase Root;',
           '    }',
           '',
           '    internal static class GuideTables',
           '    {']
    for index, guide in enumerate(guides):
        if index:
            out.append('')
        out += guide.table()
    out += ['    }', '}', '']
    return out


def main():
    guides = []
    for spec in GUIDES:
        guide = Guide(spec)
        lines = guide.build()
        path = os.path.join(LAYOUTS, spec['layout'] + '.xml')
        with open(path, 'w', newline='') as f:
            f.write('\n'.join(lines))
        print('written', os.path.relpath(path, ROOT), len(lines), 'lines; seen %d x %d;' % (guide.width, guide.height),
              len(guide.texts), 'texts,', len(guide.keys), 'keys,', len(guide.tinted), 'tinted')
        print('   strings:', ' '.join(guide.names()))
        guides.append(guide)
    with open(TABLES, 'w', newline='', encoding='utf-8') as f:
        f.write('\r\n'.join(tables(guides)))


if __name__ == '__main__':
    main()
