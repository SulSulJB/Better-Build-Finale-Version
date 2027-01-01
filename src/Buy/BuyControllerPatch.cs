// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;
using System;

namespace BetterBuildByJojobou
{
    [TypePatch(typeof(BuyController))]
    public class BuyControllerPatch
    {
        private const uint RoomWindowID = 0x00002000U;
        private const uint CollectionCatalogWindowID = 0x00000420U;

        // Pixel numbers below go through UIScale: with Tiny UI Fix the layouts are
        // bigger by its scale, and these numbers must follow (1 without it).

        /*
         * Right-hand breathing room between the last column and the
         * scrollbar (pixels). Tune these by eye in game.
         *
         * Sort by ROOM used to keep ALL the leftover width, which left more
         * space on the right than on the left: RoomRightTrim removes part
         * of it. Raise it to tighten the right side, lower it to loosen.
         *
         * Sort by FUNCTION (and categories) kept only whole columns, so the
         * last column touched the scrollbar: FunctionRightPadding adds a
         * little room (never more than the width that is really free).
         */
        private static float RoomRightTrim { get { return UIScale.Px(8f); } }
        internal static float ScreenEdgeOvershoot { get { return UIScale.Px(18f); } }
        // The button strip sits 10 px inside the box edge, plus 6 px of margin.
        private static float SpreadSafety { get { return UIScale.Px(2f); } }
        private static float FunctionRightPadding { get { return UIScale.Px(4f); } }

        // ----------------------------------------------------------------
        // CATALOG PREVIEW PANEL (the description shown when an item is
        // clicked)
        // ----------------------------------------------------------------
        //
        // EA does not read the position of that panel from the layout: its
        // code puts the bottom of the panel 5 px above the top of the
        // ORIGINAL catalog panel, minus the extra height of the expanded
        // catalog. With the taller two-row panel it therefore opened on top
        // of the catalog.
        //
        // This is EA's method with one addition: the panel is also lifted by
        // however much the catalog rises above EA's original bar: a taller
        // catalog panel and / or a grid box raised above the panel (two-row
        // layout). With the original layout that amount is 0 and nothing
        // changes.

        private static float OriginalPanelTop { get { return UIScale.Px(-1f); } }

        // In EA's layout the grid box starts 12 px (13 for collections)
        // below the top of its panel.
        private static float OriginalGridTop { get { return UIScale.Px(12f); } }

        // How far the closed grid box of this catalog rises above its
        // original position (0 with the original layout, 36 with two rows; 51 before V4.1).
        private static float GetGridLift(
            ExpandableCatalogGrid expandable)
        {
            if (expandable == null)
            {
                return 0f;
            }

            float top =
                expandable.Area.TopLeft.y;

            // Original layouts: 12 or 13. Anything clearly above that is a
            // raised grid.
            if (top >= OriginalGridTop - UIScale.Px(2f))
            {
                return 0f;
            }

            return OriginalGridTop - top;
        }

        private static readonly System.Reflection.BindingFlags PreviewFlags =
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public;

        private static readonly System.Reflection.FieldInfo PreviewControllerField =
            typeof(BuyController).GetField(
                "mCatalogPreviewController", PreviewFlags);

        private static readonly System.Reflection.FieldInfo PreviewExpandableField =
            typeof(BuyController).GetField(
                "mExpandableCatalogGrid", PreviewFlags);

        private static readonly System.Reflection.FieldInfo PreviewReshowField =
            typeof(BuyController).GetField(
                "mCatalogPreviewPanelReshowWin", PreviewFlags);

        private static readonly System.Reflection.FieldInfo PreviewReshowAreaField =
            typeof(BuyController).GetField(
                "mOriginalCatalogPreviewPanelReshowWinArea", PreviewFlags);

        private static readonly System.Reflection.FieldInfo PreviewPanelWindowField =
            typeof(BuyController).GetField(
                "mWindowSortByFunction", PreviewFlags);

        private static System.Reflection.PropertyInfo sPreviewOffsetProperty;

