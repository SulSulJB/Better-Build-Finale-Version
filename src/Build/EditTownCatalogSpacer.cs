// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - Edit Town catalog bottom spacer
     *
     * Target:
     * - Edit Town catalog (trees, rocks, decorations)
     *   ItemGrid 0x1001 inside the "Gardening catalog" window 0x1002.
     *
     * Principle (same as the Buy and Build catalogs):
     * with 2 visible rows of 81 px in a shorter window, the native grid
     * stops scrolling before the last real row is fully visible.
     * Add one real invisible cell in a 51 px spacer row after the last
     * actual catalog row so the scroll range is long enough.
     *
     * Attach() is called by CatalogItemHD when it adds an Edit Town cell.
     * It only remembers the grid and listens to it; the spacer itself is
     * (re)applied when the grid reports a change.
     *
     * No Task, timer, or polling.
     * No diagnostic notifications.
     */
    public static class EditTownCatalogSpacer
    {
        private static float SpacerHeight { get { return UIScale.Px(51f); } }

        /*
         * Edit Town catalog: ItemGrid 0x1001 inside the "Gardening catalog"
         * window 0x1002 (same IDs as CatalogItemHD).
         */
        private const uint EditTownGridID =
            0x00001001U;

        private const uint EditTownCatalogWindowID =
            0x00001002U;

        private static readonly BindingFlags Flags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static readonly FieldInfo NativeGridField =
            typeof(ItemGrid).GetField(
                "mGrid",
                Flags
            );

        private static ItemGrid sGrid;
        private static WindowBase sSpacerCell;
        private static int sSpacerRow = -1;

        /*
         * True only for the Edit Town catalog grid.
         * Used by BuyBuildLastRow so that clicking an item in the last
         * visible row does not make the catalog jump, like in Buy and Build.
         */
        public static bool IsEditTownGrid(ItemGrid itemGrid)
        {
            if (itemGrid == null ||
                itemGrid.ID != EditTownGridID)
            {
                return false;
            }

            WindowBase parent =
                itemGrid.Parent;

            while (parent != null)
            {
                if (parent.ID == EditTownCatalogWindowID)
                {
                    return true;
                }

                parent =
                    parent.Parent;
            }

            return false;
        }

        public static void Attach(ItemGrid itemGrid)
        {
            if (itemGrid == null)
            {
                return;
            }

            if (object.ReferenceEquals(sGrid, itemGrid))
            {
                return;
            }

            Detach();

            sGrid = itemGrid;
            sGrid.ItemRowsChanged -=
                OnGridChanged;

            sGrid.ItemRowsChanged +=
                OnGridChanged;

            sGrid.VisibleSizeChanged -=
                OnGridChanged;

            sGrid.VisibleSizeChanged +=
                OnGridChanged;

            sGrid.Detach -=
                OnGridDetach;

            sGrid.Detach +=
                OnGridDetach;
        }

        private static void OnGridChanged()
        {
            ApplySpacer();
        }

        private static void OnGridDetach(
            WindowBase sender,
            UIEventArgs eventArgs)
        {
            Detach();
        }

        private static void Detach()
        {
            if (sGrid != null)
            {
                sGrid.ItemRowsChanged -=
                    OnGridChanged;

                sGrid.VisibleSizeChanged -=
                    OnGridChanged;

                sGrid.Detach -=
                    OnGridDetach;
            }

            sGrid = null;
            sSpacerCell = null;
            sSpacerRow = -1;
        }

        private static Grid GetNativeGrid(
            ItemGrid itemGrid)
        {
            if (itemGrid == null ||
                NativeGridField == null)
            {
                return null;
            }

            return
                NativeGridField.GetValue(
                    itemGrid
                ) as Grid;
        }

        private static WindowBase CreateSpacerCell()
        {
            /*
             * Edit Town cells use EA's BuildCatalogItem layout. It is only
             * used here as a harmless native Grid cell container, resized to
             * 0x0 and disabled.
             */
            ResourceKey key =
                ResourceKey.CreateUILayoutKey(
                    "BuildCatalogItem",
                    0U
                );

            Layout layout =
                UIManager.LoadLayout(
                    key
                );

            if (layout == null)
            {
                return null;
            }

            WindowBase spacer =
                layout.GetWindowByExportID(
                    1
                );

            if (spacer == null)
            {
                return null;
            }

            spacer.Area =
                new Rect(
                    0f,
                    0f,
                    0f,
                    0f
                );

            spacer.Enabled = false;
            spacer.Visible = true;
            spacer.DisposeOnDetach = true;

            return spacer;
        }

        private static void ApplySpacer()
        {
            if (sGrid == null)
            {
                return;
            }

            Grid nativeGrid =
                GetNativeGrid(
                    sGrid
                );

            if (nativeGrid == null)
            {
                return;
            }

            int realRows =
                (int)sGrid.ItemRows;

            if (realRows < 0)
            {
                realRows = 0;
            }

            /*
             * Only needed when the window shows 2 rows of which the second
             * one is cut by the bottom of the frame.
             */
            bool useSpacer =
                sGrid.VisibleRows >= 2U &&
                !sGrid.HasTempItem &&
                realRows > 0;

            int oldSpacerRow =
                sSpacerRow;

            WindowBase spacer =
                sSpacerCell;

            /*
             * If EA replaced the previous spacer cell with a real catalog
             * item while populating the grid, never touch that real item.
             *
             * Drop the stale spacer reference and create a new spacer at
             * the new end of the catalog.
             */
            if (oldSpacerRow >= 0 &&
                oldSpacerRow < nativeGrid.RowCount &&
                spacer != null &&
                !object.ReferenceEquals(
                    nativeGrid.GetCellWindow(
                        0,
                        oldSpacerRow
                    ),
                    spacer
                ))
            {
                spacer = null;
                sSpacerCell = null;
            }

            /*
             * Remove the old spacer only if the cell still contains
             * the exact spacer window created by Better Build.
             * This prevents holes in the catalog.
             */
            if (oldSpacerRow >= 0 &&
                oldSpacerRow < nativeGrid.RowCount &&
                oldSpacerRow != realRows &&
                spacer != null &&
                object.ReferenceEquals(
                    nativeGrid.GetCellWindow(
                        0,
                        oldSpacerRow
                    ),
                    spacer
                ))
            {
                nativeGrid.ClearCell(
                    0,
                    oldSpacerRow
                );
            }

            if (useSpacer)
            {
                if (spacer == null)
                {
                    spacer =
                        CreateSpacerCell();

                    sSpacerCell =
                        spacer;
                }

                if (spacer == null)
                {
                    return;
                }

                nativeGrid.RowCount =
                    realRows + 1;

                nativeGrid.SetRowHeight(
                    realRows,
                    SpacerHeight
                );

                nativeGrid.SetCellWindow(
                    0,
                    realRows,
                    spacer,
                    false
                );

                sSpacerRow =
                    realRows;
            }
            else
            {
                if (oldSpacerRow >= 0 &&
                    oldSpacerRow < nativeGrid.RowCount &&
                    spacer != null &&
                    object.ReferenceEquals(
                        nativeGrid.GetCellWindow(
                            0,
                            oldSpacerRow
                        ),
                        spacer
                    ))
                {
                    nativeGrid.ClearCell(
                        0,
                        oldSpacerRow
                    );
                }

                if (nativeGrid.RowCount !=
                    realRows)
                {
                    nativeGrid.RowCount =
                        realRows;
                }

                sSpacerRow =
                    -1;
            }

            nativeGrid.Refresh();

            RefreshScrollbar(
                sGrid,
                nativeGrid
            );
        }

        private static void RefreshScrollbar(
            ItemGrid itemGrid,
            Grid nativeGrid)
        {
            int visibleRange = 0;
            int upperBound = 0;
            uint increment = 0U;

            nativeGrid.GetScrollMetrics(
                false,
                ref visibleRange,
                ref upperBound,
                ref increment
            );

            Scrollbar scrollbar =
                itemGrid.VScrollbar;

            if (scrollbar == null)
            {
                return;
            }

            scrollbar.UpperBoundValue =
                upperBound;

            scrollbar.VisibleRange =
                visibleRange;

            scrollbar.ArrowDelta =
                (int)increment;

            scrollbar.Visible =
                upperBound >
                visibleRange;
        }
    }
}