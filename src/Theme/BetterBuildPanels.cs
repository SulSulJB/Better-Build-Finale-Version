// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * The colours and the place of Better Build's own small panels (the save button's menu,
     * the keys guide).
     *
     * Colours: their texts and their white pictures are written in the game's blue in their
     * layouts. Under an interface theme whose colours are known they take the theme's: its
     * title colour for the main texts, its text colour for the second lines, the pictures
     * and the veil of a flat row (a window's shade tints what it draws). Without a theme
     * nothing is changed.
     *
     * Place: a panel opens over the toolbar button it belongs to. What is seen of a panel
     * (the game's text field) starts a little inside its window, and so does a button's
     * face: the numbers below are those soft edges, measured in game, so that the panel is
     * seen 4 pixels above the button and its side in line with the button's.
     */
    internal static class BetterBuildPanels
    {
        // The soft edge of the field: of a panel (left, right, bottom), of a toolbar button
        // (its sides, squeezed; its top). tools/panel_parts.py has the same numbers.
        private const float PanelLeft = 3f;
        private const float PanelRight = 2f;
        private const float PanelBottom = 2f;
        private const float ButtonSide = 1f;
        private const float ButtonTop = 2f;
        // What is seen between the button and its panel, and the least kept to the screen's edges.
        private const float SeenGap = 4f;
        private const float ScreenEdge = 4f;

        // A picture, or a flat row (its veil): the theme's text colour.
        internal static void Tint(WindowBase window)
        {
            try
            {
                if (window != null && BetterBuildThemeText.Themed())
                {
                    window.ShadeColor = Opaque(BetterBuildThemeText.Ink());
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterBuildPanels.Tint", exception);
            }
        }

        // A second line, a caption: the theme's text colour.
        internal static void Ink(Text text)
        {
            try
            {
                if (text != null && BetterBuildThemeText.Themed())
                {
                    text.TextColor = Opaque(BetterBuildThemeText.Ink());
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterBuildPanels.Ink", exception);
            }
        }

        // A main text: the theme's title colour.
        internal static void Title(Text text)
        {
            try
            {
                if (text != null && BetterBuildThemeText.Themed())
                {
                    text.TextColor = Opaque(BetterBuildThemeText.TitleInk());
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterBuildPanels.Title", exception);
            }
        }

        // One of Better Build's text panels (the save button's menu, the guides) in the look
        // of the game's small text panels, as the interface mod draws them: the panel of its
        // text tooltip (opaque, for long texts) and its text colour on the given texts and on
        // the given icons and lines (drawn white, shaded), the rows of its "…" button's menu
        // on the given rows. False, nothing changed: the game's panel was not read, the panel
        // keeps its own look (and its texts theirs).
        internal static bool MenuLook(Window panel, Button[] rows, WindowBase[] texts, WindowBase[] marks)
        {
            try
            {
                BetterBuildPictures.TextMenuLook look = BetterBuildPictures.TextMenu();
                StdDrawable back = panel != null ? panel.Drawable as StdDrawable : null;
                if (look == null || back == null)
                {
                    return false;
                }
                for (int state = 0; state < 8; state++)
                {
                    back[(DrawableBase.ControlStates)state] = look.Panel;
                }
                BetterBuildPictures.CutAs(back, look.PanelCut);
                panel.ShadeColor = Opaque(look.PanelShade);
                panel.Invalidate();

                Color ink = Opaque(look.Ink);
                foreach (WindowBase window in texts)
                {
                    Text text = window as Text;
                    if (text != null)
                    {
                        text.TextColor = ink;
                    }
                }
                foreach (WindowBase mark in marks)
                {
                    if (mark != null)
                    {
                        mark.ShadeColor = ink;
                    }
                }
                foreach (Button row in rows)
                {
                    // The veil under the mouse (Better Build's, white) in the text's colour; the
                    // game's rows' pictures in their own colours.
                    if (row != null)
                    {
                        row.ShadeColor = look.Row != null ? new Color(0xffffffffU) : ink;
                    }
                }
                if (look.Row != null)
                {
                    foreach (Button row in rows)
                    {
                        MultiDrawable layers = row != null ? row.Drawable as MultiDrawable : null;
                        StdDrawable frames = layers != null ? layers[0U] as StdDrawable : null;
                        if (frames == null)
                        {
                            continue;
                        }
                        // Only what a row shows under the mouse and pressed. At rest it stays
                        // empty (Better Build's own frame): the game's picture of a row at rest
                        // is a dark veil, which made the menu darker than the guides.
                        for (int state = 0; state < 8; state++)
                        {
                            bool rest = (state & 3) < 2;
                            if (!rest && look.Row[state] != null)
                            {
                                frames[(DrawableBase.ControlStates)state] = look.Row[state];
                            }
                        }
                        BetterBuildPictures.CutAs(frames, look.RowCut);
                        row.Invalidate();
                    }
                }
                return true;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterBuildPanels.MenuLook", exception);
                return false;
            }
        }

        private static Color Opaque(Color color)
        {
            return new Color((color.ARGB & 0x00ffffffU) | 0xff000000U);
        }

        // The top of a toolbar button's row, on the screen: the top of the plate behind the
        // row (BetterBuildToolbarPlate) when it is shown, else the button's own top.
        internal static float RowTop(WindowBase button)
        {
            float own = button.WindowToScreen(new Vector2(0f, 0f)).y;
            try
            {
                WindowBase parent = button.Parent;
                if (parent == null)
                {
                    return own;
                }
                WindowBase plate = parent.GetChildByID(BetterBuildToolbarPlate.PlateId, false);
                if (plate == null || !plate.Visible)
                {
                    plate = parent.GetChildByID(BetterBuildToolbarPlate.GridPlateId, false);
                }
                if (plate == null || !plate.Visible || plate.Area.Height <= 0f)
                {
                    return own;
                }
                return Math.Min(own, plate.WindowToScreen(new Vector2(0f, 0f)).y);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterBuildPanels.RowTop", exception);
                return own;
            }
        }

        // Puts a panel over a button: seen SeenGap above it (above its row's plate), its seen right side (or its left)
        // in line with the button's, kept on the screen; under the button if there is no room
        // above. False if it could not be placed.
        internal static bool PlaceOver(WindowBase panel, WindowBase button, bool alignRight)
        {
            Window top = UIManager.GetUITopWindow();

            if (panel == null || button == null || top == null)
            {
                return false;
            }

            Rect area = panel.Area;
            float width = area.Width;
            float height = area.Height;
            Rect face = button.Area;
            Vector2 corner = top.ScreenToWindow(button.WindowToScreen(new Vector2(0f, 0f)));
            // Over the row's plate, not into it: from the plate's top when it is shown.
            float rowTop = top.ScreenToWindow(new Vector2(0f, RowTop(button))).y;
            Rect screen = top.Area;
            float right = UIScale.Px(PanelRight);
            float bottom = UIScale.Px(PanelBottom);
            float x = alignRight
                ? corner.x + face.Width - UIScale.Px(ButtonSide) + right - width
                : corner.x + UIScale.Px(ButtonSide) - UIScale.Px(PanelLeft);
            // Seen SeenGap above what is seen under it: the button's picture (a little lower
            // than its window), or the plate's top when the plate rises above the button.
            float between = UIScale.Px(SeenGap) - UIScale.Px(ButtonTop) - bottom;
            float y = corner.y - between - height;
            if (rowTop < corner.y)
            {
                y = Math.Min(y, rowTop - (UIScale.Px(SeenGap) - bottom) - height);
            }
            float screenEdge = UIScale.Px(ScreenEdge);

            x = (float)Math.Round(Math.Max(screenEdge, Math.Min(screen.Width - width - screenEdge, x)));
            y = (float)Math.Round(y);

            if (y < screenEdge)
            {
                y = (float)Math.Round(corner.y + face.Height + between);
            }

            panel.Area = new Rect(x, y, x + width, y + height);
            return true;
        }
    }
}
