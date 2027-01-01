// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using MonoPatcherLib;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - the catalog stays where it is when an object is clicked
     *
     * The game's ItemGrid.OnGridSelectionChanged moves the scrollbar to the
     * top of the first visible row on every selection: whenever the catalog
     * is not exactly on a row (thumb dragged, Tiny UI Fix's scrollbar, the
     * bottom spacer row of Better Build), a click on an object scrolls it by
     * itself. In Better Build's catalogs (Buy: Room / Function / Collections,
     * Build: the active catalog, Edit Town) the clicked object is already on
     * screen: the scrollbar is left alone.
     *
     * Does not change any scroll metrics, grid row heights, layouts,
     * scrollbar bounds, population, or Normal/Extended transitions.
     * CAS and all other ItemGrids: the game's behaviour.
     *
     * MonoPatcher: install ONE ItemGrid.OnGridSelectionChanged patch only.
     */
    [TypePatch(typeof(ItemGrid))]
    public class BuyBuildLastRow
    {
        private const uint RoomCatalogID = 0x00002101U;
        private const uint FunctionCatalogID = 0x00002102U;
        private const uint CollectionCatalogID = 0x00000423U;

        private static readonly BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly BindingFlags StaticFlags =
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo NativeGridField =
            typeof(ItemGrid).GetField("mGrid", InstanceFlags);

        private static readonly FieldInfo ScrollIncrementField =
            typeof(ItemGrid).GetField("mScrollIncrement", InstanceFlags);

        private static readonly FieldInfo SelectionChangedField =
            typeof(ItemGrid).GetField("SelectionChanged", InstanceFlags);

        // Existing BuildCatalogUI already tracks the active Build catalog.
        // Reading its field leaves the original V1 Build spacer untouched.
        private static readonly FieldInfo ActiveBuildGridField =
            typeof(BuildCatalogUI).GetField("mCatalogGrid", StaticFlags);

        private static bool IsTargetCatalog(ItemGrid itemGrid)
        {
            if (itemGrid == null || itemGrid.HorizontalScrolling)
            {
                return false;
            }

            // Edit Town catalog (logic kept in EditTownCatalogSpacer).
            if (EditTownCatalogSpacer.IsEditTownGrid(itemGrid))
            {
                return true;
            }

            WindowBase ancestor = itemGrid;
            while (ancestor != null)
            {
                if (ancestor.ID == RoomCatalogID ||
                    ancestor.ID == FunctionCatalogID ||
                    ancestor.ID == CollectionCatalogID)
                {
                    return true;
                }
                ancestor = ancestor.Parent;
            }

            return ActiveBuildGridField != null &&
                object.ReferenceEquals(
                    ActiveBuildGridField.GetValue(null), itemGrid);
        }

        // Signature of the EA UI.dll method replaced by MonoPatcher.
        private void OnGridSelectionChanged(
            WindowBase sender,
            UISelectionChangeEventArgs eventArgs)
        {
            ItemGrid itemGrid = (ItemGrid)(object)this;
            Grid nativeGrid = NativeGridField != null
                ? NativeGridField.GetValue(itemGrid) as Grid
                : null;

            Scrollbar scrollbar = itemGrid.HorizontalScrolling
                ? itemGrid.HScrollbar
                : itemGrid.VScrollbar;

            // The game's behaviour for every other grid.
            if (nativeGrid != null &&
                scrollbar != null &&
                ScrollIncrementField != null &&
                !IsTargetCatalog(itemGrid))
            {
                int firstColumn = 0;
                int firstRow = 0;
                nativeGrid.GetFirstVisibleCell(ref firstColumn, ref firstRow);

                int increment =
                    (int)(uint)ScrollIncrementField.GetValue(itemGrid);

                int firstVisibleIndex = itemGrid.HorizontalScrolling
                    ? firstColumn
                    : firstRow;

                scrollbar.TargetValue = firstVisibleIndex * increment;
            }

            // Always forward the game event. Selection is never cancelled.
            if (SelectionChangedField != null)
            {
                UIEventHandler<UISelectionChangeEventArgs> callback =
                    SelectionChangedField.GetValue(itemGrid)
                    as UIEventHandler<UISelectionChangeEventArgs>;
                if (callback != null)
                {
                    callback(itemGrid, eventArgs);
                }
            }
        }
    }
}