// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - the plate behind its catalog toolbar row: a piece of the catalog's own frame,
 * rising from it like a tab, so that the row is part of the catalog instead of floating over
 * the scene.
 *
 * What the layout gives (BetterBuild_UiAdd_Plate, and BetterBuild_UiAdd_GridPlate inside an
 * opened catalog, shown only while it is open): one window, of no size, behind all its
 * brothers (the catalog draws over it). Its picture is the game's catalog frame.
 *
 * What is done here, once, when the toolbar is dressed (BetterBuildToolbar): the plate takes
 * the place of the row as it is in this screen (the toolbar's windows that are shown, above
 * the catalog), a few pixels around it, its right side on the catalog frame's right side, its
 * bottom under the frame; and it takes the frame's picture and slicing from the catalog
 * itself, as the interface mod in use draws it. Nothing written here: no colour, no picture.
 * If the row or the catalog's frame is not found, the plate stays hidden and nothing changes.
 */
using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildToolbarPlate
    {
        internal const uint PlateId = 0x0BC5E210U;
        internal const uint GridPlateId = 0x0000020AU;

        // The catalog's frame, in a catalog grid ("grid bk", and the same when opened).
        private const uint FrameId = 0x00000302U;
        private const uint OpenFrameId = 0x00000202U;

        // The toolbar's windows: Better Build's buttons and search box, and inside an opened
        // catalog their copies. The game's Filter button is told by the frame part Better
        // Build gave it.
        private static readonly uint[] RowIds =
        {
            0x0BC50061U, 0x0BC50060U, 0x0BC50010U, 0x0BC50002U, 0x0BC50000U, 0x0BC50020U,
            0x00000206U, 0x00000205U, 0x00000207U, 0x00000203U,
            // The game's own on a collection's row, left of Better Build's: organize, remove.
            0x00000428U, 0x00000427U,
        };
        private const uint FramePartId = 0x0BC5E203U;

        private const float Margin = 6f;     // around the row (8 between equal things, 6 here)
        private const float Under = 12f;     // how far the plate goes under the catalog's frame

        internal static bool Is(uint id)
        {
            return id == PlateId || id == GridPlateId;
        }

        internal static void Fit(Window plate)
        {
            if (plate == null)
            {
                return;
            }
            try
            {
                if (!TryFit(plate))
                {
                    plate.Visible = false;
                }
            }
            catch (Exception bbError)
            {
                plate.Visible = false;
                BetterBuildLog.Quiet("BetterBuildToolbarPlate.Fit", bbError);
            }
        }

        private static bool TryFit(Window plate)
        {
            WindowBase parent = plate.Parent;
            if (parent == null)
            {
                return false;
            }

            // The catalog's frame: its top counted from the parent's top, its right side from
            // the parent's right side, as the plate's own numbers are (anchored top and right).
            Window frame;
            float frameTop, frameRight;
            bool behind;
            if (!FindFrame(parent, plate.ID == GridPlateId, out frame, out frameTop, out frameRight, out behind))
            {
                BetterBuildUiDelta.Problem("Toolbar plate 0x" + parent.ID.ToString("x") + ": no catalog frame found");
                return false;
            }

            // The row: the toolbar's windows shown, above the frame.
            bool any = false;
            float left = 0f, top = 0f, right = 0f;
            for (uint i = 0; i < 256U; i++)
            {
                WindowBase child = parent.GetChildByIndex(i);
                if (child == null)
                {
                    break;
                }
                if (child == plate || !child.Visible || !InRow(child))
                {
                    continue;
                }
                Rect a = child.Area;
                if (a.BottomRight.y > frameTop || a.BottomRight.x <= a.TopLeft.x)
                {
                    continue;
                }
                if (!any)
                {
                    left = a.TopLeft.x;
                    top = a.TopLeft.y;
                    right = a.BottomRight.x;
                    any = true;
                }
                else
                {
                    left = Math.Min(left, a.TopLeft.x);
                    top = Math.Min(top, a.TopLeft.y);
                    right = Math.Max(right, a.BottomRight.x);
                }
            }
            if (!any)
            {
                // An opened catalog's row is hidden while the catalog is closed: fitted when
                // it opens. Elsewhere a row not found is a problem.
                if (plate.ID == GridPlateId)
                {
                    return false;
                }
                BetterBuildUiDelta.Problem("Toolbar plate 0x" + parent.ID.ToString("x") + ": no toolbar shown above the frame");
                return false;
            }

            float margin = UIScale.Px(Margin);
            // Under the frame when the catalog is drawn over the plate; else on its edge.
            float bottom = behind ? frameTop + UIScale.Px(Under) : frameTop;
            plate.Area = new Rect(left - margin, top - margin, Math.Max(right + margin, frameRight), bottom);

            // The frame's picture and slicing, as the catalog has them.
            StdDrawable own = plate.Drawable as StdDrawable;
            StdDrawable source = frame.Drawable as StdDrawable;
            UIImage picture = source != null ? source[DrawableBase.ControlStates.kNormal] : null;
            if (own != null && picture != null)
            {
                own[DrawableBase.ControlStates.kNormal] = picture;
                own.ScaleType = source.ScaleType;
                own.ScaleArea = source.ScaleArea;
            }
            plate.Invalidate();
            return true;
        }

        private static bool InRow(WindowBase window)
        {
            uint id = window.ID;
            for (int i = 0; i < RowIds.Length; i++)
            {
                if (RowIds[i] == id)
                {
                    return true;
                }
            }
            return window is Button && window.GetChildByID(FramePartId, false) != null;
        }

        // The catalog's frame: in the plate's parent when it is the catalog's own window (an
        // opened catalog), else in the catalog next to the plate, else in a catalog next to the
        // plate's parent (the terrain paints: the row is in a panel over the catalog; the plate
        // then sits on the frame's edge, not under it).
        //
        // A window's Area holds its anchoring's numbers, not its place: an edge anchored to
        // its parent's edge is counted from that edge. The catalog, the window it loads in
        // itself and its frame are anchored on all sides, the plate on the top and the right:
        // the frame's top is the sum of the tops on the way, its right side the sum of the
        // right sides.
        private static bool FindFrame(WindowBase parent, bool inGrid, out Window frame, out float top, out float right, out bool behind)
        {
            frame = null;
            top = 0f;
            right = 0f;
            behind = true;
            if (inGrid)
            {
                frame = Frame(parent, false);
                if (frame == null)
                {
                    return false;
                }
                Rect f = frame.Area;
                top = f.TopLeft.y;
                right = f.BottomRight.x;
                return true;
            }
            if (FrameNextTo(parent, out frame, out top, out right))
            {
                return true;
            }
            WindowBase grand = parent.Parent;
            if (grand == null || !FrameNextTo(grand, out frame, out top, out right))
            {
                return false;
            }
            Rect p = parent.Area;
            top -= p.TopLeft.y;
            right -= p.BottomRight.x;
            behind = false;
            return true;
        }

        private static bool FrameNextTo(WindowBase parent, out Window frame, out float top, out float right)
        {
            frame = null;
            top = 0f;
            right = 0f;
            for (uint i = 0; i < 256U; i++)
            {
                WindowBase child = parent.GetChildByIndex(i);
                if (child == null)
                {
                    return false;
                }
                if (!(child is ExpandableCatalogGrid) || !child.Visible)
                {
                    continue;
                }
                // The frame is in the layout the grid loads inside itself (its own window,
                // 0x0A5FE3B0): found at any depth.
                frame = Frame(child, true);
                if (frame != null)
                {
                    for (WindowBase up = frame; up != null && up != parent; up = up.Parent)
                    {
                        Rect u = up.Area;
                        top += u.TopLeft.y;
                        right += u.BottomRight.x;
                    }
                    return true;
                }
            }
            return false;
        }

        private static Window Frame(WindowBase grid, bool deep)
        {
            Window frame = grid.GetChildByID(FrameId, deep) as Window;
            if (frame == null || !(frame.Drawable is StdDrawable))
            {
                frame = grid.GetChildByID(OpenFrameId, deep) as Window;
            }
            return frame != null && frame.Drawable is StdDrawable ? frame : null;
        }
    }
}
