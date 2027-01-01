// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - Buy catalog bottom spacer
     *
     * Targets:
     * - Sort by Room
     * - Sort by Function
     * - Collections
     * - Normal + Extended
     *
     * Principle:
     * the native grid ignores an empty row when calculating scroll range.
     * Add one real invisible cell in a spacer row of the measured missing height (at most 51 px) after the last
     * actual catalog row.
     *
     * No Task, timer, or polling.
     * No diagnostic notifications.
     */
    public static class BuyCatalogBottomSpacer
    {
        /*
         * The spacer exists because the catalog viewport was shorter than
         * the rows the grid believes it shows: the last row was cut off, so
         * an extra row was needed to scroll it fully into view.
         *
         * Its height is now measured instead of fixed:
         *
         *   missing = (rows * rowHeight + GridPaddingSum) - viewport height
         *
         * - 1.5-row layout (126 px viewport): 162 + 15 - 126 = 51 px, the
         *   value that used to be hard-coded.
         * - 2-full-row layout (rows of 78 px, 160 px viewport): 156 + 6 - 160
         *   = 2 px, the same 2 px as with the old 81 px rows: no blank band at the
         *   end of the catalog.
         *
         * GridPaddingSum = GridClipPadding top (5) + bottom (1) of the
         * ItemGrid in Buy/BuildExpandableCatalogGrid.
         */
        private static float MaxSpacerHeight { get { return UIScale.Px(51f); } }
        private static float GridPaddingSum { get { return UIScale.Px(6f); } }
        private static float MinSpacerHeight { get { return UIScale.Px(2f); } }

        // Height last applied per CatalogTarget (Room, Function, Collection).
        private static readonly float[] sAppliedSpacerHeight =
            new float[3];

        private static float ComputeSpacerHeight(
            ItemGrid itemGrid,
            Grid nativeGrid)
        {
            try
            {
                float rowHeight =
                    nativeGrid.DefaultRowHeight;

                float viewport =
                    itemGrid.PhysicalArea.Height;

                if (rowHeight <= 0f ||
                    viewport <= 0f)
                {
                    return MaxSpacerHeight;
                }

                float missing =
                    (float)itemGrid.VisibleRows * rowHeight +
                    GridPaddingSum -
                    viewport;

                if (missing > MaxSpacerHeight)
                {
                    return MaxSpacerHeight;
                }

                return missing < MinSpacerHeight
                    ? 0f
                    : missing;
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error(
                    "BuyCatalogBottomSpacer.ComputeSpacerHeight",
                    exception
                );

                return MaxSpacerHeight;
            }
        }

        private enum CatalogTarget
        {
            Room,
            Function,
            Collection
        }

        private static readonly BindingFlags Flags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static BuyController sController;

        private static ExpandableCatalogGrid sRoomExpandable;
        private static ExpandableCatalogGrid sFunctionExpandable;
        private static ExpandableCatalogGrid sCollectionExpandable;

        private static ItemGrid sRoomGrid;
        private static ItemGrid sFunctionGrid;
        private static ItemGrid sCollectionGrid;

        private static WindowBase sRoomSpacerCell;
        private static WindowBase sFunctionSpacerCell;
        private static WindowBase sCollectionSpacerCell;

        private static int sRoomSpacerRow = -1;
        private static int sFunctionSpacerRow = -1;
        private static int sCollectionSpacerRow = -1;

        public static void Attach(BuyController controller)
        {
            if (controller == null)
            {
                return;
            }

            if (object.ReferenceEquals(sController, controller))
            {
                RefreshReferences(controller);
                ApplyAll();
                return;
            }

            Detach();

            sController = controller;

            RefreshReferences(controller);

            sController.Detach -= OnControllerDetach;
            sController.Detach += OnControllerDetach;

            ApplyAll();
        }

        private static void RefreshReferences(
            BuyController controller)
        {
            ExpandableCatalogGrid newRoom =
                GetExpandableGrid(
                    controller,
                    "mGridSortByRoom"
                );

            ItemGrid newRoomGrid =
                newRoom != null
                    ? newRoom.Grid
                    : null;

            ExpandableCatalogGrid newFunction =
                GetExpandableGrid(
                    controller,
                    "mGridSortByFunction"
                );

            ItemGrid newFunctionGrid =
                newFunction != null
                    ? newFunction.Grid
                    : null;

            ExpandableCatalogGrid newCollection =
                GetExpandableGrid(
                    controller,
                    "mGridCollection"
                );

            ItemGrid newCollectionGrid =
                newCollection != null
                    ? newCollection.Grid
                    : null;

            if (!object.ReferenceEquals(
                    sRoomExpandable,
                    newRoom) ||
                !object.ReferenceEquals(
                    sRoomGrid,
                    newRoomGrid))
            {
                UnbindExpandable(
                    sRoomExpandable,
                    sRoomGrid
                );

                sRoomExpandable =
                    newRoom;

                sRoomGrid =
                    newRoomGrid;

                BindExpandable(
                    sRoomExpandable,
                    sRoomGrid
                );
            }

            if (!object.ReferenceEquals(
                    sFunctionExpandable,
                    newFunction) ||
                !object.ReferenceEquals(
                    sFunctionGrid,
                    newFunctionGrid))
            {
                UnbindExpandable(
                    sFunctionExpandable,
                    sFunctionGrid
                );

                sFunctionExpandable =
                    newFunction;

                sFunctionGrid =
                    newFunctionGrid;

                BindExpandable(
                    sFunctionExpandable,
                    sFunctionGrid
                );
            }

            if (!object.ReferenceEquals(
                    sCollectionExpandable,
                    newCollection) ||
                !object.ReferenceEquals(
                    sCollectionGrid,
                    newCollectionGrid))
            {
                UnbindExpandable(
                    sCollectionExpandable,
                    sCollectionGrid
                );

                sCollectionExpandable =
                    newCollection;

                sCollectionGrid =
                    newCollectionGrid;

                BindExpandable(
                    sCollectionExpandable,
                    sCollectionGrid
                );
            }
        }

        private static ExpandableCatalogGrid GetExpandableGrid(
            BuyController controller,
            string fieldName)
        {
            FieldInfo field =
                BetterBuildReflection.BuyField(fieldName);

            if (field == null)
            {
                return null;
            }

            return field.GetValue(controller)
                as ExpandableCatalogGrid;
        }

        private static void BindExpandable(
            ExpandableCatalogGrid expandable,
            ItemGrid grid)
        {
            if (expandable != null)
            {
                expandable.ExpandChanged -=
                    OnExpandableChanged;

                expandable.ExpandChanged +=
                    OnExpandableChanged;
            }

            BindGrid(grid);
        }

        private static void UnbindExpandable(
            ExpandableCatalogGrid expandable,
            ItemGrid grid)
        {
            if (expandable != null)
            {
                expandable.ExpandChanged -=
                    OnExpandableChanged;
            }

            UnbindGrid(grid);
        }

        private static void BindGrid(
            ItemGrid grid)
        {
            if (grid == null)
            {
                return;
            }

            grid.ItemRowsChanged -=
                OnGridChanged;

            grid.ItemRowsChanged +=
                OnGridChanged;

            grid.VisibleSizeChanged -=
                OnGridChanged;

            grid.VisibleSizeChanged +=
                OnGridChanged;
        }

        private static void UnbindGrid(
            ItemGrid grid)
        {
            if (grid == null)
            {
                return;
            }

            grid.ItemRowsChanged -=
                OnGridChanged;

            grid.VisibleSizeChanged -=
                OnGridChanged;
        }

        /*
         * In Buy mode EA adds catalog items one by one, and ItemRowsChanged
         * fires for every single item. Applying the spacer each time meant,
         * for a 1000-item catalog, 3000 native Grid refreshes plus one
         * layout load per new row.
         *
         * The event now only marks the spacer as dirty; one short delayed
         * task applies it once for the whole burst of items.
         */
        private const float ApplyDelayMs = 150f;

        private static bool sApplyScheduled;

        private static void OnGridChanged()
        {
            if (sApplyScheduled)
            {
                return;
            }

            sApplyScheduled = true;

            try
            {
                Simulator.AddObject(
                    new Sims3.Gameplay.OneShotFunctionTask(
                        new Sims3.Gameplay.Function(ApplyScheduled),
                        StopWatch.TickStyles.Milliseconds,
                        ApplyDelayMs
                    )
                );
            }
            catch (System.Exception exception)
            {
                sApplyScheduled = false;

                BetterBuildLog.Error(
                    "BuyCatalogBottomSpacer.OnGridChanged",
                    exception
                );

                ApplyAll();
            }
        }

        private static void ApplyScheduled()
        {
            sApplyScheduled = false;

            try
            {
                // Grids are null after Detach: ApplyAll then does nothing.
                ApplyAll();
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error(
                    "BuyCatalogBottomSpacer.ApplyScheduled",
                    exception
                );
            }
        }

        private static void OnExpandableChanged()
        {
            ApplyAll();
        }

        private static void OnControllerDetach(
            WindowBase sender,
            UIEventArgs eventArgs)
        {
            Detach();
        }

        private static void Detach()
        {
            // Buy grids are going away: forget which grid was a Buy grid.
            CatalogItemHD.InvalidateTargetCache();

            UnbindExpandable(
                sRoomExpandable,
                sRoomGrid
            );

            UnbindExpandable(
                sFunctionExpandable,
                sFunctionGrid
            );

            UnbindExpandable(
                sCollectionExpandable,
                sCollectionGrid
            );

            if (sController != null)
            {
                sController.Detach -=
                    OnControllerDetach;
            }

            sRoomGrid = null;
            sFunctionGrid = null;
            sCollectionGrid = null;

            sRoomExpandable = null;
            sFunctionExpandable = null;
            sCollectionExpandable = null;

            sRoomSpacerCell = null;
            sFunctionSpacerCell = null;
            sCollectionSpacerCell = null;

            sRoomSpacerRow = -1;
            sFunctionSpacerRow = -1;
            sCollectionSpacerRow = -1;

            sController = null;
        }

        private static FieldInfo sNativeGridField;
        private static bool sNativeGridFieldResolved;

        private static Grid GetNativeGrid(
            ItemGrid itemGrid)
        {
            if (itemGrid == null)
            {
                return null;
            }

            // Looked up once, not on every call.
            if (!sNativeGridFieldResolved)
            {
                sNativeGridField =
                    typeof(ItemGrid).GetField(
                        "mGrid",
                        Flags
                    );

                sNativeGridFieldResolved = true;
            }

            if (sNativeGridField == null)
            {
                return null;
            }

            return sNativeGridField.GetValue(itemGrid)
                as Grid;
        }

        private static WindowBase CreateSpacerCell()
        {
            ResourceKey key =
                ResourceKey.CreateUILayoutKey(
                    "BuyCatalogItem",
                    0U
                );

            Layout layout =
                UIManager.LoadLayout(key);

            if (layout == null)
            {
                return null;
            }

            WindowBase spacer =
                layout.GetWindowByExportID(1);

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

        private static void ApplyAll()
        {
            ApplySpacer(
                sRoomGrid,
                sRoomExpandable,
                CatalogTarget.Room
            );

            ApplySpacer(
                sFunctionGrid,
                sFunctionExpandable,
                CatalogTarget.Function
            );

            ApplySpacer(
                sCollectionGrid,
                sCollectionExpandable,
                CatalogTarget.Collection
            );
        }

        private static WindowBase GetSpacerCell(
            CatalogTarget target)
        {
            if (target == CatalogTarget.Room)
            {
                return sRoomSpacerCell;
            }

            if (target == CatalogTarget.Function)
            {
                return sFunctionSpacerCell;
            }

            return sCollectionSpacerCell;
        }

        private static void SetSpacerCell(
            CatalogTarget target,
            WindowBase spacer)
        {
            if (target == CatalogTarget.Room)
            {
                sRoomSpacerCell = spacer;
            }
            else if (target == CatalogTarget.Function)
            {
                sFunctionSpacerCell = spacer;
            }
            else
            {
                sCollectionSpacerCell = spacer;
            }
        }

        private static int GetSpacerRow(
            CatalogTarget target)
        {
            if (target == CatalogTarget.Room)
            {
                return sRoomSpacerRow;
            }

            if (target == CatalogTarget.Function)
            {
                return sFunctionSpacerRow;
            }

            return sCollectionSpacerRow;
        }

        private static void SetSpacerRow(
            CatalogTarget target,
            int row)
        {
            if (target == CatalogTarget.Room)
            {
                sRoomSpacerRow = row;
            }
            else if (target == CatalogTarget.Function)
            {
                sFunctionSpacerRow = row;
            }
            else
            {
                sCollectionSpacerRow = row;
            }
        }

        private static void ApplySpacer(
            ItemGrid itemGrid,
            ExpandableCatalogGrid expandable,
            CatalogTarget target)
        {
            if (itemGrid == null ||
                expandable == null)
            {
                return;
            }

            Grid nativeGrid =
                GetNativeGrid(itemGrid);

            if (nativeGrid == null)
            {
                return;
            }

            int realRows =
                (int)itemGrid.ItemRows;

            if (realRows < 0)
            {
                realRows = 0;
            }

            /*
             * Use the same spacer rule for:
             * Normal / Extended / Collections.
             */
            float spacerHeight =
                ComputeSpacerHeight(
                    itemGrid,
                    nativeGrid
                );

            bool useSpacer =
                itemGrid.VisibleRows >= 2U &&
                !itemGrid.HasTempItem &&
                realRows > 0 &&
                spacerHeight > 0f;

            int oldSpacerRow =
                GetSpacerRow(target);

            WindowBase spacer =
                GetSpacerCell(target);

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
                SetSpacerCell(
                    target,
                    null
                );
            }

            /*
             * Two-full-row layout: the viewport already shows complete rows,
             * no spacer is wanted and none of ours is installed. Leave the
             * grid exactly as EA manages it.
             */
            if (spacerHeight <= 0f &&
                spacer == null &&
                oldSpacerRow < 0)
            {
                return;
            }

            /*
             * Already correct: do not rewrite the Grid and do not Refresh().
             * Only the scrollbar metrics are refreshed in case the viewport
             * changed (same rule as BuildCatalogBottomSpacer).
             */
            if (useSpacer &&
                spacer != null &&
                oldSpacerRow == realRows &&
                System.Math.Abs(
                    sAppliedSpacerHeight[(int)target] -
                    spacerHeight) < 0.5f &&
                nativeGrid.RowCount == realRows + 1 &&
                object.ReferenceEquals(
                    nativeGrid.GetCellWindow(
                        0,
                        realRows
                    ),
                    spacer
                ))
            {
                RefreshScrollbar(
                    itemGrid,
                    nativeGrid
                );

                return;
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

                    SetSpacerCell(
                        target,
                        spacer
                    );
                }

                if (spacer == null)
                {
                    return;
                }

                nativeGrid.RowCount =
                    realRows + 1;

                nativeGrid.SetRowHeight(
                    realRows,
                    spacerHeight
                );

                sAppliedSpacerHeight[(int)target] =
                    spacerHeight;

                nativeGrid.SetCellWindow(
                    0,
                    realRows,
                    spacer,
                    false
                );

                SetSpacerRow(
                    target,
                    realRows
                );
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

                if (nativeGrid.RowCount != realRows)
                {
                    nativeGrid.RowCount =
                        realRows;
                }

                SetSpacerRow(
                    target,
                    -1
                );
            }

            nativeGrid.Refresh();

            RefreshScrollbar(
                itemGrid,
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
                upperBound > visibleRange;
        }
    }
}