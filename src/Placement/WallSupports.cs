// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.UI;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	// ---- A wall object hung low, on an unseen support of its own (RC61).
	// The game lights an object by the room its origin is in (DecoLevels): a wall object hung
	// low has its origin under its floor, in the space under the house, and goes dark; the
	// game's object light (CAS) is weaker than a lit room (seen in game, RC59).
	// A support of its own, standing in the room above that floor, holds the object in its
	// private slot, and its root draws the object back down where it was (the way a resized
	// object is drawn by its support): the object's own place is the support's, in that room.
	// Not the resize support: its own class (WallLightSupport), list and worker. A resized
	// object is never put on one, and one is let go of before an object is resized.
	// Made in Buy and Build modes for an object at rest (RC61, seen in game: filed in the room
	// above its floor, lit as that room), and after a world is loaded for the active lot's.
	// Kept in Live mode. Let go of when the object is clicked, taken, moved by Better Build
	// or resized, and before a save (a save never holds one), made again right after it.
	// Let go of, the object is where it was, with the game's object light (DecoLevels).
	private static readonly Dictionary<GameObject, WallLightSupport> wallSupports = new Dictionary<GameObject, WallLightSupport>();
	private static readonly Dictionary<GameObject, bool> wallSupportQueue = new Dictionary<GameObject, bool>();
	private static readonly Dictionary<GameObject, bool> wallSupportFailed = new Dictionary<GameObject, bool>();
	private static bool wallSupportWorker;
	private static int wallSupportEpoch;
	private static bool wallSupportSaveHook;
	private static readonly List<GameObject> wallSupportsSaved = new List<GameObject>();

	// Asked by the light check (DecoLevels) for a wall object hung low.
	private static void RequestWallSupport(GameObject obj)
	{
		if (continuousQuitting || ctrlDragActive || smoothTiltActive || !Alive(obj) || obj.Parent != null
			|| obj.InInventory || IsWindowWithCutout(obj) || wallSupports.ContainsKey(obj) || wallSupportFailed.ContainsKey(obj)
			|| continuousScales.ContainsKey(obj) || obj.ObjectId == World.HandToolGetObjectHeld()) return;
		FollowWallSupportSaves();
		wallSupportQueue[obj] = true;
		if (wallSupportWorker) return;
		wallSupportWorker = true;
		try { Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(new Sims3.Gameplay.Function(RunWallSupports))); }
		catch (ResetException) { wallSupportWorker = false; throw; }
		catch (Exception ex)
		{
			wallSupportWorker = false;
			wallSupportQueue.Clear();
			Log("SUPPORT mural tache: " + ex.Message);
		}
	}

	// A new epoch (every support let go of: a save, a lot written out, a world changed)
	// empties the queue: what is queued after it is for the new one, and this worker, still
	// running, takes it (RequestWallSupport starts none while it runs).
	private static void RunWallSupports()
	{
		try
		{
			while (wallSupportQueue.Count > 0 && !continuousQuitting)
			{
				int epoch = wallSupportEpoch;
				GameObject obj = null;
				foreach (GameObject key in wallSupportQueue.Keys) { obj = key; break; }
				wallSupportQueue.Remove(obj);
				MakeWallSupport(obj, epoch);
				Simulator.Sleep(0u);
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural: " + ex.Message); }
		finally { wallSupportWorker = false; }
	}

	private static bool WallSupportStill(GameObject obj, Matrix44 visible, int epoch)
	{
		return epoch == wallSupportEpoch && !continuousQuitting && Alive(obj) && obj.Parent == null
			&& !continuousScales.ContainsKey(obj) && obj.ObjectId != World.HandToolGetObjectHeld()
			&& !ctrlDragActive && !smoothTiltActive && NearPose(Objects.GetTransform(obj.ObjectId), visible);
	}

	private static void MakeWallSupport(GameObject obj, int epoch)
	{
		if (!Alive(obj) || wallSupports.ContainsKey(obj)) return;
		// At rest: the same place a moment later, out of the hand.
		Matrix44 visible = Objects.GetTransform(obj.ObjectId);
		for (int i = 0; i < 3; i++)
		{
			if (!WallSupportStill(obj, visible, epoch)) return;
			WaitScaleProbeFrame();
		}
		if (!WallSupportStill(obj, visible, epoch)) return;
		int want;
		string why;
		bool low;
		float floor;
		if (!PlanWallLevel(obj, obj, out want, out why, out low, out floor) || !ValidY(floor)) return;
		float lift = floor + 0.05f - visible.pos.y;
		if (!(lift > 0.001f) || lift > 3f) return;
		Matrix44 raised = visible;
		raised.pos.y += lift;
		// Down again by the support's root, in its own axes (the object's).
		Vector3 offset = new Vector3(-lift * visible.right.y, -lift * visible.up.y, -lift * visible.at.y);
		WallLightSupport support = null;
		SimBuilder builder = null;
		ObjectGuid id = ObjectGuid.InvalidObjectGuid;
		bool failed = true;
		string step = "creation";
		try
		{
			builder = CreateContinuousBuilder();
			ResourceKey rig = CASUtils.GetRigKeyForAgeGenderSpecies(CASAgeGenderFlags.Adult | CASAgeGenderFlags.Male | CASAgeGenderFlags.Human);
			System.Collections.Hashtable props = new System.Collections.Hashtable();
			props["modelPtr"] = builder.ModelHandle;
			props["rigKey"] = rig;
			props["enableSimPoseProcessing"] = 1u;
			props["animationRunsInRealtime"] = 1u;
			props["slotKey"] = new ResourceKey(0xD89F455343414C04UL, 0xD3044521u, 0u);
			props["scriptClass"] = "Sims3.BetterBuildPlacement.WallLightSupport";
			Simulator.ObjectInitParameters creation = null;
			GlobalFunctions.FillInInitData(new Vector3(raised.pos.x, raised.pos.y, raised.pos.z), want, Vector3.UnitZ, ref creation);
			creation.SafeToRefresh = false;
			id = Simulator.CreateObject(GlobalFunctions.CreateProductKey("CASSim"), props, creation);
			if (!id.IsValid) throw new InvalidOperationException("creation: " + Simulator.sCreateObjectError);
			IScriptProxy proxy = Simulator.GetProxy(id);
			support = proxy == null ? null : proxy.Target as WallLightSupport;
			if (!Alive(support)) throw new InvalidOperationException("script absent");
			support.wallTarget = obj;
			support.wallLift = lift;
			support.wallVisible = visible;
			support.wallBuilder = builder;
			builder = null;
			wallSupports[obj] = support;
			step = "animation";
			ReadyWallSupport(support, offset);
			// Let go of meanwhile (clicked, moved, mode left): nothing more to do.
			failed = false;
			WallLightSupport still;
			if (!wallSupports.TryGetValue(obj, out still) || still != support) throw new InvalidOperationException("lache");
			if (!WallSupportStill(obj, visible, epoch)) throw new InvalidOperationException("objet bouge");
			step = "accroche";
			failed = true;
			AttachWallSupport(obj, support, raised);
			support.wallReady = true;
			LightWallObject(obj, false, "support");
			Log("SUPPORT mural " + N(obj) + " leve de " + F2(lift) + ": etage " + Objects.GetLevel(obj.ObjectId)
				+ " piece " + Objects.GetRoomId(obj.ObjectId) + " (voulu " + want + ")");
		}
		catch (ResetException)
		{
			DropWallSupport(obj, support, id, builder);
			throw;
		}
		catch (Exception ex)
		{
			WallLightSupport mapped;
			bool mine = support == null || (wallSupports.TryGetValue(obj, out mapped) && mapped == support);
			if (failed && mine) wallSupportFailed[obj] = true;
			Log("SUPPORT mural " + (failed && mine ? "ECHEC " : "abandon ") + N(obj) + " (" + step + "): " + ex.Message);
			DropWallSupport(obj, support, id, builder);
		}
	}

	private static void ReadyWallSupport(WallLightSupport support, Vector3 offset)
	{
		bool slot = false;
		Slot[] slots = Slots.GetContainmentSlotNames(support.ObjectId);
		if (slots != null) foreach (Slot name in slots) if ((uint)name == ContinuousScaleSlot) slot = true;
		if (!slot) throw new InvalidOperationException("emplacement prive absent");
		// An unseen helper: no footprint (the real object's placement checks stay).
		uint[] footprints = support.GetFootprintNameHashes();
		if (footprints != null)
		{
			foreach (uint footprint in footprints)
			{
				if (support.IsFootprintEnabled(footprint) && !support.DisableFootprint(footprint))
					throw new InvalidOperationException("empreinte non desactivee");
			}
		}
		World.ObjectSetOpacity(support.ObjectId, 1f, 0f);
		Animation.ForceAnimation(support.ObjectId, true);
		support.wallBuilder.AttachToSceneObject(support.ObjectId);
		HideSupportModel(support.ObjectId);
		support.wallClient = StateMachineClient.Acquire(support.ObjectId, "cas", AnimationPriority.kAPDefault, false);
		if (support.wallClient == null) throw new InvalidOperationException("controleur CAS absent");
		support.wallClient.SetActor("x", support);
		support.wallClient.EnterState("x", "Enter");
		bool ready = false;
		for (int i = 0; i < 16 && !ready; i++)
		{
			if (support.wallBuilder == null || !Alive(support) || continuousQuitting) throw new InvalidOperationException("lache");
			ready = support.wallBuilder.ResetAnimation();
			if (!ready) WaitScaleProbeFrame();
		}
		if (!ready) throw new InvalidOperationException("animation CAS non initialisee");
		SimBuilder builder = support.wallBuilder;
		if (builder == null || !Alive(support)) throw new InvalidOperationException("lache");
		if (!builder.SetFacialBlend(new ResourceKey(0xD89F455343414C01UL, 0x0358B08Au, 0u), 0f)
			|| !builder.SetFacialBlend(new ResourceKey(0xD89F455343414C05UL, 0x0358B08Au, 0u), offset.x)
			|| !builder.SetFacialBlend(new ResourceKey(0xD89F455343414C08UL, 0x0358B08Au, 0u), offset.y)
			|| !builder.SetFacialBlend(new ResourceKey(0xD89F455343414C0BUL, 0x0358B08Au, 0u), offset.z))
			throw new InvalidOperationException("FACE racine non chargee");
		builder.BuildModel(0);
		HideSupportModel(support.ObjectId);
		builder.ApplyBoneDeltas();
		// What the root really moves (a blend may be held within a range).
		Vector3 p = Vector3.Origin, scale = Vector3.Origin;
		Quaternion rotation = new Quaternion();
		bool found = false;
		for (uint i = 0; i < builder.GetNumBones() && !found; i++)
		{
			string bone = builder.GetBoneDelta(i, ref p, ref rotation, ref scale);
			found = bone != null && ResourceUtils.HashString32(bone) == ResourceUtils.HashString32(ContinuousScaleBone);
		}
		if (!found) throw new InvalidOperationException("racine absente");
		if (Math.Abs(p.x - offset.x) > 0.005f || Math.Abs(p.y - offset.y) > 0.005f || Math.Abs(p.z - offset.z) > 0.005f)
			throw new InvalidOperationException("racine " + PickVector(p) + " au lieu de " + PickVector(offset));
	}

	private static void AttachWallSupport(GameObject obj, WallLightSupport support, Matrix44 raised)
	{
		continuousScaleSync = true;
		try
		{
			Objects.SetTransform(support.ObjectId, raised);
			TransformParentingReturnCode result = Slots.AttachToSlot(obj.ObjectId, support.ObjectId, ContinuousScaleSlot, true, false);
			if (!Slots.IsSuccess(result)) throw new InvalidOperationException("objet/racine: " + result);
			Objects.SetTransform(obj.ObjectId, raised);
		}
		finally { continuousScaleSync = false; }
	}

	// The object off its support, where it was seen (and shown, if the module hid it).
	private static void LetGoWallSupport(GameObject obj, WallLightSupport support)
	{
		if (!Alive(obj) || support == null) return;
		if (support.wallLevelHidden)
		{
			support.wallLevelHidden = false;
			uint flags = World.ObjectGetHiddenFlags(obj.ObjectId);
			if ((flags & (uint)HiddenFlags.Model) != 0) World.ObjectSetHiddenFlags(obj.ObjectId, flags & ~(uint)HiddenFlags.Model);
		}
		if (obj.Parent != support) return;
		continuousScaleSync = true;
		try
		{
			Slots.DetachFromSlot(obj.ObjectId);
			Objects.SetTransform(obj.ObjectId, support.wallVisible);
		}
		finally { continuousScaleSync = false; }
	}

	private static void DestroyWallSupport(WallLightSupport support)
	{
		if (support == null) return;
		support.wallTarget = null;
		support.wallReady = false;
		try { if (support.wallClient != null) support.wallClient.Dispose(); }
		finally
		{
			support.wallClient = null;
			try { if (support.wallBuilder != null) support.wallBuilder.Dispose(); }
			finally
			{
				support.wallBuilder = null;
				if (Alive(support)) support.Destroy();
			}
		}
	}

	private static void DropWallSupport(GameObject obj, WallLightSupport support, ObjectGuid id, SimBuilder builder)
	{
		try
		{
			WallLightSupport mapped;
			if (obj != null && wallSupports.TryGetValue(obj, out mapped) && mapped == support) wallSupports.Remove(obj);
			if (support != null)
			{
				LetGoWallSupport(obj, support);
				DestroyWallSupport(support);
			}
			else if (id.IsValid)
			{
				World.RemoveObjectFromObjectManager(id);
				Simulator.DestroyObject(id);
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural nettoyage: " + ex.Message); }
		finally { if (builder != null) builder.Dispose(); }
	}

	private static bool ReleaseWallSupport(GameObject obj, string why)
	{
		if (obj == null) return false;
		wallSupportQueue.Remove(obj);
		WallLightSupport support;
		if (!wallSupports.TryGetValue(obj, out support)) return false;
		wallSupports.Remove(obj);
		try
		{
			LetGoWallSupport(obj, support);
			DestroyWallSupport(support);
			// Lit as before while it is low (its check puts that right after a move).
			if (Alive(obj) && obj.Parent == null)
			{
				LightWallObject(obj, true, "support retire");
				CheckWallLevelSoon(obj);
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural retrait " + N(obj) + ": " + ex.Message); }
		Log("SUPPORT mural retire " + N(obj) + " (" + why + ")");
		return true;
	}

	private static void ReleaseAllWallSupports(string why)
	{
		wallSupportEpoch++;
		wallSupportQueue.Clear();
		if (wallSupports.Count == 0) return;
		foreach (GameObject obj in new List<GameObject>(wallSupports.Keys)) ReleaseWallSupport(obj, why);
	}

	// A place given by Better Build to an object on its support: nothing to do where it is
	// seen; anywhere else the support lets go of it first.
	private static bool WallSupportHolds(GameObject obj, Matrix44 pose)
	{
		WallLightSupport support;
		if (!wallSupports.TryGetValue(obj, out support)) return false;
		if (support.wallReady && obj.Parent == support && SameDecoPlace(support.wallVisible, pose, 0.002f)) return true;
		ReleaseWallSupport(obj, "deplace");
		return false;
	}

	// Where an object on its support is seen, or false.
	private static bool WallSupportPose(GameObject obj, out Matrix44 pose)
	{
		pose = new Matrix44();
		WallLightSupport support;
		if (obj == null || wallSupports.Count == 0 || !wallSupports.TryGetValue(obj, out support) || obj.Parent != support) return false;
		pose = support.wallVisible;
		return true;
	}

	// A click on an object on its support: let go of it first, so that the game's hand takes
	// it where it is seen (the click's own pick was made with the object on its support).
	private static bool TakeWallSupportAtCursor(ref ScenePickArgs args)
	{
		if (wallSupports.Count == 0 || args.mMouseEvent == null || args.mMouseEvent.MouseKey != MouseKeys.kMouseLeft
			|| World.HandToolGetObjectHeld() != ObjectGuid.InvalidObjectGuid) return false;
		try
		{
			GameObject native = new ObjectGuid(args.mObjectId).ObjectFromId<GameObject>();
			WallLightSupport nativeSupport = native as WallLightSupport;
			GameObject picked = null;
			if (nativeSupport != null) picked = nativeSupport.wallTarget;
			else if (native != null && wallSupports.ContainsKey(native)) picked = native;
			if (picked == null)
			{
				Vector3 origin, direction;
				if (!GetScaledPickRay(args, out origin, out direction)) return false;
				float nativeDistance = args.mObjectType != ScenePickObjectType.None
					? PickDot(args.mDisplayPos - origin, direction) : float.MaxValue;
				if (!(nativeDistance > 0f) || !PickFinite(nativeDistance)) nativeDistance = float.MaxValue;
				float nearest = float.MaxValue;
				foreach (KeyValuePair<GameObject, WallLightSupport> pair in wallSupports)
				{
					GameObject obj = pair.Key;
					if (!Alive(obj) || obj.Parent != pair.Value) continue;
					float distance;
					if (HitScaledBounds(pair.Value.wallVisible, Objects.GetBoundingBox(obj.ObjectId), 1f, origin, direction, out distance)
						&& distance < nearest && distance <= nativeDistance + 0.05f)
					{
						nearest = distance;
						picked = obj;
					}
				}
			}
			if (picked == null) return false;
			ReleaseWallSupport(picked, "clic");
			// The game's own pick: its hand takes it. Another tool: the next click.
			if ((nativeSupport == null && native == picked) || !DecoHandToolSelected()) return false;
			scaledPickPending = picked;
			scaledPickOwnsClick = true;
			scaledPickDownX = UIManager.GetCursorPosition().x;
			scaledPickDownY = UIManager.GetCursorPosition().y;
			return true;
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural clic: " + ex.Message); return false; }
	}

	// The game took an object (or a support) in its hand.
	private static void ReleaseWallSupportTaken(ObjectGuid id)
	{
		if (wallSupports.Count == 0) return;
		GameObject taken = id.ObjectFromId<GameObject>();
		WallLightSupport support = taken as WallLightSupport;
		ReleaseWallSupport(support != null ? support.wallTarget : taken, "pris");
	}

	// Each tick in Buy and Build modes: a support whose object is gone or off it goes too.
	private static void SweepWallSupports()
	{
		UpdateScaledWallLifts();
		if (wallSupports.Count == 0) return;
		UpdateWallSupportLevels(false);
		List<GameObject> gone = null;
		foreach (KeyValuePair<GameObject, WallLightSupport> pair in wallSupports)
		{
			if (pair.Value.wallReady && (!Alive(pair.Key) || !Alive(pair.Value) || pair.Key.Parent != pair.Value))
			{
				if (gone == null) gone = new List<GameObject>();
				gone.Add(pair.Key);
			}
		}
		if (gone != null) foreach (GameObject obj in gone) ReleaseWallSupport(obj, "perdu");
	}

	// ---- A resized wall object hung low. Its resize support (ContinuousScale) shows it off its
	// own place already (continuousOffset): that support is raised above the floor the same
	// way, its offset lowered as much, so the object is seen where it was and is filed, and
	// lit, by the room in front of it (seen in game with the unseen wall support, RC61). No
	// second support stands under it: the two never get in each other's way (seen in game,
	// RC61: resized before or after, the object stayed dark). Nothing of the resize code
	// changes: its support goes on with its own work, the lift goes with its offset (moved,
	// resized, saved and loaded with it). Taken off again once the object is no longer low.
	private sealed class ScaledWallState
	{
		public Matrix44 place;
		public Vector3 offset;
		public float lift; // known for the session only: after a load, part of the offset
	}

	private static readonly Dictionary<ContinuousScaleCarrier, ScaledWallState> scaledWalls
		= new Dictionary<ContinuousScaleCarrier, ScaledWallState>();
	private static int scaledWallTicks;
	// The model is built again in a task of its own: the game lets it wait for its parts only
	// there (seen in game, RC62: "Attempting to yield in a non-yielding context" from the
	// interface's tick, and the object stayed dark).
	private static readonly Dictionary<ContinuousScaleCarrier, bool> scaledWallQueue
		= new Dictionary<ContinuousScaleCarrier, bool>();
	private static bool scaledWallWorker;

	// A resized wall object at rest on its resize support, its support not at work.
	private static bool ScaledWallIdle(GameObject obj, ContinuousScaleCarrier carrier)
	{
		return Alive(obj) && Alive(carrier) && carrier.continuousReady && carrier.continuousBuilder != null
			&& obj.Parent == carrier && obj.ObjectId != World.HandToolGetObjectHeld() && obj != continuousWallPlacementTarget
			&& !obj.InInventory && IsWallAttachedObject(obj) && !IsWindowWithCutout(obj)
			&& !continuousQuitting && !continuousParked && !continuousScaleSync && !ctrlDragActive && !smoothTiltActive
			&& !continuousWorkerQueued && !continuousQueue.ContainsKey(obj);
	}

	// A few times a second in Buy and Build modes; only a support moved or changed since it
	// was last looked at is looked at again.
	private static void UpdateScaledWallLifts()
	{
		if (++scaledWallTicks < 20) return;
		scaledWallTicks = 0;
		if (scaledWalls.Count > 0)
		{
			List<ContinuousScaleCarrier> gone = null;
			foreach (KeyValuePair<ContinuousScaleCarrier, ScaledWallState> pair in scaledWalls)
			{
				ContinuousScaleCarrier now;
				if (Alive(pair.Key) && Alive(pair.Key.continuousTarget) && continuousScales.TryGetValue(pair.Key.continuousTarget, out now)
					&& now == pair.Key) continue;
				if (gone == null) gone = new List<ContinuousScaleCarrier>();
				gone.Add(pair.Key);
			}
			if (gone != null)
			{
				foreach (ContinuousScaleCarrier carrier in gone)
				{
					scaledWalls.Remove(carrier);
					// Back to its normal size: checked as any wall object (its own support).
					GameObject target = carrier != null ? carrier.continuousTarget : null;
					if (Alive(target) && !continuousScales.ContainsKey(target)) CheckWallLevelSoon(target);
				}
			}
		}
		if (continuousScales.Count == 0 || scaledWallWorker) return;
		foreach (KeyValuePair<GameObject, ContinuousScaleCarrier> pair in continuousScales)
		{
			GameObject obj = pair.Key;
			ContinuousScaleCarrier carrier = pair.Value;
			if (!ScaledWallIdle(obj, carrier)) continue;
			ScaledWallState state;
			if (scaledWalls.TryGetValue(carrier, out state) && ContinuousPoseEquals(state.place, Objects.GetTransform(carrier.ObjectId))
				&& state.offset.x == carrier.continuousOffset.x && state.offset.y == carrier.continuousOffset.y
				&& state.offset.z == carrier.continuousOffset.z) continue;
			scaledWallQueue[carrier] = true;
		}
		if (scaledWallQueue.Count == 0) return;
		scaledWallWorker = true;
		try { Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(new Sims3.Gameplay.Function(RunScaledWallLifts))); }
		catch (ResetException) { scaledWallWorker = false; throw; }
		catch (Exception ex)
		{
			scaledWallWorker = false;
			scaledWallQueue.Clear();
			Log("TAILLE murale tache: " + ex.Message);
		}
	}

	private static void RunScaledWallLifts()
	{
		int epoch = wallSupportEpoch;
		try
		{
			while (scaledWallQueue.Count > 0 && epoch == wallSupportEpoch)
			{
				ContinuousScaleCarrier carrier = null;
				foreach (ContinuousScaleCarrier first in scaledWallQueue.Keys) { carrier = first; break; }
				scaledWallQueue.Remove(carrier);
				GameObject obj = Alive(carrier) ? carrier.continuousTarget : null;
				try
				{
					ContinuousScaleCarrier now;
					if (!Alive(obj) || !continuousScales.TryGetValue(obj, out now) || now != carrier || !ScaledWallIdle(obj, carrier)) continue;
					ScaledWallState state;
					if (!scaledWalls.TryGetValue(carrier, out state)) { state = new ScaledWallState(); scaledWalls[carrier] = state; }
					bool done = LiftScaledWallObject(obj, carrier, Objects.GetTransform(carrier.ObjectId), state);
					// Looked at again only once it moves or changes (or after a step given up).
					if (done)
					{
						state.place = Objects.GetTransform(carrier.ObjectId);
						state.offset = carrier.continuousOffset;
					}
					// Lit by its room, never by the game's object light (put on as its unseen wall
					// support was let go of for the resize).
					if (done && wallLit.ContainsKey(obj)) LightWallObject(obj, false, "support de taille");
				}
				catch (ResetException) { throw; }
				catch (Exception ex)
				{
					Log("TAILLE murale " + N(obj) + ": " + ex.Message);
					// Not tried again and again: once more only when it moves or changes.
					ScaledWallState failed;
					if (Alive(carrier) && scaledWalls.TryGetValue(carrier, out failed))
					{
						failed.place = Objects.GetTransform(carrier.ObjectId);
						failed.offset = carrier.continuousOffset;
					}
				}
			}
		}
		finally
		{
			scaledWallWorker = false;
			if (epoch != wallSupportEpoch) scaledWallQueue.Clear();
		}
	}

	// True when the place was looked at to the end (lifted, lowered or left as it is).
	private static bool LiftScaledWallObject(GameObject obj, ContinuousScaleCarrier carrier, Matrix44 place, ScaledWallState state)
	{
		if (!ValidY(place.pos.y)) return true;
		Matrix44 visible = OffsetContinuousPose(place, carrier.continuousOffset, 1f);
		// Its own place, the lift taken off.
		float natural = place.pos.y - state.lift;
		// The floors half a metre in front of the wall, where it faces.
		float fx = visible.at.x, fz = visible.at.z;
		float length = (float)Math.Sqrt(fx * fx + fz * fz);
		if (!(length > 0.01f)) return true;
		Vector3 front = new Vector3(visible.pos.x + fx / length * 0.5f, visible.pos.y, visible.pos.z + fz / length * 0.5f);
		Sims3.Gameplay.Core.Lot lot = Sims3.Gameplay.Core.LotManager.GetLotAtPoint(front);
		if (lot == null || lot.IsWorldLot) return true;
		LotDisplayLevelInfo floors = World.LotGetDisplayLevelInfo(lot.LotId);
		// The floor its model is mostly on (the middle of its box, at its size).
		float middle = ModelMiddle(obj, visible, carrier.continuousSize);
		if (!ValidY(middle)) return true;
		int level = int.MinValue;
		float bottom = float.NaN, top = float.PositiveInfinity;
		for (int l = floors.mMin; l <= floors.mMax; l++)
		{
			float h = World.GetLevelHeight(front.x, front.z, l);
			if (ValidY(h) && h <= middle && (level == int.MinValue || h > bottom)) { level = l; bottom = h; }
		}
		if (level == int.MinValue) return true;
		if (level < floors.mMax)
		{
			float next = World.GetLevelHeight(front.x, front.z, level + 1);
			if (ValidY(next) && next - bottom >= 0.5f) top = next;
		}
		// Kept in that floor when it has a room in front of it; out of doors both floors light
		// it alike: its own place.
		float want = natural;
		LotLocation there = new LotLocation();
		World.GetLotLocationAtFloor(new Vector3(front.x, bottom + 0.5f, front.z), ref there, eRoomDefinition.Default);
		if (there.mLevel == level && there.mRoom != 0)
		{
			if (want < bottom + 0.05f) want = bottom + 0.05f;
			if (want > top - 0.05f) want = Math.Max(bottom + 0.05f, top - 0.05f);
		}
		float move = want - place.pos.y;
		if (Math.Abs(move) < 0.01f || Math.Abs(want - natural) > 3f) return true;
		Vector3 offset = carrier.continuousOffset;
		float size = carrier.continuousSize;
		Vector3 lowered = new Vector3(offset.x - move * place.right.y, offset.y - move * place.up.y, offset.z - move * place.at.y);
		Matrix44 raised = place;
		raised.pos.y += move;
		// The model built first: the game may wait for it (the other tasks go on meanwhile).
		SimBuilder builder = carrier.continuousBuilder;
		SetContinuousRootOffset(carrier, lowered);
		builder.BuildModel(0);
		HideSupportModel(carrier.ObjectId);
		builder.ApplyBoneDeltas();
		// Nothing else changed it while it was built (moved, resized, taken): else its own
		// offset back on its model, and looked at again later.
		if (!Alive(obj) || !Alive(carrier) || carrier.continuousBuilder != builder || !ScaledWallIdle(obj, carrier)
			|| carrier.continuousSize != size || carrier.continuousOffset.x != offset.x || carrier.continuousOffset.y != offset.y
			|| carrier.continuousOffset.z != offset.z || !ContinuousPoseEquals(Objects.GetTransform(carrier.ObjectId), place))
		{
			if (Alive(carrier) && carrier.continuousBuilder == builder && !continuousWorkerQueued)
			{
				SetContinuousRootOffset(carrier, carrier.continuousOffset);
				builder.BuildModel(0);
				HideSupportModel(carrier.ObjectId);
				builder.ApplyBoneDeltas();
			}
			Log("TAILLE murale " + N(obj) + ": abandon (change pendant la preparation)");
			return false;
		}
		// Then, with nothing in between, the support and its object moved to the raised place.
		Matrix44 objectPlace = Objects.GetTransform(obj.ObjectId);
		bool before = continuousScaleSync;
		continuousScaleSync = true;
		try
		{
			carrier.continuousOffset = lowered;
			Objects.SetTransform(carrier.ObjectId, raised);
			if (!ContinuousPoseEquals(Objects.GetTransform(obj.ObjectId), raised)) Objects.SetTransform(obj.ObjectId, raised);
		}
		catch
		{
			carrier.continuousOffset = offset;
			try
			{
				Objects.SetTransform(carrier.ObjectId, place);
				Objects.SetTransform(obj.ObjectId, objectPlace);
			}
			catch (Exception rollback) { Log("TAILLE murale retour: " + rollback.Message); }
			continuousScaleSync = before;
			// Its own offset back on its model.
			try
			{
				SetContinuousRootOffset(carrier, offset);
				builder.BuildModel(0);
				HideSupportModel(carrier.ObjectId);
				builder.ApplyBoneDeltas();
			}
			catch (Exception rollback) { Log("TAILLE murale modele: " + rollback.Message); }
			throw;
		}
		finally { continuousScaleSync = before; }
		state.lift = want - natural;
		Log("TAILLE murale " + N(obj) + (move > 0f ? " support leve de " : " support baisse de ") + F2(Math.Abs(move))
			+ " (leve de " + F2(state.lift) + "): etage " + Objects.GetLevel(obj.ObjectId) + " piece " + Objects.GetRoomId(obj.ObjectId)
			+ " (voulu " + level + ")");
		return true;
	}

	private static string ScaledWallReport(GameObject obj)
	{
		ContinuousScaleCarrier carrier;
		ScaledWallState state;
		if (!continuousScales.TryGetValue(obj, out carrier) || carrier == null) return null;
		return "etage mural: support de taille" + (scaledWalls.TryGetValue(carrier, out state) && state.lift != 0f
			? ", leve de " + F2(state.lift) : "") + "; objet etage " + Objects.GetLevel(obj.ObjectId) + " piece " + Objects.GetRoomId(obj.ObjectId);
	}

	// ---- The floors. The game does not hide what stands on a support with its floor (seen with
	// resized objects: ContinuousScale). In Buy and Build modes, on the lot being built, an
	// object whose support stands on a floor above the one shown has its model hidden (in the
	// scene only), shown again with its floor, when the modes are left or the support lets go.
	private static int wallSupportLevelTicks;

	private static void UpdateWallSupportLevels(bool now)
	{
		if (wallSupports.Count == 0) return;
		if (!now && ++wallSupportLevelTicks < 15) return;
		wallSupportLevelTicks = 0;
		foreach (KeyValuePair<GameObject, WallLightSupport> pair in wallSupports)
		{
			try { UpdateWallSupportLevel(pair.Key, pair.Value); }
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SUPPORT mural etage " + N(pair.Key) + ": " + ex.Message); }
		}
	}

	private static void UpdateWallSupportLevel(GameObject obj, WallLightSupport support)
	{
		if (!Alive(obj) || !Alive(support)) return;
		bool hide = init && support.wallReady && obj.Parent == support && WallSupportAboveShown(support);
		uint flags = World.ObjectGetHiddenFlags(obj.ObjectId);
		bool hidden = (flags & (uint)HiddenFlags.Model) != 0;
		if (hide)
		{
			// Hidden by something else: not the module's to show again later.
			if (hidden && !support.wallLevelHidden) return;
			if (!hidden) World.ObjectSetHiddenFlags(obj.ObjectId, flags | (uint)HiddenFlags.Model);
			support.wallLevelHidden = true;
		}
		else if (support.wallLevelHidden)
		{
			if (hidden) World.ObjectSetHiddenFlags(obj.ObjectId, flags & ~(uint)HiddenFlags.Model);
			support.wallLevelHidden = false;
		}
	}

	// The support stands just above the floor its object hangs on (MakeWallSupport): above
	// the floor shown when that floor is at or above the next one's ground.
	private static bool WallSupportAboveShown(WallLightSupport support)
	{
		Matrix44 place = Objects.GetTransform(support.ObjectId);
		Vector3 at = new Vector3(place.pos.x, place.pos.y, place.pos.z);
		if (!ValidY(at.y)) return false;
		Sims3.Gameplay.Core.Lot lot = Sims3.Gameplay.Core.LotManager.GetLotAtPoint(at);
		if (lot == null || lot.IsWorldLot || lot != Sims3.Gameplay.Core.LotManager.sActiveBuildBuyLot) return false;
		LotDisplayLevelInfo shown = World.LotGetDisplayLevelInfo(lot.LotId);
		if (shown.mCurrent >= shown.mMax || shown.mCurrent < shown.mMin) return false;
		float next = World.GetLevelHeight(at.x, at.z, shown.mCurrent + 1);
		return ValidY(next) && at.y - 0.05f >= next - 0.05f;
	}

	internal static void BeforeWallSupportDestroyed(WallLightSupport support)
	{
		GameObject obj = support.wallTarget;
		if (obj == null)
		{
			// Better Build's own (it let go first), or one the module never knew, such as one
			// in a lot from the Library saved before it was let go of for the export: whatever
			// stands in its slots is put down where it is, not destroyed with it.
			LetGoOfStrayWallSupport(support);
			return;
		}
		support.wallTarget = null;
		WallLightSupport mapped;
		if (wallSupports.TryGetValue(obj, out mapped) && mapped == support) wallSupports.Remove(obj);
		LetGoWallSupport(obj, support);
		try { if (support.wallClient != null) support.wallClient.Dispose(); }
		catch (ResetException) { throw; }
		catch (Exception) { }
		support.wallClient = null;
		try { if (support.wallBuilder != null) support.wallBuilder.Dispose(); }
		catch (ResetException) { throw; }
		catch (Exception) { }
		support.wallBuilder = null;
		Log("SUPPORT mural detruit par le jeu: " + N(obj) + " lache");
	}

	private static void LetGoOfStrayWallSupport(WallLightSupport support)
	{
		if (ContinuousWorldGoing()) return;
		Slot[] slots = null;
		try { slots = Slots.GetContainmentSlotNames(support.ObjectId); }
		catch (ResetException) { throw; }
		catch (Exception) { return; }
		if (slots == null) return;
		foreach (Slot slot in slots)
		{
			try
			{
				ObjectGuid child = Slots.GetContainedObject(support.ObjectId, (uint)slot);
				if (child == ObjectGuid.InvalidObjectGuid) continue;
				Matrix44 place = Objects.GetTransform(child);
				place.pos.y -= support.wallLift;
				Slots.DetachFromSlot(child);
				if (ValidY(place.pos.y)) Objects.SetTransform(child, place);
				Log("SUPPORT mural inconnu: objet pose a sa place");
			}
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SUPPORT mural inconnu: " + ex.Message); }
		}
	}

	// ---- Saves and loading: a save never holds a support.
	private static void FollowWallSupportSaves()
	{
		if (wallSupportSaveHook) return;
		LoadSaveManager.ObjectGroupSaving -= new ObjectGroupSavingHandler(OnWallSupportSaving);
		LoadSaveManager.ObjectGroupSaving += new ObjectGroupSavingHandler(OnWallSupportSaving);
		World.OnLotLevelInfoChangeCallback -= OnWallSupportLevelChange;
		World.OnLotLevelInfoChangeCallback += OnWallSupportLevelChange;
		wallSupportSaveHook = true;
	}

	// The floor shown changed: the objects on supports follow it at once.
	private static void OnWallSupportLevelChange(object sender, EventArgs args)
	{
		try { UpdateWallSupportLevels(true); }
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural etage suivi: " + ex.Message); }
	}

	private static void OnWallSupportSaving(IScriptObjectGroup group)
	{
		// Called from the game's save: nothing may leave this function.
		try
		{
			if (!ParkWallSupports()) return;
			// Made again once the game's save is over (the save lets no other script run).
			Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(new Sims3.Gameplay.Function(UnparkWallSupports)));
		}
		catch (Exception ex) { try { Log("SUPPORT mural sauvegarde: " + ex.Message); } catch { } }
	}

	// Before a save: every support lets go of its object (and none is being made); true when
	// there was one. The objects are kept to be put back on one after the save.
	private static bool ParkWallSupports()
	{
		if (wallSupports.Count == 0 && wallSupportQueue.Count == 0) return false;
		foreach (GameObject obj in wallSupports.Keys) if (!wallSupportsSaved.Contains(obj)) wallSupportsSaved.Add(obj);
		foreach (GameObject obj in wallSupportQueue.Keys) if (!wallSupportsSaved.Contains(obj)) wallSupportsSaved.Add(obj);
		ReleaseAllWallSupports("sauvegarde");
		return true;
	}

	private static void UnparkWallSupports()
	{
		try
		{
			if (wallSupportsSaved.Count == 0) return;
			List<GameObject> objs = new List<GameObject>(wallSupportsSaved);
			wallSupportsSaved.Clear();
			foreach (GameObject obj in objs) if (Alive(obj)) RequestWallSupport(obj);
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural apres sauvegarde: " + ex.Message); }
	}

	// A world loaded: the active lot's wall objects hung low get their light and support (a
	// save holds none). Once its lot is known (up to a minute).
	// In a task of our own, outside UIManager.TaskCount: the scan waits for an active lot (up to a
	// minute), and there is none while a family is being chosen. A counted OneShotFunctionTask kept
	// the "start playing" check mark grey (the game starts a household only when none is counted).
	[Persistable(false)]
	private sealed class WallScanTask : Task
	{
		public override void Simulate()
		{
			try { ScanWallSupports(); }
			catch (ResetException) { }
			catch (Exception) { }
			finally { Simulator.DestroyObject(ObjectId); }
		}
	}

	private static void ScanWallSupportsSoon()
	{
		try { Simulator.AddObject(new WallScanTask()); }
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural chargement: " + ex.Message); }
	}

	private static void ScanWallSupports()
	{
		int epoch = wallSupportEpoch;
		try
		{
			Sims3.Gameplay.Core.Lot lot = null;
			for (int i = 0; i < 500 && lot == null; i++)
			{
				if (epoch != wallSupportEpoch || continuousQuitting) return;
				lot = Sims3.Gameplay.Core.LotManager.ActiveLot;
				if (lot != null && lot.IsWorldLot) lot = null;
				if (lot == null) WaitScaleProbeFrame();
			}
			if (lot == null) return;
			int seen = 0, low = 0;
			foreach (GameObject obj in lot.GetObjects<GameObject>())
			{
				if (epoch != wallSupportEpoch || continuousQuitting) return;
				if (obj == null || obj.InInventory || obj.Parent != null || IsContinuousScaleCarrier(obj) || !IsWallAttachedObject(obj)
					|| IsWindowWithCutout(obj) || continuousScales.ContainsKey(obj)) continue;
				if (++seen % 25 == 0) Simulator.Sleep(0u);
				int want;
				string why;
				bool hung;
				float floor;
				if (!Alive(obj) || !PlanWallLevel(obj, obj, out want, out why, out hung, out floor)) continue;
				low++;
				LightWallObject(obj, true, why);
				RequestWallSupport(obj);
			}
			Log("SUPPORT mural chargement: " + low + " objet(s) mural(aux) bas sur " + seen);
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural chargement: " + ex.Message); }
	}

	// A world loaded, or Buy and Build modes opened: a support the module does not know (none
	// should be found) lets go of its object, put back down where it was seen, and goes.
	private static void RetireStrayWallSupports()
	{
		try
		{
			foreach (WallLightSupport support in Sims3.Gameplay.Queries.GetObjects<WallLightSupport>())
			{
				GameObject obj = support.wallTarget;
				WallLightSupport mapped;
				if (obj != null && wallSupports.TryGetValue(obj, out mapped) && mapped == support) continue;
				support.wallTarget = null;
				if (Alive(obj) && obj.Parent == support)
				{
					Matrix44 pose = Objects.GetTransform(obj.ObjectId);
					pose.pos.y -= support.wallLift;
					Slots.DetachFromSlot(obj.ObjectId);
					Objects.SetTransform(obj.ObjectId, pose);
				}
				if (Alive(support)) support.Destroy();
				Log("SUPPORT mural inconnu retire" + (obj != null ? " (" + N(obj) + ")" : ""));
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural inconnus: " + ex.Message); }
	}

	private static void ForgetWallSupports()
	{
		wallSupportEpoch++;
		wallSupports.Clear();
		wallSupportQueue.Clear();
		wallSupportFailed.Clear();
		wallSupportsSaved.Clear();
		scaledWalls.Clear();
		scaledWallQueue.Clear();
		wallSupportSaveHook = false;
		FollowWallSupportSaves();
		RetireStrayWallSupports();
	}
}
