// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - BuildController hook
     *
     * FULL-WIDTH PERFORMANCE FIX + optimized Build bottom spacer.
     *
     * No Task.
     * No timer.
     * No polling.
     */
    [TypePatch(typeof(BuildController))]
    public class BuildControllerPatch
    {
        private static readonly BindingFlags Flags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static readonly FieldInfo ForceResizeField =
            typeof(BuildController).GetField(
                "mbForceResizeCatalogGrid",
                Flags
            );

        private static readonly FieldInfo CatalogNeedsRefreshField =
            typeof(BuildController).GetField(
                "mCatalogNeedsARefresh",
                Flags
            );

        private static readonly MethodInfo RebuildCatalogMethod =
            typeof(BuildController).GetMethod(
                "RebuildCatalog",
                Flags,
                null,
                System.Type.EmptyTypes,
                null
            );

        /*
         * ItemGrid internals used for the no-repopulate column fix.
         *
         * The public VisibleColumns setter calls RepopulateGrid() when the
         * value changes. On very large Build catalogs that is the expensive
         * path we want to avoid.
         *
         * Build clears the ItemGrid before ResizeCatalogGrid() and populates it
         * immediately afterward, so while ItemRows == 0 we can safely prepare
         * the empty native grid directly.
         */
        private static readonly FieldInfo VisibleColsField =
            typeof(ItemGrid).GetField(
                "mVisibleCols",
                Flags
            );

        private static readonly FieldInfo NativeGridField =
            typeof(ItemGrid).GetField(
                "mGrid",
                Flags
            );

        private static readonly MethodInfo UpdateGridSizeMethod =
            typeof(ItemGrid).GetMethod(
                "UpdateGridSize",
                Flags,
                null,
                System.Type.EmptyTypes,
                null
            );

        private static readonly MethodInfo UpdateScrollbarMethod =
            typeof(ItemGrid).GetMethod(
                "UpdateScrollbar",
                Flags,
                null,
                System.Type.EmptyTypes,
                null
            );

        /*
         * EA's Build filter normally swaps the star icon after filters change.
         *
         * Better Build preserves the important native behavior:
         * - mark catalog dirty
         * - rebuild catalog
         *
         * but skips EA's old star-icon replacement.
         */
        private void CatalogProductFilterChanged()
        {
            BuildController self =
                (BuildController)(object)this;

            if (CatalogNeedsRefreshField != null)
            {
                CatalogNeedsRefreshField.SetValue(
                    self,
                    true
                );
            }

            if (RebuildCatalogMethod != null)
            {
                RebuildCatalogMethod.Invoke(
                    self,
                    null
                );
            }
        }

        private static void SetVisibleColumnsWithoutRepopulate(
            ItemGrid catalogGrid,
            uint columns)
        {
            if (catalogGrid == null ||
                columns < 1U)
            {
                return;
            }

            /*
             * IMPORTANT SAFETY RULE:
             * only touch the native layout while the catalog is EMPTY.
             *
             * PopulateCatalogGrid() clears ItemGrid before calling
             * ResizeCatalogGrid(), so this is the safe window.
             *
             * If a later UI resize happens while items are already present,
             * leave the existing column layout alone.
             */
            if (catalogGrid.ItemRows != 0U)
            {
                return;
            }

            if (VisibleColsField == null ||
                NativeGridField == null)
            {
                return;
            }

            uint currentColumns =
                (uint)VisibleColsField.GetValue(
                    catalogGrid
                );

            if (currentColumns == columns)
            {
                return;
            }

            Grid nativeGrid =
                NativeGridField.GetValue(
                    catalogGrid
                ) as Grid;

            if (nativeGrid == null)
            {
                return;
            }

            /*
             * Mirror the lightweight state that VisibleColumns ultimately
             * needs, but deliberately skip RepopulateGrid() and the
             * VisibleSizeChanged event.
             *
             * The grid is empty here, so there are no cells to rearrange.
             */
            VisibleColsField.SetValue(
                catalogGrid,
                columns
            );

            nativeGrid.ColumnCount =
                (int)columns;

            if (UpdateGridSizeMethod != null)
            {
                UpdateGridSizeMethod.Invoke(
                    catalogGrid,
                    null
                );
            }

            if (UpdateScrollbarMethod != null)
            {
                UpdateScrollbarMethod.Invoke(
                    catalogGrid,
                    null
                );
            }
        }

        /*
         * Breathing room (pixels) kept between the last column and the
         * scrollbar after trimming. Raise it for more space, lower it
         * (0 = tiles touch the scrollbar) for less.
         */
        // Measured in game: 7 px on the left, 12 px on the right with 14.
        // 9 gives about 7 px on the right, matching the left side.
        private static float TrimRightMargin { get { return UIScale.Px(9f); } }
        private static float TrimSlack { get { return UIScale.Px(5f); } }

        // Distance from the right edge of the screen to where the cells must
        // stop: the button strip starts about 29 px from the edge, plus 8 px.
        private static float StripReserve { get { return UIScale.Px(37f); } }

        // ----------------------------------------------------------------
        // Description panel: same correction as BuyControllerPatch. EA puts
        // it 5 px above the ORIGINAL top of the bar; with the raised catalog
        // box it must be lifted by how far the box rises above the bar.
        // ----------------------------------------------------------------
        private static float RaisedCatalogLift { get { return UIScale.Px(32f); } }

        private static readonly FieldInfo PreviewControllerField =
            typeof(BuildController).GetField("mCatalogPreviewController", Flags);

        private static readonly FieldInfo PreviewExpandableField =
            typeof(BuildController).GetField("mCurrExpandableCatalogGrid", Flags);

        private static readonly FieldInfo PreviewReshowField =
            typeof(BuildController).GetField("mCatalogPreviewPanelReshowWin", Flags);

        private static readonly FieldInfo PreviewReshowAreaField =
            typeof(BuildController).GetField("mOriginalCatalogPreviewPanelReshowWinArea", Flags);

        private static PropertyInfo sPreviewOffsetProperty;

        public void UpdateCatalogPreviewHeight()
        {
            BuildController self =
                (BuildController)(object)this;

            try
            {
                if (PreviewControllerField == null)
                {
                    return;
                }

                object preview =
                    PreviewControllerField.GetValue(self);

                if (preview == null)
                {
                    return;
                }

                float lift = 0f;

                if (PreviewExpandableField != null)
                {
                    ExpandableCatalogGrid expandable =
                        PreviewExpandableField.GetValue(self)
                        as ExpandableCatalogGrid;

                    if (expandable != null)
                    {
                        lift = expandable.ExtraHeight;

                        // EA's grids start at 0..13 px; a raised one starts
                        // well above the top of its panel.
                        if (expandable.Area.TopLeft.y < -UIScale.Px(15f))
                        {
                            lift += RaisedCatalogLift;
                        }
                    }
                }

                if (sPreviewOffsetProperty == null)
                {
                    sPreviewOffsetProperty =
                        preview.GetType().GetProperty("Offset", Flags);
                }

                if (sPreviewOffsetProperty != null)
                {
                    sPreviewOffsetProperty.SetValue(
                        preview,
                        new Vector2(0f, 0f - lift),
                        null
                    );
                }

                if (PreviewReshowField != null &&
                    PreviewReshowAreaField != null)
                {
                    WindowBase reshow =
                        PreviewReshowField.GetValue(self)
                        as WindowBase;

                    if (reshow != null)
                    {
                        Rect original =
                            (Rect)PreviewReshowAreaField.GetValue(self);

                        reshow.Area =
                            new Rect(
                                original.TopLeft.x,
                                original.TopLeft.y - lift,
                                original.BottomRight.x,
                                original.BottomRight.y - lift
                            );
                    }
                }
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error(
                    "Build: UpdateCatalogPreviewHeight",
                    exception
                );
            }
        }

        public void ResizeCatalogGrid(
            ItemGrid catalogGrid,
            int numItems,
            Window currentCatalogWindow,
            Window middlePuckWindow)
        {
            BuildController self =
                (BuildController)(object)this;

            // The toolbar's style, if no tick of the screen brought it yet (never throws).
            BetterBuildToolbar.Up(self);

            // Red pause border above the catalog (never throws).
            PauseBorderOverlay.Sync(self);

            // Used by CatalogItemHD to decide if HD thumbnails are affordable.
            CatalogItemHD.BuildItemCount = numItems;

            /*
             * Preserve EA's field lifecycle.
             * Better Build handles the actual width before EA calculates
             * VisibleColumns, so we do not need to force a second resize.
             */
            if (ForceResizeField != null)
            {
                ForceResizeField.SetValue(
                    self,
                    false
                );
            }

            /*
             * =====================================================
             * BETTER BUILD PERFORMANCE FIX
             * =====================================================
             *
             * IMPORTANT:
             *
             * Expand BOTH the catalog window and ItemGrid BEFORE
             * EA's native ResizeCatalogGrid().
             *
             * EA will then calculate VisibleColumns ONCE using the
             * final Better Build width.
             *
             * We never assign VisibleColumns after EA has populated
             * the catalog, which avoids the huge Paints/Floors lag.
             */
            // Raised-catalog layout: the grid box starts above its panel.
            bool raisedCatalog = false;

            for (WindowBase probe = catalogGrid;
                 probe != null;
                 probe = probe.Parent)
            {
                if (probe is ExpandableCatalogGrid)
                {
                    raisedCatalog =
                        probe.Area.TopLeft.y < -UIScale.Px(15f);

                    // Tiny UI Fix: its copy of the scrollbar on the middle of the strip.
                    TinyUIScrollbar.Follow(probe);

                    break;
                }
            }

            SceneMgrWindow sceneWindow =
                UIManager.GetSceneWindow();

            if (sceneWindow != null &&
                currentCatalogWindow != null &&
                catalogGrid != null)
            {
                /*
                 * 1) Extend the BLUE catalog window to the screen edge.
                 */
                Vector2 windowRightEdge =
                    currentCatalogWindow.WindowToScreen(
                        new Vector2(
                            currentCatalogWindow.Area.Width,
                            0f
                        )
                    );

                // Raised-catalog layout: run a little past the screen edge
                // so the right end of the bar is never visible (and do not
                // trim it back afterwards).
                float windowRemainingWidth =
                    sceneWindow.Area.Width +
                    (raisedCatalog
                        ? BuyControllerPatch.ScreenEdgeOvershoot
                        : 0f) -
                    windowRightEdge.x;

                if (windowRemainingWidth > 0f)
                {
                    Rect windowArea =
                        currentCatalogWindow.Area;

                    windowArea.Width +=
                        windowRemainingWidth;

                    currentCatalogWindow.Area =
                        windowArea;
                }

                /*
                 * 2) Extend the ItemGrid independently.
                 *
                 * The grid starts shorter than its parent window, so adding
                 * the same delta to both preserves the original empty gap.
                 *
                 * Target the inside-right edge of the now-expanded catalog
                 * window instead. Leave a tiny 4px border for the frame.
                 */
                Vector2 desiredGridRightEdge =
                    currentCatalogWindow.WindowToScreen(
                        new Vector2(
                            currentCatalogWindow.Area.Width - UIScale.Px(4f),
                            0f
                        )
                    );

                Vector2 gridRightEdge =
                    catalogGrid.WindowToScreen(
                        new Vector2(
                            catalogGrid.Area.Width,
                            0f
                        )
                    );

                float gridRemainingWidth =
                    desiredGridRightEdge.x -
                    gridRightEdge.x;

                if (gridRemainingWidth > 0f)
                {
                    Rect gridArea =
                        catalogGrid.Area;

                    gridArea.Width +=
                        gridRemainingWidth;

                    catalogGrid.Area =
                        gridArea;
                }
            }

            /*
             * Let EA finish the resize and calculate VisibleColumns
             * exactly once from the already-expanded Better Build grid.
             *
             * forceResize = false is intentional:
             * the grid is already at our desired maximum width, so EA
             * must not shrink it back down based on the number of items.
             */
            /*
             * Raised layout, catalog already filled and already running to
             * the screen edge: this is EA's second call, at the end of the
             * population. Its resize would snap the window back and count
             * fewer columns than Better Build set up, which re-lays out the
             * whole catalog. Nothing has to change: skip it.
             */
            bool alreadySized = false;

            if (raisedCatalog &&
                sceneWindow != null &&
                catalogGrid != null &&
                currentCatalogWindow != null &&
                catalogGrid.ItemRows != 0U)
            {
                float sizedEdge =
                    currentCatalogWindow.WindowToScreen(
                        new Vector2(
                            currentCatalogWindow.Area.Width,
                            0f
                        )
                    ).x;

                alreadySized =
                    System.Math.Abs(
                        sizedEdge -
                        (sceneWindow.Area.Width +
                         BuyControllerPatch.ScreenEdgeOvershoot)) < 1.5f;
            }

            if (!alreadySized)
            {
                // EA counts the columns from the cell padding: give it the
                // layout's own value, the even spacing is re-applied below.
                if (catalogGrid != null)
                {
                    CatalogSpacing.Reset(catalogGrid);
                }

                BuildController.ResizeCatalogGrid(
                    catalogGrid,
                    numItems,
                    currentCatalogWindow,
                    middlePuckWindow,
                    false
                );
            }

            /*
             * =====================================================
             * FULL-WIDTH COLUMN FIX WITHOUT REPOPULATE
             * =====================================================
             *
             * EA has now completed its own resize.
             *
             * Better Build wants the empty ItemGrid to use all available
             * horizontal space. Calculate the same full-width column count
             * we used in the old version, but DO NOT assign the public
             * VisibleColumns property.
             *
             * Instead, prepare the empty native grid directly so the
             * subsequent BeginPopulating() fills the correct number of
             * columns from the start.
             */
            if (catalogGrid != null &&
                catalogGrid.ItemRows == 0U)
            {
                float paddingWidth =
                    catalogGrid.CellPadding.Width +
                    catalogGrid.CellPadding.TopLeft.x * 2f;

                float cellPitch =
                    paddingWidth +
                    catalogGrid.CellArea.x;

                float usableWidth =
                    catalogGrid.Area.Width -
                    UIScale.Px(16f);

                usableWidth -=
                    catalogGrid.GridPadding.TopLeft.x +
                    catalogGrid.GridPadding.BottomRight.x;

                if (cellPitch > 0f &&
                    usableWidth > 0f)
                {
                    uint columns =
                        (uint)(
                            (usableWidth - catalogGrid.CellArea.x) /
                            cellPitch +
                            1f
                        );

                    if (columns < 2U)
                    {
                        columns = 2U;
                    }

                    SetVisibleColumnsWithoutRepopulate(
                        catalogGrid,
                        columns
                    );
                }
            }

            /*
             * Raised-catalog layout: nothing is trimmed. EA's resize above
             * snapped the window back to a whole number of columns, so run
             * it to the screen edge again (and a little past it: the right
             * end of the bar is then never visible). The grid gets the same
             * extra width, as in the trim below.
             */
            if (raisedCatalog &&
                sceneWindow != null &&
                catalogGrid != null &&
                currentCatalogWindow != null)
            {
                float rightEdge =
                    currentCatalogWindow.WindowToScreen(
                        new Vector2(
                            currentCatalogWindow.Area.Width,
                            0f
                        )
                    ).x;

                float extend =
                    sceneWindow.Area.Width +
                    BuyControllerPatch.ScreenEdgeOvershoot -
                    rightEdge;

                if (extend > 0.5f)
                {
                    Rect extendWindowArea =
                        currentCatalogWindow.Area;

                    extendWindowArea.Width += extend;

                    currentCatalogWindow.Area =
                        extendWindowArea;

                    Rect extendGridArea =
                        catalogGrid.Area;

                    extendGridArea.Width += extend;

                    catalogGrid.Area =
                        extendGridArea;
                }
            }

            /*
             * Raised layout: columns and spacing are measured ON SCREEN, from
             * where the first cell starts to where the button strip begins.
             * (The grid's own Area is not reliable here: it is anchored to a
             * window that was just resized.)
             */
            if (raisedCatalog &&
                sceneWindow != null &&
                catalogGrid != null &&
                catalogGrid.VisibleColumns > 0U)
            {
                float pitch =
                    CatalogSpacing.BasePitch(catalogGrid);

                float cellsLeft =
                    catalogGrid.WindowToScreen(
                        new Vector2(0f, 0f)).x +
                    catalogGrid.GridPadding.TopLeft.x -
                    CatalogSpacing.CurrentShift(catalogGrid);

                float usable =
                    sceneWindow.Area.Width -
                    StripReserve -
                    cellsLeft;

                uint columns =
                    catalogGrid.VisibleColumns;

                // One more column when it really fits, only while the grid
                // is still empty (nothing to re-lay out).
                if (pitch > 0f &&
                    catalogGrid.ItemRows == 0U)
                {
                    float withOneMore =
                        (float)columns * pitch +
                        catalogGrid.CellArea.x;

                    if (withOneMore <= usable)
                    {
                        SetVisibleColumnsWithoutRepopulate(
                            catalogGrid,
                            columns + 1U
                        );

                        columns =
                            catalogGrid.VisibleColumns;
                    }
                }

                float used =
                    (float)(columns - 1U) * pitch +
                    catalogGrid.CellArea.x;

                CatalogSpacing.Spread(
                    catalogGrid,
                    usable - used,
                    columns
                );
            }

            /*
             * =====================================================
             * TRIM THE UNUSED STRIP ON THE RIGHT
             * =====================================================
             *
             * The window and grid were stretched to the screen edge, but
             * only a whole number of columns fits. The leftover (up to one
             * cell wide) showed as an empty strip before the scrollbar.
             * Shrink the grid and its window by exactly that leftover so
             * the last column sits against the scrollbar, like Buy mode.
             *
             * Original (non-raised) layout only.
             *
             * Runs on every resize (also the one after population), using
             * the column count the grid currently has, so it stays stable.
             */
            if (!raisedCatalog &&
                catalogGrid != null &&
                currentCatalogWindow != null &&
                catalogGrid.VisibleColumns > 0U)
            {
                float trimPadding =
                    catalogGrid.CellPadding.Width +
                    catalogGrid.CellPadding.TopLeft.x * 2f;

                float trimPitch =
                    trimPadding +
                    catalogGrid.CellArea.x;

                float neededWidth =
                    (catalogGrid.VisibleColumns - 1U) * trimPitch +
                    catalogGrid.CellArea.x +
                    UIScale.Px(16f) +
                    TrimRightMargin +
                    catalogGrid.GridPadding.TopLeft.x +
                    catalogGrid.GridPadding.BottomRight.x;

                float surplus =
                    catalogGrid.Area.Width - neededWidth;

                if (trimPitch > 0f &&
                    surplus > 1f &&
                    surplus < trimPitch + 1f + TrimSlack)
                {
                    Rect trimGridArea =
                        catalogGrid.Area;

                    trimGridArea.Width -= surplus;

                    catalogGrid.Area =
                        trimGridArea;

                    Rect trimWindowArea =
                        currentCatalogWindow.Area;

                    trimWindowArea.Width -= surplus;

                    currentCatalogWindow.Area =
                        trimWindowArea;
                }
            }

            /*
             * Keep Better Build's Build-mode controls/search.
             */
            try
            {
                BuildCatalogUI.Attach(
                    self,
                    catalogGrid,
                    currentCatalogWindow
                );
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error(
                    "Build: BuildCatalogUI.Attach",
                    exception
                );
            }
            try
            {
                BetterBuildInterfaceToggle.Attach(
                    self,
                    catalogGrid,
                    currentCatalogWindow
                );
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error(
                    "Build: BetterBuildInterfaceToggle.Attach",
                    exception
                );
            }

            // The manipulation mode's toggle of this catalog (handles drawn over a selected
            // object: plants, trees, pool objects...).
            ObjectManipulator.Attach(
                self,
                currentCatalogWindow
            );

            /*
             * Optimized BUILD bottom spacer.
             *
             * Attach() is cheap before population (ItemRows == 0).
             * EA's own GridCleanupTick calls ResizeCatalogGrid() again after
             * population, which gives the spacer its final real row count.
             *
             * The spacer itself no longer listens to ItemRowsChanged, so it
             * does not Refresh() the native Grid every population chunk.
             */
            try
            {
                BuildCatalogBottomSpacer.Attach(
                    self,
                    catalogGrid
                );
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error(
                    "Build: BuildCatalogBottomSpacer.Attach",
                    exception
                );
            }
        }
    }
}