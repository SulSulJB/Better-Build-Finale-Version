// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay.Abstracts;
using Sims3.SimIFace;
using Sims3.UI;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	private static void RefreshScaledPlacementFeedback(UIMouseEventArgs mouse)
	{
		if (mouse == null || !init || !modAlt || modCtrl || !DecoHandToolInUse()
			|| continuousScaleSync || continuousWallPlacementTarget != null || continuousQuitting
			|| !smoothTiltActive || smoothTiltOp == null || !smoothTiltOp.freeMove) return;
		GameObject obj = smoothTiltOp.obj;
		ContinuousScaleCarrier carrier;
		if (!Alive(obj) || IsWallAttachedObject(obj) || !continuousScales.TryGetValue(obj, out carrier)
			|| !Alive(carrier) || !carrier.continuousReady || World.HandToolGetObjectHeld() != obj.ObjectId
			|| (obj.Parent != null && obj.Parent != carrier)) return;

		// Never use HandToolHide/Show here: b45 made the held model and its
		// rectangle disappear. Let the ordinary move update native feedback,
		// outside the private render slot, then restore our exact free pose.
		// Unlike b42, the native (possibly snapped) pose is NOT adopted.
		Matrix44 wanted = GetDecoTransform(obj.ObjectId);
		continuousWallPlacementTarget = obj;
		try
		{
			continuousScaleSync = true;
			Slots.DetachFromSlot(obj.ObjectId);
			Objects.SetTransform(obj.ObjectId, wanted);
			continuousScaleSync = false;
			UserToolUtils.ForwardUserToolMouseEvent(UserToolUtils.UserToolMouseEventType.kUserToolMouseMove,
				mouse.MousePosition.x, mouse.MousePosition.y, (uint)mouse.MouseKey,
				(uint)(mouse.Modifiers & ~Modifiers.kModifierMaskLMB));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("ALT carre: " + ex.Message); }
		finally
		{
			continuousScaleSync = false;
			continuousWallPlacementTarget = null;
			if (!continuousQuitting && Alive(obj) && Alive(carrier))
			{
				try { SyncContinuousScalePose(obj, wanted); }
				catch (ResetException) { throw; }
				catch (Exception ex) { Log("ALT carre restauration: " + ex.Message); }
			}
		}
	}
}
