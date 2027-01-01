// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

// Resized objects and saved games.
//
// A resized object is shown on an invisible support (ContinuousScaleCarrier), in a slot of
// that support. The game's own code destroys an object with everything that stands in its
// slots (GameObject.Destroy), and a support is made of things that only live while the game
// runs (a Create-a-Sim model): players reported resized objects gone after saving, closing
// the game and loading. (Better Build's own loading code removed a support that came back
// without knowing its object, with the object still on it.) A save that holds a player's
// object as the child of a support is only as safe as that support.
//
// So a save never holds one:
//   - just before the game writes a save (SaveGuard in Better Build calls BBBeforeSave),
//     every resized object is taken off its support and put back where the game has it
//     without Better Build: in its place on its furniture, or free, at its normal size;
//   - just after (BBAfterSave), each is put back on its support: nothing of it is seen, the
//     game shows a still picture while it saves;
//   - the sizes are written apart, in a small list of the save (continuousSaved), and on
//     each support too (an empty support stays in the save: a second record);
//   - at loading, the supports found in the save are never used again: each lets go of
//     whatever stands on it and is removed, and new supports are made, the way they are made
//     when the player resizes an object.
// With Better Build taken out, or anything of the above failing, a save still holds every
// object, at its normal size.
//
// The place kept is the object's own (its "physical" pose): for an object on a wall, the
// support shows its mesh a little off it (continuousOffset), so that the bigger or smaller
// object stays against the wall; at its normal size the object is where the game put it.
using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.SimIFace;

namespace Sims3.BetterBuildPlacement;

// What a save keeps of the sizes: plain lists side by side (an object, its number, its size,
// the three numbers of its support's offset). The number is read when the object itself
// does not come back.
[Persistable]
public class ContinuousSaved
{
	public List<GameObject> targets = new List<GameObject>();
	public List<ulong> ids = new List<ulong>();
	public List<float> sizes = new List<float>();
	public List<float> offsets = new List<float>();

	public ContinuousSaved() { }

	public void Add(GameObject target, float size, Vector3 offset)
	{
		targets.Add(target); ids.Add(target.ObjectId.Value); sizes.Add(size);
		offsets.Add(offset.x); offsets.Add(offset.y); offsets.Add(offset.z);
	}
}

public partial class PlacementTools
{
	// Saved with the game, the way a script mod's settings are (the module's assembly says
	// [assembly: PersistableStatic], ModuleInfo.cs: the game reads no other).
	[PersistableStatic] private static ContinuousSaved continuousSaved;

	private class ContinuousRestore
	{
		public float size;
		public Vector3 offset;
		// Where the object stood when the world was loaded (before any other support grew).
		public Matrix44 pose;
		public bool hasPose;
	}

	// An object taken off its support for a save: where it is seen, and how many resized
	// objects it stands on (furniture first, when taken off and put back).
	private class ContinuousParkedEntry
	{
		public GameObject obj;
		public Matrix44 visible;
		public int depth;
	}

	// The sizes read from a save, until each object is back on a support of its own.
	private static Dictionary<GameObject, ContinuousRestore> continuousRestore = new Dictionary<GameObject, ContinuousRestore>();
	// A save is being written: no object is put on a support.
	private static bool continuousParked;
	// Parked from the game's save event (the usual way is BBBeforeSave and BBAfterSave):
	// nothing tells the end of the save then, it is found from the ticks or a task.
	private static bool continuousParkedByEvent;
	private static int continuousParkedTicks;
	private static List<ContinuousParkedEntry> continuousParkedList = new List<ContinuousParkedEntry>();
	// The module itself removes a support.
	private static int continuousOwnDestroy;
	// Objects whose support the game removed once: given a new one, once.
	private static Dictionary<GameObject, bool> continuousRebuilt = new Dictionary<GameObject, bool>();

	private static float ClampContinuousSize(float size)
	{
		if (float.IsNaN(size) || float.IsInfinity(size)) return 1f;
		return Math.Max(MinObjectScale, Math.Min(MaxObjectScale, size));
	}

