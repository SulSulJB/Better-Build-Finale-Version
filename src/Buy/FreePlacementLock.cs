// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.BetterBuildPlacement;
using Sims3.SimIFace;
using Sims3.UI;

// The switch below (NudgeCursorWhenIdle) is a constant: when it is turned off, the code it
// guards is skipped on purpose.
#pragma warning disable 0162

namespace BetterBuildByJojobou
{
    /*
     * Alt tap = free placement locked, at the current height.
     *
     * Alt held is the game's free placement (no snapping to slots / grid) for as long as it is
     * held. While an object is held with the hand tool, tapping Alt on its own (pressed and let
     * go quickly, the mouse still, nothing else pressed meanwhile):
     *   - locks the object's current height above the floor,
     *   - keeps the hand tool in that free placement as if Alt stayed held.
     * A held object is detached from its slot, so the slot it came from is free for other
     * objects. Tap Alt again, drop the object, or leave Buy mode to end it. Shift stays the
     * game's (Shift to place copies).
     *
     * How it works (read from the game's UI code): the scene window passes every mouse event
     * to the native hand tool together with the modifier keys (Shift / Control / Alt flags).
     * The hand tool takes "Alt is down" from that flag. While the mode is on we add the Alt
     * flag to each mouse move before the scene window forwards it. No real key is pressed and
     * no game file or method is replaced.
     *
     * Alt itself is seen as a key, through Better Build's own trigger table
     * (BetterBuildAltKey.triggers, taken before the hand tool's), and also on the
     * modifier flag of mouse events.
     *
     * This class also owns the scene window's mouse hook that the save button's menu, the
     * guides, the manipulation mode and the placement shortcuts read first.
     */
    internal static class FreePlacementLock
    {
        // Alt alone, as a trigger of the game's tool tables (userTools.triggers: AltKey).
        private const uint StateAlt = 0x02551012U;

        // A tap: Alt let go within this time, the cursor moved by no more than this.
        private const int TapMaxMs = 400;
        private const float TapMaxMove = 6f;

        private static SceneMgrWindow sScene;
        private static UIEventHandler<UIMouseEventArgs> sSceneMouseHandler;

        /*
         * Two members of the game's UI are not public: the scene window's own
         * mouse handler, and the field that holds a mouse event's modifier flags.
         * They are reached by reflection, so this compiles with the game's DLLs as
         * they are as well as with DLLs that have been made public.
         */
        private const BindingFlags AnyInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly MethodInfo SceneMouseMethod =
            typeof(SceneMgrWindow).GetMethod("SceneMgrWindow_MouseMessage", AnyInstance);

        private static readonly FieldInfo ModifiersField =
            typeof(UIEventArgs).GetField("mArg3", AnyInstance);

        private static bool sAltDown;
        private static bool sTapClean;
        private static int sAltDownTick;
        private static Vector2 sAltDownCursor;
        private static bool sLatched;
        private static bool sWeSentAltCommand;
        private static int sLastToggleTick;

        /*
         * Alt as a key: Better Build's trigger table, hooked on the scene window
         * before the hand tool's table, and only while an object is in the hand
         * (Alt stays the game's alone otherwise). The scene window's own code
         * forwards the key to the tool in use, as it does for the game's
         * userTools table.
         */
        private const string AltKeyMap = "BetterBuildAltKey";
        private static uint sAltKeyHook = uint.MaxValue;
        private static bool sAltKeyHookRefused;

        /*
         * Without that table (its hook refused), Alt can only be seen on mouse
         * events, and the mouse sends none while it is still: while an object is
         * held and the mouse is still, the cursor is then moved by one pixel back
         * and forth (each move a mouse event with the modifier keys). Never with
         * the table: the cursor, and an object in free placement, shook with it.
         */
        private const bool NudgeCursorWhenIdle = true;
        private const int IdleBeforeNudgeMs = 60;
        private const int NudgeIntervalMs = 35;
        private const int OurEventWindowMs = 30;

        private static int sLastRealMouseTick;
        private static int sLastNudgeTick;
        private static int sNudgeSign = 1;

        private static ObjectGuid sObject = ObjectGuid.InvalidObjectGuid;
        private static float sTargetHeight;
        private static bool sApplying;

