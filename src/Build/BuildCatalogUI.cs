// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.BuildBuy;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - Build mode UI bindings
     *
     * Handles ONLY Build mode:
     * - integrated TextEdit search (Normal + Expanded)
     * - MoveObjects checkbox (Normal + Expanded)
     * - hide the native Build DLC/CC filter while Expanded
     * - place the DLC/CC panel above its button, exactly like in Buy
     * - hide all NORMAL Better Build controls while Expanded
     *
     * The active Build catalog changes constantly (walls, floors, fences,
     * stairs, roof, terrain, gardening, collections, etc.), so this class
     * binds to the catalog currently passed by BuildControllerPatch.
     *
     * No Task.
     * No timer.
     * No polling.
     */
    public static class BuildCatalogUI
    {
        private const uint NormalSearchWindowID = 0x0bc50000U;
        private const uint NormalSearchTextID = 0x0bc50001U;
        private const uint NormalClearSearchButtonID = 0x0bc50030U;
        private const uint NormalAllCatalogButtonID = 0x0bc50002U;
        private const uint NormalMoveObjectsButtonID = 0x0bc50010U;
        private const uint NormalSaveButtonID = 0x0bc50020U;

        private const uint ExpandedSearchTextID = 0x00000204U;
        private const uint ExpandedClearSearchButtonID = 0x00000208U;
        private const uint ExpandedAllCatalogButtonID = 0x00000205U;
        private const uint ExpandedMoveObjectsButtonID = 0x00000206U;
        private const uint ExpandedSaveButtonID = 0x00000207U;

        // Better Build interface toggle button (B)
        private const uint NormalInterfaceToggleButtonID = 0x0bc50040U;
        private const uint ExpandedInterfaceToggleButtonID = 0x00000209U;

        /*
         * DLC/CC panel placement: the same values as in Buy
         * (BuyFilterExtended), so the panel sits at the same place
         * above its button in both modes.
         */
        private static float FilterPanelGap { get { return UIScale.Px(5f); } }
        private static float FilterPanelOffsetX { get { return UIScale.Px(15f); } }
        private static float FilterPanelOffsetY { get { return UIScale.Px(64f); } }

        // Read on every keystroke and focus change: localize it once.
        private static string sSearchPlaceholder;

        private static string SearchPlaceholder
        {
            get
            {
                if (sSearchPlaceholder != null)
                {
                    return sSearchPlaceholder;
                }

                string text =
                    Localization.LocalizeString(
                        "Jojobou/BetterBuild/CatalogSearch:SearchPlaceholder",
                        new object[0]
                    );

                // Only keep it once the string tables are really loaded
                // (an unresolved key comes back as the key itself).
                if (!string.IsNullOrEmpty(text) &&
                    text.IndexOf("Jojobou/") < 0)
                {
                    sSearchPlaceholder = text;
                }

                return text;
            }
        }

        private static readonly BindingFlags InstanceFlags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static readonly BindingFlags StaticFlags =
            BindingFlags.Static |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static readonly FieldInfo CatalogProductFilterField =
            typeof(BuildController).GetField(
                "mCatalogProductFilter",
                InstanceFlags
            );

        private static readonly FieldInfo CurrentCatalogToolField =
            typeof(BuildController).GetField(
                "mCurrentCatalogTool",
                InstanceFlags
            );

        private static readonly FieldInfo CurrentCatalogProductField =
            typeof(BuildController).GetField(
                "mCurrentCatalogProduct",
                InstanceFlags
            );

        private static readonly FieldInfo CatalogFilterField =
            typeof(BuildController).GetField(
                "mCatalogFilter",
                InstanceFlags
            );

        private static readonly FieldInfo ProductListField =
            typeof(BuildController).GetField(
                "mProductList",
                InstanceFlags
            );

        private static readonly FieldInfo UnfilteredProductListField =
            typeof(BuildController).GetField(
                "mUnfilteredProductList",
                InstanceFlags
            );

        private static readonly FieldInfo PresetListField =
            typeof(BuildController).GetField(
                "mPresetList",
                InstanceFlags
            );

        private static readonly MethodInfo GetProductListMethod =
            typeof(BuildController).GetMethod(
                "GetProductList",
                InstanceFlags
            );

        private static readonly MethodInfo GetPresetListMethod =
            typeof(BuildController).GetMethod(
                "GetPresetList",
                InstanceFlags
            );

        private static readonly MethodInfo PopulateCatalogMethod =
            typeof(BuildController).GetMethod(
                "PopulateCatalog",
                InstanceFlags,
                null,
                new Type[]
                {
                    typeof(ItemGrid),
                    typeof(UserToolUtils.BuildBuyProductType),
                    typeof(uint)
                },
                null
            );

        private static readonly MethodInfo RebuildCatalogMethod =
            typeof(BuildController).GetMethod(
                "RebuildCatalog",
                InstanceFlags,
                null,
                Type.EmptyTypes,
                null
            );

        private static readonly FieldInfo SharedMoveObjectsStateField =
            typeof(MoveObjectsToggle).GetField(
                "sEnabled",
                StaticFlags
            );

        private static BuildController mController;
        private static ItemGrid mCatalogGrid;
        private static Window mCatalogWindow;
        private static ExpandableCatalogGrid mExpandableGrid;
        private static Button mNativeFilterButton;

        // Native DLC/CC panel and the filter button we listen to.
        private static CatalogProductFilter mFilterPanel;
        private static Button mBoundFilterButton;

        private static WindowBase mNormalSearchWindow;
        private static TextEdit mNormalSearch;
        private static TextEdit mExpandedSearch;

        private static Button mNormalClearSearch;
        private static Button mExpandedClearSearch;

        private static Button mNormalMoveObjects;
        private static Button mExpandedMoveObjects;

        private static Button mNormalAllCatalog;
        private static Button mExpandedAllCatalog;
        private static Button mNormalSave;
        private static Button mExpandedSave;

        private static Button mNormalInterfaceToggle;
        private static Button mExpandedInterfaceToggle;

        private static bool mUpdatingSearchBoxes;
        private static bool mPlaceholderMode = true;
        private static string mCurrentQuery = "";
        private static string mCurrentText = SearchPlaceholder;

        private static readonly Dictionary<BuildBuyProduct, string>
            sSearchableNameCache =
                new Dictionary<BuildBuyProduct, string>();

        public static void Attach(
            BuildController controller,
            ItemGrid catalogGrid,
            Window currentCatalogWindow)
        {
            if (controller == null ||
                catalogGrid == null ||
                currentCatalogWindow == null)
            {
                return;
            }

            ExpandableCatalogGrid expandable =
                FindExpandableParent(
                    catalogGrid
                );

            if (expandable == null)
            {
                return;
            }

            bool sameCatalog =
                object.ReferenceEquals(
                    mController,
                    controller
                ) &&
                object.ReferenceEquals(
                    mCatalogGrid,
                    catalogGrid
                ) &&
                object.ReferenceEquals(
                    mCatalogWindow,
                    currentCatalogWindow
                ) &&
                object.ReferenceEquals(
                    mExpandableGrid,
                    expandable
                );

            if (!sameCatalog)
            {
                DetachCurrentCatalog();

                mController = controller;
                mCatalogGrid = catalogGrid;
                mCatalogWindow = currentCatalogWindow;
                mExpandableGrid = expandable;

                mNativeFilterButton =
                    mCatalogGrid.Tag as Button;

                mExpandableGrid.ExpandChanged -=
                    OnExpandChanged;

                mExpandableGrid.ExpandChanged +=
                    OnExpandChanged;

                mController.Detach -=
                    OnControllerDetach;

                mController.Detach +=
                    OnControllerDetach;

                /*
                 * Build categories are separate catalogs.
                 * Start each newly-selected Build catalog clean.
                 */
                mCurrentQuery = "";
                mCurrentText = SearchPlaceholder;
                mPlaceholderMode = true;
            }
            else
            {
                mNativeFilterButton =
                    mCatalogGrid.Tag as Button;
            }

            RefreshBindings();
            UpdateVisibility();
            SyncMoveObjectsButtons();

            /*
             * DLC/CC panel placement. Optional: whatever happens here,
             * Build mode keeps working exactly as before.
             */
            try
            {
                RebindFilterPanel();
                RebindNativeFilterButton();
                PositionFilterPanel();
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BuildCatalogUI.Attach", bbLogged);
            }
        }

        private static ExpandableCatalogGrid FindExpandableParent(
            WindowBase window)
        {
            WindowBase current = window;

            while (current != null)
            {
                ExpandableCatalogGrid expandable =
                    current as ExpandableCatalogGrid;

                if (expandable != null)
                {
                    return expandable;
                }

                current = current.Parent;
            }

            return null;
        }

        private static void RefreshBindings()
        {
            if (mCatalogWindow == null ||
                mExpandableGrid == null)
            {
                return;
            }

            WindowBase normalSearchWindow =
                mCatalogWindow.GetChildByID(
                    NormalSearchWindowID,
                    true
                );

            TextEdit normalSearch =
                mCatalogWindow.GetChildByID(
                    NormalSearchTextID,
                    true
                ) as TextEdit;

            TextEdit expandedSearch =
                mExpandableGrid.GetChildByID(
                    ExpandedSearchTextID,
                    true
                ) as TextEdit;

            Button normalClearSearch =
                mCatalogWindow.GetChildByID(
                    NormalClearSearchButtonID,
                    true
                ) as Button;

            Button expandedClearSearch =
                mExpandableGrid.GetChildByID(
                    ExpandedClearSearchButtonID,
                    true
                ) as Button;

            Button normalMove =
                mCatalogWindow.GetChildByID(
                    NormalMoveObjectsButtonID,
                    true
                ) as Button;

            Button expandedMove =
                mExpandableGrid.GetChildByID(
                    ExpandedMoveObjectsButtonID,
                    true
                ) as Button;

            mNormalSearchWindow =
                normalSearchWindow;

            RebindSearch(
                ref mNormalSearch,
                normalSearch
            );

            RebindSearch(
                ref mExpandedSearch,
                expandedSearch
            );

            RebindClearSearch(
                ref mNormalClearSearch,
                normalClearSearch
            );

            RebindClearSearch(
                ref mExpandedClearSearch,
                expandedClearSearch
            );

            RebindMoveObjects(
                ref mNormalMoveObjects,
                normalMove
            );

            RebindMoveObjects(
                ref mExpandedMoveObjects,
                expandedMove
            );

            mNormalAllCatalog =
                mCatalogWindow.GetChildByID(
                    NormalAllCatalogButtonID,
                    true
                ) as Button;

            mExpandedAllCatalog =
                mExpandableGrid.GetChildByID(
                    ExpandedAllCatalogButtonID,
                    true
                ) as Button;

            string allCatalogTooltip =
                Localization.LocalizeString(
                    "Jojobou/BetterBuild/CatalogSearch:AllCatalogTooltip",
                    new object[0]
                );

            if (mNormalAllCatalog != null)
            {
                mNormalAllCatalog.TooltipText =
                    allCatalogTooltip;
            }

            if (mExpandedAllCatalog != null)
            {
                mExpandedAllCatalog.TooltipText =
                    allCatalogTooltip;
            }

            mNormalSave =
                mCatalogWindow.GetChildByID(
                    NormalSaveButtonID,
                    true
                ) as Button;

            mExpandedSave =
                mExpandableGrid.GetChildByID(
                    ExpandedSaveButtonID,
                    true
                ) as Button;

            string saveTooltip =
                Localization.LocalizeString(
                    "Jojobou/BetterBuild/QuickSaveButton:Tooltip",
                    new object[0]
                );

            if (mNormalSave != null)
            {
                mNormalSave.TooltipText =
                    saveTooltip;
            }

            if (mExpandedSave != null)
            {
                mExpandedSave.TooltipText =
                    saveTooltip;
            }

            // Quick save in Build mode: save in place, stay in Build.
            if (mNormalSave != null)
            {
                mNormalSave.Click -= OnSaveClick;
                mNormalSave.Click += OnSaveClick;
            }

            if (mExpandedSave != null)
            {
                mExpandedSave.Click -= OnSaveClick;
                mExpandedSave.Click += OnSaveClick;
            }

            /*
             * Better Build B button.
             * The Normal and Expanded LAYOs each contain their own copy.
             * Keep references to both so UpdateVisibility() can guarantee
             * that only the copy matching the current catalog state is shown.
             */
            mNormalInterfaceToggle =
                mCatalogWindow.GetChildByID(
                    NormalInterfaceToggleButtonID,
                    true
                ) as Button;

            mExpandedInterfaceToggle =
                mExpandableGrid.GetChildByID(
                    ExpandedInterfaceToggleButtonID,
                    true
                ) as Button;
        }

        private static void RebindSearch(
            ref TextEdit current,
            TextEdit next)
        {
            if (object.ReferenceEquals(
                current,
                next))
            {
                return;
            }

            if (current != null)
            {
                current.TextChange -=
                    OnTextChange;

                current.FocusAcquired -=
                    OnSearchFocusAcquired;

                current.FocusLost -=
                    OnSearchFocusLost;
            }

            current = next;

            if (current == null)
            {
                return;
            }

            current.TextChange -=
                OnTextChange;

            current.FocusAcquired -=
                OnSearchFocusAcquired;

            current.FocusLost -=
                OnSearchFocusLost;

            if (current.Caption != mCurrentText)
            {
                current.Caption =
                    mCurrentText;
            }

            current.TextChange +=
                OnTextChange;

            current.FocusAcquired +=
                OnSearchFocusAcquired;

            current.FocusLost +=
                OnSearchFocusLost;
        }

        private static void RebindClearSearch(
            ref Button current,
            Button next)
        {
            if (object.ReferenceEquals(
                current,
                next))
            {
                return;
            }

            if (current != null)
            {
                current.Click -=
                    OnClearSearchClick;
            }

            current = next;

            if (current != null)
            {
                current.TooltipText =
                    Localization.LocalizeString(
                        "Jojobou/BetterBuild/CatalogSearch:ClearSearchTooltip",
                        new object[0]
                    );

                current.Click -=
                    OnClearSearchClick;

                current.Click +=
                    OnClearSearchClick;
            }
        }

        private static void OnSaveClick(
            WindowBase sender,
            UIButtonClickEventArgs eventArgs)
        {
            QuickSaveButton.SaveInPlace(mController, sender);
        }

        private static void OnClearSearchClick(
            WindowBase sender,
            UIButtonClickEventArgs eventArgs)
        {
            if (mController == null)
            {
                return;
            }

            /*
             * The X clears the current search, restores the placeholder in
             * Normal + Expanded, and restores the complete active catalog.
             *
             * SetSearchTextEverywhere temporarily detaches TextChange, so
             * the localized placeholder is never interpreted as a real search query.
             */
            mCurrentQuery = "";
            mCurrentText = SearchPlaceholder;
            mPlaceholderMode = true;

            SetSearchTextEverywhere(
                SearchPlaceholder
            );

            RestoreCatalog();
        }

        private static void RebindMoveObjects(
            ref Button current,
            Button next)
        {
            if (object.ReferenceEquals(
                current,
                next))
            {
                return;
            }

            if (current != null)
            {
                current.Click -=
                    OnMoveObjectsClick;
            }

            current = next;

            if (current != null)
            {
                current.Click -=
                    OnMoveObjectsClick;

                current.Click +=
                    OnMoveObjectsClick;
            }
        }

        private static void OnMoveObjectsClick(
            WindowBase sender,
            UIButtonClickEventArgs eventArgs)
        {
            /*
             * Some stable Buy versions keep the MoveObjects helpers private.
             * Build therefore sends the same native cheat command directly,
             * then updates the SAME private static sEnabled field used by Buy.
             *
             * Result:
             * - no dependency on public helper methods
             * - Buy/Build checkbox state stays synchronized
             * - the working Buy MoveObjectsToggle class remains untouched
             */
            bool enabled =
                eventArgs.ButtonSelected;

            CommandSystem.ExecuteCommandString(
                enabled
                    ? "moveObjects on"
                    : "moveObjects off"
            );

            if (SharedMoveObjectsStateField != null)
            {
                SharedMoveObjectsStateField.SetValue(
                    null,
                    enabled
                );
            }

            SyncMoveObjectsButtons();
        }

        private static bool GetSharedMoveObjectsState()
        {
            if (SharedMoveObjectsStateField == null)
            {
                return false;
            }

            object value =
                SharedMoveObjectsStateField.GetValue(
                    null
                );

            return
                value is bool &&
                (bool)value;
        }

        private static void SyncMoveObjectsButtons()
        {
            bool enabled =
                GetSharedMoveObjectsState();

            string tooltip =
                Localization.LocalizeString(
                    "Jojobou/BetterBuild/MoveObjectsToggle:Tooltip",
                    new object[0]
                );

            SyncMoveButton(
                mNormalMoveObjects,
                enabled,
                tooltip
            );

            SyncMoveButton(
                mExpandedMoveObjects,
                enabled,
                tooltip
            );
        }

        private static void SyncMoveButton(
            Button button,
            bool enabled,
            string tooltip)
        {
            if (button == null)
            {
                return;
            }

            button.Selected =
                enabled;

            button.TooltipText =
                tooltip;
        }

        private static void OnExpandChanged()
        {
            RefreshBindings();
            UpdateVisibility();
            SyncMoveObjectsButtons();
        }

        private static void UpdateVisibility()
        {
            if (mExpandableGrid == null)
            {
                return;
            }

            bool expanded =
                mExpandableGrid.Expanded;

            /*
             * The B button follows ONLY the catalog layout.
             * It must stay available even while the Better Build interface
             * itself is hidden.
             */
            // Never show both B buttons at once.
            if (mNormalInterfaceToggle != null)
            {
                mNormalInterfaceToggle.Visible =
                    !expanded;
            }

            if (mExpandedInterfaceToggle != null)
            {
                mExpandedInterfaceToggle.Visible =
                    expanded;
            }

            /*
             * All OTHER normal Better Build controls must respect the shared
             * InterfaceToggle state. This prevents BuildCatalogUI from
             * making them visible again after the player hides the interface
             * and then changes category or Normal / Expanded state.
             */
            bool normalControlsVisible =
                !expanded &&
                BetterBuildInterfaceToggle.InterfaceVisible;

            if (mNativeFilterButton != null)
            {
                mNativeFilterButton.Visible =
                    normalControlsVisible;

                if (!normalControlsVisible)
                {
                    mNativeFilterButton.Selected =
                        false;
                }
            }

            if (mNormalSearchWindow != null)
            {
                mNormalSearchWindow.Visible =
                    normalControlsVisible;
            }

            if (mNormalMoveObjects != null)
            {
                mNormalMoveObjects.Visible =
                    normalControlsVisible;
            }

            if (mNormalAllCatalog != null)
            {
                mNormalAllCatalog.Visible =
                    normalControlsVisible;
            }

            if (mNormalSave != null)
            {
                mNormalSave.Visible =
                    normalControlsVisible;
            }

            /*
             * The DLC/CC popup itself is one native shared panel.
             * Close it whenever its normal-mode button is not available.
             */
            if (!normalControlsVisible &&
                mController != null &&
                CatalogProductFilterField != null)
            {
                CatalogProductFilter panel =
                    CatalogProductFilterField.GetValue(
                        mController
                    ) as CatalogProductFilter;

                if (panel != null)
                {
                    panel.Visible = false;
                }
            }
        }

        // ============================================================
        // DLC/CC PANEL POSITION
        // ============================================================

        private static void RebindFilterPanel()
        {
            CatalogProductFilter next = null;

            if (mController != null &&
                CatalogProductFilterField != null)
            {
                next =
                    CatalogProductFilterField.GetValue(
                        mController
                    ) as CatalogProductFilter;
            }

            if (!object.ReferenceEquals(
                    mFilterPanel,
                    next))
            {
                if (mFilterPanel != null)
                {
                    mFilterPanel.VisibilityChange -=
                        OnFilterPanelVisibilityChange;

                    mFilterPanel.FiltersChanged -=
                        OnFilterPanelFiltersChanged;
                }

                mFilterPanel = next;
            }

            if (mFilterPanel != null)
            {
                mFilterPanel.VisibilityChange -=
                    OnFilterPanelVisibilityChange;

                mFilterPanel.VisibilityChange +=
                    OnFilterPanelVisibilityChange;

                // After the game's own handler: the Filter button gets its icon back.
                mFilterPanel.FiltersChanged -=
                    OnFilterPanelFiltersChanged;

                mFilterPanel.FiltersChanged +=
                    OnFilterPanelFiltersChanged;
            }
        }

        private static void RebindNativeFilterButton()
        {
            if (!object.ReferenceEquals(
                    mBoundFilterButton,
                    mNativeFilterButton))
            {
                if (mBoundFilterButton != null)
                {
                    mBoundFilterButton.Click -=
                        OnNativeFilterClick;
                }

                mBoundFilterButton =
                    mNativeFilterButton;
            }

            if (mBoundFilterButton != null)
            {
                mBoundFilterButton.Click -=
                    OnNativeFilterClick;

                mBoundFilterButton.Click +=
                    OnNativeFilterClick;
            }
        }

        private static void OnNativeFilterClick(
            WindowBase sender,
            UIButtonClickEventArgs eventArgs)
        {
            /*
             * Fallback only: EA's own click handler runs first, puts the
             * panel inside this button and shows it (VisibilityChange).
             */
            PositionFilterPanel();
        }

        // The game gives the Filter button its own "*" icon at each change of the
        // filters: Better Build's icon is put back (FilterButtonIcon).
        private static void OnFilterPanelFiltersChanged()
        {
            FilterButtonIcon.Restore(
                mFilterPanel != null
                    ? mFilterPanel.Tag as Button
                    : null);
        }

        private static void OnFilterPanelVisibilityChange(
            WindowBase sender,
            UIVisibilityChangeEventArgs eventArgs)
        {
            // The game turns its Filter buttons on or off with the list,
            // with no event of the buttons: the toolbar shows it.
            BetterBuildToolbar.RefreshAll();
            PositionFilterPanel();
        }

        private static void PositionFilterPanel()
        {
            try
            {
                if (mFilterPanel == null ||
                    !mFilterPanel.Visible ||
                    mFilterPanel.Parent == null)
                {
                    return;
                }

                Button filterButton =
                    mNativeFilterButton;

                if (filterButton == null ||
                    !filterButton.Visible ||
                    !filterButton.Selected ||
                    mExpandableGrid == null ||
                    mExpandableGrid.Expanded)
                {
                    return;
                }

                /*
                 * EA opens the panel inside the filter button of the
                 * current catalog; Better Build then moves it next to
                 * that button. Any other case is left to EA.
                 */
                if (!mFilterPanel.Parent.Equals(
                        filterButton) &&
                    !mFilterPanel.Parent.Equals(
                        filterButton.Parent))
                {
                    return;
                }

                /*
                 * Same rule as Buy: centred on the filter checkbox,
                 * just above the Better Build row.
                 */
                Vector2 filterTopLeft =
                    filterButton.WindowToScreen(
                        new Vector2(0f, 0f)
                    );

                float filterCenterX =
                    filterTopLeft.x +
                    (filterButton.Area.Width / 2f);

                float panelWidth =
                    mFilterPanel.Area.Width;

                float panelHeight =
                    mFilterPanel.Area.Height;

                Vector2 targetScreen =
                    new Vector2(
                        filterCenterX -
                        (panelWidth / 2f) +
                        FilterPanelOffsetX,
                        filterTopLeft.y -
                        panelHeight -
                        FilterPanelGap +
                        FilterPanelOffsetY
                    );

                // Area is in the parent's coordinates.
                Vector2 targetLocal =
                    mFilterPanel.Parent.ScreenToWindow(
                        targetScreen
                    );

                Rect area = mFilterPanel.Area;

                area.Set(
                    targetLocal.x,
                    targetLocal.y,
                    targetLocal.x + panelWidth,
                    targetLocal.y + panelHeight
                );

                mFilterPanel.Area = area;
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BuildCatalogUI.PositionFilterPanel", bbLogged);

                // Placement must never break Build mode.
            }
        }

        private static void OnTextChange(
            WindowBase sender,
            UITextChangeEventArgs eventArgs)
        {
            TextEdit textEdit =
                sender as TextEdit;

            if (textEdit == null ||
                mController == null ||
                mUpdatingSearchBoxes)
            {
                return;
            }

            string rawText =
                textEdit.Caption;

            if (rawText == null)
            {
                rawText = "";
            }

            mCurrentText = rawText;

            SyncSearchBoxes(
                textEdit,
                rawText
            );

            /*
             * Same manual placeholder behavior as the stable Buy search.
             */
            if (mPlaceholderMode)
            {
                if (rawText.Length == 0)
                {
                    mPlaceholderMode = false;
                    mCurrentQuery = "";
                    RestoreCatalog();
                    return;
                }

                if (SearchPlaceholder.StartsWith(
                        rawText,
                        StringComparison.Ordinal))
                {
                    mCurrentQuery = "";
                    return;
                }

                mPlaceholderMode = false;
            }

            string query =
                rawText.Trim();

            mCurrentQuery =
                query;

            if (query.Length == 0)
            {
                RestoreCatalog();
                return;
            }

            ScheduleSearch(
                query
            );
        }

        /*
         * Same short wait as the Buy search: one search after the last
         * keystroke instead of one per letter.
         */
        private const float SearchDelayMs = 180f;

        private static int sSearchToken;

        private static void ScheduleSearch(
            string query)
        {
            int token = ++sSearchToken;

            Sims3.Gameplay.Function run =
                delegate
                {
                    // A newer keystroke, a clear or a detach replaced it.
                    if (token != sSearchToken ||
                        mController == null)
                    {
                        return;
                    }

                    try
                    {
                        SearchCatalog(
                            query
                        );
                    }
                    catch (Exception exception)
                    {
                        BetterBuildLog.Error(
                            "BuildCatalogUI.ScheduleSearch",
                            exception
                        );
                    }
                };

            try
            {
                Simulator.AddObject(
                    new Sims3.Gameplay.OneShotFunctionTask(
                        run,
                        StopWatch.TickStyles.Milliseconds,
                        SearchDelayMs
                    )
                );
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "BuildCatalogUI.ScheduleSearch (schedule)",
                    exception
                );

                run();
            }
        }

        private static void OnSearchFocusAcquired(
            WindowBase sender,
            UIFocusChangeEventArgs eventArgs)
        {
            /*
             * The game sends focus events for TWO things: the keyboard
             * (a click in the box) and the mouse (the cursor merely being
             * over the box). Only the keyboard one is a real focus change.
             * Reacting to the mouse one made the placeholder come back as
             * soon as the cursor left the box.
             */
            if (eventArgs == null ||
                eventArgs.InputContext != InputContext.kICKeyboard)
            {
                return;
            }

            TextEdit textEdit =
                sender as TextEdit;

            if (textEdit == null ||
                mUpdatingSearchBoxes ||
                textEdit.Caption != SearchPlaceholder)
            {
                return;
            }

            /*
             * The placeholder is visual only. As soon as the user focuses
             * the search box, switch to a real empty input.
             */
            mCurrentText = "";
            mPlaceholderMode = false;

            SetSearchTextEverywhere(
                ""
            );
        }

        private static void OnSearchFocusLost(
            WindowBase sender,
            UIFocusChangeEventArgs eventArgs)
        {
            /*
             * The game sends focus events for TWO things: the keyboard
             * (a click in the box) and the mouse (the cursor merely being
             * over the box). Only the keyboard one is a real focus change.
             * Reacting to the mouse one made the placeholder come back as
             * soon as the cursor left the box.
             */
            if (eventArgs == null ||
                eventArgs.InputContext != InputContext.kICKeyboard)
            {
                return;
            }

            TextEdit textEdit =
                sender as TextEdit;

            if (textEdit == null ||
                mUpdatingSearchBoxes ||
                !String.IsNullOrEmpty(
                    mCurrentQuery) ||
                !String.IsNullOrEmpty(
                    textEdit.Caption))
            {
                return;
            }

            mCurrentText =
                SearchPlaceholder;

            mPlaceholderMode =
                true;

            SetSearchTextEverywhere(
                SearchPlaceholder
            );
        }

        private static void SyncSearchBoxes(
            TextEdit source,
            string text)
        {
            mUpdatingSearchBoxes =
                true;

            try
            {
                SyncSearchBox(
                    mNormalSearch,
                    source,
                    text
                );

                SyncSearchBox(
                    mExpandedSearch,
                    source,
                    text
                );
            }
            finally
            {
                mUpdatingSearchBoxes =
                    false;
            }
        }

        private static void SyncSearchBox(
            TextEdit edit,
            TextEdit source,
            string text)
        {
            if (edit == null ||
                edit == source ||
                edit.Caption == text)
            {
                return;
            }

            edit.TextChange -=
                OnTextChange;

            edit.Caption = text;

            edit.TextChange +=
                OnTextChange;
        }

        private static void SetSearchTextEverywhere(
            string text)
        {
            mUpdatingSearchBoxes =
                true;

            try
            {
                SetSearchText(
                    mNormalSearch,
                    text
                );

                SetSearchText(
                    mExpandedSearch,
                    text
                );
            }
            finally
            {
                mUpdatingSearchBoxes =
                    false;
            }
        }

        private static void SetSearchText(
            TextEdit edit,
            string text)
        {
            if (edit == null)
            {
                return;
            }

            edit.TextChange -=
                OnTextChange;

            edit.Caption = text;

            edit.TextChange +=
                OnTextChange;
        }

        private static void SearchCatalog(
            string query)
        {
            if (mController == null ||
                mCatalogGrid == null ||
                GetProductListMethod == null ||
                GetPresetListMethod == null ||
                PopulateCatalogMethod == null)
            {
                return;
            }

            try
            {
                object tool =
                    GetFieldValue(
                        CurrentCatalogToolField
                    );

                object productType =
                    GetFieldValue(
                        CurrentCatalogProductField
                    );

                uint category =
                    GetUIntField(
                        CatalogFilterField
                    );

                if (tool == null ||
                    productType == null)
                {
                    return;
                }

                List<string> words =
                    ParseQuery(
                        query
                    );

                List<object> currentPresets =
                    GetListField(
                        PresetListField
                    );

                if (currentPresets != null)
                {
                    List<object> source =
                        GetPresetListMethod.Invoke(
                            mController,
                            new object[]
                            {
                                tool,
                                productType,
                                category
                            }
                        ) as List<object>;

                    List<object> filtered =
                        FilterItems(
                            source,
                            words
                        );

                    SetFieldValue(
                        PresetListField,
                        filtered
                    );

                    SetFieldValue(
                        ProductListField,
                        null
                    );

                    SetFieldValue(
                        UnfilteredProductListField,
                        null
                    );
                }
                else
                {
                    List<object> source =
                        GetProductListMethod.Invoke(
                            mController,
                            new object[]
                            {
                                tool,
                                productType,
                                category
                            }
                        ) as List<object>;

                    List<object> filtered =
                        FilterItems(
                            source,
                            words
                        );

                    SetFieldValue(
                        ProductListField,
                        filtered
                    );

                    SetFieldValue(
                        UnfilteredProductListField,
                        new List<object>(
                            filtered
                        )
                    );

                    SetFieldValue(
                        PresetListField,
                        null
                    );
                }

                mCatalogGrid.SelectedItem =
                    -1;

                PopulateCatalogMethod.Invoke(
                    mController,
                    new object[]
                    {
                        mCatalogGrid,
                        productType,
                        category
                    }
                );
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BuildCatalogUI.SearchCatalog", bbLogged);

                /*
                 * Search must never break Build mode.
                 * A failed search simply leaves the current catalog state.
                 */
            }
        }

        private static void RestoreCatalog()
        {
            // Cancels a search that is still waiting to run.
            sSearchToken++;

            if (mController == null ||
                RebuildCatalogMethod == null)
            {
                return;
            }

            try
            {
                RebuildCatalogMethod.Invoke(
                    mController,
                    null
                );
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BuildCatalogUI.RestoreCatalog", bbLogged);
            }
        }

        private static List<object> FilterItems(
            List<object> source,
            List<string> words)
        {
            List<object> result =
                new List<object>();

            if (source == null)
            {
                return result;
            }

            foreach (object item in source)
            {
                BuildBuyProduct product =
                    item as BuildBuyProduct;

                if (product == null)
                {
                    BuildBuyPreset preset =
                        item as BuildBuyPreset;

                    if (preset != null)
                    {
                        product =
                            preset.Product;
                    }
                }

                if (product != null &&
                    ProductMatches(
                        product,
                        words))
                {
                    result.Add(
                        item
                    );
                }
            }

            return result;
        }

        private static bool ProductMatches(
            BuildBuyProduct product,
            List<string> words)
        {
            string searchableName;

            if (!sSearchableNameCache.TryGetValue(
                    product,
                    out searchableName))
            {
                string localizedName =
                    Responder.Instance.LocalizationModel
                        .FillInTokens(
                            false,
                            product.CatalogName,
                            new object[0]
                        );

                searchableName =
                    NormalizeText(
                        localizedName
                    );

                sSearchableNameCache[product] =
                    searchableName;
            }

            foreach (string word in words)
            {
                if (searchableName.IndexOf(
                        word,
                        StringComparison.Ordinal) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static List<string> ParseQuery(
            string query)
        {
            List<string> words =
                new List<string>();

            string[] pieces =
                query.Split(
                    new char[] { ' ' },
                    StringSplitOptions.RemoveEmptyEntries
                );

            foreach (string piece in pieces)
            {
                string word =
                    NormalizeText(
                        piece
                    );

                if (word.Length > 0)
                {
                    words.Add(
                        word
                    );
                }
            }

            return words;
        }

        private static string NormalizeText(
            string text)
        {
            if (String.IsNullOrEmpty(
                    text))
            {
                return "";
            }

            return
                text.Trim()
                    .ToLowerInvariant();
        }

        private static object GetFieldValue(
            FieldInfo field)
        {
            if (field == null ||
                mController == null)
            {
                return null;
            }

            return
                field.GetValue(
                    mController
                );
        }

        private static uint GetUIntField(
            FieldInfo field)
        {
            object value =
                GetFieldValue(
                    field
                );

            if (value is uint)
            {
                return
                    (uint)value;
            }

            return 0U;
        }

        private static List<object> GetListField(
            FieldInfo field)
        {
            object value =
                GetFieldValue(
                    field
                );

            return
                value as List<object>;
        }

        private static void SetFieldValue(
            FieldInfo field,
            object value)
        {
            if (field == null ||
                mController == null)
            {
                return;
            }

            field.SetValue(
                mController,
                value
            );
        }

        private static void OnControllerDetach(
            WindowBase sender,
            UIEventArgs eventArgs)
        {
            DetachAll();
        }

        private static void DetachCurrentCatalog()
        {
            UnbindSearch(
                ref mNormalSearch
            );

            UnbindSearch(
                ref mExpandedSearch
            );

            UnbindClearSearch(
                ref mNormalClearSearch
            );

            UnbindClearSearch(
                ref mExpandedClearSearch
            );

            UnbindMoveObjects(
                ref mNormalMoveObjects
            );

            UnbindMoveObjects(
                ref mExpandedMoveObjects
            );

            if (mExpandableGrid != null)
            {
                mExpandableGrid.ExpandChanged -=
                    OnExpandChanged;
            }

            if (mBoundFilterButton != null)
            {
                mBoundFilterButton.Click -=
                    OnNativeFilterClick;
            }

            mBoundFilterButton = null;

            mCatalogGrid = null;
            mCatalogWindow = null;
            mExpandableGrid = null;
            mNativeFilterButton = null;

            mNormalSearchWindow = null;
            mNormalAllCatalog = null;
            mExpandedAllCatalog = null;
            if (mNormalSave != null)
            {
                mNormalSave.Click -= OnSaveClick;
            }

            if (mExpandedSave != null)
            {
                mExpandedSave.Click -= OnSaveClick;
            }

            mNormalSave = null;
            mExpandedSave = null;
            mNormalInterfaceToggle = null;
            mExpandedInterfaceToggle = null;
        }

        private static void DetachAll()
        {
            DetachCurrentCatalog();

            if (mController != null)
            {
                mController.Detach -=
                    OnControllerDetach;
            }

            if (mFilterPanel != null)
            {
                mFilterPanel.VisibilityChange -=
                    OnFilterPanelVisibilityChange;

                mFilterPanel.FiltersChanged -=
                    OnFilterPanelFiltersChanged;
            }

            mFilterPanel = null;

            mController = null;

            mCurrentQuery = "";
            mCurrentText = SearchPlaceholder;
            mPlaceholderMode = true;
            mUpdatingSearchBoxes = false;

            sSearchableNameCache.Clear();
        }

        private static void UnbindSearch(
            ref TextEdit textEdit)
        {
            if (textEdit != null)
            {
                textEdit.TextChange -=
                    OnTextChange;

                textEdit.FocusAcquired -=
                    OnSearchFocusAcquired;

                textEdit.FocusLost -=
                    OnSearchFocusLost;
            }

            textEdit = null;
        }

        private static void UnbindClearSearch(
            ref Button button)
        {
            if (button != null)
            {
                button.Click -=
                    OnClearSearchClick;
            }

            button = null;
        }

        private static void UnbindMoveObjects(
            ref Button button)
        {
            if (button != null)
            {
                button.Click -=
                    OnMoveObjectsClick;
            }

            button = null;
        }
    }
}