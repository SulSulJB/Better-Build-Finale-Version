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
     * Better Build - even catalog spacing
     *
     * The catalog box runs to the edge of the screen, but only a whole number
     * of 81 px cells fits in it. Instead of leaving the remainder as an empty
     * band on the right, it is shared between the columns: the gap between
     * cells grows by a few pixels (never more than MaxExtra).
     *
     * Only the grid's cell padding is changed. Cell size, thumbnails and HD
     * thumbnails are untouched.
     */
    public static class CatalogSpacing
    {
        private static float MaxExtra { get { return UIScale.Px(13f); } }

        private sealed class State
        {
            public float BaseRight;
            public float AppliedRight;
            public float Shift;             // cells moved right by this much (centring)
        }

        private static readonly Dictionary<ItemGrid, State> sStates =
            new Dictionary<ItemGrid, State>();

        // The right cell padding the layout gave this grid.
        public static float BaseRight(ItemGrid grid)
        {
            float current =
                grid.CellPadding.BottomRight.x;

            State state;

            if (sStates.TryGetValue(grid, out state) &&
                Math.Abs(state.AppliedRight - current) < 0.01f)
            {
                return state.BaseRight;
            }

            // Unknown grid, or one the game rebuilt from its layout.
            state = new State();
            state.Shift = 0f;
            state.BaseRight = current;
            state.AppliedRight = current;
            sStates[grid] = state;

            return current;
        }

        // Width of one column as the layout defines it.
        public static float BasePitch(ItemGrid grid)
        {
            return
                grid.CellArea.x +
                BaseRight(grid) -
                grid.CellPadding.TopLeft.x;
        }

        // How far the cells are currently moved right for centring.
        public static float CurrentShift(ItemGrid grid)
        {
            State state;

            return sStates.TryGetValue(grid, out state)
                ? state.Shift
                : 0f;
        }

        public static void Reset(ItemGrid grid)
        {
            Apply(grid, 0f, 0f);
        }

        // Shares 'leftover' pixels between 'columns' columns.
        public static void Spread(
            ItemGrid grid,
            float leftover,
            uint columns)
        {
            float extra = 0f;

            if (columns > 0U &&
                leftover > 0f)
            {
                extra =
                    (float)Math.Floor(
                        (double)(leftover / (float)columns));

                if (extra > MaxExtra)
                {
                    extra = MaxExtra;
                }
            }

            // What the whole-pixel gaps could not use is split in two: half
            // stays on the right, half moves the cells right, so the row of
            // cells is centred in the box.
            float shift = 0f;

            if (columns > 0U &&
                leftover > 0f)
            {
                float residual =
                    leftover - extra * (float)columns;

                if (residual > 0f)
                {
                    shift =
                        (float)Math.Floor((double)(residual / 2f));

                    if (shift > MaxShift)
                    {
                        shift = MaxShift;
                    }
                }
            }

            Apply(grid, extra, shift);
        }

        private static float MaxShift { get { return UIScale.Px(40f); } }

        private static void Apply(
            ItemGrid grid,
            float extra,
            float shift)
        {
            try
            {
                if (grid == null)
                {
                    return;
                }

                float wanted =
                    BaseRight(grid) + extra;

                Rect padding =
                    grid.CellPadding;

                if (Math.Abs(padding.BottomRight.x - wanted) >= 0.01f)
                {
                    grid.CellPadding =
                        new Rect(
                            padding.TopLeft.x,
                            padding.TopLeft.y,
                            wanted,
                            padding.BottomRight.y
                        );

                    sStates[grid].AppliedRight = wanted;
                }

                // Centring: move the cells right inside the grid. The same
                // amount is taken off the right side, so the grid keeps its
                // total width.
                State state = sStates[grid];

                if (Math.Abs(state.Shift - shift) >= 0.01f)
                {
                    float delta = shift - state.Shift;

                    Rect gutter =
                        grid.GridPadding;

                    grid.GridPadding =
                        new Rect(
                            gutter.TopLeft.x + delta,
                            gutter.TopLeft.y,
                            gutter.BottomRight.x - delta,
                            gutter.BottomRight.y
                        );

                    state.Shift = shift;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "CatalogSpacing.Apply",
                    exception
                );
            }
        }

        public static void Clear()
        {
            sStates.Clear();
        }
    }
}