        // Safe to call as often as needed (world load, every Buy mode open):
        // it only (re)hooks when the scene window is not hooked yet.
        public static void Init()
        {
            try
            {
                SceneMgrWindow current = UIManager.GetSceneWindow();

                if (current != null &&
                    object.ReferenceEquals(current, sScene))
                {
                    return;
                }

                Shutdown();

                sScene = current;

                if (sScene == null)
                {
                    return;
                }

                // Check everything this needs BEFORE touching the game: if one
                // piece is missing, the feature stays off and nothing is changed.
                if (SceneMouseMethod == null || ModifiersField == null)
                {
                    BetterBuildLog.Quiet(
                        "FreePlacementLock.Init",
                        new Exception(
                            "Scene window mouse handler or modifier field not found"));

                    sScene = null;
                    return;
                }

                if (!CreatedHandlerCanBeRemoved())
                {
                    BetterBuildLog.Quiet(
                        "FreePlacementLock.Init",
                        new Exception(
                            "A handler made by reflection is not recognised for removal"));

                    sScene = null;
                    return;
                }

                sScene.TriggerDown += OnTriggerDown;
                sScene.TriggerUp += OnTriggerUp;
                sScene.Tick += OnTick;
                World.OnHandToolMovementCallback += OnHandToolMovement;

                /*
                 * Our mouse handler must run BEFORE the scene window's own one,
                 * because that one forwards the event (with its modifier flags)
                 * to the hand tool. Handlers run in subscription order, so we
                 * take the scene window's handler out, add ours, and put it back.
                 */
                sSceneMouseHandler =
                    (UIEventHandler<UIMouseEventArgs>)Delegate.CreateDelegate(
                        typeof(UIEventHandler<UIMouseEventArgs>),
                        sScene,
                        SceneMouseMethod);

                sScene.MouseMove -= sSceneMouseHandler;
                sScene.MouseDown -= sSceneMouseHandler;
                sScene.MouseUp -= sSceneMouseHandler;

                sScene.MouseMove += OnMouse;
                sScene.MouseDown += OnMouse;
                sScene.MouseUp += OnMouse;

                sScene.MouseMove += sSceneMouseHandler;
                sScene.MouseDown += sSceneMouseHandler;
                sScene.MouseUp += sSceneMouseHandler;
            }
            catch (Exception ex)
            {
                BetterBuildLog.Error("FreePlacementLock.Init", ex);
            }
        }

        // Removing the scene window's own handler (see Init) only works if a handler
        // made by reflection is recognised as the same one the game added with its own
        // code. The game removes handlers with List.Remove, which uses Delegate.Equals:
        // this checks that exact behaviour on a harmless object before relying on it.
        private sealed class HandlerProbe
        {
            public void Handle(WindowBase sender, UIMouseEventArgs args)
            {
            }
        }

        private static bool CreatedHandlerCanBeRemoved()
        {
            try
            {
                HandlerProbe probe = new HandlerProbe();

                UIEventHandler<UIMouseEventArgs> compiled =
                    new UIEventHandler<UIMouseEventArgs>(probe.Handle);

                UIEventHandler<UIMouseEventArgs> created =
                    (UIEventHandler<UIMouseEventArgs>)Delegate.CreateDelegate(
                        typeof(UIEventHandler<UIMouseEventArgs>),
                        probe,
                        typeof(HandlerProbe).GetMethod("Handle"));

                System.Collections.Generic.List<Delegate> list =
                    new System.Collections.Generic.List<Delegate>();

                list.Add(compiled);

                return list.Remove(created);
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.HandlerProbe", ex);
                return false;
            }
        }

        private static void Shutdown()
        {
            EndFreePlacement();

            try
            {
                if (sScene != null)
                {
                    sScene.TriggerDown -= OnTriggerDown;
                    sScene.TriggerUp -= OnTriggerUp;
                    sScene.Tick -= OnTick;

                    SyncAltKeyHook(false);
                    sScene.MouseMove -= OnMouse;
                    sScene.MouseDown -= OnMouse;
                    sScene.MouseUp -= OnMouse;
                }

                World.OnHandToolMovementCallback -= OnHandToolMovement;
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.Shutdown", ex);
            }

            sScene = null;
            sAltKeyHook = uint.MaxValue;
            sAltKeyHookRefused = false;
            sSceneMouseHandler = null;
            sAltDown = false;
            sTapClean = false;
        }

        // ------------------------------------------------------------------
        // Alt tap detection
        // ------------------------------------------------------------------

        // Any key other than Alt alone while Alt is down (Alt+Ctrl, Alt+a key...): not a tap.
        private static void OnTriggerDown(
            WindowBase sender,
            UITriggerEventArgs args)
        {
            if (args.TriggerCode != StateAlt)
            {
                sTapClean = false;
            }
            else if (!sAltDown)
            {
                NoteAltDown();
            }
        }

        private static void OnTriggerUp(
            WindowBase sender,
            UITriggerEventArgs args)
        {
            if (args != null && args.TriggerCode == StateAlt && sAltDown)
            {
                NoteAltUp();
            }
        }

        private static void NoteAltDown()
        {
            sAltDown = true;
            sTapClean = true;
            sAltDownTick = System.Environment.TickCount;

            try
            {
                sAltDownCursor = UIManager.GetCursorPosition();
            }
            catch (Exception ex)
            {
                sTapClean = false;
                BetterBuildLog.Quiet("FreePlacementLock.NoteAltDown", ex);
            }
        }

