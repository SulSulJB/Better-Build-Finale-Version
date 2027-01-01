// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
using Sims3.UI;
namespace Sims3.BetterBuildPlacement;
// New host adapter. No tunable bootstrap and no automatic initialization.
// BetterBuild must route each event exactly once (BetterBuildBridge.cs).
public partial class PlacementTools
{
    public static bool init;
    public static GameObject selectedObject;
    public static List<GameObject> selectedObjects = new List<GameObject>();
    public static Dictionary<GameObject, float> objectHeights = new Dictionary<GameObject, float>();
    private static float GetObjectHeight(GameObject obj)
    {
        float height;
        return objectHeights.TryGetValue(obj, out height) && ValidY(height) ? height : GetDecoPosition(obj).y;
    }

    // Fresh, orthonormal local-axis rotations. Never scale the pose matrix.
    private static Matrix44 RotatePitch(Matrix44 pose, float degrees)
    {
        float radians = degrees * (float)Math.PI / 180f;
        float c = (float)Math.Cos(radians), s = (float)Math.Sin(radians);
        Vector4 up = pose.up, at = pose.at;
        pose.up = new Vector4(up.x*c - at.x*s, up.y*c - at.y*s, up.z*c - at.z*s, up.w);
        pose.at = new Vector4(at.x*c + up.x*s, at.y*c + up.y*s, at.z*c + up.z*s, at.w);
        return pose;
    }
    private static Matrix44 RotateRoll(Matrix44 pose, float degrees)
    {
        float radians = degrees * (float)Math.PI / 180f;
        float c = (float)Math.Cos(radians), s = (float)Math.Sin(radians);
        Vector4 right = pose.right, up = pose.up;
        pose.right = new Vector4(right.x*c - up.x*s, right.y*c - up.y*s, right.z*c - up.z*s, right.w);
        pose.up = new Vector4(up.x*c + right.x*s, up.y*c + right.y*s, up.z*c + right.z*s, up.w);
        return pose;
    }