	private static Vector3 CleanContinuousOffset(Vector3 offset)
	{
		if (float.IsNaN(offset.x) || float.IsNaN(offset.y) || float.IsNaN(offset.z)
			|| float.IsInfinity(offset.x) || float.IsInfinity(offset.y) || float.IsInfinity(offset.z)) return new Vector3();
		return offset;
	}

	private static bool ContinuousOffsetIsZero(Vector3 offset)
	{
		return offset.x == 0f && offset.y == 0f && offset.z == 0f;
	}

	// How many resized objects (keys of the given dictionary) an object stands on.
	private static int ContinuousDepth<T>(GameObject obj, Dictionary<GameObject, T> resized)
	{
		int depth = 0;
		GameObject up = obj == null ? null : obj.Parent as GameObject;
		for (int i = 0; i < 16 && up != null; i++)
		{
			if (up != obj && resized.ContainsKey(up)) depth++;
			up = up.Parent as GameObject;
		}
		return depth;
	}

	// ---- Before and after a save.

	// Called by Better Build just before the game writes a save, and just after.
	public static void BBBeforeSave()
	{
		try
		{
			// No unseen wall support in a save either (WallSupports).
			ParkWallSupports();
			continuousParkedByEvent = false;
			ParkContinuousScales();
		}
		catch (ResetException)
		{
			try { UnparkContinuousScales(); } catch (Exception) { }
			throw;
		}
		catch (Exception ex) { Log("SAUVEGARDE avant: " + ex.GetType().Name + " " + ex.Message); }
	}

	public static void BBAfterSave()
	{
		try { UnparkWallSupports(); }
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT mural apres: " + ex.Message); }
		try { UnparkContinuousScales(); }
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SAUVEGARDE apres: " + ex.GetType().Name + " " + ex.Message); }
	}

	// The game's own event, raised for each group of objects a save writes: the second way
	// in, should BBBeforeSave not have been called (the first group parks everything).
	// Taken again at each world loaded, as the game's own code does.
	private static void FollowContinuousSaves()
	{
		LoadSaveManager.ObjectGroupSaving -= new ObjectGroupSavingHandler(OnContinuousGroupSaving);
		LoadSaveManager.ObjectGroupSaving += new ObjectGroupSavingHandler(OnContinuousGroupSaving);
	}

	private static void ForgetContinuousSaveEvent()
	{
		try { LoadSaveManager.ObjectGroupSaving -= new ObjectGroupSavingHandler(OnContinuousGroupSaving); }
		catch (Exception) { }
	}