        private static void NoteAltUp()
        {
            sAltDown = false;

            if (!sTapClean)
            {
                return;
            }

            sTapClean = false;

            if (unchecked(System.Environment.TickCount - sAltDownTick) > TapMaxMs || MovedSinceAltDown())
            {
                return;
            }

            Toggle();
        }

        // Alt held while the mouse moves is the game's free placement, not a tap.
        private static bool MovedSinceAltDown()
        {
            try
            {
                Vector2 now = UIManager.GetCursorPosition();
                float dx = now.x - sAltDownCursor.x;
                float dy = now.y - sAltDownCursor.y;
                return dx * dx + dy * dy > TapMaxMove * TapMaxMove;
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.MovedSinceAltDown", ex);
                return true;
            }
        }

        /*
         * Runs before the scene window's own mouse handler (see Init).
         * 1) sees Alt go down / up through the modifier flag,
         * 2) while free placement is locked, adds the Alt flag so that the scene
         *    window forwards "Alt is down" to the hand tool.
         */
        private static void OnMouse(
            WindowBase sender,
            UIMouseEventArgs args)
        {
            if (args == null)
            {
                return;
            }

            // A click in the scene closes the save button's menu and the guide shown.
            SaveMenu.OnSceneMouse(args);
            GuidePanel.OnSceneMouse(args);

            // The manipulation mode takes its clicks and drags first: those the game's hand
            // tool and camera must not see.
            if (ObjectManipulator.OnSceneMouse(sScene, args))
            {
                return;
            }

            // The placement shortcuts' gestures (Ctrl, Ctrl + Shift with the mouse, an object in
            // the hand): the hand tool does not move the object meanwhile.
            if (PlacementShortcuts.OnSceneMouse(sScene, args))
            {
                return;
            }

            try
            {
                int nowTick = System.Environment.TickCount;

                if (sLastNudgeTick == 0 ||
                    unchecked(nowTick - sLastNudgeTick) > OurEventWindowMs)
                {
                    sLastRealMouseTick = nowTick;
                }

                // The keys really held (read before the Alt flag is added below).
                Modifiers held = args.Modifiers;
                bool alt = (held & Modifiers.kModifierMaskAlt) != 0;

                // Alt with Shift or Ctrl, or with a mouse button: not a tap.
                bool withOther = alt &&
                    ((held & (Modifiers.kModifierMaskShift | Modifiers.kModifierMaskControl)) != 0 ||
                     args.Type != 8u);

                if (alt && !sAltDown)
                {
                    NoteAltDown();
                }
                else if (!alt && sAltDown)
                {
                    NoteAltUp();
                }

                if (withOther)
                {
                    sTapClean = false;
                }

                /*
                 * Add the Alt flag to mouse MOVES only (also while the left button
                 * is held, so the held object keeps moving and rotating freely
                 * instead of snapping back to its slot).
                 * NOT to button presses / releases: an Alt-click makes the game
                 * grab the object under the cursor (it started rotating the
                 * counter instead of the held object).
                 */
                if (sLatched &&
                    args.Type == 8u)
                {
                    ModifiersField.SetValue(
                        args,
                        (int)ModifiersField.GetValue(args) |
                            (int)Modifiers.kModifierMaskAlt);
                }
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.OnMouse", ex);
            }
        }

        // ------------------------------------------------------------------
        // Free placement mode
        // ------------------------------------------------------------------

        private static ObjectGuid GetHeld()
        {
            ObjectGuid id = World.HandToolGetObjectHeld();

            if (id == ObjectGuid.InvalidObjectGuid && sScene != null)
            {
                id = sScene.TopDraggedObject;
            }

            return id;
        }

        private static void Toggle()
        {
            // One tap, one toggle.
            int now = System.Environment.TickCount;

            if (sLastToggleTick != 0 &&
                unchecked(now - sLastToggleTick) < 300)
            {
                return;
            }

            sLastToggleTick = now;

            try
            {
                if (sLatched)
                {
                    EndFreePlacement();
                    return;
                }

                ObjectGuid id = GetHeld();

                if (id == ObjectGuid.InvalidObjectGuid)
                {
                    return;
                }

                // Wall-mounted objects keep the game's own behaviour.
                if (World.ObjectCanBeMovedUpAndDownOnWall(id))
                {
                    return;
                }

                sObject = id;
                sTargetHeight = Objects.GetHeightAboveFloor(id);

                // Better Build already turns this command on while Buy mode is
                // open; only turn it on (and later off) ourselves if it is not.
                if (!BetterBuildPlacementControls.AltSnapCommandActive)
                {
                    CommandSystem.ExecuteCommandString(
                        "disableSnappingToSlotsOnAlt on");
                    sWeSentAltCommand = true;
                }

                sLatched = true;

                // The placement module holds the object as with Alt held (free, without
                // slots, its height kept); one owner of the object in the hand.
                if (PlacementTools.BBEnabled)
                {
                    PlacementTools.BBSetAltLatch(true);
                }
            }
            catch (Exception ex)
            {
                BetterBuildLog.Error("FreePlacementLock.Toggle", ex);
                EndFreePlacement();
            }
        }

