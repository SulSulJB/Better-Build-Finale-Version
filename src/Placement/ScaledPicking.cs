// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.UI;
using Sims3.SimIFace;
using Sims3.UI;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	private static SceneMgrWindow decoMouseWindow;
	private static ScenePickHandler decoOtherMouseDown, decoOtherMouseUp, decoOtherMouseMove;
	private static ScenePickHandler decoDownWrapper, decoUpWrapper, decoMoveWrapper;
	private static GameObject scaledPickPending;
	private static bool scaledPickOwnsClick;
	private static float scaledPickDownX, scaledPickDownY;
	private static bool scaledHoverActive;
	private static uint scaledHoverSavedCursor, scaledHoverCursor;
	private static Modifiers scaledHoverButtons;

	// A head observer cannot consume a multicast event: its last return wins.
	// Wrap the existing list, retain its exact result, and OR only our own capture.
	private static ScenePickHandler UnwrapSceneHandler(ScenePickHandler installed, ScenePickHandler wrapper, ScenePickHandler previous)
	{
		ScenePickHandler result = null;
		if (installed != null)
			foreach (ScenePickHandler handler in installed.GetInvocationList())
				result = (ScenePickHandler)Delegate.Combine(result, handler == wrapper ? previous : handler);
		return result;
	}

	private static void AttachSceneMouseHooks(SceneMgrWindow window)
	{
		if (decoMouseWindow != window) DetachSceneMouseHooks();
		decoMouseWindow = window;
		MaintainSceneMouseHooks();
	}

	private static void MaintainSceneMouseHooks()
	{
		SceneMgrWindow window = decoMouseWindow;
		if (window == null) return;
		// Called at every frame: the three wrappers are made once.
		if (decoDownWrapper == null)
		{
			decoDownWrapper = new ScenePickHandler(DispatchDecoMouseDown);
			decoUpWrapper = new ScenePickHandler(DispatchDecoMouseUp);
			decoMoveWrapper = new ScenePickHandler(DispatchDecoMouseMove);
		}
		ScenePickHandler down = decoDownWrapper, up = decoUpWrapper, move = decoMoveWrapper;
		if (window.UserToolMouseDown != down)
		{
			decoOtherMouseDown = UnwrapSceneHandler(window.UserToolMouseDown, down, decoOtherMouseDown);
			window.UserToolMouseDown = down;
		}
		if (window.UserToolMouseUp != up)
		{
			decoOtherMouseUp = UnwrapSceneHandler(window.UserToolMouseUp, up, decoOtherMouseUp);
			window.UserToolMouseUp = up;
		}
		if (window.UserToolMouseMove != move)
		{
			decoOtherMouseMove = UnwrapSceneHandler(window.UserToolMouseMove, move, decoOtherMouseMove);
			window.UserToolMouseMove = move;
		}
	}

	private static void DetachSceneMouseHooks()
	{
		ClearScaledHover();
		if (decoMouseWindow != null)
		{
			decoMouseWindow.UserToolMouseDown = UnwrapSceneHandler(decoMouseWindow.UserToolMouseDown, new ScenePickHandler(DispatchDecoMouseDown), decoOtherMouseDown);
			decoMouseWindow.UserToolMouseUp = UnwrapSceneHandler(decoMouseWindow.UserToolMouseUp, new ScenePickHandler(DispatchDecoMouseUp), decoOtherMouseUp);
			decoMouseWindow.UserToolMouseMove = UnwrapSceneHandler(decoMouseWindow.UserToolMouseMove, new ScenePickHandler(DispatchDecoMouseMove), decoOtherMouseMove);
		}
		decoMouseWindow = null;
		decoOtherMouseDown = decoOtherMouseUp = decoOtherMouseMove = null;
		scaledHoverButtons = Modifiers.kModifierMaskNone;
		CancelScaledPick();
		ClearScaledMeshCache();
	}

	private static void CancelScaledPick()
	{
		scaledPickPending = null;
		scaledPickOwnsClick = false;
	}

	private static bool DispatchDecoMouseDown(WindowBase window, ref ScenePickArgs args)
	{
		ReadScaledHoverButtons(args);
		ClearScaledHover();
		OnSceneUserToolButton(window, ref args);
		// An object on its unseen wall support: let go of before the game's hand (WallSupports).
		if (TakeWallSupportAtCursor(ref args)) return true;
		bool consumed = decoOtherMouseDown != null && decoOtherMouseDown(window, ref args);
		if (consumed || BeginScaledPick(ref args)) return true;
		return ForwardScaledWallPlacement(args.mMouseEvent, UserToolUtils.UserToolMouseEventType.kUserToolMouseDown);
	}

	private static bool DispatchDecoMouseUp(WindowBase window, ref ScenePickArgs args)
	{
		ReadScaledHoverButtons(args);
		OnSceneUserToolButton(window, ref args);
		if (scaledPickOwnsClick)
		{
			GameObject obj = scaledPickPending;
			scaledPickPending = null;
			scaledPickOwnsClick = false;
			bool attached = Alive(obj) && AttachScaledPick(obj, false);
			if (!attached && World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid)
			{
				carrying = false; carryObj = null; handObj = null;
			}
			return true; // The paired down was consumed; do not pick/place behind it.
		}
		if (decoOtherMouseUp != null && decoOtherMouseUp(window, ref args)) return true;
		return ForwardScaledWallPlacement(args.mMouseEvent, UserToolUtils.UserToolMouseEventType.kUserToolMouseUp);
	}

	private static bool DispatchDecoMouseMove(WindowBase window, ref ScenePickArgs args)
	{
		ReadScaledHoverButtons(args);
		if (scaledPickOwnsClick && args.mMouseEvent != null
			&& (GestureModifiers(args.mMouseEvent) & Modifiers.kModifierMaskLMB) == 0) CancelScaledPick();
		if (scaledPickOwnsClick)
		{
			float dx = UIManager.GetCursorPosition().x - scaledPickDownX;
			float dy = UIManager.GetCursorPosition().y - scaledPickDownY;
			if (Alive(scaledPickPending) && dx * dx + dy * dy > UIManager.kMouseDragDistanceSquared)
			{
				GameObject obj = scaledPickPending;
				scaledPickPending = null;
				// A drag drops on native MouseUp; a short click remains in hand.
				if (AttachScaledPick(obj, true)) scaledPickOwnsClick = false;
			}
			if (scaledPickOwnsClick) return true;
		}
		// Release our last cursor BEFORE native feedback runs. Otherwise saving a
		// new "previous" cursor can save our own hand and keep it after exit.
		ClearScaledHover();
		OnSceneUserToolMove(window, ref args);
		bool consumed = decoOtherMouseMove != null && decoOtherMouseMove(window, ref args);
		// Custom transforms sample the real cursor. Native mouse movement would
		// move/turn the placement indicator during height, tilt or size as well.
		// Keep placement buttons live while consuming only those movements.
		bool resizing = init && smoothScaleKeyDown && !smoothTiltWaitRelease && !modCtrl && !modAlt && Alive(altHeldObj);
		bool movingWall = smoothTiltActive && IsPlaneMove(smoothTiltOp);
		bool fixedTransform = (ctrlDragActive && ctrlDragInit) || (smoothTiltActive && !movingWall);
		if (!consumed && movingWall && smoothTiltOp.freeMove && args.mMouseEvent != null)
			RefreshScaledPlacementFeedback(args.mMouseEvent);
		if (!consumed && !resizing && !movingWall && !fixedTransform && ForwardScaledAltMove(args.mMouseEvent)) return true;
		if (!consumed && !resizing && !movingWall && !fixedTransform && continuousScales.Count != 0 && CanScaledHover() && args.mMouseEvent != null)
		{
			// Run the same move EA would forward, ONCE, before overriding its cursor.
			// b31 swallowed this move while hovered: native hit/feedback could lag.
			UIMouseEventArgs mouse = args.mMouseEvent;
			UserToolUtils.ForwardUserToolMouseEvent(UserToolUtils.UserToolMouseEventType.kUserToolMouseMove,
				mouse.MousePosition.x, mouse.MousePosition.y, (uint)mouse.MouseKey, (uint)mouse.Modifiers);
			args = decoMouseWindow.GetPickArgs();
			args.mMouseEvent = mouse;
			UpdateScaledHover(ref args);
			return true; // Already forwarded; EA must not send this move twice.
		}
		return consumed || resizing || movingWall || fixedTransform;
	}

	private static void ReadScaledHoverButtons(ScenePickArgs args)
	{
		if (args.mMouseEvent != null)
			scaledHoverButtons = GestureModifiers(args.mMouseEvent) & (Modifiers.kModifierMaskLMB | Modifiers.kModifierMaskRMB | Modifiers.kModifierMaskMMB);
	}

	private static void SetScaledHoverPick(ScenePickArgs args)
	{
		if (decoMouseWindow == null) return;
		// SceneWindow's native tooltip provider uses mLastPick; GameObject.OnHover
		// uses the previous move. Keep both on the same target, also between moves.
		decoMouseWindow.mPrevMouseMovePickArgs = args;
		SceneWindow scene = decoMouseWindow as SceneWindow;
		if (scene != null) scene.mLastPick = args;
	}

	private static void ClearScaledHover()
	{
		if (!scaledHoverActive) return;
		scaledHoverActive = false;
		if (decoMouseWindow == null) return;
		if (decoMouseWindow.CursorID == scaledHoverCursor) decoMouseWindow.CursorID = scaledHoverSavedCursor;
		// Never leave the last giant's tooltip active after pickup, tool/mode exit
		// or a move onto UI. The next ordinary move restores the native target.
		SetScaledHoverPick(default(ScenePickArgs));
	}

	private static bool UpdateScaledHover(ref ScenePickArgs args)
	{
		GameObject target;
		Vector3 hit;
		if (!CanScaledHover() || !FindScaledPick(args, out target, out hit))
		{
			bool wasActive = scaledHoverActive;
			ClearScaledHover();
			if (wasActive && DecoHandToolSelected() && World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid)
				SetScaledHoverPick(args);
			return false;
		}
		if (!scaledHoverActive) scaledHoverSavedCursor = decoMouseWindow.CursorID;
		scaledHoverActive = true;
		args.mObjectId = target != null ? target.ObjectId.Value : 0uL;
		args.mObjectType = target != null ? ScenePickObjectType.Object : ScenePickObjectType.None;
		args.mCASId = 0;
		Vector2 cursor = UIManager.GetCursorPosition();
		args.mX = (int)cursor.x; args.mY = (int)cursor.y;
		args.mWorldPos = args.mDisplayPos = hit;
		SetScaledHoverPick(args);
		// Use the game's actual Build/Buy move cursor; no invented tooltip/name.
		// A shrunken object's former empty volume gets the ordinary arrow.
		scaledHoverCursor = (uint)(target != null ? BuyController.CursorIDs.MoveCursor : BuyController.CursorIDs.DefaultCursor);
		decoMouseWindow.CursorID = scaledHoverCursor;
		return true;
	}

	private static bool CanScaledHover()
	{
		return decoMouseWindow != null && !decoMouseWindow.IgnoreMouseFromCamera && !scaledPickOwnsClick
			&& scaledHoverButtons == Modifiers.kModifierMaskNone && DecoHandToolSelected()
			&& World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid
			&& UIManager.GetWindowFromPoint(UIManager.GetCursorPosition()) == decoMouseWindow;
	}

	private static void TickScaledHover()
	{
		if (decoMouseWindow == null || (continuousScales.Count == 0 && !scaledHoverActive)) return;
		ScenePickArgs args = decoMouseWindow.GetPickArgs();
		args.mMouseEvent = decoMouseWindow.mPrevMouseMovePickArgs.mMouseEvent;
		UpdateScaledHover(ref args);
	}

	private static bool DecoHandToolSelected()
	{
		if (bbScene == null || CameraController.IsMapViewModeEnabled()) return false;
		BuyController buy = BuyController.sController;
		if (buy != null && buy.Visible)
		{
			// After an object bought is put down the game does not light its hand button
			// again, though the hand is the tool in use (seen in game: Better Build's delete
			// button did nothing then): the hand, unless another tool's button is lit.
			if (buy.mHandButton != null && buy.mHandButton.Selected) return true;
			return !(buy.mDesignButton != null && buy.mDesignButton.Selected)
				&& !(buy.mSellButton != null && buy.mSellButton.Selected)
				&& !(buy.mCloneButton != null && buy.mCloneButton.Selected)
				&& World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid;
		}
		BuildController build = BuildController.sController;
		return build != null && build.Visible && build.mCatalogHandToolButton != null && build.mCatalogHandToolButton.Selected;
	}

	// The hand tool is the tool in use: its button is lit, or it holds an object. An object
	// just taken from the catalog is held with the hand button unlit: a wall object
	// resized in the hand before being put down could not be placed (its click was left to
	// the game with the object still on its rendering support, which no wall accepts).
	private static bool DecoHandToolInUse()
	{
		if (DecoHandToolSelected()) return true;
		if (bbScene == null || CameraController.IsMapViewModeEnabled()) return false;
		if (World.HandToolGetObjectHeld() == ObjectGuid.InvalidObjectGuid) return false;
		BuyController buy = BuyController.sController;
		if (buy != null && buy.Visible) return true;
		BuildController build = BuildController.sController;
		return build != null && build.Visible;
	}

	private static bool PickFinite(float value)
	{
		return !float.IsNaN(value) && !float.IsInfinity(value);
	}

	private static float PickDot(Vector3 a, Vector3 b)
	{
		return a.x * b.x + a.y * b.y + a.z * b.z;
	}

	private static Vector3 PickCross(Vector3 a, Vector3 b)
	{
		return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
	}

	private static bool NormalizePickVector(ref Vector3 vector)
	{
		float length = (float)Math.Sqrt(PickDot(vector, vector));
		if (!PickFinite(length) || length < 0.000001f) return false;
		vector = vector * (1f / length);
		return true;
	}

	private static bool GetScaledPickRay(ScenePickArgs args, out Vector3 origin, out Vector3 direction)
	{
		origin = CameraController.GetPosition();
		direction = new Vector3();
		// Always use the LIVE pointer. Both mDisplayPos and mX/mY are native
		// cached pick data, not a new raycast at the current mouse position.
		Vector2 cursor = UIManager.GetCursorPosition();
		if (!PickFinite(cursor.x) || !PickFinite(cursor.y)) return false;
		// Invert the game's projection on a plane perpendicular to the view.
		Vector3 forward = CameraController.GetTarget() - origin;
		if (!NormalizePickVector(ref forward)) return false;
		Vector3 right = PickCross(forward, Math.Abs(forward.y) < 0.99f ? Vector3.UnitY : Vector3.UnitZ);
		if (!NormalizePickVector(ref right)) return false;
		Vector3 up = PickCross(right, forward);
		Vector3 center = origin + forward * 10f;
		Vector2 c = new Vector2(), r = new Vector2(), u = new Vector2();
		if (!World.GetScreenSpacePos(center, out c) || !World.GetScreenSpacePos(center + right, out r)
			|| !World.GetScreenSpacePos(center + up, out u)) return false;
		float rx = r.x - c.x, ry = r.y - c.y, ux = u.x - c.x, uy = u.y - c.y;
		float det = rx * uy - ry * ux;
		if (!PickFinite(det) || Math.Abs(det) < 0.000001f) return false;
		float x = cursor.x - c.x, y = cursor.y - c.y;
		direction = forward * 10f + right * ((x * uy - y * ux) / det) + up * ((rx * y - ry * x) / det);
		return NormalizePickVector(ref direction);
	}

	private static bool NativePickAtCursor(ScenePickArgs args)
	{
		if (args.mObjectType == ScenePickObjectType.None) return true;
		Vector2 projected;
		if (!World.GetScreenSpacePos(args.mDisplayPos, out projected)) return false;
		Vector2 cursor = UIManager.GetCursorPosition();
		float x = projected.x - cursor.x, y = projected.y - cursor.y;
		// Allow pixel rounding, not an old background hit on a different ray.
		return PickFinite(x) && PickFinite(y) && x * x + y * y <= 4f;
	}

	private static bool PickSlab(float origin, float direction, float min, float max, ref float near, ref float far)
	{
		if (!PickFinite(origin) || !PickFinite(direction) || !PickFinite(min) || !PickFinite(max) || min > max) return false;
		if (Math.Abs(direction) < 0.0000001f) return origin >= min && origin <= max;
		float a = (min - origin) / direction, b = (max - origin) / direction;
		if (a > b) { float swap = a; a = b; b = swap; }
		near = Math.Max(near, a); far = Math.Min(far, b);
		return near <= far;
	}

	private static bool HitScaledBounds(Matrix44 pose, BoundingBox bounds, float size, Vector3 origin, Vector3 direction, out float distance)
	{
		distance = 0f;
		if (!PickFinite(size) || size <= 0f) return false;
		// EA BoundingBox is model-local (EA callers rotate it and add Position).
		// Transform the ray into the object's RIGID basis, scale only the local box.
		Vector3 relative = origin - new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
		Vector3 right = new Vector3(pose.right.x, pose.right.y, pose.right.z);
		Vector3 up = new Vector3(pose.up.x, pose.up.y, pose.up.z);
		Vector3 at = new Vector3(pose.at.x, pose.at.y, pose.at.z);
		float near = 0f, far = float.MaxValue;
		if (!PickSlab(PickDot(relative, right), PickDot(direction, right), bounds.min.x * size, bounds.max.x * size, ref near, ref far)
			|| !PickSlab(PickDot(relative, up), PickDot(direction, up), bounds.min.y * size, bounds.max.y * size, ref near, ref far)
			|| !PickSlab(PickDot(relative, at), PickDot(direction, at), bounds.min.z * size, bounds.max.z * size, ref near, ref far)) return false;
		if (!PickFinite(near)) return false;
		distance = near;
		return true;
	}

	private static bool ScaledPickVisible(GameObject obj)
	{
		return Alive(obj) && obj.InWorld && (obj.GetHiddenFlags() & (HiddenFlags.Model | HiddenFlags.Darklot)) == 0;
	}

	// One query shared by clicks, hover and stationary-pointer refresh. It never
	// attaches an object, queues a click or changes the engine's native pick cache.
	private static bool FindScaledPick(ScenePickArgs args, out GameObject nearest, out Vector3 hit)
	{
		nearest = null;
		hit = args.mDisplayPos;
		if (!DecoHandToolSelected()
			|| continuousScales.Count == 0 || Alive(ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>()))) return false;
		try
		{
			Vector3 origin, direction;
			if (!GetScaledPickRay(args, out origin, out direction)) return false;
			bool nativeCurrent = NativePickAtCursor(args);
			// Keep the native identity even if its cached impact lags the pointer.
			// A stale ordinary hit is not a resized object's empty former volume:
			// forcing an arrow there fights the game's hand on every refresh.
			GameObject native = ResolveDecoTarget(new ObjectGuid(args.mObjectId).ObjectFromId<GameObject>());
			float nativeSize = GetContinuousScale(native);
			// An unavailable mesh is UNKNOWN, not a geometric miss. Preserve EA's
            // pick in that case; otherwise every resized CC becomes unpickable.
            bool nativeScaled = ScaledPickVisible(native) && Math.Abs(nativeSize - 1f) > 0.00001f
                && CanRefineScaledPick(native);
			float nativeDistance = float.MaxValue;
			bool nativeInside = false;
			if (nativeScaled)
				nativeInside = HitScaledObject(native, nativeSize, origin, direction, out nativeDistance);
			if (nativeCurrent && !nativeScaled && args.mObjectType != ScenePickObjectType.None)
				nativeDistance = PickDot(args.mDisplayPos - origin, direction);
			if ((nativeScaled && !nativeInside) || nativeDistance <= 0f || !PickFinite(nativeDistance)) nativeDistance = float.MaxValue;
			float nearestDistance = nativeDistance;
			foreach (KeyValuePair<GameObject, ContinuousScaleCarrier> pair in continuousScales)
			{
				GameObject obj = pair.Key;
				ContinuousScaleCarrier carrier = pair.Value;
				if (!ScaledPickVisible(obj) || !Alive(carrier) || !carrier.continuousReady || Math.Abs(carrier.continuousSize - 1f) <= 0.00001f) continue;
				float distance;
				if (HitScaledObject(obj, carrier.continuousSize, origin, direction, out distance)
					&& distance + 0.001f < nearestDistance)
				{
					nearest = obj; nearestDistance = distance;
				}
			}
			// Only suppress an empty native hit belonging to a resized object.
			// Stale positions still cannot occlude a genuinely intersected giant.
			if (nearest == null && (!nativeScaled || nativeInside)) return false;
			if (nearest != null) hit = origin + direction * nearestDistance;
			return true;
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("TAILLE selection: " + ex.Message); return false; }
	}

	private static bool BeginScaledPick(ref ScenePickArgs args)
	{
		if (args.mMouseEvent == null || args.mMouseEvent.MouseKey != MouseKeys.kMouseLeft) return false;
		GameObject nearest;
		Vector3 hit;
		if (!FindScaledPick(args, out nearest, out hit)) return false;
		// Suppress the old large hit area of a shrunken object as well.
		scaledPickPending = nearest;
		scaledPickOwnsClick = true;
		scaledPickDownX = UIManager.GetCursorPosition().x;
		scaledPickDownY = UIManager.GetCursorPosition().y;
		Log(nearest != null ? "TAILLE clic volume " + N(nearest) + " x" + GetContinuousScale(nearest).ToString("F3")
			: "TAILLE clic hors petit objet");
		return true;
	}

	private static bool AttachScaledPick(GameObject obj, bool dropOnMouseUp)
	{
		try
		{
			if (!DecoHandToolSelected() || !ScaledPickVisible(obj)
				|| World.HandToolGetObjectHeld() != ObjectGuid.InvalidObjectGuid) return false;
			if (!World.HandToolAllowUserPickup(obj.ObjectId.Value))
			{
				Log("TAILLE prise volume refus natif " + N(obj));
				return false;
			}
			Matrix44 before = GetDecoTransform(obj.ObjectId);
			RememberOrientation(obj, before);
			if (!World.HandToolAttach(obj.ObjectId, dropOnMouseUp)) return false;
			TrackAltObject(obj);
			handObj = obj; lastTouchedObj = obj; selectedObject = obj; carryObj = obj; carrying = true;
			SetDecoTransform(obj, before);
			Log("TAILLE prise volume " + N(obj));
			return true;
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("TAILLE prise: " + ex.Message); return false; }
	}

	private static string PickNumber(float value)
	{
		return value.ToString("F2");
	}

	private static string PickVector(Vector3 vector)
	{
		return PickNumber(vector.x) + "/" + PickNumber(vector.y) + "/" + PickNumber(vector.z);
	}
}