        // How much taller than EA's the catalog panel is (0 with the
        // original layout, 36 with the two-row layout; 51 before V4.1).
        private static float GetPanelExtraHeight(
            BuyController controller)
        {
            if (PreviewPanelWindowField == null)
            {
                return 0f;
            }

            WindowBase panel =
                PreviewPanelWindowField.GetValue(controller)
                as WindowBase;

            if (panel == null)
            {
                return 0f;
            }

            float extra =
                OriginalPanelTop - panel.Area.TopLeft.y;

            return extra > 0f
                ? extra
                : 0f;
        }

        public void UpdateCatalogPreviewHeight()
        {
            BuyController self =
                (BuyController)(object)this;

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

                float expandedExtra = 0f;
                float gridLift = 0f;

                if (PreviewExpandableField != null)
                {
                    ExpandableCatalogGrid expandable =
                        PreviewExpandableField.GetValue(self)
                        as ExpandableCatalogGrid;

                    if (expandable != null)
                    {
                        expandedExtra =
                            expandable.ExtraHeight;

                        gridLift =
                            GetGridLift(expandable);
                    }
                }

                float panelExtra =
                    GetPanelExtraHeight(self) +
                    gridLift;

                // The controller class is internal to the game: its public
                // Offset property is reached through reflection.
                if (sPreviewOffsetProperty == null)
                {
                    sPreviewOffsetProperty =
                        preview.GetType().GetProperty(
                            "Offset", PreviewFlags);
                }

                if (sPreviewOffsetProperty != null)
                {
                    sPreviewOffsetProperty.SetValue(
                        preview,
                        new Vector2(
                            0f,
                            0f - expandedExtra - panelExtra
                        ),
                        null
                    );
                }

                // The small strip that re-opens the panel sits just above the
                // catalog too: same lift as the panel itself.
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
                                original.TopLeft.y - expandedExtra - panelExtra,
                                original.BottomRight.x,
                                original.BottomRight.y - expandedExtra - panelExtra
                            );
                    }
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: UpdateCatalogPreviewHeight",
                    exception
                );
            }
        }

        private void ResizeCatalogGrid(
            WindowBase window,
            ExpandableCatalogGrid exGrid,
            float defaultWidth,
            uint defaultColumns,
            int gridCount,
            bool forceResize)
        {
            // The toolbar's style, if no tick of the screen brought it yet (never throws).
            BetterBuildToolbar.Up((BuyController)(object)this);

            /*
             * Placement controls must be attached independently of the catalog
             * resize calculation below. ResizeCatalogGrid can return early
             * (for example if the grid is not ready yet), and we must not
             * lose the Better Build placement handlers because of that.
             */
            try
            {
                BetterBuildPlacementControls.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: BetterBuildPlacementControls.Attach",
                    exception
                );
            }

            // The manipulation mode's toggle (handles drawn over a selected object).
            try
            {
                ObjectManipulator.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: ObjectManipulator.Attach",
                    exception
                );
            }

            // Red pause border above the catalog (never throws).
            PauseBorderOverlay.Sync(
                (BuyController)(object)this
            );

            gridCount = Math.Max(4, gridCount);

            SceneMgrWindow sceneWindow =
                UIManager.GetSceneWindow();

            if (sceneWindow == null)
            {
                return;
            }

            Vector2 defaultRightEdge =
                window.WindowToScreen(
                    new Vector2(
                        defaultWidth,
                        0f
                    )
                );

            float availableWidth =
                sceneWindow.Area.Width -
                defaultRightEdge.x;

            // Width of a column as the layout defines it (CatalogSpacing may
            // have widened the gaps on an earlier call).
            float columnWidth =
                exGrid.Grid != null
                    ? CatalogSpacing.BasePitch(exGrid.Grid)
                    : exGrid.CellArea.x +
                      exGrid.CellPadding.Width;

            if (columnWidth <= 0f)
            {
                return;
            }

            int extraColumns =
                (int)Math.Floor(
                    (double)(
                        availableWidth /
                        columnWidth
                    )
                );

            if (extraColumns < 0)
            {
                extraColumns = 0;
            }

            float usedByColumns =
                (float)extraColumns *
                columnWidth;

            float remainingWidth =
                availableWidth -
                usedByColumns;

            if (remainingWidth < 0f)
            {
                remainingWidth = 0f;
            }

            float newWidth =
                defaultWidth +
                usedByColumns;

            /*
             * Sort by ROOM keeps the leftover width only with EA's oval end
             * cap (original bar: default width 700), where that space was
             * hidden inside the cap. In the "raised catalog" layout the bar
             * ends with the grid box (default width below 695): leftover
             * width would show as an empty band between the last column and
             * the buttons, so ROOM then hugs its columns like FUNCTION.
             */
            bool isRoomWindow =
                window.ID ==
                RoomWindowID;

            // Raised-catalog layout: the grid box starts above its panel.
            bool raisedCatalog =
                exGrid.Area.TopLeft.y < 0f;

            bool isRoom =
                isRoomWindow &&
                !raisedCatalog;

            /*
             * The ROOM grid declares one column fewer than its default
             * width really holds: it always shows one more column. With the
             * oval cap that column came with the leftover width; without the
             * cap it must still be counted, or its place stays empty.
             */
            bool roomWithoutCap =
                isRoomWindow &&
                !isRoom;

            bool isCollection =
                window.ID ==
                CollectionCatalogWindowID;

            if (isRoom)
            {
                float roomExtra =
                    remainingWidth - RoomRightTrim;

                if (roomExtra < 0f)
                {
                    roomExtra = 0f;
                }

                newWidth +=
                    roomExtra;
            }
            else if (!isCollection)
            {
                float functionExtra =
                    Math.Min(
                        FunctionRightPadding,
                        remainingWidth
                    );

                if (functionExtra > 0f)
                {
                    newWidth +=
                        functionExtra;
                }
            }

            /*
             * Raised-catalog layout: the bar runs to the edge of the screen
             * and a little past it, so its right end (rounded corner, shadow)
             * is never visible. Whatever width is left after the last whole
             * column stays inside the box, before the button strip.
             */
            if (raisedCatalog)
            {
                newWidth =
                    defaultWidth +
                    availableWidth +
                    ScreenEdgeOvershoot;
            }

            Rect area =
                window.Area;

            area.Width =
                newWidth;

            window.Area =
                area;

            uint visibleColumns =
                defaultColumns +
                (uint)extraColumns;

            if ((isRoom &&
                 remainingWidth > 0f) ||
                roomWithoutCap)
            {
                visibleColumns++;
            }

            /*
             * COLLECTION only:
             *
             * BuildExpandableCatalogGrid keeps a different margin / scrollbar
             * behavior than BuyExpandableCatalogGrid. With the standard
             * calculation, one extra column is reported as visible and
             * overflows on the right.
             *
             * Keep the blue background at the same width, but remove only
             * that extra logical column.
             */
            if (isCollection &&
                visibleColumns >
                    defaultColumns)
            {
                visibleColumns--;
            }

            // Raised layout: the bar runs past the screen edge, which can
            // leave room for one more whole column.
            float spreadLeftover =
                remainingWidth +
                ScreenEdgeOvershoot -
                SpreadSafety;

            if (raisedCatalog &&
                spreadLeftover >= columnWidth)
            {
                visibleColumns++;
                spreadLeftover -= columnWidth;
            }

            exGrid.VisibleColumns =
                visibleColumns;

            // Tiny UI Fix: its copy of the scrollbar on the middle of the strip.
            TinyUIScrollbar.Follow(exGrid);

            // Share what is left after the last whole column between the
            // columns instead of leaving an empty band on the right.
            if (exGrid.Grid != null)
            {
                if (raisedCatalog)
                {
                    CatalogSpacing.Spread(
                        exGrid.Grid,
                        spreadLeftover,
                        visibleColumns
                    );
                }
                else
                {
                    CatalogSpacing.Reset(exGrid.Grid);
                }
            }

            try
            {
                CatalogSearch.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: CatalogSearch.Attach",
                    exception
                );
            }

            try
            {
                BuyFilterExtended.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: BuyFilterExtended.Attach",
                    exception
                );
            }

            try
            {
                MoveObjectsToggle.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: MoveObjectsToggle.Attach",
                    exception
                );
            }

            try
            {
                QuickSaveButton.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: QuickSaveButton.Attach",
                    exception
                );
            }

            try
            {
                BuyCatalogBottomSpacer.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: BuyCatalogBottomSpacer.Attach",
                    exception
                );
            }
            try
            {
                BetterBuildInterfaceToggle.Attach(
                    (BuyController)(object)this
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "Buy: BetterBuildInterfaceToggle.Attach",
                    exception
                );
            }
        }
    }
}