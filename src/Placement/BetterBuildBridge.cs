// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.CAS;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
    private static SceneMgrWindow bbScene;
    private const string BBShortcutMap = "BetterBuildPlacementKeys";
    private static uint bbShortcutHook = uint.MaxValue;
    private static void BBRemoveShortcutHook()
    {
        if (bbShortcutHook != uint.MaxValue)
        {
            // A size key held when its table goes: its release would never come.
            try { BBEndStep(); }
            catch (ResetException) { throw; }
            catch (Exception ex) { Log("TAILLE touche fin: " + ex.Message); }
        }
        if (bbScene != null && bbShortcutHook != uint.MaxValue) bbScene.RemoveTriggerHook(bbShortcutHook);
        bbShortcutHook = uint.MaxValue;
    }
    private static void BBRefreshShortcutHook()
    {
        // (Not while a terrain tool is in use: [ and ] are its brush's keys.)
        if (!BBGesturesOn || bbScene == null || BBTerrainToolInUse()) { BBRemoveShortcutHook(); return; }
        if (bbShortcutHook != uint.MaxValue) return;
        // Match the proven dedicated hook of the original host. Native active
        // hand-tool maps must not consume these keys before our scene listener.
        bbShortcutHook = bbScene.AddTriggerHook(BBShortcutMap, TriggerActivationMode.kPermanent, int.MaxValue);
        Log(bbShortcutHook == uint.MaxValue ? "RACCOURCIS echec inscription" : "RACCOURCIS prioritaires actifs");
    }
    private static bool BBTerrainToolInUse()
    {
        try { return UserToolUtils.TerrainSculptToolActive() || UserToolUtils.TerrainPaintToolActive(); }
        catch (ResetException) { throw; }
        catch (Exception) { return false; }
    }

    // The two keys right of P ([ and ] on a US keyboard, ^ and ç on a Canadian one), for
    // keyboards without the <> key next to left Shift: the left one makes the object in the
    // hand (or the manipulation mode's selected object) smaller, the right one bigger. A
    // tap is a step; held, the size goes on changing until the key is let go. One operation
    // of the history for the whole press.
    private const uint ShrinkTrigger = 0x53435A2Du, GrowTrigger = 0x53435A2Bu;
    private const float StepFactor = 1.06f, StepHoldRate = 1.012f;
    private const int StepHoldFrames = 20;
    private static int bbStepDir, bbStepFrames, bbHookTick;
    private static GameObject bbStepObj;
    private static void BBStepKey(int dir, bool down)
    {
        if (!down)
        {
            if (bbStepDir == dir) BBEndStep();
            return;
        }
        if (bbStepDir == dir) return;   // the key repeating
        BBEndStep();
        if (bbKeyboardSize) return;
        GameObject target = ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>());
        if (!Alive(target)) target = Alive(altHeldObj) ? altHeldObj : null;
        if (!Alive(target) && bbGizmoEnabled && Alive(bbSelection)) target = bbSelection;
        if (!Alive(target) || IsWindowWithCutout(target)) return;
        BBGizmoBegin(target, 9);
        if (bbSizeOp == null) return;
        bbStepObj = target; bbStepDir = dir; bbStepFrames = 0;
        BBRequestSize(target, bbSizeOp.scaleBefore * (dir > 0 ? StepFactor : 1f / StepFactor));
        Log("TAILLE touche " + (dir > 0 ? "+" : "-") + " " + N(target));
    }
    private static void BBTickStep()
    {
        if (bbStepDir == 0) return;
        if (bbSizeOp == null || bbSizeOp.obj != bbStepObj || !Alive(bbStepObj) || !bbGestures)
        {
            bbStepDir = 0; bbStepObj = null;
            return;
        }
        if (++bbStepFrames < StepHoldFrames) return;
        BBRequestSize(bbStepObj, BBExactSize(bbStepObj) * (bbStepDir > 0 ? StepHoldRate : 1f / StepHoldRate));
    }
    private static void BBEndStep()
    {
        if (bbStepDir == 0) return;
        bbStepDir = 0; bbStepObj = null;
        BBGizmoEnd(true);
    }

    private static bool bbShortcutsContext, bbGizmoContext, bbWorldHooks;
    private static DecoUndoOp bbSizeOp;
    private static GameObject bbSelection;
    private static Matrix44 bbSelectionPose;
    private static float bbSelectionSize;
    private static bool bbGizmoEnabled, bbKeyboardSize;
    private static float bbKeyboardStartY;
    public static bool BBKeyboardOwnsMouse { get { return bbKeyboardSize; } }
    public static void BBSetGizmoEnabled(bool enabled)
    {
        if (!enabled && bbKeyboardSize) BBEndKeyboardSize();
        bbGizmoEnabled = enabled;
    }
    private static void BBEndKeyboardSize()
    {
        if (!bbKeyboardSize) return;
        bbKeyboardSize = false;
        BBGizmoEnd(true);
    }
    private static void BBTickKeyboardSize()
    {
        if (!bbKeyboardSize || bbSizeOp == null) return;
        if (!Alive(bbSizeOp.obj)) { BBEndKeyboardSize(); return; }
        float dy = bbKeyboardStartY - UIManager.GetCursorPosition().y;
        float factor = (float)Math.Exp(Math.Max(-10f, Math.Min(10f, dy * SmoothScaleLogPerPixel)));
        BBRequestSize(bbSizeOp.obj, bbSizeOp.scaleBefore * factor);
    }

    // The module is on whenever Better Build has it bound in Buy or Build mode. The shortcuts'
    // toggle only turns the keyboard gestures on and off: Ctrl + mouse (height), Ctrl + Shift
    // + mouse (tilt), <> + mouse (size), Ctrl+A (height copied). Alt (free placement, wall objects
    // anywhere on their wall), the heights and turns kept in the hand, resized objects and
    // the history are the same with the toggle on or off.
    private static bool bbGestures;
    public static bool BBEnabled { get { return init; } }
    public static bool BBGesturesOn { get { return init && bbGestures; } }

    // What Better Build expects of this module (read by reflection: an older copy of the
    // module loaded in its place is told apart, and said in game).
    public const int BBApiVersion = 27;

    // Better Build's Alt tap (FreePlacementLock): Alt counts as held (free placement
    // without slots, the object's height kept) until Better Build lets it go (the object put
    // down, Alt tapped again, the shortcuts turned off). One owner of the object in the hand.
    private static bool bbAltLatch;
    public static void BBSetAltLatch(bool latched)
    {
        if (bbAltLatch == latched) return;
        bbAltLatch = latched;
        if (BBEnabled) SetAltState(latched);
    }
    public static bool BBBusy { get { return ctrlDragActive || smoothTiltActive; } }

    public static void BBShortcutsAttach(SceneMgrWindow scene, bool enabled)
    {
        bbShortcutsContext = true;
        BBBind(scene);
        BBSetEnabled(enabled);
    }
    public static void BBGizmoAttach(SceneMgrWindow scene)
    {
        bbGizmoContext = true;
        BBBind(scene);
    }
    public static void BBShortcutsDetach()
    {
        BBSetEnabled(false); bbShortcutsContext = false;
        if (!bbGizmoContext) BBUnbind();
    }
    public static void BBGizmoDetach()
    {
        BBEndKeyboardSize(); BBGizmoEnd(false); bbGizmoEnabled = false; bbGizmoContext = false;
        if (!bbShortcutsContext) BBUnbind();
    }
    // The shortcuts' toggle: the keyboard gestures on or off.
    public static void BBSetEnabled(bool enabled)
    {
        enabled = enabled && bbShortcutsContext;
        if (bbGestures != enabled)
        {
            bbGestures = enabled;
            if (!enabled) BBEndGestures();
            Log(enabled ? "RACCOURCIS actifs" : "RACCOURCIS inactifs");
        }
        BBRefreshShortcutHook();
    }
    // The gestures under way end; Alt, the object in the hand and what is kept of it stay.
    private static void BBEndGestures()
    {
        BBEndStep();
        BBEndKeyboardSize();
        bool tilting = smoothTiltKeyDown;
        EndCtrlDrag(false); EndSmoothTilt(); FinalizePendingOp();
        RestoreNativeTiltShift(tilting);
        modCtrl = smoothScaleKeyDown = smoothTiltKeyDown = false;
        ctrlDragActive = ctrlDragInit = smoothTiltWaitRelease = waitForDragRelease = false;
    }
    private static void BBActivate()
    {
        if (init) return;
        init = true;
        RetireStrayWallSupports();
        CheckLotWallLevels();
        Log("OUTILS actifs");
    }
    private static void BBDeactivate()
    {
        if (!init) return;
        // (A world being left may not let its objects be touched: the state is reset anyway.)
        try
        {
            BBEndStep();
            BBEndKeyboardSize();
            EndCtrlDrag(false); EndSmoothTilt(); FinalizePendingOp();
            RestoreNativeForward(); RestoreNativeTiltShift(smoothTiltKeyDown);
        }
        catch (ResetException) { throw; }
        catch (Exception ex) { Log("OUTILS arret: " + ex.GetType().Name + " " + ex.Message); }
        bbAltLatch = false;
        modCtrl = modAlt = modLmb = smoothScaleKeyDown = smoothTiltKeyDown = false;
        ctrlDragActive = ctrlDragInit = smoothTiltActive = smoothTiltWaitRelease = waitForDragRelease = false;
        smoothTiltOp = null; wallPositionHold = rotLockActive = false;
        postDropFrames = heightHoldFrames = 0;
        TrackAltObject(null); handObj = carryObj = null; carrying = false;
        // Buy and Build modes left: the journal goes with the game's own list.
        undoOps.Clear(); redoOps.Clear(); deferredApplyOps.Clear(); pendingOp = null;
        wallLevelChecks.Clear();
        init = false;
        // Out of Buy and Build modes no resized object stays hidden with its floor.
        try { UpdateWallSupportLevels(true); }
        catch (ResetException) { throw; }
        catch (Exception ex) { Log("SUPPORT mural etages: " + ex.Message); }
        try { UpdateContinuousLevels(); }
        catch (ResetException) { throw; }
        catch (Exception ex) { Log("ETAGE sortie: " + ex.Message); }
        Log("OUTILS inactifs");
    }
    // The game's undo list is followed from the world's loading to its end, in and out of
    // Buy and Build modes: its length is only ever told when it changes.
    private static bool bbHistoryHook;
    private static void BBFollowHistory()
    {
        if (bbHistoryHook) return;
        World.OnUndoRedoStateChangeCallback -= OnUndoRedoChanged;
        World.OnUndoRedoStateChangeCallback += OnUndoRedoChanged;
        bbHistoryHook = true;
    }
    private static void BBForgetHistory()
    {
        World.OnUndoRedoStateChangeCallback -= OnUndoRedoChanged;
        bbHistoryHook = false;
        nUndo = nRedo = 0;
    }
    private static void BBBind(SceneMgrWindow scene)
    {
        if (scene == null) return;
        if (bbScene != scene)
        {
            BBUnbind(); bbScene = scene;
            scene.MouseDown += BBMouseDown;
            scene.MouseUp += BBMouseUp;
            scene.Tick += BBTick;
            scene.TriggerDown -= scene.OnTriggerDown;
            scene.TriggerDown += BBTriggerDown;
            scene.TriggerDown += scene.OnTriggerDown;
            UIManager.RegisterEvent<UITriggerEventArgs>(scene,
                (uint)WindowBase.WindowBaseEvents.kEventWindowBaseTriggerUp, BBTriggerUp);
        }
        AttachAltSlotFilter(); AttachPlacementHooks(); AttachSceneMouseHooks(scene);
        BBRefreshShortcutHook();
        if (!bbWorldHooks)
        {
            World.OnHandToolPickupCallback += BBPickup;
            World.OnHandToolMovementCallback += BBMovement;
            World.OnHandToolChangedCallback += HostChanged;
            World.OnHandToolEditCallback += HostEdit;
            World.OnHandToolRotatedCallback += OnHandToolRotatedEvt;
            World.OnHandToolRotateToMoveCallback += HostRotateToMove;
            bbWorldHooks = true;
        }
        BBFollowHistory();
        BBActivate();
    }
    private static void BBUnbind()
    {
        BBDeactivate();
        BBRemoveShortcutHook();
        if (bbScene != null)
        {
            RestoreNativeForward(); RestoreNativeTiltShift(smoothTiltKeyDown);
            bbScene.MouseDown -= BBMouseDown; bbScene.MouseUp -= BBMouseUp;
            bbScene.Tick -= BBTick; bbScene.TriggerDown -= BBTriggerDown;
            UIManager.DeRegisterEvent<UITriggerEventArgs>(bbScene,
                (uint)WindowBase.WindowBaseEvents.kEventWindowBaseTriggerUp, BBTriggerUp);
        }
        DetachSceneMouseHooks();
        World.HandToolAllowPlacementInSlotCallback -= FilterAltSlot;
        World.OnHandToolPlacementValidityChangedCallback -= OnPlacementValidityChanged;
        World.HandToolAllowUserPickupCallback -= ObserveBeforePickup;
        World.OnHandToolMovementInSlotCallback -= OnSurfaceMovement;
        World.OnHandToolPlacementInSlotCallback -= OnSurfacePlacement;
        World.OnHandToolUnslottedCallback -= OnSurfaceExit;
        if (bbWorldHooks)
        {
            World.OnHandToolPickupCallback -= BBPickup;
            World.OnHandToolMovementCallback -= BBMovement;
            World.OnHandToolChangedCallback -= HostChanged;
            World.OnHandToolEditCallback -= HostEdit;
            World.OnHandToolRotatedCallback -= OnHandToolRotatedEvt;
            World.OnHandToolRotateToMoveCallback -= HostRotateToMove;
            bbWorldHooks = false;
        }
        bbScene = null;
    }
    public static void BBWorldLoaded()
    {
        BBUnbind(); init = false; bbGestures = false; bbShortcutsContext = bbGizmoContext = false;
        bbSizeOp = null; bbPoseOp = null; bbSelection = null; bbGizmoEnabled = bbKeyboardSize = false;
        HostWorldLoaded();
        // A world just loaded has nothing to undo.
        BBForgetHistory(); BBFollowHistory();
        Log("Better Build: module de placement charge");
    }
    public static void BBWorldQuit()
    {
        // The world's objects are going: nothing of them is touched from here on.
        continuousQuitting = true;
        BBUnbind(); init = false; bbGestures = false; bbShortcutsContext = bbGizmoContext = false;
        bbSizeOp = null; bbPoseOp = null; bbSelection = null; bbGizmoEnabled = bbKeyboardSize = false; HostWorldQuit();
        BBForgetHistory();
    }
    public static bool BBBeforeMouse(SceneMgrWindow scene, UIMouseEventArgs args)
    {
        if (BBEnabled && args != null) UpdateMods(GestureModifiers(args));
        return false; // Our ScenePick wrappers own forwarding and consumption.
    }
    private static void BBMouseDown(WindowBase sender, UIMouseEventArgs args)
    {
        if (BBEnabled) OnCtrlMouseDown(sender,args);
    }
    private static void BBMouseUp(WindowBase sender, UIMouseEventArgs args)
    {
        if (BBEnabled) OnCtrlMouseUp(sender,args);
    }
    private static void BBPickup(object sender, World.HandToolEventArgs args)
    {
        // Taken by the game's hand: off its unseen wall support (WallSupports).
        ReleaseWallSupportTaken(args.ObjectId);
        if (BBEnabled) { HostPickup(sender,args); Log("PRISE " + N(altHeldObj)); }
    }
    private static void BBMovement(object sender, World.HandToolEventArgs args)
    {
        if (!BBEnabled) return;
        OnHandToolMovement(sender,args);
        NoteHeightInHand();
        // A wall object moved by the game's hand: its light checked once it stops (DecoLevels).
        CheckWallLevelSoon(ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>()));
    }
    private static void BBTick(WindowBase sender, UIEventArgs args)
    {
        try
        {
            BBTickDelete();
            if (++bbHookTick >= 20)
            {
                bbHookTick = 0;
                BBRefreshShortcutHook();
            }
            if (BBEnabled)
            {
                BBTickStep();
                BBTickKeyboardSize();
                GameObject held = ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>());
                if (Alive(held) && held != altHeldObj && !continuousScaleSync) TrackAltObject(held);
                OnCtrlTick(sender,args);
            }
            else { MaintainSceneMouseHooks(); TickUndoJournal(); TickContinuousScales(); }
        }
        catch (ResetException) { throw; }
        catch (Exception ex) { Log("BB suivi: " + ex.Message); }
    }
    private static void BBTriggerDown(WindowBase sender, UITriggerEventArgs args)
    {
        if (args == null) return;
        uint code = args.TriggerCode;
        if (code == 1280263969u) { MeasurePlaceReport(); BBDumpLog(); ShowLog(); return; }
        if (code == 39129088u || code == 39129089u)
        {
            // The journal's turn when its operation is the latest thing done; the game's own
            // otherwise (its handler comes after this one, and is held back by the journal).
            try { BBHistoryStep(code == 39129088u); }
            catch (ResetException) { throw; }
            catch (Exception ex) { Log("HISTORIQUE touche: " + ex.GetType().Name + " " + ex.Message); }
            return;
        }
        if (!BBEnabled) return;
        bool gesture = code == SmoothScaleTrigger || code == StateCtrlTrigger || code == StateCtrlShiftTrigger;
        bool step = code == ShrinkTrigger || code == GrowTrigger;
        // The shortcuts off: their keys are the game's alone.
        if (!bbGestures && (gesture || step || code == CopyLastHeightTrigger)) return;
        if (step) { BBStepKey(code == GrowTrigger ? 1 : -1, true); return; }
        if (code == SmoothScaleTrigger && bbKeyboardSize) return;
        if (gesture)
        {
            GameObject held = ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>());
            // Native query can be temporarily empty during a valid carried gesture.
            // Keep the event-tracked target until an actual changed/placed event.
            if (!Alive(held)) held = altHeldObj;
            TrackAltObject(held);
            if (Alive(held)) handObj = carryObj = held;
            Log("GESTE main=" + N(held) + " attente=" + smoothTiltWaitRelease);
            if (code == SmoothScaleTrigger && !Alive(held) && bbGizmoEnabled && Alive(bbSelection))
            {
                BBGizmoBegin(bbSelection,9);
                if (bbSizeOp != null)
                {
                    bbKeyboardStartY = UIManager.GetCursorPosition().y;
                    bbKeyboardSize = true;
                    Log("TAILLE clavier selection " + N(bbSelection));
                    return;
                }
            }
        }
        if (code == CopyLastHeightTrigger) Log("HAUTEUR copie demandee hist=" + placedHistory.Count);
        HostTriggerDown(sender,args);
        if (code == SmoothScaleTrigger && !Alive(altHeldObj))
            Log("TAILLE : aucun objet tenu. Prendre un objet avec le gizmo desactive.");
    }
    private static void BBTriggerUp(WindowBase sender, UITriggerEventArgs args)
    {
        if (args != null && args.TriggerCode == SmoothScaleTrigger && bbKeyboardSize)
        { BBEndKeyboardSize(); return; }
        if (args != null && (args.TriggerCode == ShrinkTrigger || args.TriggerCode == GrowTrigger))
        { BBStepKey(args.TriggerCode == GrowTrigger ? 1 : -1, false); return; }
        if (BBEnabled && args != null) HostTriggerUp(sender,args);
    }

    // Stable API called by the existing ObjectSizer and gizmo; no dependency on BetterBuildByJojobou.dll.
    public static ObjectGuid BBPlacedBy(GameObject obj)
    { return Alive(obj) ? obj.ObjectId : ObjectGuid.InvalidObjectGuid; }
    public static int BBPercentOf(GameObject obj)
    { return (int)Math.Round(BBExactSize(obj) * 100f); } // Display/legacy API only.
    public static float BBExactSize(GameObject obj)
    {
        float queued;
        if (obj != null && continuousQueue.TryGetValue(obj,out queued)) return queued;
        return GetContinuousScale(obj);
    }
    public static Matrix44 BBGetPose(GameObject obj)
    { return Alive(obj) ? GetDecoTransform(obj.ObjectId) : new Matrix44(); }
    public static void BBSetPose(GameObject obj, Matrix44 pose)
    {
        if (Alive(obj)) { SetDecoTransform(obj,pose); RememberOrientation(obj,pose); }
    }
    public static Matrix44 BBGetTransform(ObjectGuid id)
    { return GetDecoTransform(id); }
    public static void BBSetTransform(ObjectGuid id, Matrix44 pose)
    { BBSetPose(id.ObjectFromId<GameObject>(),pose); }
    public static bool BBSetPercent(GameObject obj, int percent)
    { return BBRequestSize(obj,percent / 100f); }
    private static bool BBRequestSize(GameObject obj, float size)
    {
        if (!Alive(obj) || obj is Sim || obj is RoomConnectionObject || IsContinuousScaleCarrier(obj)
            || continuousQuitting || !PickFinite(size)) return false;
        size = Math.Max(Math.Min(GetContinuousScale(obj),GetMinimumObjectScale(obj)),Math.Min(MaxObjectScale,size));
        RequestContinuousScale(obj,size);
        CheckWallLevelSoon(obj);
        return true;
    }
    public static void BBSweep() { TickContinuousScales(); }

    public static void BBRememberSelection(GameObject obj)
    {
        if (obj != bbSelection) BBEndKeyboardSize();
        bbSelection = obj;
        if (!Alive(obj)) return;
        bbSelectionPose = BBGetPose(obj); bbSelectionSize = BBExactSize(obj);
    }
    public static void BBRestoreSelection(GameObject obj)
    {
        if (obj != bbSelection || !Alive(obj)) return;
        BBGizmoEnd(false);
        DecoUndoOp op = BBNewPoseOp(obj);
        BBRequestSize(obj,bbSelectionSize); BBSetPose(obj,bbSelectionPose);
        BBRecordPoseOp(op);
    }

    // Better Build's manipulation mode, its handles other than the size one (moving, turning,
    // tilting) and its Straighten and Cancel buttons: one operation of the history each, the
    // object's whole pose and size before and after, undone and redone in their order with
    // the game's own operations (the same journal as the gestures').
    private static DecoUndoOp bbPoseOp;
    private static DecoUndoOp BBNewPoseOp(GameObject obj)
    {
        FinalizePendingOp();
        DecoUndoOp op = new DecoUndoOp(); op.obj = obj;
        op.before = op.after = BBGetPose(obj);
        op.scaleBefore = op.scaleAfter = BBExactSize(obj);
        op.snapBefore = nUndo; op.fullPose = true;
        return op;
    }
    private static void BBRecordPoseOp(DecoUndoOp op)
    {
        if (op == null || !Alive(op.obj)) return;
        op.after = BBGetPose(op.obj); op.scaleAfter = BBExactSize(op.obj);
        pendingOp = op; FinalizePendingOp();
    }

    // One step of the history, asked by Ctrl+Z or Ctrl+Y (BBTriggerDown) or by a button of
    // the game's interface (BBUndo, BBRedo). True: an operation of the journal was undone or
    // redone here alone, and the game's own undo must not run for this request. False: the
    // game's turn (nothing of ours on top, or an operation the game's own record goes with).
    private static bool BBHistoryStep(bool undo)
    {
        BBGizmoEnd(true);
        List<DecoUndoOp> list = undo ? undoOps : redoOps;
        PruneHistory(list);
        // Nothing is in the hand: no object of an earlier gesture stands in the way.
        if (World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid && !Alive(altHeldObj)) handObj = null;
        DecoUndoOp top = list.Count != 0 ? list[list.Count - 1] : null;
        // Create-a-Style open: its own changes made since come first.
        if (top != null && !BBDesignLetsUs(top)) return false;
        int count = list.Count;
        if (undo) HandleUndoTrigger(); else HandleRedoTrigger();
        return top != null && list.Count != count && !top.rec;
    }
    public static bool BBCanUndo { get { return undoOps.Count != 0; } }
    public static bool BBCanRedo { get { return redoOps.Count != 0; } }
    public static bool BBUndo() { return BBHistoryButton(true); }
    public static bool BBRedo() { return BBHistoryButton(false); }
    private static bool BBHistoryButton(bool undo)
    {
        if (!BBHistoryStep(undo)) return false;
        // No trigger of the game goes with a click: nothing to hold back.
        RestoreNativeForward();
        return true;
    }

    // Create-a-Style keeps a history of its own while its panel is open (the game's undo and
    // redo are its alone then). How deep it is: the journal's operations made while it was
    // this deep or deeper come before its own changes; -1 with the panel closed.
    private static int BBDesignDepth()
    {
        try
        {
            CASCompositorController design = CASCompositorController.Instance;
            if (design == null || !design.DesignModeToolActive || design.mUndoRedoQueue == null) return -1;
            int depth = 0;
            for (int i = 0; i < design.mUndoRedoQueue.Count && i <= design.mUndoRedoIndex; i++)
                if (design.mUndoRedoQueue[i] != null) depth += design.mUndoRedoQueue[i].mUndoRedoIndex;
            return depth;
        }
        catch (ResetException) { throw; }
        catch (Exception) { return -1; }
    }
    private static bool BBDesignLetsUs(DecoUndoOp op)
    {
        int depth = BBDesignDepth();
        return depth < 0 || depth <= Math.Max(0, op.designAfter);
    }

    // The game's tool in use takes the clicks on objects for itself (the sledgehammer, the
    // eyedropper, a wall, floor or terrain tool): Better Build's manipulation mode leaves
    // them to it. The hand and Create-a-Style's brush share them with it.
    public static bool BBGameToolOwnsClicks()
    {
        try
        {
            BuyController buy = BuyController.sController;
            if (buy != null && buy.Visible)
                return (buy.mSellButton != null && buy.mSellButton.Selected)
                    || (buy.mCloneButton != null && buy.mCloneButton.Selected);
            BuildController build = BuildController.sController;
            if (build != null && build.Visible)
            {
                switch (build.mToolState)
                {
                    case BuildController.ToolState.Unknown:
                    case BuildController.ToolState.Hand:
                    case BuildController.ToolState.Object:
                    case BuildController.ToolState.Design:
                        return false;
                    default:
                        return true;
                }
            }
        }
        catch (ResetException) { throw; }
        catch (Exception ex) { Log("OUTIL du jeu: " + ex.Message); }
        return false;
    }

    // Better Build's manipulation mode, its delete button: the object is sold the game's own
    // way, so the money comes back and the game's undo brings the object back. It is taken
    // in the hand, then given the game's own "delete the object in the hand" (what dropping
    // an object on the sell panel does), a frame later: the hand is not ready the moment it
    // takes an object. If that does nothing the delete key is tried, and if the object is
    // still there it is put back where it stood.
    private static ObjectGuid bbDeleteId = ObjectGuid.InvalidObjectGuid;
    private static int bbDeleteStage, bbDeleteWait;
    public static bool BBDeleteObject(GameObject obj)
    {
        try
        {
            if (!Alive(obj) || obj is Sim || obj is RoomConnectionObject || IsContinuousScaleCarrier(obj)
                || World.HandToolGetObjectHeld() != ObjectGuid.InvalidObjectGuid
                || bbDeleteId != ObjectGuid.InvalidObjectGuid) return false;
            // In use, or holding something in use: the game would not sell it either.
            string blocked = UserToolUtils.CheckDeleteObject(obj.ObjectId);
            if (blocked != null) { Log("GIZMO suppression refusee: " + blocked); return false; }
            BBGizmoEnd(true);
            // After an object bought is put down the game's hand button is not lit, though
            // the hand is the tool in use: lit here, as a click on it would.
            BBUseHandTool();
            Matrix44 before = GetDecoTransform(obj.ObjectId);
            if (!World.HandToolAttach(obj.ObjectId, false))
            {
                Log("GIZMO suppression: prise refusee " + N(obj));
                return false;
            }
            // As it stood (the hand may have moved it): the game's undo puts it back there.
            SetDecoTransform(obj, before);
            bbDeleteId = obj.ObjectId; bbDeleteStage = 1; bbDeleteWait = 0;
            Log("GIZMO suppression " + N(obj));
            return true;
        }
        catch (ResetException) { throw; }
        catch (Exception ex)
        {
            Log("GIZMO suppression: " + ex.GetType().Name + " " + ex.Message);
            bbDeleteId = ObjectGuid.InvalidObjectGuid;
            return false;
        }
    }
    private static void BBTickDelete()
    {
        if (bbDeleteId == ObjectGuid.InvalidObjectGuid) return;
        try
        {
            bool held = World.HandToolGetObjectHeld() == bbDeleteId;
            bbDeleteWait++;
            if (bbDeleteStage == 1)
            {
                if (held && bbDeleteWait >= 2)
                {
                    UserToolUtils.ToolInputGeneric(UserToolUtils.ToolInputID.DeleteHandToolObject, 0f, 0f, 0, 0);
                    bbDeleteStage = 2; bbDeleteWait = 0;
                }
                else if (bbDeleteWait > 30)
                {
                    Log("GIZMO suppression: objet pas en main");
                    bbDeleteId = ObjectGuid.InvalidObjectGuid;
                }
                return;
            }
            if (!held)
            {
                Log("GIZMO suppression faite");
                bbDeleteId = ObjectGuid.InvalidObjectGuid;
                return;
            }
            if (bbDeleteWait == 4)
            {
                // The game's delete key, an object in the hand (userTools: ProductDelete).
                UserToolUtils.ForwardUserToolTriggerEvent(UserToolUtils.TriggerAction.kTypeTriggerDown, 39129092u);
                UserToolUtils.ForwardUserToolTriggerEvent(UserToolUtils.TriggerAction.kTypeTriggerUp, 39129092u);
            }
            else if (bbDeleteWait > 12)
            {
                // Not sold: let go of, back where it stood (userTools: ToolCancel).
                UserToolUtils.ForwardUserToolTriggerEvent(UserToolUtils.TriggerAction.kTypeTriggerDown, 39129091u);
                UserToolUtils.ForwardUserToolTriggerEvent(UserToolUtils.TriggerAction.kTypeTriggerUp, 39129091u);
                Log("GIZMO suppression: echec, objet remis");
                bbDeleteId = ObjectGuid.InvalidObjectGuid;
            }
        }
        catch (ResetException) { throw; }
        catch (Exception ex)
        {
            Log("GIZMO suppression suivi: " + ex.GetType().Name + " " + ex.Message);
            bbDeleteId = ObjectGuid.InvalidObjectGuid;
        }
    }
    // The game's hand tool chosen as a click on its button does, if its button is not lit.
    private static void BBUseHandTool()
    {
        BuyController buy = BuyController.sController;
        if (buy != null && buy.Visible)
        {
            if (buy.mHandButton != null && !buy.mHandButton.Selected)
                buy.OnHandTool(buy.mHandButton, new UIButtonClickEventArgs());
            return;
        }
        BuildController build = BuildController.sController;
        if (build != null && build.Visible && build.mCatalogHandToolButton != null && !build.mCatalogHandToolButton.Selected)
            build.OnHandClick(build.mCatalogHandToolButton, new UIButtonClickEventArgs());
    }

    public static void BBGizmoBegin(GameObject obj, int part)
    {
        BBGizmoEnd(true);
        if (!Alive(obj) || obj is RoomConnectionObject) return;
        if (part != 9)
        {
            EndCtrlDrag(false); EndSmoothTilt();
            bbPoseOp = BBNewPoseOp(obj);
            return;
        }
        EndCtrlDrag(false); EndSmoothTilt(); FinalizePendingOp();
        bbSizeOp = new DecoUndoOp(); bbSizeOp.obj = obj;
        bbSizeOp.before = bbSizeOp.after = BBGetPose(obj);
        bbSizeOp.scaleBefore = bbSizeOp.scaleAfter = BBExactSize(obj);
        bbSizeOp.snapBefore = nUndo; bbSizeOp.rotationOnly = bbSizeOp.scaleOnly = true;
        continuousFailures.Remove(obj); EnsureContinuousScale(obj);
        Log("GIZMO taille debut " + N(obj));
    }
    public static bool BBGizmoMove(GameObject obj, int part, Vector2 mouse, Vector2 pivot, float startDistance)
    {
        if (part != 9) return false;
        if (bbSizeOp == null || bbSizeOp.obj != obj || !Alive(obj)) return true;
        float dx=mouse.x-pivot.x,dy=mouse.y-pivot.y;
        float ratio=(float)Math.Sqrt(dx*dx+dy*dy)/Math.Max(8f,startDistance);
        float size=bbSizeOp.scaleBefore*ratio;
        if(BBRequestSize(obj,size)) bbSizeOp.scaleAfter=BBExactSize(obj);
        return true;
    }
    public static void BBGizmoEnd(bool done)
    {
        bbKeyboardSize = false;
        if (bbPoseOp != null)
        {
            // Recorded as it ends, done or not (Better Build leaves the object where a drag
            // let go of it); nothing is recorded if nothing changed.
            DecoUndoOp pose = bbPoseOp; bbPoseOp = null;
            BBRecordPoseOp(pose);
        }
        if (bbSizeOp == null) return;
        DecoUndoOp op=bbSizeOp; bbSizeOp=null;
        if(!Alive(op.obj)) return;
        if(!done) { continuousQueue.Remove(op.obj); BBRequestSize(op.obj,op.scaleBefore); BBSetPose(op.obj,op.before); return; }
        op.scaleAfter=FinishContinuousScaleGesture(op.obj);
        op.after=BBGetPose(op.obj); pendingOp=op; FinalizePendingOp();
        Log("GIZMO taille fin " + op.scaleAfter.ToString("F4"));
    }
    public static void BBDumpLog()
    {
        uint handle=0;
        try
        {
            Simulator.CreateExportFile(ref handle,"BetterBuildPlacementFix");
            if(handle==0) return;
            string report="Better Build - journal du module de placement\n"+string.Join("\n",logBuf.ToArray())+"\n";
            char[] chars=new char[report.Length+1]; report.CopyTo(0,chars,0,report.Length);
            Simulator.AppendToScriptErrorFile(handle,chars);
        }
        catch (ResetException) { throw; }
        catch (Exception ex) { Log("Export journal: " + ex.Message); }
        finally { if(handle!=0) Simulator.CloseScriptErrorFile(handle); }
    }
}
