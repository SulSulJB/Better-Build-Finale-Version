// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.BetterBuildPlacement;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace BetterBuildByJojobou
{
    /*
     * The game's undo and redo buttons (Buy and Build modes) also undo and redo what the
     * manipulation mode and the placement shortcuts did.
     *
     * The placement module keeps a journal of its own operations (a handle's move, turn, tilt
     * or size, Straighten, Cancel, the shortcuts' gestures), each one placed among the game's
     * own operations by the length of the game's undo list when it was made. Ctrl+Z and
     * Ctrl+Y reach the journal through the scene window's triggers; the buttons do not: the
     * game's handler of each button is taken off and called from here, after the journal has
     * had its turn (PlacementTools.BBUndo / BBRedo: true when an operation of the journal was
     * undone or redone alone).
     *
     * The game turns a button off when its own list is empty. With operations in the journal
     * the button is kept on (the game's list lengths are followed here to turn it off again
     * when both are empty).
     *
     * No method of the game is replaced: the game's handlers are reached by reflection, and
     * left where they are if they cannot be taken off and put back.
     *
     * Each button has its own handler here. (One handler for both, telling them apart by the
     * window the click came from, left the buttons dead: the game hands out a new object for
     * a window it has not looked up lately, so the button hooked and the click's sender were
     * two objects for one button, nothing matched, and the game's own undo was never called.
     * Seen in game.) Whatever happens here, the game's handler is called unless the journal
     * did the work.
     */
    internal static class PlacementHistoryButtons
    {
        private sealed class Hooked
        {
            internal Button Button;
            internal UIEventHandler<UIButtonClickEventArgs> Game;
            internal bool Undo;
        }

        private static WindowBase sController;
        private static readonly List<Hooked> sHooked = new List<Hooked>();
        private static Hooked sUndo;
        private static Hooked sRedo;
        private static bool sWorldHooked;
        private static bool sKnown;
        private static uint sGameUndo;
        private static uint sGameRedo;
        private static int sTicks;

        internal static void Attach(WindowBase controller, uint undoId, uint redoId, string undoHandler, string redoHandler)
        {
            if (controller == null || object.ReferenceEquals(controller, sController))
            {
                return;
            }

            try
            {
                Detach();
                sController = controller;
                sController.Detach += OnControllerDetach;
                sController.Tick += OnTick;

                Hook(controller, undoId, undoHandler, true);
                Hook(controller, redoId, redoHandler, false);

                if (!sWorldHooked)
                {
                    World.OnUndoRedoStateChangeCallback += OnGameHistoryChange;
                    sWorldHooked = true;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("PlacementHistoryButtons.Attach", exception);
            }
        }

        private static void Hook(WindowBase controller, uint id, string handler, bool undo)
        {
            Button button = controller.GetChildByID(id, true) as Button;
            MethodInfo method = controller.GetType().GetMethod(handler,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (button == null || method == null)
            {
                return;
            }

            UIEventHandler<UIButtonClickEventArgs> game =
                (UIEventHandler<UIButtonClickEventArgs>)Delegate.CreateDelegate(
                    typeof(UIEventHandler<UIButtonClickEventArgs>), controller, method);

            if (game == null || !Removable(game, controller, method))
            {
                return;
            }

            Hooked hooked = new Hooked();
            hooked.Button = button;
            hooked.Game = game;
            hooked.Undo = undo;

            // The game's handler off, ours on: ours calls the game's.
            button.Click -= game;

            if (undo)
            {
                sUndo = hooked;
                button.Click += OnUndoClick;
            }
            else
            {
                sRedo = hooked;
                button.Click += OnRedoClick;
            }

            sHooked.Add(hooked);
        }

        // A delegate made by reflection takes the game's own (compiled) one off an event only
        // if the two are equal: checked on a list before anything of the game is touched.
        private static bool Removable(UIEventHandler<UIButtonClickEventArgs> made, object target, MethodInfo method)
        {
            try
            {
                UIEventHandler<UIButtonClickEventArgs> again =
                    (UIEventHandler<UIButtonClickEventArgs>)Delegate.CreateDelegate(
                        typeof(UIEventHandler<UIButtonClickEventArgs>), target, method);

                List<Delegate> list = new List<Delegate>();
                list.Add(again);
                return list.Remove(made);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void OnUndoClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            Click(sUndo, true, sender, eventArgs);
        }

        private static void OnRedoClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            Click(sRedo, false, sender, eventArgs);
        }

        private static void Click(Hooked hooked, bool undo, WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            try
            {
                // An object in the hand: the game's alone (it lets go of it instead). With
                // Create-a-Style open the journal still has its turn when its operation is the
                // latest thing done (the placement module tells which comes first).
                if (World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid &&
                    (undo ? PlacementTools.BBUndo() : PlacementTools.BBRedo()))
                {
                    if (eventArgs != null)
                    {
                        eventArgs.Handled = true;
                    }

                    Sync();
                    return;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("PlacementHistoryButtons.Click", exception);
            }

            // The game's own undo or redo, as if this class were not there.
            try
            {
                if (hooked != null && hooked.Game != null)
                {
                    hooked.Game(sender, eventArgs);
                }
                else
                {
                    UserToolUtils.UserToolGeneric(undo ? 100U : 101U, new ResourceKey(0UL, 0U, 0U));
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("PlacementHistoryButtons.Game", exception);
            }

            Sync();
        }

        private static bool DesignMode()
        {
            CASCompositorController compositor = CASCompositorController.Instance;
            return compositor != null && compositor.DesignModeToolActive;
        }

        private static void OnGameHistoryChange(object sender, EventArgs eventArgs)
        {
            World.UndoRedoStateChangeEventArgs change = eventArgs as World.UndoRedoStateChangeEventArgs;

            if (change != null)
            {
                sGameUndo = change.UndoListLen;
                sGameRedo = change.RedoListLen;
                sKnown = true;
            }
        }

        private static void OnTick(WindowBase sender, UIEventArgs eventArgs)
        {
            if (++sTicks % 6 == 0)
            {
                Sync();
            }
        }

        // A button on while the journal has something for it; off again when the journal and
        // the game's list are both empty (the game's lengths are known from its first change).
        private static void Sync()
        {
            try
            {
                if (sHooked.Count == 0)
                {
                    return;
                }

                // Create-a-Style open: the game turns the buttons on and off by its own
                // history; a button is only ever turned on here then.
                bool design = DesignMode();

                foreach (Hooked hooked in sHooked)
                {
                    if (hooked.Button == null || hooked.Button.Disposed)
                    {
                        continue;
                    }

                    bool ours = hooked.Undo ? PlacementTools.BBCanUndo : PlacementTools.BBCanRedo;
                    bool games = (hooked.Undo ? sGameUndo : sGameRedo) != 0U;

                    if (ours)
                    {
                        if (!hooked.Button.Enabled)
                        {
                            hooked.Button.Enabled = true;
                        }
                    }
                    else if (!design && sKnown && hooked.Button.Enabled != games)
                    {
                        hooked.Button.Enabled = games;
                    }
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("PlacementHistoryButtons.Sync", exception);
            }
        }

        private static void OnControllerDetach(WindowBase sender, UIEventArgs eventArgs)
        {
            Detach();
        }

        private static void Detach()
        {
            try
            {
                foreach (Hooked hooked in sHooked)
                {
                    if (hooked.Button != null && !hooked.Button.Disposed)
                    {
                        if (hooked.Undo)
                        {
                            hooked.Button.Click -= OnUndoClick;
                        }
                        else
                        {
                            hooked.Button.Click -= OnRedoClick;
                        }

                        hooked.Button.Click += hooked.Game;
                    }
                }

                if (sController != null)
                {
                    sController.Detach -= OnControllerDetach;
                    sController.Tick -= OnTick;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("PlacementHistoryButtons.Detach", exception);
            }

            sHooked.Clear();
            sUndo = null;
            sRedo = null;
            sController = null;
        }
    }
}