        // Also ended by the placement shortcuts' toggle (one owner of the object in the hand).
        internal static void EndFreePlacement()
        {
            if (!sLatched)
            {
                return;
            }

            sLatched = false;
            PlacementTools.BBSetAltLatch(false);
            sObject = ObjectGuid.InvalidObjectGuid;

            try
            {
                if (sWeSentAltCommand)
                {
                    CommandSystem.ExecuteCommandString(
                        "disableSnappingToSlotsOnAlt off");
                    sWeSentAltCommand = false;
                }
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.End", ex);
            }
        }

        // The Alt key table while an object is in the hand, and only then.
        private static void SyncAltKeyHook(bool held)
        {
            if (sScene == null)
            {
                return;
            }

            if (held)
            {
                if (sAltKeyHook != uint.MaxValue || sAltKeyHookRefused)
                {
                    return;
                }

                sAltKeyHook = sScene.AddTriggerHook(
                    AltKeyMap, TriggerActivationMode.kPermanent, int.MaxValue);

                if (sAltKeyHook == uint.MaxValue)
                {
                    // Tried again with the next object: the cursor nudge meanwhile.
                    sAltKeyHookRefused = true;
                    BetterBuildLog.Quiet(
                        "FreePlacementLock.SyncAltKeyHook",
                        new Exception("Alt key table not hooked: the cursor nudge is used"));
                }

                return;
            }

            sAltKeyHookRefused = false;

            if (sAltKeyHook != uint.MaxValue)
            {
                sScene.RemoveTriggerHook(sAltKeyHook);
                sAltKeyHook = uint.MaxValue;
            }
        }

        private static void OnTick(
            WindowBase sender,
            UIEventArgs args)
        {
            try
            {
                SyncAltKeyHook(GetHeld() != ObjectGuid.InvalidObjectGuid);
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.SyncAltKeyHook", ex);
            }

            NudgeIfIdle();

            if (!sLatched)
            {
                return;
            }

            ObjectGuid held = GetHeld();

            // Dropped, replaced, or left Buy mode: end the mode.
            if (held == ObjectGuid.InvalidObjectGuid || held != sObject)
            {
                EndFreePlacement();
                return;
            }

            ApplyHeight(held);
        }

        private static void NudgeIfIdle()
        {
            // Not while a shortcut's gesture holds the cursor where it began.
            if (!NudgeCursorWhenIdle || sAltKeyHook != uint.MaxValue || PlacementShortcuts.Busy)
            {
                return;
            }

            try
            {
                if (GetHeld() == ObjectGuid.InvalidObjectGuid)
                {
                    return;
                }

                int now = System.Environment.TickCount;

                if (unchecked(now - sLastRealMouseTick) < IdleBeforeNudgeMs ||
                    unchecked(now - sLastNudgeTick) < NudgeIntervalMs)
                {
                    return;
                }

                sNudgeSign = -sNudgeSign;

                Vector2 p = UIManager.GetCursorPosition();

                sLastNudgeTick = now;

                UIManager.SetCursorPosition(
                    new Vector2(p.x + sNudgeSign, p.y));
            }
            catch (Exception ex)
            {
                BetterBuildLog.Quiet("FreePlacementLock.Nudge", ex);
            }
        }

        private static void OnHandToolMovement(
            object sender,
            World.HandToolEventArgs args)
        {
            if (!sLatched || sApplying || args == null || args.ObjectId != sObject)
            {
                return;
            }

            ApplyHeight(args.ObjectId);
        }

        private static void ApplyHeight(
            ObjectGuid id)
        {
            // The placement module keeps the height itself (BBSetAltLatch).
            if (sApplying || PlacementTools.BBEnabled)
            {
                return;
            }

            float correction =
                sTargetHeight - Objects.GetHeightAboveFloor(id);

            if (correction > -0.0001f && correction < 0.0001f)
            {
                return;
            }

            Vector3 pos = Objects.GetPosition(id);

            if (pos == Vector3.OutOfWorld ||
                pos == Vector3.Empty ||
                pos == Vector3.Invalid)
            {
                return;
            }

            pos.y += correction;

            sApplying = true;

            try
            {
                Objects.SetPosition(id, pos);
            }
            finally
            {
                sApplying = false;
            }
        }
    }
}
