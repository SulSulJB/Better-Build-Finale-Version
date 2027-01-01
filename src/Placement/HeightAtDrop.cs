// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay.Abstracts;
using Sims3.SimIFace;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	// ---- Put down at the height it was shown.
	// While Better Build keeps the height of the object in the hand (Ctrl and the mouse, a
	// height kept from before, Alt), the game puts it down at its own height: the floor or
	// the surface under the cursor. The holds that put the height back from the click on
	// (carrying, heightHold) do not always cover the game's drop: seen in game (RC52), a
	// height changed with Ctrl was lost once the object was put down.
	// So the height shown in the hand just before the drop is held for a short while
	// against the game's own drop. The height only: where it is put down (x and z) is the
	// game's, as with the Alt lock (RC52: the Alt drop lands where it was clicked).
	// Only for an object free of any support (the game's slots place it themselves) and not
	// on a wall (the wall moves are the game's).
	private static GameObject dropHeightNoted;
	private static float dropHeightNotedY;
	private static GameObject dropHeightObj;
	private static float dropHeightY;
	private static int dropHeightFrames;
	private static bool dropHeightLogged;
	private const int DropHeightFrames = 30;

	// Better Build keeps this held object's height: the game's height is not the one shown.
	private static bool KeepsHeightAtDrop(GameObject obj)
	{
		if (IsWallAttachedObject(obj) || obj.IsOnWall) return false;
		if (obj.Parent != null && !IsContinuousScaleCarrier(obj.Parent as GameObject)) return false;
		return AltOwnsHeight(obj) || objectHeights.ContainsKey(obj) || (ctrlDragActive && ctrlPoseObj == obj);
	}

	// After each of Better Build's moves of the object in the hand, and each frame.
	private static void NoteHeightInHand()
	{
		try
		{
			GameObject held = ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>());
			// Put down since: the edit may not have been seen (or came first).
			if (dropHeightNoted != null && dropHeightNoted != held) StartHeightAtDrop(dropHeightNoted);
			dropHeightNoted = null;
			if (!Alive(held) || held == dropHeightObj || continuousScaleSync || !KeepsHeightAtDrop(held)) return;
			Matrix44 pose = GetDecoTransform(held.ObjectId);
			if (!ValidY(pose.pos.y)) return;
			dropHeightNoted = held;
			dropHeightNotedY = pose.pos.y;
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { dropHeightNoted = null; Log("HAUTEUR en main: " + ex.Message); }
	}

	private static void StartHeightAtDrop(GameObject obj)
	{
		dropHeightNoted = null;
		if (!Alive(obj) || obj.InInventory) return;
		dropHeightObj = obj;
		dropHeightY = dropHeightNotedY;
		dropHeightFrames = DropHeightFrames;
		dropHeightLogged = false;
		// The heights kept after a drop agree with it, or they would pull it elsewhere.
		objectHeights[obj] = dropHeightY;
		if (heightHoldObj == obj) heightHoldY = dropHeightY;
		if (postDropObj == obj) postDropMatrix.pos.y = dropHeightY;
	}

	// The game's edit of the object: put down, or taken back to where it was (no drop), or
	// moved by an undo or a redo (its height is then the history's).
	private static void NoteDropHeightEdit(World.HandToolEventArgs args)
	{
		World.HandToolEditEventArgs edit = args as World.HandToolEditEventArgs;
		if (edit == null) return;
		GameObject obj = ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>());
		if (obj == null) return;
		if (edit.EditType == World.eEditTypeHandTool.kEditTypePlaced)
		{
			if (obj == dropHeightNoted) StartHeightAtDrop(obj);
		}
		else if (edit.EditType == World.eEditTypeHandTool.kEditTypeCancelled
			|| edit.EditType == World.eEditTypeHandTool.kEditTypeDeleted
			|| edit.EditType == World.eEditTypeHandTool.kEditTypeUndone
			|| edit.EditType == World.eEditTypeHandTool.kEditTypeRedone)
		{
			if (obj == dropHeightNoted) dropHeightNoted = null;
			if (obj == dropHeightObj) StopHeightAtDrop();
		}
	}

	private static void StopHeightAtDrop()
	{
		dropHeightObj = null;
		dropHeightFrames = 0;
	}

	// Each frame, at the end of Better Build's own moves.
	private static void TickHeightAtDrop()
	{
		NoteHeightInHand();
		if (dropHeightFrames <= 0) return;
		dropHeightFrames--;
		GameObject obj = dropHeightObj;
		try
		{
			if (!Alive(obj) || obj.InInventory
				|| (obj.Parent != null && !IsContinuousScaleCarrier(obj.Parent as GameObject)))
			{
				StopHeightAtDrop();
				return;
			}
			// Still told as in the hand for a moment: waited for.
			if (World.HandToolGetObjectHeld() == obj.ObjectId) return;
			Matrix44 pose = GetDecoTransform(obj.ObjectId);
			if (Math.Abs(pose.pos.y - dropHeightY) < 0.002f) return;
			if (!dropHeightLogged)
			{
				dropHeightLogged = true;
				Log("HAUTEUR gardee a la pose " + N(obj) + " jeu y=" + Math.Round(pose.pos.y, 3)
					+ " -> y=" + Math.Round(dropHeightY, 3));
			}
			pose.pos.y = dropHeightY;
			SetDecoTransform(obj, pose);
		}
		catch (ResetException) { throw; }
		catch (Exception ex)
		{
			StopHeightAtDrop();
			Log("HAUTEUR a la pose: " + ex.Message);
		}
	}
}