    public static void HostWorldLoaded()
    {
        wallLevelChecks.Clear(); decoLevelRefused.Clear(); wallLit.Clear(); ForgetWallSupports(); ScanWallSupportsSoon();
        objectOrientations.Clear(); surfaceOwners.Clear(); surfaceSlots.Clear();
        orientationObj = null; selectedObject = null;
        undoOps.Clear(); redoOps.Clear(); deferredApplyOps.Clear(); pendingOp = null;
        placedHistory.Clear(); placedHeights.Clear(); lastCopyTargets.Clear();
        LoadContinuousScales();
        ForgetContinuousLevels(); FollowContinuousLevels();
    }
    public static void HostWorldQuit()
    {
        // HostExitBuildBuy must already have run while the scene was still valid.
        ForgetContinuousLevels();
        QuitContinuousScales(); init = false; smoothTiltActive = false; smoothTiltOp = null;
    }
    public static void HostPickup(object sender, World.HandToolEventArgs args)
    {
        GameObject target = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
        if (!Alive(target)) return;
        PurgeDead(); TrackAltObject(target);
        if (target == dropHeightObj) StopHeightAtDrop();
        reportObj = target;
        if (copiedHeightDrag != null && (copiedHeightDrag.obj != target || nativePlacementSeen)) ForgetDragPlacement();
        handObj = lastTouchedObj = selectedObject = target;
        UpdateCtrlState();
        if (ctrlDragActive && !ctrlDragInit) CaptureCtrlPose(target);
    }
    // ContinuousScale also invokes this after a native slot operation.
    public static void OnHandToolMovement(object sender, World.HandToolEventArgs args)
    {
        GameObject target = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
        if (!Alive(target) || target == continuousWallPlacementTarget) return;
        if (!smoothTiltActive && !ctrlDragActive && target.Parent == null && surfaceOwners.ContainsKey(target))
        { surfaceOwners[target] = null; surfaceSlots.Remove(target); }
        TrackAltObject(target); ApplyRememberedOrientation(target);
        if (copiedHeightDrag != null && copiedHeightDrag.obj != target) ForgetDragPlacement();
        handObj = carryObj = lastMovedObj = lastTouchedObj = selectedObject = target;
        if (modLmb) sawMoveWhileDown = true; else carrying = true;
        CorrectScaledWallPlacement(target); UpdateFreeSnapshot();
        if (HandleSmoothTilt() || HandleCtrlDrag() || ApplyAltHeight()) return;
        ApplyRotLock();
        float height;
        if (!UsesSurfaceHeight(target) && !target.IsOnWall && objectHeights.TryGetValue(target, out height) && ValidY(height))
        { Vector3 p = GetDecoPosition(target); p.y = height; SetDecoPosition(target, p); }
    }
    public static void HostEdit(object sender, World.HandToolEventArgs args)
    {
        NoteWallPutDown(args);
        OnHandToolEdit(sender, args);
        World.HandToolEditEventArgs edit = args as World.HandToolEditEventArgs;
        if (!continuousScaleSync && edit != null && edit.EditType == World.eEditTypeHandTool.kEditTypePlaced)
            RecordPlaced(ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>()));
        // Put down, moved back or undone: a wall object is checked for its floor (DecoLevels).
        if (!continuousScaleSync && edit != null && edit.EditType != World.eEditTypeHandTool.kEditTypeDeleted)
            CheckWallLevelSoon(ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>()));
    }
    public static void HostChanged(object sender, World.HandToolEventArgs args) { OnAltHandToolChanged(sender, args); }
    public static void HostRotateToMove(object sender, World.HandToolEventArgs args) { OnHandToolRotateToMoveEvt(sender, args); }
    public static void HostTriggerUp(WindowBase sender, UITriggerEventArgs args) { OnCtrlTriggerUp(sender, args); }
    // Invoke BEFORE the host forwards the event to the native tool. See undo notes.
    public static void HostTriggerDown(WindowBase sender, UITriggerEventArgs args)
    {
        uint code = args.TriggerCode;
        if (code == SmoothScaleTrigger) { SetSmoothScaleKey(true); if(smoothTiltActive) SuppressNativeForward(); return; }
        // Ctrl + Shift: the tilt. Shift alone is the game's (copies): nothing of ours ends.
        if (code == StateCtrlShiftTrigger) { SetCtrlKeys(true, true); SetSmoothTiltKey(bbGestures); if(smoothTiltActive) SuppressNativeForward(); return; }
        if (code == StateShiftTrigger) return;
        if (code == StateCtrlTrigger) { nativeRotationFrames = 0; modCtrl = true; return; }
        if (IsAltTrigger(code)) { SetAltState(true); return; }
        if (code == 39129088u) { HandleUndoTrigger(); return; }
        if (code == 39129089u) { HandleRedoTrigger(); return; }
        if (code == 1280263969u) { EndCtrlDrag(false); FinalizePendingOp(); waitForDragRelease=modCtrl; MeasurePlaceReport(); ShowLog(); return; }
        EndSmoothTilt(); smoothTiltWaitRelease=AnySmoothGestureKeyDown();
        if (code == 0x02552003u || code == 0x02552004u)
        { smoothTiltOp=null; rotLockActive=false; NoteKeyRotation(); ForgetDragPlacement(); }
        FinishNativeReplay(); if (!ctrlDragActive) FinalizePendingOp();
        if (code == CopyLastHeightTrigger)
        {
            List<GameObject> targets = CopyHeightTargets();
            List<Matrix44> before = new List<Matrix44>();
            foreach (GameObject target in targets) before.Add(GetDecoTransform(target.ObjectId));
            CopyLastPlacedHeight(); RecordHotkeyDiffs(targets, before, "copy-height");
        }
    }
	private static void WaitScaleProbeFrame()
	{
		// Real time, including paused buy mode. Two Sleep(0) calls alone do not
		// establish that a new animation/render frame has been evaluated.
		StopWatch watch = StopWatch.Create(StopWatch.TickStyles.Milliseconds);
		if (watch == null) throw new InvalidOperationException("horloge absente");
		try
		{
			watch.Start();
			while (watch.GetElapsedTime() < 120u) Simulator.Sleep(0u);
		}
		finally { watch.Dispose(); }
	}
}
