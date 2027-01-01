// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - when its changes reach the game's screens (BetterBuildUiDelta).
 *
 * Each hook replaces one method of the game that runs only for Better Build's own screens,
 * at the start of the screen's Init, before the game's code looks at its windows:
 *
 *   Buy               BuyController.InitBuyPuck       (the first thing BuyController.Init does)
 *   Build             BBCompositorManager.Load        (the first thing BuildController.Init does)
 *   Create-a-Style    CASCompositorController.Load    (it loads the panel; its Init does nothing
 *                                                      with the windows, StartupInit comes later)
 *   Edit Town, and the catalog cells: ItemGrid.AddItem (CatalogItemHD), for a grid of these
 *                                                      screens only
 *
 * None of these is a method Better CAS replaces (it hooks UIManager.IsCustomControl, and the
 * Create-a-Sim panels): the two mods never replace each other's hooks, and each works alone.
 * None is virtual (a replaced virtual method breaks the game's method tables). MonoPatcher
 * cannot call the game's own method from its replacement: each replacement does what the
 * game's did, the same steps, through reflection where the game's members are private.
 * The patch classes hold only the replacements (MonoPatcher replaces every method of the
 * class that has a twin in the game's class); the work is in BetterBuildUiDeltaHooks.
 */
using System;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterBuildByJojobou
{
    [TypePatch(typeof(BuyController))]
    public class BuyControllerPatch_UiDelta
    {
        // Replaces BuyController.InitBuyPuck (public, called once, first, by Init).
        public void InitBuyPuck()
        {
            BetterBuildUiDeltaHooks.InitBuyPuck((BuyController)(object)this);
        }
    }

    [TypePatch(typeof(BBCompositorManager))]
    public class BBCompositorManagerPatch_UiDelta
    {
        // Replaces BBCompositorManager.Load (public static), called first by BuildController.Init
        // (and later in BuyController.Init).
        public static void Load()
        {
            BetterBuildUiDeltaHooks.CompositorManagerLoad();
        }
    }

    [TypePatch(typeof(CASCompositorController))]
    public class CASCompositorControllerPatch_UiDelta
    {
        // Replaces CASCompositorController.Load (public static): Buy, Build and Create-a-Sim.
        public static void Load()
        {
            BetterBuildUiDeltaHooks.CompositorLoad();
        }
    }

    internal static class BetterBuildUiDeltaHooks
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // ------------------------------------------------------------ Buy

        // BuyController.InitBuyPuck's own ControlIDs (UI.dll 1.67).
        private const uint BuyPuckFirstId = 2413817856U;
        private const uint BuyReturnButtonId = 2413820420U;

        internal static void InitBuyPuck(BuyController controller)
        {
            BetterBuildUiDelta.Screen("Buy", controller);

            // The game's InitBuyPuck, step by step. Without it Buy mode has no puck: a
            // failure here is a real error, logged and shown.
            try
            {
                object puck = Field(typeof(BuyController), "mPuckController", false).GetValue(controller);
                Type puckType = puck.GetType();
                MethodInfo init = puckType.GetMethod("Init", AnyInstance, null, new Type[]
                {
                    typeof(WindowBase), typeof(uint), typeof(bool), typeof(bool), typeof(bool), typeof(bool),
                    typeof(int), typeof(int), typeof(int), typeof(float), typeof(float)
                }, null);
                init.Invoke(puck, new object[]
                {
                    controller, BuyPuckFirstId, controller.mIsBuildModeAllowed, controller.mIsBuyModeAllowed, true, false,
                    StaticValue(typeof(BuyController), "kZoomIncrement"), StaticValue(typeof(BuyController), "kPitchIncrement"),
                    StaticValue(typeof(BuyController), "kYawIncrement"), StaticValue(typeof(BuyController), "kClickTime"),
                    StaticValue(typeof(BuyController), "kLerpTime")
                });
                FieldInfo callback = Field(puckType, "OnModeChangeCallback", true);
                MethodInfo handler = typeof(BuyController).GetMethod("OnModeChangeHandler", AnyInstance);
                Delegate added = Delegate.CreateDelegate(callback.FieldType, controller, handler);
                callback.SetValue(null, Delegate.Combine(callback.GetValue(null) as Delegate, added));

                object model = Field(typeof(BuyController), "mBuyModel", false).GetValue(controller);
                IBuyModel buyModel = model as IBuyModel;
                if (buyModel != null && buyModel.FromGameEntry)
                {
                    puckType.GetMethod("SetReturnButtonTooltip", AnyInstance).Invoke(puck, new object[]
                    {
                        Responder.Instance.LocalizationModel.LocalizeString("Ui/Tooltip/GameEntry/EditTown:ReturnTo")
                    });
                    Button button = controller.GetChildByID(BuyReturnButtonId, true) as Button;
                    StdDrawable drawing = button != null ? button.Drawable as StdDrawable : null;
                    if (drawing != null)
                    {
                        drawing[DrawableBase.ControlStates.kNormal] = Png("puck_modes_mapview_normal_r2");
                        drawing[DrawableBase.ControlStates.kDisabled] = Png("puck_modes_mapview_di_r2");
                        drawing[DrawableBase.ControlStates.kHighlighted] = Png("puck_modes_mapview_hi_r2");
                        drawing[DrawableBase.ControlStates.kActive] = Png("puck_modes_mapview_active_r2");
                        drawing[DrawableBase.ControlStates.kCheckedActive] = Png("puck_modes_mapview_active_r2");
                        drawing[DrawableBase.ControlStates.kCheckedDisabled] = Png("puck_modes_mapview_active_r2");
                        drawing[DrawableBase.ControlStates.kCheckedNormal] = Png("puck_modes_mapview_active_r2");
                        drawing[DrawableBase.ControlStates.kCheckedHighlighted] = Png("puck_modes_mapview_active_r2");
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Error("BetterBuildUiDeltaHooks.InitBuyPuck", bbError);
            }
        }

        private static UIImage Png(string name)
        {
            return UIManager.LoadUIImage(ResourceKey.CreatePNGKey(name, 0U));
        }

        // ------------------------------------------------------------ Build

        private static readonly FieldInfo BuildControllerField =
            typeof(BuildController).GetField("sController", AnyStatic);

        internal static void CompositorManagerLoad()
        {
            // Build mode being made: its BuildController exists (its constructor names it)
            // and its Init has just begun. Buy calls this too, later, with no Build mode.
            try
            {
                BuildController build = BuildControllerField != null ? BuildControllerField.GetValue(null) as BuildController : null;
                if (build != null && !build.InitCalled)
                {
                    BetterBuildUiDelta.Screen("Build", build);
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Error("BetterBuildUiDeltaHooks.Build", bbError);
            }

            // The game's BBCompositorManager.Load.
            if (BBCompositorManager.Instance == null)
            {
                Field(typeof(BBCompositorManager), "sController", true).SetValue(null, new BBCompositorManager());
                CASCompositorController.Load();
            }
        }

        // ------------------------------------------------------------ Create-a-Style

        internal static void CompositorLoad()
        {
            // The game's CASCompositorController.Load, then Better Build's changes to the panel.
            string name = Responder.Instance.CASModel.CASMode != CASMode.CreateABot ? "CASCompositor" : "CABCompositor";
            FieldInfo layoutField = Field(typeof(CASCompositorController), "sLayout", true);
            if (layoutField.GetValue(null) != null)
            {
                return;
            }
            Layout layout = UIManager.LoadLayoutAndAddToWindow(ResourceKey.CreateUILayoutKey(name, 0U), UICategory.CAS);
            layoutField.SetValue(null, layout);
            CASCompositorController controller = layout != null ? layout.GetWindowByExportID(1) as CASCompositorController : null;
            Field(typeof(CASCompositorController), "sController", true).SetValue(null, controller);
            if (controller == null)
            {
                if (layout != null)
                {
                    layout.Shutdown();
                    layout.Dispose();
                }
                layoutField.SetValue(null, null);
                return;
            }
            BetterBuildUiDelta.Screen(name, controller);
        }

        // ------------------------------------------------------------ Edit Town and the cells

        private const string EditTownPanel = "EditTownNeighborhoodPloppablesPanel";

        private static ItemGrid sGrid;
        private static uint sGridHandle;
        private static bool sGridOurs;

        /// <summary>
        /// Called by ItemGrid.AddItem (CatalogItemHD) before a cell goes in a grid: true when
        /// the grid is one of Better Build's screens (Buy, Build, Edit Town's decorations,
        /// Create-a-Style), whose cells get Better Build's changes. The first time it meets
        /// Edit Town's grid, Edit Town's panel gets its changes (the panel's Init fills its
        /// grid at once: this is before the first cell).
        /// </summary>
        internal static bool OurGrid(ItemGrid grid)
        {
            uint handle = BetterBuildBorrow.Handle(grid);
            if (handle != 0U && handle == sGridHandle && ReferenceEquals(grid, sGrid))
            {
                return sGridOurs;
            }
            bool ours = false;
            WindowBase panel = null;
            for (WindowBase step = grid.Parent; step != null; step = step.Parent)
            {
                if (step is BuyController || step is BuildController || step is CASCompositorController)
                {
                    ours = true;
                    break;
                }
                if (step.GetType().Name == EditTownPanel)
                {
                    ours = true;
                    panel = step;
                    break;
                }
            }
            sGrid = grid;
            sGridHandle = handle;
            sGridOurs = ours;
            if (panel != null)
            {
                BetterBuildUiDelta.Screen(EditTownPanel, panel);
            }
            return ours;
        }

        // ------------------------------------------------------------ reflection

        private static FieldInfo Field(Type type, string name, bool isStatic)
        {
            FieldInfo field = type.GetField(name, isStatic ? AnyStatic : AnyInstance);
            if (field == null)
            {
                throw new MissingFieldException(type.Name, name);
            }
            return field;
        }

        private static object StaticValue(Type type, string name)
        {
            return Field(type, name, true).GetValue(null);
        }
    }
}
