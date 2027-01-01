// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - the catalog scrollbar under Tiny UI Fix
     *
     * Tiny UI Fix hides each scrollbar and draws a bigger copy of it in its
     * place: a child window of the scrollbar (control 0x7085840a). For a
     * scrollbar placed by anchors, like the catalog's, the copy starts at the
     * LEFT of the scrollbar's area and is as wide as the scaled bar picture.
     * The catalog's area (EA's 17 px) is wider than the picture: the copy then
     * sits a few pixels left of the middle of the area, where the expand
     * button and the B button above it are centred.
     *
     * The scrollbar's area is narrowed to the copy's width, on the same middle.
     * Tiny UI Fix follows the area of the scrollbar and redraws its copy there.
     * Nothing is done without Tiny UI Fix (there is no copy), and nothing when
     * the copy already fills the area.
     */
    internal static class TinyUIScrollbar
    {
        // Catalog scrollbar ("Mini V-scroll") of the expandable catalog grids.
        private const uint CatalogScrollbarID = 0x06000002U;

        // Tiny UI Fix's copy of a scrollbar (scaledScrollbarMimicLayoutID).
        private const uint TinyUICopyID = 0x7085840aU;

        // Tiny UI Fix makes its copy on a tick after the scrollbar appears.
        private const int MaxTicks = 120;

        private static readonly Dictionary<uint, int> sTicks =
            new Dictionary<uint, int>();

        internal static void Follow(WindowBase grid)
        {
            try
            {
                if (grid == null || !UIScale.FromTinyUI)
                {
                    return;
                }

                if (Centre(grid))
                {
                    return;
                }

                sTicks[BetterBuildBorrow.Handle(grid)] = 0;
                grid.Tick -= OnTick;
                grid.Tick += OnTick;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("TinyUIScrollbar.Follow", bbError);
            }
        }

        private static void OnTick(
            WindowBase sender,
            UIEventArgs eventArgs)
        {
            try
            {
                uint handle = BetterBuildBorrow.Handle(sender);
                int ticks;

                sTicks.TryGetValue(handle, out ticks);

                if (Centre(sender) || ++ticks >= MaxTicks)
                {
                    sender.Tick -= OnTick;
                    sTicks.Remove(handle);
                    return;
                }

                sTicks[handle] = ticks;
            }
            catch (Exception bbError)
            {
                sender.Tick -= OnTick;
                BetterBuildLog.Quiet("TinyUIScrollbar.OnTick", bbError);
            }
        }

        // True when nothing is left to do: centred, or nothing to centre.
        private static bool Centre(WindowBase grid)
        {
            Scrollbar bar =
                grid.GetChildByID(CatalogScrollbarID, true) as Scrollbar;

            if (bar == null)
            {
                return true;
            }

            WindowBase copy = bar.GetChildByID(TinyUICopyID, false);

            if (copy == null)
            {
                return false;
            }

            float wanted = Math.Abs(copy.Area.Width);
            Rect area = bar.Area;
            float width = area.BottomRight.x - area.TopLeft.x;

            if (wanted < 1f || width - wanted < 1f)
            {
                return true;
            }

            float middle = (area.TopLeft.x + area.BottomRight.x) * 0.5f;

            bar.Area = new Rect(
                middle - wanted * 0.5f,
                area.TopLeft.y,
                middle + wanted * 0.5f,
                area.BottomRight.y
            );

            return true;
        }
    }
}
