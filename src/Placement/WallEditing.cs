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
	private static bool wallPositionHold;
	private static Vector3 wallSmoothedPosition;
	private static float wallReleaseX, wallReleaseY;
	private static bool wallStartFailed;
	private static int wallScaleMeasureFrames;
	private static Vector3 wallScalePoseError, wallScaleCarrierError, wallScaleDisplayError;
	private static bool wallScaleMeasureFailed;

	private static bool IsWindowWithCutout(GameObject obj)
	{
		return obj is Windows;
	}

	private static bool IsCurtain(GameObject obj)
	{
		return obj is Sims3.Gameplay.Interfaces.ICurtain;
	}

	private static bool IsWallAttachedObject(GameObject obj)
	{
		return Alive(obj) && (obj.IsWallObject || IsCurtain(obj) || IsWindowWithCutout(obj));
	}

	private static bool AllowsDecoTilt(GameObject obj)
	{
		return Alive(obj) && !IsWindowWithCutout(obj) && !IsCurtain(obj);
	}

	private static bool CurtainWallAtPoint(GameObject obj, Vector3 point, Vector3 normal)
	{
		// Structural wall query: unlike a screen pick, a window opening does not
		// turn the wall behind a curtain into empty space. Keep the probe short
		// so an opposite wall cannot validate movement off the current wall.
		if (!IsCurtain(obj) || obj.LotCurrent == null) return false;
		try
		{
			return World.WallExistsBetweenPoints(obj.LotCurrent.LotId,
				point + normal * 0.025f, point - normal * 0.025f, eRoomDefinition.PlacementBlocking);
		}
		catch (ResetException) { throw; }
		catch { return false; }
	}

	private static bool IsPlaneMove(DecoUndoOp op)
	{
		return op != null && (op.wallMove || op.freeMove);
	}

	private static bool ScaledFreeMoveRequested()
	{
		// Keep an already active move through the placement button pair. A real
		// held-left mouse movement ends it explicitly for native rotation.
		return modAlt && (!modLmb || (smoothTiltActive && smoothTiltOp != null && smoothTiltOp.freeMove))
			&& !smoothTiltKeyDown && !smoothScaleKeyDown
			&& Alive(altHeldObj) && !IsWallAttachedObject(altHeldObj) && HasReadyContinuousScale(altHeldObj);
	}

	private static bool WallMoveRequested()
	{
		return modAlt && !smoothTiltKeyDown && !smoothScaleKeyDown
			&& IsWallAttachedObject(altHeldObj) && !IsWindowWithCutout(altHeldObj);
	}

	private static bool AnySmoothGestureKeyDown()
	{
		return smoothTiltKeyDown || smoothScaleKeyDown || modAlt;
	}

	private static bool WallNormal(Matrix44 pose, out Vector3 normal)
	{
		normal = new Vector3(pose.at.x, 0f, pose.at.z);
		return NormalizePickVector(ref normal);
	}

	private static bool WallHit(float x, float y, out Vector3 hit)
	{
		hit = new Vector3();
		if (!PickFinite(x) || !PickFinite(y)) return false;
		Vector3 origin = new Vector3(), destination = new Vector3();
		try
		{
			return World.PickWallAtWindowPoint((int)x, (int)y, ref hit, ref origin, ref destination)
				&& PickFinite(hit.x) && PickFinite(hit.y) && PickFinite(hit.z);
		}
		catch (ResetException) { throw; }
		catch { return false; }
	}

	private static bool TryWallPlane(GameObject obj, Matrix44 pose, out Vector3 point, out Vector3 normal)
	{
		point = new Vector3();
		normal = new Vector3();
		if (!IsWallAttachedObject(obj) || IsWindowWithCutout(obj) || !WallNormal(pose, out normal)) return false;
		try
		{
		if (IsCurtain(obj))
		{
			// EA wall objects use a native anchor half a tile in front of the
			// wall. Read the rigid origin, not the animated scale compensation.
			// Verify it against actual structure before using this convention.
			Matrix44 rigid = Objects.GetTransform(obj.ObjectId);
			Vector3 anchor = new Vector3(rigid.pos.x, rigid.pos.y, rigid.pos.z) - normal * 0.5f;
			if (CurtainWallAtPoint(obj, anchor, normal)) { point = anchor; return true; }
		}
		// Pick the actual wall behind the object's visible centre, not another
		// wall under a pointer that may already have moved across the room.
		BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
		Vector3 c = (bounds.min + bounds.max) * (GetContinuousScale(obj) * 0.5f);
		Vector3 probe = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z)
			+ new Vector3(pose.right.x, pose.right.y, pose.right.z) * c.x
			+ new Vector3(pose.up.x, pose.up.y, pose.up.z) * c.y
			+ new Vector3(pose.at.x, pose.at.y, pose.at.z) * c.z;
		Vector2 screen;
		if (!World.GetScreenSpacePos(probe, out screen) || !WallHit(screen.x, screen.y, out point)) return false;
		// A screen ray through glass may hit the opposite side of the room.
		return !IsCurtain(obj) || Math.Abs(PickDot(point - probe, normal)) < 0.75f;
		}
		catch (ResetException) { throw; }
		catch { return false; }
	}

	private static bool WallMousePoint(Vector3 point, Vector3 normal, bool requireWall, out Vector3 hit)
	{
		hit = point;
		Vector3 origin, direction;
		if (!GetScaledPickRay(default(ScenePickArgs), out origin, out direction)) return false;
		float denominator = PickDot(direction, normal);
		if (Math.Abs(denominator) < 0.0001f) return false;
		float distance = PickDot(point - origin, normal) / denominator;
		if (!PickFinite(distance) || distance <= 0f) return false;
		hit = origin + direction * distance;
		if (requireWall)
		{
			Vector2 cursor = UIManager.GetCursorPosition();
			Vector3 actual;
			bool onWall = (WallHit(cursor.x, cursor.y, out actual)
				&& Math.Abs(PickDot(actual - point, normal)) <= 0.05f)
				|| CurtainWallAtPoint(altHeldObj, hit, normal);
			if (onWall)
			{
				wallLastOnWall = hit;
				wallLastOnWallKnown = true;
			}
			else
			{
				// The mouse over a window or door opening, past an edge, over the cut part
				// of a wall, or over another wall seen through an opening: the object used
				// to stop dead until the mouse was back on its wall (seen in game as a
				// freeze of a second or two while sliding a frame). It keeps following on
				// its wall's plane near where the wall was last under the mouse, and holds
				// beyond: never projected through the rest of the lot.
				Vector3 away = hit - wallLastOnWall;
				if (!wallLastOnWallKnown || PickDot(away, away) > WallFollowReach * WallFollowReach) return false;
			}
		}
		return true;
	}

	// How far from the last place its wall was under the mouse an object still follows
	// (metres: an opening of a tile or two, the cut part of a wall).
	private const float WallFollowReach = 1.6f;
	private static Vector3 wallLastOnWall;
	private static bool wallLastOnWallKnown;

	private static bool BeginWallMove(DecoUndoOp op)
	{
		Vector3 point, normal, mouse;
		// A move begins with the mouse on the wall.
		wallLastOnWallKnown = false;
		if (!TryWallPlane(op.obj, op.before, out point, out normal)
			|| !WallMousePoint(point, normal, true, out mouse))
		{
			if (!wallStartFailed) Log("MUR attente: mur non detecte");
			wallStartFailed = true;
			return false;
		}
		op.wallMove = true;
		reportObj = op.obj;
		op.wallPoint = point;
		op.wallNormal = normal;
		op.wallMouseStart = mouse;
		wallSmoothedPosition = new Vector3(op.before.pos.x, op.before.pos.y, op.before.pos.z);
		wallPositionHold = true;
		Log("MUR plan " + PickVector(point) + " n=" + PickVector(normal));
		return true;
	}

	private static void UpdateWallMove(DecoUndoOp op)
	{
		Vector3 mouse;
		if (WallMousePoint(op.wallPoint, op.wallNormal, op.wallMove, out mouse) && (op.freeMove || inputSmoothingTick))
		{
			Vector3 target = new Vector3(op.before.pos.x, op.before.pos.y, op.before.pos.z) + mouse - op.wallMouseStart;
			if (op.freeMove) wallSmoothedPosition = target;
			else wallSmoothedPosition += (target - wallSmoothedPosition) * DragSmoothing;
		}
		smoothTiltPose = op.before;
		smoothTiltPose.pos.x = wallSmoothedPosition.x;
		smoothTiltPose.pos.y = wallSmoothedPosition.y;
		smoothTiltPose.pos.z = wallSmoothedPosition.z;
		if (op.freeMove) smoothTiltPose.pos.y = op.before.pos.y;
	}

	private static bool BeginScaledFreeMove(DecoUndoOp op)
	{
		Vector3 point = new Vector3(op.before.pos.x, op.before.pos.y, op.before.pos.z), mouse;
		if (!WallMousePoint(point, Vector3.UnitY, false, out mouse)) return false;
		op.freeMove = true;
		op.wallPoint = point;
		op.wallNormal = Vector3.UnitY;
		op.wallMouseStart = mouse;
		wallSmoothedPosition = point;
		wallPositionHold = true;
		return true;
	}

	private static void BeginWallScaleMeasure()
	{
		wallScaleMeasureFrames = 0;
		wallScaleMeasureFailed = false;
		wallScalePoseError = wallScaleCarrierError = wallScaleDisplayError = new Vector3();
	}

	private static Vector3 WallScaleMaxError(Vector3 previous, Vector3 observed, Vector3 expected)
	{
		if (!PickFinite(observed.x) || !PickFinite(observed.y) || !PickFinite(observed.z)
			|| !PickFinite(expected.x) || !PickFinite(expected.y) || !PickFinite(expected.z))
			throw new InvalidOperationException("position mesuree non finie");
		return new Vector3(Math.Max(previous.x, Math.Abs(observed.x - expected.x)),
			Math.Max(previous.y, Math.Abs(observed.y - expected.y)), Math.Max(previous.z, Math.Abs(observed.z - expected.z)));
	}

	private static void MeasureWallScaleFrame()
	{
		if (!smoothTiltActive || smoothTiltOp == null || !smoothTiltOp.wallScale || !Alive(smoothTiltOp.obj)) return;
		try
		{
			GameObject obj = smoothTiltOp.obj;
			Matrix44 expected = WallScalePose(smoothTiltOp.before, smoothTiltOp.wallScaleOffset,
				smoothTiltOp.scaleBefore, GetContinuousScale(obj));
			Matrix44 actual = GetDecoTransform(obj.ObjectId), support;
			Vector3 displayed = Objects.GetDisplayPosition(obj.ObjectId);
			Matrix44 physical = Objects.GetTransform(obj.ObjectId);
			if (!TryContinuousCarrierPose(obj, out support)) { wallScaleMeasureFailed = true; return; }
			Vector3 expectedPosition = new Vector3(expected.pos.x, expected.pos.y, expected.pos.z);
			Vector3 actualPosition = new Vector3(actual.pos.x, actual.pos.y, actual.pos.z);
			Vector3 supportPosition = new Vector3(support.pos.x, support.pos.y, support.pos.z);
			wallScalePoseError = WallScaleMaxError(wallScalePoseError, actualPosition, expectedPosition);
			wallScaleCarrierError = WallScaleMaxError(wallScaleCarrierError, supportPosition, expectedPosition);
			// Keep this diagnostic relative to the native rigid origin. The ROOT
			// translation now intentionally separates it from the logical origin.
			wallScaleDisplayError = WallScaleMaxError(wallScaleDisplayError, displayed,
				new Vector3(physical.pos.x, physical.pos.y, physical.pos.z));
			wallScaleMeasureFrames++;
		}
		catch (ResetException) { throw; }
		catch { wallScaleMeasureFailed = true; }
	}

	private static void ReportWallScaleMeasure()
	{
		Log("MUR suivi ticks=" + wallScaleMeasureFrames + " incomplet=" + (wallScaleMeasureFailed || wallScaleMeasureFrames == 0));
		Log("MUR ecart pose " + WallScaleErrorText(wallScalePoseError));
		Log("MUR ecart support " + WallScaleErrorText(wallScaleCarrierError));
		Log("MUR ecart affichage " + WallScaleErrorText(wallScaleDisplayError));
	}

	private static string WallScaleErrorText(Vector3 error)
	{
		return error.x.ToString("F4") + "/" + error.y.ToString("F4") + "/" + error.z.ToString("F4");
	}

	private static bool TryWallScaleOffset(GameObject obj, Matrix44 pose, float size, out Vector3 offset)
	{
		offset = new Vector3();
		if (!IsWallAttachedObject(obj) || IsWindowWithCutout(obj) || !PickFinite(size) || size <= 0f) return false;
		if (smoothTiltActive && smoothTiltOp != null && smoothTiltOp.obj == obj && smoothTiltOp.wallScale)
		{
			offset = smoothTiltOp.wallScaleOffset;
			return true;
		}
		Vector3 point, normal;
		if (TryWallPlane(obj, pose, out point, out normal))
		{
			Vector3 position = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
			offset = normal * (PickDot(point - position, normal) / size);
		}
		else if (!WallModelBackOffset(obj, pose, out offset) || !WallNormal(pose, out normal)) return false;
		// Keep the model centre fixed along the wall as well as preserving its
		// contact depth. Local bounds are unscaled; include the current tilt.
		Vector3 centre;
		if (WallModelCentre(obj, pose, out centre))
			offset += centre - normal * PickDot(centre, normal);
		return true;
	}

	private static bool WallModelCentre(GameObject obj, Matrix44 pose, out Vector3 centre)
	{
		centre = new Vector3();
		try
		{
			BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
			if (bounds.min.x > bounds.max.x || bounds.min.y > bounds.max.y || bounds.min.z > bounds.max.z) return false;
			Vector3 c = (bounds.min + bounds.max) * 0.5f;
			centre = new Vector3(pose.right.x, pose.right.y, pose.right.z) * c.x
				+ new Vector3(pose.up.x, pose.up.y, pose.up.z) * c.y
				+ new Vector3(pose.at.x, pose.at.y, pose.at.z) * c.z;
			return PickFinite(centre.x) && PickFinite(centre.y) && PickFinite(centre.z);
		}
		catch (ResetException) { throw; }
		catch { return false; }
	}

	private static bool WallModelBackOffset(GameObject obj, Matrix44 pose, out Vector3 offset)
	{
		offset = new Vector3();
		Vector3 normal;
		if (!WallNormal(pose, out normal)) return false;
		try
		{
		BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
		if (bounds.min.x > bounds.max.x || bounds.min.y > bounds.max.y || bounds.min.z > bounds.max.z) return false;
		Vector3 right = new Vector3(pose.right.x, pose.right.y, pose.right.z);
		Vector3 up = new Vector3(pose.up.x, pose.up.y, pose.up.z);
		Vector3 at = new Vector3(pose.at.x, pose.at.y, pose.at.z);
		float x = PickDot(right, normal), y = PickDot(up, normal), z = PickDot(at, normal);
		float back = x * (x < 0f ? bounds.max.x : bounds.min.x)
			+ y * (y < 0f ? bounds.max.y : bounds.min.y) + z * (z < 0f ? bounds.max.z : bounds.min.z);
		if (!PickFinite(back)) return false;
		offset = normal * back;
		return true;
		}
		catch (ResetException) { throw; }
		catch { return false; }
	}

	private static void CorrectScaledWallPlacement(GameObject obj)
	{
		if (!IsWallAttachedObject(obj) || IsWindowWithCutout(obj) || smoothTiltActive || ctrlDragActive || continuousScaleSync) return;
		float size = GetContinuousScale(obj);
		if (size == 1f) return;
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		Vector3 point, normal, back;
		if (!TryWallPlane(obj, pose, out point, out normal) || !WallModelBackOffset(obj, pose, out back)) return;
		Vector3 position = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
		float adjustment = -PickDot(back, normal) * size - PickDot(position - point, normal);
		if (!PickFinite(adjustment) || Math.Abs(adjustment) < 0.00001f) return;
		Vector3 delta = normal * adjustment;
		pose.pos.x += delta.x; pose.pos.z += delta.z;
		SetDecoTransform(obj, pose);
	}

	private static Matrix44 WallScalePose(Matrix44 pose, Vector3 offset, float before, float after)
	{
		Vector3 delta = offset * (before - after);
		pose.pos.x += delta.x; pose.pos.y += delta.y; pose.pos.z += delta.z;
		return pose;
	}

	private static void RememberWallScaleHeight(GameObject obj, Matrix44 pose)
	{
		if (!Alive(obj) || !ValidY(pose.pos.y)) return;
		objectHeights[obj] = pose.pos.y;
		if (placedHeights.ContainsKey(obj)) placedHeights[obj] = pose.pos.y;
		if (heightHoldObj == obj) heightHoldY = pose.pos.y;
	}

	private static Matrix44 WallScaleResult(GameObject obj, Matrix44 current, Vector3 offset, float before, float after)
	{
		// A held gesture has one fixed reference. Native hand-tool feedback can
		// temporarily report another pose: never integrate that into the anchor.
		if (smoothTiltActive && smoothTiltOp != null && smoothTiltOp.obj == obj && smoothTiltOp.wallScale)
			return WallScalePose(smoothTiltOp.before, smoothTiltOp.wallScaleOffset, smoothTiltOp.scaleBefore, after);
		return WallScalePose(current, offset, before, after);
	}

	private static void ReleaseWallPositionOnMouseMove()
	{
		if (!wallPositionHold || smoothTiltActive || smoothTiltOp == null || altHeldObj != smoothTiltOp.obj) return;
		Vector2 mouse = UIManager.GetCursorPosition();
		if (Math.Abs(mouse.x - wallReleaseX) + Math.Abs(mouse.y - wallReleaseY) > 0.01f) wallPositionHold = false;
	}
}
