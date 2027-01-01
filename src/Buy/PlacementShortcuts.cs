// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.BetterBuildPlacement;
using Sims3.Gameplay.Utilities;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * The placement shortcuts' toggle (Buy and Build modes), left of the manipulation mode's.
     *
     * The shortcuts themselves are the placement module's (src/Placement, PlacementTools):
     * while an object is in the hand, Ctrl + mouse up / down (its height), Ctrl + Shift +
     * mouse (its tilt), the <> key + mouse up / down (its size, also for the manipulation mode's
     * selected object), Ctrl+A (the height of the last other object put down), all with the
     * game's undo and redo. This class turns those keys on and off with the toggle and gives
     * the module the scene window and its mouse events. A right click on the toggle opens
     * the keys guide (GuidePanel), which its tooltip points to.
     *
     * The module itself is on whenever Buy or Build mode is open: Alt (free, without slots;
     * wall objects anywhere on their wall), the heights and turns kept in the hand, resized
     * objects and the history are the same with the toggle on or off.
     */
    internal static class PlacementShortcuts
    {
        private const uint RoomWindowID = 0x00002000U;
        private const uint FunctionWindowID = 0x00002001U;
        private const uint CollectionWindowID = 0x00000410U;

        internal const uint ButtonID = 0x0BC50061U;

        private static WindowBase sController;
        private static readonly List<Button> sToggles = new List<Button>();
        private static bool sOn;

        internal static bool On
        {
            get { return sOn; }
        }

        // A gesture of the module under way (the cursor is its own meanwhile).
        internal static bool Busy
        {
            get { return PlacementTools.BBBusy; }
        }

        // Buy mode: the toggles of its three catalogs.
        internal static void Attach(BuyController controller)
        {
            if (controller == null)
            {
                return;
            }

            try
            {
                Use(controller);
                Bind(controller.GetChildByID(RoomWindowID, true));
                Bind(controller.GetChildByID(FunctionWindowID, true));
                Bind(controller.GetChildByID(CollectionWindowID, true));
                SyncToggles();
                PlacementTools.BBShortcutsAttach(UIManager.GetSceneWindow(), sOn);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("PlacementShortcuts.Attach", exception);
            }
        }

        // Build mode: the toggle of the catalog shown.
        internal static void Attach(BuildController controller, WindowBase catalog)
        {
            if (controller == null)
            {
                return;
            }

            try
            {
                Use(controller);
                Bind(catalog);
                SyncToggles();
                PlacementTools.BBShortcutsAttach(UIManager.GetSceneWindow(), sOn);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("PlacementShortcuts.Attach (Build)", exception);
            }
        }

        // Called by FreePlacementLock's mouse handler, after the manipulation mode's: the
        // module reads the keys held from every mouse event of the scene window.
        internal static bool OnSceneMouse(SceneMgrWindow scene, UIMouseEventArgs args)
        {
            return PlacementTools.BBBeforeMouse(scene, args);
        }

        private static void Use(WindowBase controller)
        {
            if (object.ReferenceEquals(sController, controller))
            {
                return;
            }

            Detach();
            sController = controller;
            sController.Detach -= OnControllerDetach;
            sController.Detach += OnControllerDetach;
        }

        private static void Bind(WindowBase catalog)
        {
            Button button = catalog != null ? catalog.GetChildByID(ButtonID, true) as Button : null;

            if (button == null)
            {
                return;
            }

            for (int i = sToggles.Count - 1; i >= 0; i--)
            {
                if (sToggles[i] == null || sToggles[i].Disposed)
                {
                    sToggles.RemoveAt(i);
                }
                else if (object.ReferenceEquals(sToggles[i], button))
                {
                    return;
                }
            }

            button.Click -= OnToggleClick;
            button.Click += OnToggleClick;
            button.MouseDown -= OnToggleMouseDown;
            button.MouseDown += OnToggleMouseDown;
            sToggles.Add(button);
        }

        // A right click on the toggle: the keys guide.
        private static void OnToggleMouseDown(WindowBase sender, UIMouseEventArgs eventArgs)
        {
            GuidePanel.OnButtonMouseDown(GuideTables.Keys, sender, eventArgs);
        }

        private static void OnToggleClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            sOn = eventArgs.ButtonSelected;
            SyncToggles();

            // A free placement locked by an Alt tap ends when the shortcuts are turned on or
            // off.
            FreePlacementLock.EndFreePlacement();
            PlacementTools.BBSetEnabled(sOn);
        }

        private static void SyncToggles()
        {
            string tooltip = Localization.LocalizeString(
                "Jojobou/BetterBuild/PlacementShortcuts:Tooltip", new object[0]);

            foreach (Button button in sToggles)
            {
                if (button == null || button.Disposed)
                {
                    continue;
                }

                button.Selected = sOn;
                button.TooltipText = tooltip;
                BetterBuildToolbar.Refresh(button);
            }
        }

        private static void OnControllerDetach(WindowBase sender, UIEventArgs eventArgs)
        {
            Detach();
        }

        private static void Detach()
        {
            PlacementTools.BBShortcutsDetach();

            // The mode is left: its panels go with it.
            GuidePanel.Close();
            SaveMenu.Close();

            try
            {
                if (sController != null)
                {
                    sController.Detach -= OnControllerDetach;
                }

                foreach (Button button in sToggles)
                {
                    if (button != null)
                    {
                        button.Click -= OnToggleClick;
                        button.MouseDown -= OnToggleMouseDown;
                    }
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("PlacementShortcuts.Detach", exception);
            }

            sToggles.Clear();
            sController = null;
        }
    }
}
