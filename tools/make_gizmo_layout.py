"""Writes resources/layouts/BetterBuildGizmo.xml: the pictures of the manipulation mode's
handles (ObjectManipulator.cs), in one layout so that they are made in one go.

    python3 tools/make_gizmo_layout.py

A root window (export ID 1, ignoring the mouse) and, inside it, picture windows that are
hidden and ignore the mouse too (the code tests the mouse against the handles' shapes
itself). They are drawn in this order, each over the ones before it:
    round stroke ends, stroke pieces, arrowheads, the disc (3 pieces), the size handle,
    the toolbar's buttons, their marks.
Their control IDs follow each other from 0x0BC5F000 in that same order: the counts below
are the code's (ObjectManipulator: KnobCount, SegmentCount, HeadCount...).
"""
import os

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = os.path.join(ROOT, 'resources', 'layouts', 'BetterBuildGizmo.xml')

FIRST_ID = 0x0BC5F000
GROUPS = [('round end', 4), ('stroke piece', 272), ('arrowhead', 8), ('disc', 3),
          ('size handle', 1), ('toolbar button', 6), ('toolbar mark', 6)]
# Added after the marks (V4.1), so that the IDs above keep their numbers: the toolbar buttons
# drawn like Better Build's toolbar toggles, a frame (the text field, 9-sliced; the code puts
# the interface mod's field in it) and a chip (shown when the mode is on, shaded with the
# theme's title colour). The code draws them under the marks, whatever their IDs.
FRAMED = [('toolbar frame', 6, '8abe699c619ffe39', 8), ('toolbar chip', 6, '885d834f2b3424eb', 1),
          ('size frame', 1, '8abe699c619ffe39', 8)]

PICTURE = '''      <object cls="Window" clsid="0x4ec1b8d8">
        <prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002012"/>
        <prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x{id:08X}"/>
        <prop name="CommandID" propid="0xeec1b002" type="uint32" value="0"/>
        <prop name="Area" propid="0xeec1b005" type="rectf" value="0,0,24,24"/>
        <prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000"/>
        <prop name="FillDrawable" propid="0xeec1b007" type="object">
          <object cls="ImageDrawable" clsid="0xcf3c4eae">
            <prop name="Image" propid="0x4f3c4a26" type="image" key=""/>
            <prop name="AlignmentHorizontal" propid="0x4f3c4a29" type="uint32" value="3"/>
            <prop name="AlignmentVertical" propid="0x4f3c4a28" type="uint32" value="3"/>
            <prop name="ImageDrawableFlags" propid="0x4f3c4a27" type="uint32" value="0x00000003"/>
            <prop name="Tiling" propid="0x4f3c4a2a" type="uint32" value="0"/>
            <prop name="Scale" propid="0x4f3c4a2b" type="float" value="1"/>
          </object>
        </prop>
        <prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff"/>
        <prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0"/>
        <prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1"/>
        <prop name="Comment" propid="Comment" type="string" value="{comment}"/>
      </object>
'''

STD = '''      <object cls="Window" clsid="0x4ec1b8d8">
        <prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002012"/>
        <prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x{id:08X}"/>
        <prop name="CommandID" propid="0xeec1b002" type="uint32" value="0"/>
        <prop name="Area" propid="0xeec1b005" type="rectf" value="0,0,32,32"/>
        <prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000"/>
        <prop name="FillDrawable" propid="0xeec1b007" type="object">
          <object cls="StdDrawable" clsid="0xb03c196f">
            <prop name="Image" propid="0x0f3ac75e" type="image" count="8">
{images}            </prop>
            <prop name="DrawMask" propid="0x0f3c000f" type="image" count="8">
{masks}            </prop>
            <prop name="HitMask" propid="0x0f3c000d" type="hitmask"/>
            <prop name="ScaleType" propid="0xef3c000a" type="uint32" value="2"/>
            <prop name="ScaleFactor" propid="0xef3c000b" type="pointf" value="1,1"/>
            <prop name="ScaleArea" propid="0xef3c000c" type="struct">
              <struct cls="Borders" clsid="Borders">
                <prop name="Left" propid="1" type="float" value="0.333333343"/>
                <prop name="Top" propid="2" type="float" value="0.333333343"/>
                <prop name="Right" propid="3" type="float" value="0.333333343"/>
                <prop name="Bottom" propid="4" type="float" value="0.333333343"/>
              </struct>
            </prop>
          </object>
        </prop>
        <prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff"/>
        <prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0"/>
        <prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1"/>
        <prop name="Comment" propid="Comment" type="string" value="{comment}"/>
      </object>
'''


def std(ident, comment, key, states):
    value = '              <value type="image" key="{}"/>\n'
    images = ''.join(value.format('2f7d0004:00000000:' + key if s < states else '') for s in range(8))
    masks = ''.join(value.format('') for _ in range(8))
    return STD.format(id=ident, comment=comment, images=images, masks=masks)


def main():
    count = sum(n for _, n in GROUPS) + sum(f[1] for f in FRAMED)
    out = ['''<?xml version='1.0' encoding='utf-8'?>
<graph class="Layout" type="Layout">
  <object cls="Window" clsid="0x4ec1b8d8" id="0x00000001">
    <prop name="WindowFlags" propid="0xeec1b000" type="uint32" value="0x00002013"/>
    <prop name="ControlID" propid="0xeec1b001" type="uint32" value="0x0BC5EFFF"/>
    <prop name="CommandID" propid="0xeec1b002" type="uint32" value="0"/>
    <prop name="Area" propid="0xeec1b005" type="rectf" value="0,0,1920,1080"/>
    <prop name="FillColor" propid="0xeec1b006" type="uint32" value="0x00000000"/>
    <prop name="ShadeColor" propid="0xeec1b004" type="uint32" value="0xffffffff"/>
    <prop name="TextFont" propid="0xeec1b00e" type="uint32" value="0"/>
    <prop name="SoundGroup" propid="0xeec1b010" type="uint32" value="1"/>
    <prop name="Comment" propid="Comment" type="string" value="Better Build: the handles of the manipulation mode, drawn over the scene"/>
    <prop name="Children" propid="0xeec1b00b" type="object" count="%d">
''' % count]
    ident = FIRST_ID
    for name, n in GROUPS:
        for i in range(n):
            out.append(PICTURE.format(id=ident, comment='%s %d' % (name, i)))
            ident += 1
    for name, n, key, states in FRAMED:
        for i in range(n):
            out.append(std(ident, '%s %d' % (name, i), key, states))
            ident += 1
    out.append('''    </prop>
  </object>
</graph>
''')
    with open(OUT, 'w', newline='\n') as f:
        f.write(''.join(out))
    print('written', OUT, count, 'pictures')


if __name__ == '__main__':
    main()
