// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better CASt - the game's "this style cannot be edited" mask, on Better Build's panel.
     *
     * When the item has no texture that can be changed (no channel: a design the game cannot
     * edit), the game shows a mask over the Create-a-Style panel (window 0x16001, a child of
     * the column of the item's textures) with its warning ("The current style is not valid.
     * Please choose a new style before going on.") and points at the item's designs, top left
     * (CASCompositorController.DoUpdateMaterialSkewerThumbnails). The mask is made for the
     * game's own panel: its picture (the game panel's shape, which is also where it stops the
     * mouse) and its place no longer matched Better Build's panel (seen in game: the warning
     * in a white box half off the panel, its text faint, the panel's buttons not answering
     * and nothing saying why).
     *
     * Each time the game shows it, the mask is laid over Better Build's panel (and the column
     * of textures when it is beside the panel, as in Buy and Build mode; in Create-a-Sim it
     * is the row of designs at the top left), down to the bar of the panel's own buttons
     * (cancel stays usable), as a transparent veil (its picture taken out in the layout):
     * nothing drawn over the panel, it only keeps the clicks off it, as the game wants until
     * another design is chosen (a white veil was asked away, seen in game); the warning in
     * the middle of the panel, in the interface's text colour. The game's arrow to the
     * designs is left as it is.
     */
    internal static class BetterCASTBadPresetMask
    {
        private const uint MaskID = 0x00016001U;          // the game's mask
        private const uint BinBackgroundID = 0x00012011U; // Better Build's panel and its buttons
        private const uint PanelEdgeID = 0x0BC5A20FU;     // the edge of the panel drawn
        private const uint UndoID = 0x0001200CU;          // the bottom bar (undo, redo, eye, cancel, OK)
        private const float AboveButtons = 6f;            // pixels kept free above that bar
        private const float WarningFromTop = 0.3f;        // the warning's place down the panel
        private const float BesidePanel = 24f;            // pixels: the column counts as beside the panel

        private static readonly Color Veil = new Color(0x00000000U);   // transparent
        private static readonly Color DarkInk = new Color(0xFF3A3A3AU);

        private static WindowBase sMask;
        private static Color sInk = new Color(0U);
        private static bool sBroken;

        internal static void Attach(WindowBase root)
        {
            if (sBroken || root == null)
            {
                return;
            }
            try
            {
                WindowBase mask = root.GetChildByID(MaskID, true);
                if (mask == null || ReferenceEquals(mask, sMask))
                {
                    return;
                }
                if (sMask != null)
                {
                    try
                    {
                        sMask.VisibilityChange -= OnVisibilityChange;
                    }
                    catch (Exception)
                    {
                    }
                }
                sMask = mask;
                sMask.VisibilityChange += OnVisibilityChange;
                if (sMask.Visible)
                {
                    Fit(root);
                }
            }
            catch (Exception bbError)
            {
                sBroken = true;
                BetterBuildLog.Quiet("BetterCASTBadPresetMask.Attach", bbError);
            }
        }

        private static void OnVisibilityChange(WindowBase sender, UIVisibilityChangeEventArgs args)
        {
            if (sender != null && sender.Visible && ReferenceEquals(sender, sMask))
            {
                WindowBase column = sender.Parent;
                Fit(column != null ? column.Parent : null);
            }
        }

        private static void Fit(WindowBase root)
        {
            if (sBroken || sMask == null || root == null)
            {
                return;
            }
            try
            {
                WindowBase column = sMask.Parent;
                WindowBase bin = root.GetChildByID(BinBackgroundID, true);
                WindowBase edge = bin != null ? bin.GetChildByID(PanelEdgeID, true) : null;
                if (column == null || bin == null || edge == null)
                {
                    return;   // not Better Build's panel: the game's mask as it is
                }
                WindowBase columnParent = column.Parent;
                if (columnParent == null)
                {
                    return;
                }

                // The panel on screen, down to its bottom bar.
                Rect panel = edge.Area;
                float bottom = panel.BottomRight.y;
                WindowBase undo = bin.GetChildByID(UndoID, true);
                float aboveButtons = UIScale.Px(AboveButtons);
                if (undo != null && undo.Area.TopLeft.y - aboveButtons > panel.TopLeft.y)
                {
                    bottom = Math.Min(bottom, undo.Area.TopLeft.y - aboveButtons);
                }
                Vector2 panelTopLeft = bin.WindowToScreen(panel.TopLeft);
                Vector2 panelBottomRight = bin.WindowToScreen(new Vector2(panel.BottomRight.x, bottom));
                // And the column of textures, to its left.
                Rect columnArea = column.Area;
                Vector2 columnTopLeft = columnParent.WindowToScreen(columnArea.TopLeft);
                Vector2 columnBottomRight = columnParent.WindowToScreen(columnArea.BottomRight);

                // The column only when it is beside the panel (Buy and Build mode). In
                // Create-a-Sim it is the row of designs at the top left of the screen: taken in,
                // the veil covered the whole screen (seen in game).
                float left = panelTopLeft.x;
                float top = panelTopLeft.y;
                float right = panelBottomRight.x;
                float lowest = panelBottomRight.y;
                float besidePanel = UIScale.Px(BesidePanel);
                bool beside = columnBottomRight.x >= panelTopLeft.x - besidePanel
                    && columnTopLeft.x <= panelBottomRight.x + besidePanel
                    && columnBottomRight.y >= panelTopLeft.y && columnTopLeft.y <= panelBottomRight.y;
                if (beside)
                {
                    left = Math.Min(left, columnTopLeft.x);
                    top = Math.Min(top, columnTopLeft.y);
                    right = Math.Max(right, columnBottomRight.x);
                }

                Vector2 a = column.ScreenToWindow(new Vector2(left, top));
                Vector2 b = column.ScreenToWindow(new Vector2(right, lowest));
                sMask.Area = new Rect(a.x, a.y, b.x, b.y);

                if (sInk.ARGB == 0U)
                {
                    sInk = BetterBuildBorrow.TextColor();
                    if (sInk.ARGB == 0U)
                    {
                        sInk = DarkInk;
                    }
                }
                sMask.FillColor = Veil;

                // The warning: in the middle of the panel, a third of the way down.
                WindowBase warning = sMask.GetChildByIndex(0);
                if (warning != null)
                {
                    Rect w = warning.Area;
                    float width = w.BottomRight.x - w.TopLeft.x;
                    float height = w.BottomRight.y - w.TopLeft.y;
                    Vector2 p0 = column.ScreenToWindow(panelTopLeft);
                    Vector2 p1 = column.ScreenToWindow(panelBottomRight);
                    float x = (p0.x + p1.x) / 2f - a.x - width / 2f;
                    float y = p0.y - a.y + (p1.y - p0.y) * WarningFromTop - height / 2f;
                    warning.Area = new Rect(x, y, x + width, y + height);
                    Text text = warning as Text;
                    if (text != null)
                    {
                        text.TextColor = new Color(sInk.ARGB | 0xFF000000U);
                    }
                }
            }
            catch (Exception bbError)
            {
                sBroken = true;
                BetterBuildLog.Quiet("BetterCASTBadPresetMask.Fit", bbError);
            }
        }
    }
}
