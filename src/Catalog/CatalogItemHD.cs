// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.BuildBuy;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - Native HD catalog item injection
     *
     * BUY:
     * - 81x81 catalog cells
     * - native LARGE thumbnails
     *
     * BUILD:
     * - 81x81 catalog cells
     * - native LARGE thumbnails for its objects (doors, windows, columns, fireplaces...),
     *   like Buy, and for its patterns (wall and floor coverings), more sparingly;
     *   terrain paints, fences, stairs and roofs keep EA's pictures
     *
     * EDIT TOWN (trees, rocks, decorations):
     * - 81x81 catalog cells
     * - native LARGE thumbnails (like Buy)
     *
     * No Task, no timer. The cells on view and on the next view get their
     * big picture at once; the others when the grid is scrolled near them,
     * on the grid's own tick (OnWaitingTick: nothing once none wait).
     */
    [TypePatch(typeof(ItemGrid))]
    public class CatalogItemHD
    {
        private const uint RoomCatalogID =
            0x00002101U;

        private const uint FunctionCatalogID =
            0x00002102U;

        /*
         * BUY Collections:
         * BuyController.mGridCollection = 1059 (0x423)
         */
        private const uint CollectionCatalogGridID =
            0x00000423U;

        /*
         * BUY product cells use 0x05AC1600.
         */
        private const uint BuyProductThumbnailWindowID =
            95163904U;

        /*
         * BUY presets use child 32.
         */
        private const uint BuildThumbnailWindowID =
            32U;

        /*
         * EDIT TOWN catalog (trees, rocks, decorations):
         * ItemGrid 0x1001 inside the "Gardening catalog" window 0x1002.
         * The panel stores a BuildBuyProduct as the cell tag and puts the
         * MEDIUM thumbnail in child 32 (BuildThumbnailWindowID) of the
         * BuildCatalogItem cell. Lots keep their own image.
         */
        private const uint EditTownGridID =
            0x00001001U;

        private const uint EditTownCatalogWindowID =
            0x00001002U;

        /*
         * Build HD thumbnails: set BuildHDEnabled to false to turn them off.
         * Only the catalog's objects get them (a product whose resource is an
         * object definition, as in Buy mode): the same pictures, asked the
         * same way and at the same pace as Buy's (the cells on view at once,
         * the others when the grid is scrolled near them), whatever the size
         * of the catalog. The cells of patterns and terrain paints are other
         * layouts, and fences, stairs and roofs are not objects: all of them
         * keep the pictures EA gives them.
         */
        private static readonly bool BuildHDEnabled = true;

        /*
         * The patterns of Build mode (wall and floor coverings: a preset each):
         * set BuildPatternHDEnabled to false to turn their HD pictures off.
         * Their catalogs are the largest of the game (hundreds of patterns with
         * custom content), so they are served more sparingly than objects: only
         * the cells on view get their big picture at once (objects: the next
         * view too), the others when the grid is scrolled to them, three per
         * turn (objects: six). The big picture of a pattern is the one the
         * game's own tooltip shows, asked the same way; a pattern that has none
         * keeps EA's.
         */
        private static readonly bool BuildPatternHDEnabled = true;

        // An object definition (OBJD): what a Buy product is too.
        private const uint ObjectDefinitionType = 0x319E4F1DU;

        /*
         * Number of items of the Build catalog being populated.
         * Set by BuildControllerPatch.ResizeCatalogGrid() right before EA
         * fills the grid.
         */
        internal static int BuildItemCount;

        // 81 pixels at the usual interface scale (Tiny UI Fix makes it bigger).
        private static float BetterBuildCellSize
        {
            get { return UIScale.Px(81f); }
        }

        private enum HDTarget
        {
            None,
            Buy,
            Build,
            EditTown
        }

        private static readonly BindingFlags Flags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static readonly FieldInfo GridField =
            typeof(ItemGrid).GetField(
                "mGrid",
                Flags
            );

        private static readonly FieldInfo TempIField =
            typeof(ItemGrid).GetField(
                "mTempEntryI",
                Flags
            );

        private static readonly FieldInfo TempJField =
            typeof(ItemGrid).GetField(
                "mTempEntryJ",
                Flags
            );

        private static readonly FieldInfo LastIField =
            typeof(ItemGrid).GetField(
                "mLastEntryI",
                Flags
            );

        private static readonly FieldInfo LastJField =
            typeof(ItemGrid).GetField(
                "mLastEntryJ",
                Flags
            );

        private static readonly FieldInfo StretchField =
            typeof(ItemGrid).GetField(
                "mbStretchCellWindows",
                Flags
            );

        private static readonly FieldInfo PopulatingField =
            typeof(ItemGrid).GetField(
                "mPopulating",
                Flags
            );

        private static readonly FieldInfo ItemRowsChangedField =
            typeof(ItemGrid).GetField(
                "ItemRowsChanged",
                Flags
            );

        private static readonly MethodInfo UpdateScrollbarMethod =
            typeof(ItemGrid).GetMethod(
                "UpdateScrollbar",
                Flags,
                null,
                Type.EmptyTypes,
                null
            );

        private static readonly FieldInfo BuildControllerField =
            typeof(BuildController).GetField(
                "sController",
                BindingFlags.Static |
                BindingFlags.NonPublic |
                BindingFlags.Public
            );

        private static readonly FieldInfo BuildCurrentGridField =
            typeof(BuildController).GetField(
                "mCurrCatalogGrid",
                Flags
            );

        private static int GetInt(
            FieldInfo field,
            ItemGrid grid)
        {
            if (field == null)
            {
                return -1;
            }

            return
                (int)field.GetValue(grid);
        }

        private static void SetInt(
            FieldInfo field,
            ItemGrid grid,
            int value)
        {
            if (field != null)
            {
                field.SetValue(
                    grid,
                    value
                );
            }
        }

        private static bool GetBool(
            FieldInfo field,
            ItemGrid grid)
        {
            return
                field != null &&
                (bool)field.GetValue(grid);
        }

        /*
         * AddItem runs once per cell and cells arrive in long runs for the
         * same grid. Where a grid sits in the window tree (Buy / Edit Town /
         * neither) cannot change while it lives, so that answer is kept for
         * the last grid instead of walking all its parents for every cell.
         *
         * The native handle is checked too: the game recycles wrapper
         * objects, and a recycled wrapper gets a different handle.
         */
        private static readonly FieldInfo WinHandleField =
            typeof(WindowBase).GetField(
                "mWinHandle",
                Flags
            );

        private static ItemGrid sLastTargetGrid;
        private static uint sLastTargetHandle;
        private static HDTarget sLastStructuralTarget;

        internal static void InvalidateTargetCache()
        {
            sLastTargetGrid = null;
            sLastTargetHandle = 0U;
            sLastStructuralTarget = HDTarget.None;
        }

        private static HDTarget GetStructuralTarget(
            ItemGrid itemGrid)
        {
            /*
             * BUY:
             * - Sort by Room
             * - Sort by Function
             * - Collections
             */
            WindowBase current =
                itemGrid.Parent;

            while (current != null)
            {
                if (current.ID == RoomCatalogID ||
                    current.ID == FunctionCatalogID ||
                    current.ID == CollectionCatalogGridID)
                {
                    return HDTarget.Buy;
                }

                current =
                    current.Parent;
            }

            /*
             * EDIT TOWN:
             * the decorations catalog grid (0x1001) lives inside the
             * "Gardening catalog" window (0x1002).
             */
            if (itemGrid.ID == EditTownGridID)
            {
                WindowBase editTownParent =
                    itemGrid.Parent;

                while (editTownParent != null)
                {
                    if (editTownParent.ID == EditTownCatalogWindowID)
                    {
                        return HDTarget.EditTown;
                    }

                    editTownParent =
                        editTownParent.Parent;
                }
            }

            return HDTarget.None;
        }

        private static HDTarget GetHDTarget(
            ItemGrid itemGrid)
        {
            if (itemGrid == null)
            {
                return HDTarget.None;
            }

            // No handle available = no caching (always recomputed).
            uint handle =
                WinHandleField == null
                    ? 0U
                    : (uint)WinHandleField.GetValue(itemGrid);

            if (handle == 0U ||
                handle != sLastTargetHandle ||
                !object.ReferenceEquals(
                    itemGrid,
                    sLastTargetGrid))
            {
                sLastStructuralTarget =
                    GetStructuralTarget(itemGrid);

                sLastTargetGrid = itemGrid;
                sLastTargetHandle = handle;
            }

            if (sLastStructuralTarget != HDTarget.None)
            {
                return sLastStructuralTarget;
            }

            /*
             * BUILD:
             * EA swaps mCurrCatalogGrid whenever
             * the Build category changes.
             */
            if (BuildControllerField != null &&
                BuildCurrentGridField != null)
            {
                BuildController controller =
                    BuildControllerField.GetValue(null)
                    as BuildController;

                if (controller != null)
                {
                    ItemGrid currentBuildGrid =
                        BuildCurrentGridField.GetValue(controller)
                        as ItemGrid;

                    if (object.ReferenceEquals(
                            itemGrid,
                            currentBuildGrid))
                    {
                        return HDTarget.Build;
                    }
                }
            }

            return HDTarget.None;
        }

        /*
         * The big pictures of the cells away from view wait until the grid
         * is scrolled near them, a few per tick. The game makes the big
         * picture of an object that has none by drawing the object: a whole
         * catalog of them asked at once (hundreds of objects with "All
         * catalog" or much custom content) kept the game busy for a long
         * time and filled its memory, for cells nobody looked at. The cells
         * on view and those of the next view get theirs at once, as before.
         */
        private sealed class Waiting
        {
            internal WindowBase Cell;
            internal uint ThumbnailWindowID;
            internal ResourceKey Key;
            internal int Index;      // its column (a grid scrolled sideways) or its row
        }

        private sealed class WaitingGrid
        {
            internal ItemGrid Grid;
            internal Grid Inner;
            internal bool Horizontal;
            internal int Tick;
            internal int Reach = ObjectReach;          // views ahead served
            internal int PerTick = UpgradesPerTick;    // big pictures per turn
            internal readonly List<Waiting> Cells = new List<Waiting>();
        }

        // By the grid's handle (the game hands out a new object for a window
        // it has not looked up lately: BetterBuildBorrow.Handle).
        private static readonly Dictionary<uint, WaitingGrid> sWaiting =
            new Dictionary<uint, WaitingGrid>();

        private const int UpgradesPerTick = 6;
        private const int PatternUpgradesPerTick = 3;
        private const int ObjectReach = 2;      // on view and on the next view
        private const int PatternReach = 1;     // on view
        private const int MaxWaitingGrids = 16;

        // Whether a cell (its column, or its row) is on view, or within 'reach' views of it.
        private static bool NearView(
            ItemGrid self,
            Grid grid,
            int index,
            bool horizontal,
            int reach)
        {
            try
            {
                int firstColumn = 0;
                int firstRow = 0;

                if (!grid.GetFirstVisibleCell(ref firstColumn, ref firstRow))
                {
                    return true;
                }

                int first = horizontal ? firstColumn : firstRow;
                int span = (int)(horizontal ? self.VisibleColumns : self.VisibleRows);

                if (span <= 0)
                {
                    return true;
                }

                return index >= first - 1 && index <= first + reach * span;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("CatalogItemHD.NearView", bbError);
                return true;
            }
        }

        // A new filling of a grid: what waited belonged to its old cells.
        private static void ClearWaiting(
            ItemGrid self)
        {
            WaitingGrid waiting;

            if (sWaiting.TryGetValue(BetterBuildBorrow.Handle(self), out waiting))
            {
                waiting.Cells.Clear();
            }
        }

        private static void Wait(
            ItemGrid self,
            Grid grid,
            bool horizontal,
            WindowBase cell,
            uint thumbnailWindowID,
            ResourceKey thumbnailKey,
            int index,
            int reach,
            int perTick)
        {
            uint handle = BetterBuildBorrow.Handle(self);
            WaitingGrid waiting;

            if (!sWaiting.TryGetValue(handle, out waiting))
            {
                if (sWaiting.Count >= MaxWaitingGrids)
                {
                    // Grids gone long ago (a catalog has a handful): their
                    // ticks find nothing and stop.
                    sWaiting.Clear();
                }

                waiting = new WaitingGrid();
                sWaiting[handle] = waiting;
                self.Tick -= OnWaitingTick;
                self.Tick += OnWaitingTick;
            }

            waiting.Grid = self;
            waiting.Inner = grid;
            waiting.Horizontal = horizontal;
            waiting.Reach = reach;
            waiting.PerTick = perTick;

            Waiting entry = new Waiting();
            entry.Cell = cell;
            entry.ThumbnailWindowID = thumbnailWindowID;
            entry.Key = thumbnailKey;
            entry.Index = index;
            waiting.Cells.Add(entry);
        }

        // Every other tick of a grid on view: the waiting cells now on view
        // or on the next view get their big picture, a few at a time.
        private static void OnWaitingTick(
            WindowBase sender,
            UIEventArgs eventArgs)
        {
            try
            {
                WaitingGrid waiting;

                if (!sWaiting.TryGetValue(BetterBuildBorrow.Handle(sender), out waiting))
                {
                    sender.Tick -= OnWaitingTick;
                    return;
                }

                if (waiting.Cells.Count == 0 ||
                    (++waiting.Tick & 1) != 0 ||
                    !sender.Visible)
                {
                    return;
                }

                int firstColumn = 0;
                int firstRow = 0;
                bool known = waiting.Inner.GetFirstVisibleCell(ref firstColumn, ref firstRow);
                int first = waiting.Horizontal ? firstColumn : firstRow;
                int span = (int)(waiting.Horizontal
                    ? waiting.Grid.VisibleColumns
                    : waiting.Grid.VisibleRows);
                int done = 0;

                for (int i = 0; i < waiting.Cells.Count && done < waiting.PerTick; )
                {
                    Waiting cell = waiting.Cells[i];

                    // (place unknown: all of them, a few per tick, as before but spread)
                    if (!known ||
                        span <= 0 ||
                        (cell.Index >= first - 1 && cell.Index <= first + waiting.Reach * span))
                    {
                        waiting.Cells.RemoveAt(i);
                        Upgrade(cell.Cell, cell.ThumbnailWindowID, cell.Key);
                        done++;
                    }
                    else
                    {
                        i++;
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("CatalogItemHD.OnWaitingTick", bbError);
            }
        }

        // The big picture of one cell (a cell gone since: nothing).
        private static void Upgrade(
            WindowBase cell,
            uint thumbnailWindowID,
            ResourceKey thumbnailKey)
        {
            if (cell == null)
            {
                return;
            }

            Window thumbnailWindow =
                cell.GetChildByID(
                    thumbnailWindowID,
                    true
                ) as Window;

            if (thumbnailWindow == null)
            {
                return;
            }

            ImageDrawable drawable =
                thumbnailWindow.Drawable
                as ImageDrawable;

            if (drawable == null)
            {
                return;
            }

            /*
             * BUY and EDIT TOWN:
             * use EA's native LARGE thumbnail.
             */
            UIImage image =
                UIManager.GetThumbnailImage(
                    new ThumbnailKey(
                        thumbnailKey,
                        ThumbnailSize.Large
                    )
                );

            /*
             * Fallback to Medium if Large doesn't exist.
             */
            if (image == null)
            {
                image =
                    UIManager.GetThumbnailImage(
                        new ThumbnailKey(
                            thumbnailKey,
                            ThumbnailSize.Medium
                        )
                    );
            }

            /*
             * IMPORTANT:
             *
             * Keep the original behavior that previously
             * produced the visible HD result.
             *
             * No ReferenceEquals optimization here.
             */
            if (image != null)
            {
                drawable.Image =
                    image;

                thumbnailWindow.Invalidate();
            }
        }

        private static void PrepareBetterBuildItem(
            ItemGridCellItem item,
            HDTarget target,
            ItemGrid self,
            Grid grid,
            int column,
            int row,
            bool horizontal)
        {
            if (item.mWin == null)
            {
                return;
            }

            /*
             * Keep Better Build's 81x81 root cell.
             */
            Rect cellArea =
                item.mWin.Area;

            item.mWin.Area =
                new Rect(
                    cellArea.TopLeft.x,
                    cellArea.TopLeft.y,
                    cellArea.TopLeft.x +
                        BetterBuildCellSize,
                    cellArea.TopLeft.y +
                        BetterBuildCellSize
                );

            /*
             * BUILD:
             * its objects only (see BuildHDEnabled).
             */
            bool pattern = false;

            if (target == HDTarget.Build)
            {
                BuildBuyProduct buildProduct =
                    item.mTag as BuildBuyProduct;

                bool buildObject =
                    buildProduct != null &&
                    buildProduct.ProductResourceKey.TypeId == ObjectDefinitionType;

                pattern =
                    BuildPatternHDEnabled &&
                    item.mTag is BuildBuyPreset;

                if (!BuildHDEnabled ||
                    (!buildObject && !pattern))
                {
                    return;
                }
            }
            else if (target != HDTarget.Buy &&
                     target != HDTarget.EditTown)
            {
                return;
            }

            ResourceKey thumbnailKey =
                ResourceKey.kInvalidResourceKey;

            uint thumbnailWindowID =
                0U;

            BuildBuyProduct product =
                item.mTag as BuildBuyProduct;

            if (product != null)
            {
                thumbnailKey =
                    product.ProductResourceKey;

                /*
                 * Edit Town reuses the BuildCatalogItem cell:
                 * its thumbnail is child 32, not the Buy product window.
                 */
                thumbnailWindowID =
                    target == HDTarget.Build ||
                    target == HDTarget.EditTown
                        ? BuildThumbnailWindowID
                        : BuyProductThumbnailWindowID;
            }
            else
            {
                /*
                 * Edit Town lots (LotData) keep EA's image.
                 */
                if (target == HDTarget.EditTown)
                {
                    return;
                }

                BuildBuyPreset preset =
                    item.mTag as BuildBuyPreset;

                if (preset == null)
                {
                    return;
                }

                thumbnailKey =
                    preset.KeyForThumbnail;

                thumbnailWindowID =
                    BuildThumbnailWindowID;
            }

            /*
             * On view or on the next view: the big picture now. Further
             * away: when the grid is scrolled near it (OnWaitingTick).
             */
            int index =
                horizontal
                    ? column
                    : row;

            int reach =
                pattern
                    ? PatternReach
                    : ObjectReach;

            if (NearView(self, grid, index, horizontal, reach))
            {
                Upgrade(
                    item.mWin,
                    thumbnailWindowID,
                    thumbnailKey
                );
            }
            else
            {
                Wait(
                    self,
                    grid,
                    horizontal,
                    item.mWin,
                    thumbnailWindowID,
                    thumbnailKey,
                    index,
                    reach,
                    pattern
                        ? PatternUpgradesPerTick
                        : UpgradesPerTick
                );
            }
        }

        /*
         * Replacement for ItemGrid.AddItem().
         *
         * EA logic is preserved.
         */
        public void AddItem(
            ItemGridCellItem item)
        {
            ItemGrid self =
                (ItemGrid)(object)this;

            /*
             * A cell of Buy, Build, Edit Town or Create-a-Style: Better
             * Build's changes to the game's cell layout (BetterBuildUiDelta).
             * The first cell of Edit Town's grid also brings Edit Town's
             * panel its changes, before the grid is measured below.
             */
            if (item.mWin != null &&
                BetterBuildUiDeltaHooks.OurGrid(self))
            {
                BetterBuildUiDelta.Cell(
                    item.mWin
                );
            }

            if (self.VisibleRows == 0U ||
                self.VisibleColumns == 0U)
            {
                return;
            }

            Grid grid =
                GridField == null
                    ? null
                    : GridField.GetValue(self)
                        as Grid;

            if (grid == null)
            {
                return;
            }

            int tempI =
                GetInt(
                    TempIField,
                    self
                );

            int tempJ =
                GetInt(
                    TempJField,
                    self
                );

            int lastI =
                GetInt(
                    LastIField,
                    self
                );

            int lastJ =
                GetInt(
                    LastJField,
                    self
                );

            bool horizontal =
                self.HorizontalScrolling;

            int entriesCountI =
                horizontal
                    ? grid.RowCount
                    : grid.ColumnCount;

            if (entriesCountI <= 0)
            {
                return;
            }

            int column;
            int row;

            if (tempI == -1)
            {
                lastI =
                    (lastI + 1) %
                    entriesCountI;

                if (lastI == 0)
                {
                    lastJ++;

                    if (horizontal)
                    {
                        grid.ColumnCount =
                            lastJ + 1;

                        grid.SetColumnWidth(
                            lastJ,
                            grid.DefaultColumnWidth
                        );
                    }
                    else
                    {
                        grid.RowCount =
                            lastJ + 1;

                        grid.SetRowHeight(
                            lastJ,
                            grid.DefaultRowHeight
                        );
                    }
                }

                column =
                    horizontal
                        ? lastJ
                        : lastI;

                row =
                    horizontal
                        ? lastI
                        : lastJ;
            }
            else
            {
                lastJ =
                    tempJ;

                lastI =
                    tempI;

                column =
                    horizontal
                        ? lastJ
                        : lastI;

                row =
                    horizontal
                        ? lastI
                        : lastJ;

                grid.ClearCell(
                    column,
                    row
                );

                // The temp entry was consumed: only this branch changes it.
                SetInt(
                    TempIField,
                    self,
                    -1
                );

                SetInt(
                    TempJField,
                    self,
                    -1
                );
            }

            SetInt(
                LastIField,
                self,
                lastI
            );

            SetInt(
                LastJField,
                self,
                lastJ
            );


            /*
             * Better Build preparation.
             */
            HDTarget hdTarget =
                GetHDTarget(
                    self
                );

            if (hdTarget != HDTarget.None)
            {
                // The first cell of a new filling: the old cells are gone.
                if (column == 0 &&
                    row == 0)
                {
                    ClearWaiting(
                        self
                    );
                }

                PrepareBetterBuildItem(
                    item,
                    hdTarget,
                    self,
                    grid,
                    column,
                    row,
                    horizontal
                );

                /*
                 * Edit Town only: remember the grid so the separate
                 * EditTownCatalogSpacer class can add its bottom spacer.
                 */
                if (hdTarget == HDTarget.EditTown)
                {
                    EditTownCatalogSpacer.Attach(
                        self
                    );
                }
            }

            if (item.mWin == null)
            {
                return;
            }

            item.mWin.Visible =
                false;

            bool stretchCellWindows =
                GetBool(
                    StretchField,
                    self
                );

            grid.SetCellWindow(
                column,
                row,
                item.mWin,
                stretchCellWindows
            );

            grid.CellTags[
                column,
                row
            ] = item.mTag;

            bool populating =
                GetBool(
                    PopulatingField,
                    self
                );

            if (!populating)
            {
                grid.Refresh();

                if (UpdateScrollbarMethod != null)
                {
                    UpdateScrollbarMethod.Invoke(
                        self,
                        null
                    );
                }

                if (ItemRowsChangedField != null)
                {
                    // Typed call: DynamicInvoke is slow reflection and
                    // this runs for every Buy catalog cell.
                    ItemGrid.ItemGridItemRowsChangedCallback callback =
                        ItemRowsChangedField.GetValue(
                            self
                        ) as ItemGrid.ItemGridItemRowsChangedCallback;

                    if (callback != null)
                    {
                        callback();
                    }
                }
            }
        }
    }
}