	private static void OnContinuousGroupSaving(IScriptObjectGroup group)
	{
		// Called from the game's save: nothing may leave this function.
		try
		{
			if (continuousQuitting) return;
			continuousParkedTicks = 0;
			if (continuousParked) return;
			if (ParkContinuousScales() == 0)
			{
				// Nothing was taken off a support: nothing to put back (the sizes are written).
				continuousParked = false;
				return;
			}
			continuousParkedByEvent = true;
			Log("SAUVEGARDE abri par l'evenement du jeu");
			// Runs once the game's save is over (the save lets no other script run).
			try { Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(new Sims3.Gameplay.Function(OnContinuousSaveOver))); }
			catch (Exception task) { Log("SAUVEGARDE tache: " + task.Message); }
		}
		catch (Exception ex)
		{
			try { Log("SAUVEGARDE evenement: " + ex.GetType().Name + " " + ex.Message); } catch { }
		}
	}

	private static void OnContinuousSaveOver()
	{
		try { if (continuousParkedByEvent) UnparkContinuousScales(); }
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SAUVEGARDE fin: " + ex.Message); }
	}

	// The size a save must keep for an object: the one wanted when its support is not ready
	// yet (a world just loaded is still giving the sizes back, one object after the other).
	// Written in the list, and on the object's support.
	private static void SnapshotContinuousSizes()
	{
		ContinuousSaved saved = new ContinuousSaved();
		Dictionary<GameObject, bool> written = new Dictionary<GameObject, bool>();
		foreach (KeyValuePair<GameObject, ContinuousScaleCarrier> pair in continuousScales)
		{
			GameObject obj = pair.Key;
			ContinuousScaleCarrier carrier = pair.Value;
			if (!Alive(obj) || !Alive(carrier)) continue;
			ContinuousRestore restore;
			float size; Vector3 offset;
			if (continuousRestore.TryGetValue(obj, out restore))
			{
				// Not on its new support yet: the size the save had.
				size = restore.size; offset = restore.offset;
			}
			else if (!carrier.continuousReady && carrier.continuousRequestedSize > 0f)
			{
				// A support still being made for a size just asked for.
				size = carrier.continuousRequestedSize; offset = carrier.continuousOffset;
			}
			else
			{
				size = carrier.continuousSize; offset = carrier.continuousOffset;
			}
			size = ClampContinuousSize(size);
			offset = CleanContinuousOffset(offset);
			carrier.continuousSavedSize = size;
			written[obj] = true;
			if (size == 1f && ContinuousOffsetIsZero(offset)) continue;
			saved.Add(obj, size, offset);
		}
		foreach (KeyValuePair<GameObject, ContinuousRestore> pair in continuousRestore)
		{
			if (!Alive(pair.Key) || written.ContainsKey(pair.Key)) continue;
			saved.Add(pair.Key, ClampContinuousSize(pair.Value.size), CleanContinuousOffset(pair.Value.offset));
		}
		continuousSaved = saved;
	}

	// Every resized object off its support, as the game has it without Better Build.
	// Returns how many were taken off a support.
	private static int ParkContinuousScales()
	{
		if (continuousQuitting) return 0;
		if (continuousParked) return continuousParkedList.Count;
		SnapshotContinuousSizes();
		continuousParked = true;
		continuousParkedList.Clear();
		// Every place read first, before anything moves: an object standing on a resized
		// piece of furniture moves with it when the furniture goes back to its normal size.
		List<ContinuousParkedEntry> entries = new List<ContinuousParkedEntry>();
		List<KeyValuePair<GameObject, ContinuousScaleCarrier>> all = new List<KeyValuePair<GameObject, ContinuousScaleCarrier>>(continuousScales);
		foreach (KeyValuePair<GameObject, ContinuousScaleCarrier> pair in all)
		{
			GameObject obj = pair.Key;
			ContinuousScaleCarrier carrier = pair.Value;
			try
			{
				if (!Alive(obj) || !Alive(carrier)) continue;
				// Hidden with its floor by the module: a save holds it shown.
				ShowContinuousTarget(carrier);
				if (obj.Parent != carrier) continue;
				ContinuousParkedEntry entry = new ContinuousParkedEntry();
				entry.obj = obj;
				entry.visible = OffsetContinuousPose(Objects.GetTransform(obj.ObjectId), carrier.continuousOffset, 1f);
				entry.depth = ContinuousDepth(obj, continuousScales);
				entries.Add(entry);
			}
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SAUVEGARDE lecture " + N(obj) + ": " + ex.GetType().Name + " " + ex.Message); }
		}
		// Furniture first: what stands on it is placed after it has changed.
		entries.Sort(delegate (ContinuousParkedEntry a, ContinuousParkedEntry b) { return a.depth.CompareTo(b.depth); });
		foreach (ContinuousParkedEntry entry in entries)
		{
			try
			{
				ContinuousScaleCarrier carrier;
				if (!continuousScales.TryGetValue(entry.obj, out carrier) || !Alive(carrier) || entry.obj.Parent != carrier) continue;
				// Its own place: where it stands at its normal size.
				Matrix44 place = OffsetContinuousPose(entry.visible, carrier.continuousOffset, -1f);
				continuousParkedList.Add(entry);
				LetGoOfContinuousTarget(entry.obj, carrier, place);
			}
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SAUVEGARDE abri " + N(entry.obj) + ": " + ex.GetType().Name + " " + ex.Message); }
		}
		Log("SAUVEGARDE objets a l'abri=" + continuousParkedList.Count + " tailles=" + continuousSaved.targets.Count);
		return continuousParkedList.Count;
	}

	// The object off its support and back in its place: on its furniture when it has one and
	// the place can be taken, free otherwise. The support stays, empty.
	private static void LetGoOfContinuousTarget(GameObject obj, ContinuousScaleCarrier carrier, Matrix44 place)
	{
		bool before = continuousScaleSync;
		continuousScaleSync = true;
		try
		{
			Slots.DetachFromSlot(obj.ObjectId);
			Slots.DetachFromSlot(carrier.ObjectId);
			try
			{
				AttachContinuousParent(obj, carrier.continuousSurface, carrier.continuousSurfaceSlot, carrier.continuousSurfaceBone);
			}
			catch (ResetException) { throw; }
			catch (Exception attach) { Log("SAUVEGARDE meuble " + N(obj) + ": " + attach.Message); }
			if (ValidY(place.pos.y)) Objects.SetTransform(obj.ObjectId, place);
		}
		finally { continuousScaleSync = before; }
	}

	private static void UnparkContinuousScales()
	{
		if (!continuousParked) return;
		continuousParked = false; continuousParkedByEvent = false; continuousParkedTicks = 0;
		List<ContinuousParkedEntry> all = new List<ContinuousParkedEntry>(continuousParkedList);
		continuousParkedList.Clear();
		if (continuousQuitting) return;
		Dictionary<GameObject, bool> done = new Dictionary<GameObject, bool>();
		int back = 0;
		// In the order taken off: furniture first, then what stands on it, each where it was seen.
		foreach (ContinuousParkedEntry entry in all)
		{
			GameObject obj = entry.obj;
			done[obj] = true;
			try
			{
				ContinuousScaleCarrier carrier;
				if (!Alive(obj) || !continuousScales.TryGetValue(obj, out carrier) || !Alive(carrier) || !carrier.continuousReady) continue;
				SyncContinuousScalePose(obj, entry.visible);
				UpdateContinuousLevel(obj, carrier);
				back++;
			}
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SAUVEGARDE retour " + N(obj) + ": " + ex.GetType().Name + " " + ex.Message); }
		}
		// A support made ready during the save (the game's event only): its object put on it.
		List<KeyValuePair<GameObject, ContinuousScaleCarrier>> others = new List<KeyValuePair<GameObject, ContinuousScaleCarrier>>(continuousScales);
		foreach (KeyValuePair<GameObject, ContinuousScaleCarrier> pair in others)
		{
			if (done.ContainsKey(pair.Key)) continue;
			try
			{
				if (Alive(pair.Key) && Alive(pair.Value) && pair.Value.continuousReady && pair.Key.Parent != pair.Value)
					SyncNewContinuousScale(pair.Key, pair.Value);
			}
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SAUVEGARDE support pret " + N(pair.Key) + ": " + ex.Message); }
		}
		Log("SAUVEGARDE objets remis=" + back + "/" + all.Count);
		// Sizes asked for during the save.
		if (continuousQueue.Count > 0) QueueContinuousWorker();
	}

	// Parked from the game's event: the save is over once the interface ticks again.
	private static bool TickContinuousParked()
	{
		if (!continuousParked) return false;
		if (continuousParkedByEvent && ++continuousParkedTicks >= 3) UnparkContinuousScales();
		return continuousParked;
	}

	// An object on its support, ready. One whose size was read from a save stands at its
	// normal-size place (where it was when the world was loaded): shown sized from there.
	private static void SyncNewContinuousScale(GameObject obj, ContinuousScaleCarrier carrier)
	{
		ContinuousRestore restore;
		if (!continuousRestore.TryGetValue(obj, out restore))
		{
			SyncContinuousScale(obj);
			return;
		}
		if (obj.Parent != carrier)
		{
			Matrix44 place = restore.hasPose && World.HandToolGetObjectHeld() != obj.ObjectId
				? restore.pose : Objects.GetTransform(obj.ObjectId);
			SyncContinuousScalePose(obj, OffsetContinuousPose(place, carrier.continuousOffset, 1f));
		}
		if (obj.Parent == carrier) continuousRestore.Remove(obj);
	}

	// ---- A support removed.

	// The only way the module removes a support.
	private static void DestroyContinuousCarrier(ContinuousScaleCarrier carrier)
	{
		if (carrier == null) return;
		continuousOwnDestroy++;
		try { carrier.Destroy(); }
		finally { continuousOwnDestroy--; }
	}

	private static bool ContinuousWorldGoing()
	{
		try { return Sims3.Gameplay.GameStates.IsGameShuttingDown || Sims3.Gameplay.GameStates.IsWorldShuttingDown; }
		catch (ResetException) { throw; }
		catch (Exception) { return false; }
	}

	// Called by a support as it is destroyed, before the game's own code: that code destroys
	// whatever stands in the slots of the object destroyed. A support never takes anything
	// with it: what stands on it is let go first, in its place. (Only when the world is being
	// closed is nothing touched: everything goes then, and was saved before.)
	// A support the game removes itself: when the furniture it stood on was removed too (the
	// player sold it), its object goes with it, as the game does with what stands on
	// furniture; otherwise the object keeps its size on a new support, once.
	internal static void BeforeContinuousCarrierDestroyed(ContinuousScaleCarrier carrier)
	{
		if (carrier == null) return;
		bool own = continuousOwnDestroy > 0;
		if (!own && ContinuousWorldGoing()) return;
		GameObject furniture = carrier.Parent as GameObject;
		GameObject target = carrier.continuousTarget;
		Matrix44 targetPlace = new Matrix44();
		bool targetOn = false;
		bool before = continuousScaleSync;
		continuousScaleSync = true;
		try
		{
			Slot[] slots = null;
			try { slots = Slots.GetContainmentSlotNames(carrier.ObjectId); }
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("SUPPORT emplacements: " + ex.Message); }
			if (slots != null)
			{
				foreach (Slot slot in slots)
				{
					// One slot failing leaves the others to be let go.
					try
					{
						ObjectGuid child = Slots.GetContainedObject(carrier.ObjectId, (uint)slot);
						if (child == ObjectGuid.InvalidObjectGuid) continue;
						GameObject held = child.ObjectFromId<GameObject>();
						Matrix44 place = Objects.GetTransform(child);
						Slots.DetachFromSlot(child);
						if (ValidY(place.pos.y)) Objects.SetTransform(child, place);
						if (held != null && held == target) { targetOn = true; targetPlace = place; }
						Log("SUPPORT retire: objet garde " + (held != null ? N(held) : (child.Value % 100000).ToString()));
					}
					catch (ResetException) { throw; }
					catch (Exception ex) { Log("SUPPORT retire: " + ex.GetType().Name + " " + ex.Message); }
				}
			}
		}
		finally { continuousScaleSync = before; }
		if (own || continuousQuitting || !Alive(target)) return;
		ContinuousScaleCarrier current;
		if (!continuousScales.TryGetValue(target, out current) || current != carrier) return;
		continuousScales.Remove(target);
		float size = ClampContinuousSize(carrier.continuousSize);
		Vector3 offset = CleanContinuousOffset(carrier.continuousOffset);
		if (!(size == 1f && ContinuousOffsetIsZero(offset)))
		{
			ContinuousRestore restore = new ContinuousRestore { size = size, offset = offset };
			if (targetOn) { restore.pose = targetPlace; restore.hasPose = true; }
			continuousRestore[target] = restore;
		}
		// Decided once the game's removal is over.
		try
		{
			Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(new Sims3.Gameplay.Function(
				delegate { AfterContinuousCarrierRemoved(target, furniture); })));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT retire tache: " + ex.Message); }
	}

	private static void AfterContinuousCarrierRemoved(GameObject target, GameObject furniture)
	{
		try
		{
			if (continuousQuitting || !Alive(target)) return;
			if (furniture != null && !Alive(furniture) && target.Parent == null && !target.InInventory)
			{
				continuousRestore.Remove(target); continuousQueue.Remove(target);
				Log("SUPPORT retire avec son meuble: objet vendu avec lui " + N(target));
				target.Destroy();
				return;
			}
			ContinuousRestore restore;
			ContinuousScaleCarrier now;
			if (!continuousRestore.TryGetValue(target, out restore) || continuousRebuilt.ContainsKey(target)
				|| (continuousScales.TryGetValue(target, out now) && Alive(now))) return;
			continuousRebuilt[target] = true;
			continuousQueue[target] = restore.size;
			QueueContinuousWorker();
			Log("SUPPORT retire par le jeu: nouveau support " + N(target));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("SUPPORT apres retrait: " + ex.GetType().Name + " " + ex.Message); }
	}

	// ---- A world loaded.

	// A support found in a save is never used again. Its object is put back in its place if
	// it still stands on it (a save of an older Better Build), the size it says is kept when
	// the save's list was not read, and it is removed (what stands on it let go first).
	private static void RetireLoadedCarrier(ContinuousScaleCarrier carrier, bool listRead)
	{
		// Removed whatever happens here.
		try { RetireLoadedTarget(carrier, listRead); }
		finally { DestroyContinuousCarrier(carrier); }
	}

	private static void RetireLoadedTarget(ContinuousScaleCarrier carrier, bool listRead)
	{
		GameObject target = carrier.continuousTarget;
		if (!Alive(target) || IsContinuousScaleCarrier(target))
		{
			// The support may not know its object any more, while the object still stands on
			// it (that is how a save could lose one before).
			target = null;
			try
			{
				ObjectGuid inSlot = Slots.GetContainedObject(carrier.ObjectId, ContinuousScaleSlot);
				if (inSlot != ObjectGuid.InvalidObjectGuid) target = inSlot.ObjectFromId<GameObject>();
			}
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("CHARGEMENT emplacement: " + ex.Message); }
			if (!Alive(target) || IsContinuousScaleCarrier(target)) target = null;
			else Log("CHARGEMENT objet retrouve sur son support " + N(target));
		}
		if (!carrier.continuousCarrier || target == null) return;
		// The size: the save's list when it was read (it is the latest), else the support's.
		float size = ClampContinuousSize(carrier.continuousSavedSize > 0f ? carrier.continuousSavedSize : carrier.continuousSize);
		Vector3 offset = CleanContinuousOffset(carrier.continuousOffset);
		bool sized = !(size == 1f && ContinuousOffsetIsZero(offset));
		if (!listRead && sized && !continuousRestore.ContainsKey(target))
			continuousRestore[target] = new ContinuousRestore { size = size, offset = offset };
		if (target.Parent == carrier)
		{
			// Saved on its support (an older Better Build): put back in its own place.
			LetGoOfContinuousTarget(target, carrier, Objects.GetTransform(target.ObjectId));
			if (!listRead)
			{
				if (sized) continuousRestore[target] = new ContinuousRestore { size = size, offset = offset };
				else continuousRestore.Remove(target);
			}
			Log("CHARGEMENT ancien support: objet remis a sa place " + N(target));
		}
		else RescueContinuousTarget(target, carrier);
		if (!listRead) ShowLoadedTarget(target);
	}

	// An older save whose support came back without its object on it, the object at a place
	// that means nothing (no number at all, or the very origin of the world): the support was
	// saved at the object's place, the object is put back there. An object in an inventory,
	// or standing on something, is left as it is.
	private static void RescueContinuousTarget(GameObject target, ContinuousScaleCarrier carrier)
	{
		try
		{
			if (target.InInventory || target.Parent != null) return;
			Matrix44 pose = Objects.GetTransform(target.ObjectId);
			bool lost = float.IsNaN(pose.pos.x) || float.IsNaN(pose.pos.y) || float.IsNaN(pose.pos.z)
				|| (Math.Abs(pose.pos.x) < 0.01f && Math.Abs(pose.pos.y) < 0.01f && Math.Abs(pose.pos.z) < 0.01f);
			if (!lost) return;
			Matrix44 support = Objects.GetTransform(carrier.ObjectId);
			if (float.IsNaN(support.pos.x) || float.IsNaN(support.pos.z) || !ValidY(support.pos.y)) return;
			if (Math.Abs(support.pos.x) < 0.01f && Math.Abs(support.pos.z) < 0.01f) return;
			LetGoOfContinuousTarget(target, carrier, support);
			Log("CHARGEMENT objet perdu remis a la place de son support " + N(target));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("CHARGEMENT objet perdu " + N(target) + ": " + ex.Message); }
	}

	// Better Build RC30 to RC34 hid the model of a resized object standing above the floor
	// shown. Should a save have kept it hidden, an object found on a support is shown.
	private static void ShowLoadedTarget(GameObject target)
	{
		try
		{
			if (!Alive(target) || target.InInventory) return;
			uint flags = World.ObjectGetHiddenFlags(target.ObjectId);
			if ((flags & (uint)HiddenFlags.Model) == 0) return;
			World.ObjectSetHiddenFlags(target.ObjectId, flags & ~(uint)HiddenFlags.Model);
			Log("CHARGEMENT objet cache remontre " + N(target));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("CHARGEMENT montrer " + N(target) + ": " + ex.Message); }
	}

	private static void LoadContinuousScales()
	{
		continuousEpoch++;
		continuousQuitting = false; continuousWorkerQueued = false; continuousScaleSync = false;
		continuousParked = continuousParkedByEvent = false; continuousParkedTicks = 0; continuousOwnDestroy = 0;
		continuousParkedList.Clear();
		continuousScales.Clear(); continuousQueue.Clear(); continuousFailures.Clear(); continuousRestore.Clear();
		continuousRebuilt.Clear();
		try { FollowContinuousSaves(); }
		catch (Exception hook) { Log("SAUVEGARDE suivi: " + hook.Message); }
		// The sizes the save's list kept (none read: a save made before, or the game's list of
		// saved fields not up to date in its cache; the supports say the sizes then).
		ContinuousSaved saved = continuousSaved;
		bool listRead = saved != null;
		int listed = 0;
		if (listRead && saved.targets != null && saved.sizes != null && saved.offsets != null)
		{
			for (int i = 0; i < saved.targets.Count && i < saved.sizes.Count && i * 3 + 2 < saved.offsets.Count; i++)
			{
				GameObject target = saved.targets[i];
				if (!Alive(target) && saved.ids != null && i < saved.ids.Count && saved.ids[i] != 0UL)
					target = new ObjectGuid(saved.ids[i]).ObjectFromId<GameObject>();
				if (!Alive(target) || IsContinuousScaleCarrier(target)) continue;
				Vector3 offset = CleanContinuousOffset(new Vector3(saved.offsets[i * 3], saved.offsets[i * 3 + 1], saved.offsets[i * 3 + 2]));
				continuousRestore[target] = new ContinuousRestore { size = ClampContinuousSize(saved.sizes[i]), offset = offset };
				listed++;
			}
		}
		// The supports the save holds.
		int retired = 0;
		foreach (ContinuousScaleCarrier carrier in Sims3.Gameplay.Queries.GetObjects<ContinuousScaleCarrier>())
		{
			try { RetireLoadedCarrier(carrier, listRead); retired++; }
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("CHARGEMENT support: " + ex.GetType().Name + " " + ex.Message); }
		}
		// Each object's place now, before any support grows; furniture first, then what
		// stands on it. (An object in an inventory waits: it keeps its size in the next save.)
		List<GameObject> order = new List<GameObject>();
		foreach (KeyValuePair<GameObject, ContinuousRestore> pair in continuousRestore)
		{
			if (!Alive(pair.Key) || pair.Key.InInventory) continue;
			pair.Value.pose = Objects.GetTransform(pair.Key.ObjectId);
			pair.Value.hasPose = ValidY(pair.Value.pose.pos.y);
			order.Add(pair.Key);
		}
		Dictionary<GameObject, int> depths = new Dictionary<GameObject, int>();
		foreach (GameObject target in order) depths[target] = ContinuousDepth(target, continuousRestore);
		order.Sort(delegate (GameObject a, GameObject b) { return depths[a].CompareTo(depths[b]); });
		foreach (GameObject target in order) continuousQueue[target] = continuousRestore[target].size;
		Log("CHARGEMENT tailles=" + listed + (listRead ? "" : " (liste non lue)") + " supports retires=" + retired + " a refaire=" + continuousQueue.Count);
		if (continuousQueue.Count > 0) QueueContinuousWorker();
	}

	// The world left: nothing of it is kept (a save is written before).
	private static void ForgetContinuousSaves()
	{
		continuousParked = continuousParkedByEvent = false; continuousParkedTicks = 0;
		continuousParkedList.Clear(); continuousRestore.Clear(); continuousRebuilt.Clear();
		continuousSaved = null;
		ForgetContinuousSaveEvent();
	}
}
