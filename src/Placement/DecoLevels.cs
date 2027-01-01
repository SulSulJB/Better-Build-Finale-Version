// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	// ---- The floor an object is filed under.
	// The game files an object under a floor, and a room on it, from where its origin is,
	// each time its place is set. Many objects hang above their origin: slid low on its wall
	// with Alt, or sunk a little into its floor, an object has its origin below the floor it
	// stands on. Seen in game (RC43, Ctrl+L): a toilet paper roll slid low on a wall of the
	// first floor was filed under the ground floor, in another room. Lit by that room it went
	// dark, and it stayed shown with the ground floor, in the air.
	// So a move made by Better Build never files an object under a lower floor than the one
	// it was on: the game's own call that sets a place together with its floor puts it back.
	// Up is left to the game: an object raised into the floor above belongs to it.
	// The call moves the object (seen in game, RC50: the check that put it back turned the
	// floor keeping off for the session, and the objects stayed dark). FileUnderLevel puts
	// the object back right after it, reads what is kept of the floor, and says how it went.
	private static readonly Dictionary<GameObject, bool> decoLevelRefused = new Dictionary<GameObject, bool>();
	private static GameObject decoLevelLoggedObj;
	private static int decoLevelLoggedLevel = int.MinValue;

	// The floor an object is on before a move, or int.MinValue when it is not kept: an object
	// on a slot follows what holds it, and an object in an inventory has no place.
	private static int DecoLevelBefore(GameObject obj)
	{
		if (decoLevelRefused.ContainsKey(obj)) return int.MinValue;
		try
		{
			if (obj.Parent != null || obj.InInventory) return int.MinValue;
			return Objects.GetLevel(obj.ObjectId);
		}
		catch (ResetException) { throw; }
		catch (Exception) { return int.MinValue; }
	}

	private static void KeepDecoLevel(GameObject obj, Matrix44 pose, int level)
	{
		if (level == int.MinValue || !Alive(obj)) return;
		try
		{
			int now = Objects.GetLevel(obj.ObjectId);
			if (now >= level || obj.Parent != null) return;
			Vector3 at = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
			Lot lot = LotManager.GetLotAtPoint(at);
			if (lot == null || lot.IsWorldLot) return;
			LotDisplayLevelInfo floors = World.LotGetDisplayLevelInfo(lot.LotId);
			if (level < floors.mMin || level > floors.mMax) return;
			int room = Objects.GetRoomId(obj.ObjectId);
			string how;
			bool kept = FileUnderLevel(obj, pose, level, out how);
			if (!kept) decoLevelRefused[obj] = true;
			if (decoLevelLoggedObj != obj || decoLevelLoggedLevel != level || !kept)
			{
				decoLevelLoggedObj = obj;
				decoLevelLoggedLevel = level;
				Log("ETAGE garde " + N(obj) + (kept ? "" : " REFUSE") + " etage " + now + " -> " + Objects.GetLevel(obj.ObjectId)
					+ " (voulu " + level + ") piece " + room + " -> " + Objects.GetRoomId(obj.ObjectId) + " " + how);
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex)
		{
			decoLevelRefused[obj] = true;
			Log("ETAGE garde: " + ex.Message);
		}
	}

	// Files the object (or the support it is resized on) under the floor `level`, staying
	// where it is. The game's call that sets a place with a floor moves it: it is put back at
	// once (before anything is drawn), and the floor is read again. Should the call have
	// read the height from that floor, it is made once more with the height so read.
	// True when the object is where it was, filed under that floor.
	private static bool FileUnderLevel(GameObject obj, Matrix44 pose, int level, out string how)
	{
		Vector3 at = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
		World.ObjectSetPosition(obj.ObjectId, at, level);
		Matrix44 placed = Objects.GetTransform(obj.ObjectId);
		int levelPlaced = Objects.GetLevel(obj.ObjectId);
		if (NearPose(placed, pose))
		{
			how = "direct";
			return levelPlaced == level;
		}
		string moved = "appel: " + PickVector(new Vector3(placed.pos.x, placed.pos.y, placed.pos.z)) + " etage " + levelPlaced;
		Objects.SetTransform(obj.ObjectId, pose);
		if (Objects.GetLevel(obj.ObjectId) == level && NearPose(Objects.GetTransform(obj.ObjectId), pose))
		{
			how = "remis en place (" + moved + ")";
			return true;
		}
		float dy = placed.pos.y - at.y;
		if (Math.Abs(placed.pos.x - at.x) < 0.002f && Math.Abs(placed.pos.z - at.z) < 0.002f && Math.Abs(dy) > 0.002f)
		{
			World.ObjectSetPosition(obj.ObjectId, new Vector3(at.x, at.y - dy, at.z), level);
			Matrix44 again = Objects.GetTransform(obj.ObjectId);
			if (NearPose(again, pose) && Objects.GetLevel(obj.ObjectId) == level)
			{
				how = "hauteur lue du sol " + F2(dy) + " (" + moved + ")";
				return true;
			}
			moved += "; 2e: " + PickVector(new Vector3(again.pos.x, again.pos.y, again.pos.z)) + " etage " + Objects.GetLevel(obj.ObjectId);
			Objects.SetTransform(obj.ObjectId, pose);
		}
		how = moved + "; remis etage " + Objects.GetLevel(obj.ObjectId);
		return false;
	}

	private static bool NearPose(Matrix44 a, Matrix44 b)
	{
		const float e = 0.002f;
		return Math.Abs(a.pos.x - b.pos.x) < e && Math.Abs(a.pos.y - b.pos.y) < e && Math.Abs(a.pos.z - b.pos.z) < e
			&& Math.Abs(a.right.x - b.right.x) < e && Math.Abs(a.right.y - b.right.y) < e && Math.Abs(a.right.z - b.right.z) < e
			&& Math.Abs(a.up.x - b.up.x) < e && Math.Abs(a.up.y - b.up.y) < e && Math.Abs(a.up.z - b.up.z) < e
			&& Math.Abs(a.at.x - b.at.x) < e && Math.Abs(a.at.y - b.at.y) < e && Math.Abs(a.at.z - b.at.z) < e;
	}

	// ---- A wall object filed under the floor below the one it hangs on.
	// Seen in game: a painting, a small canvas, a toilet paper roll, a curtain slid low on a
	// wall of the ground floor of a house on a foundation (the game counts the foundation as
	// its floor 0, the house's ground floor is its floor 1) or of an upper floor. Its origin
	// goes under that floor: the game files it under the floor below, in the room there (the
	// space under the house), and lights it from there: dark. On a wall standing on the
	// ground there is no floor below, and it stays lit (seen in game too).
	// A short while after a wall object is put down or moved (the game's hand, Alt, the
	// gizmo), and once for the lot's wall objects when Buy or Build mode opens, it is checked
	// (PlanWallLevel) and lit as on the floor it is seen on (LightWallObject, WallSupports). A
	// resized one is shown on its resize support: that support is raised (WallSupports).
	private static readonly Dictionary<GameObject, int> wallLevelChecks = new Dictionary<GameObject, int>();
	private const int WallLevelDelay = 10;
	private const int WallLevelsPerFrame = 25;

	private static void CheckWallLevelSoon(GameObject obj)
	{
		if (!IsWallAttachedObject(obj)) return;
		wallLevelChecks[obj] = WallLevelDelay;
	}

	// Entering Buy or Build mode: the wall objects of the lot are checked once, for those
	// already filed too low (put down before this version).
	private static void CheckLotWallLevels()
	{
		try
		{
			Lot lot = LotManager.sActiveBuildBuyLot;
			if (lot == null || lot.IsWorldLot) return;
			foreach (GameObject obj in lot.GetObjects<GameObject>())
			{
				if (obj != null && !obj.InInventory && !IsContinuousScaleCarrier(obj) && IsWallAttachedObject(obj))
					wallLevelChecks[obj] = WallLevelDelay;
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("ETAGE mural terrain: " + ex.Message); }
	}

	// Each frame in Buy and Build modes: nothing to do most of the time.
	private static void TickWallLevels()
	{
		SweepWallSupports();
		if (wallLevelChecks.Count == 0) return;
		ObjectGuid held = World.HandToolGetObjectHeld();
		int done = 0;
		foreach (GameObject obj in new List<GameObject>(wallLevelChecks.Keys))
		{
			if (!Alive(obj)) { wallLevelChecks.Remove(obj); continue; }
			// Still in the hand: lit already; a resized one checked once put down.
			bool own = WallLightHolder(obj) == obj;
			if (obj.ObjectId == held && !own) { wallLevelChecks[obj] = WallLevelDelay; continue; }
			// Its light at once (seen in game, RC59: dark two seconds after the drop, lit after);
			// a support filed a short while after it stops.
			int left = wallLevelChecks[obj];
			if (left > 1 && !own) { wallLevelChecks[obj] = left - 1; continue; }
			if (done >= WallLevelsPerFrame) continue;
			done++;
			wallLevelChecks.Remove(obj);
			FixWallLevel(obj);
		}
	}

	// Whose place lights it: the object itself in the game's hand (seen in game, RC61: dark
	// while slid down with Alt, lit once put down), otherwise as WallLevelHolder.
	private static GameObject WallLightHolder(GameObject obj)
	{
		return obj.ObjectId == World.HandToolGetObjectHeld() && !continuousScales.ContainsKey(obj) ? obj : WallLevelHolder(obj);
	}

	// What is filed: the object, or the support a resized object is shown on.
	private static GameObject WallLevelHolder(GameObject obj)
	{
		if (obj.Parent == null) return obj;
		GameObject parent = obj.Parent as GameObject;
		return IsContinuousScaleCarrier(parent) ? parent : null;
	}

	private static void FixWallLevel(GameObject obj)
	{
		try
		{
			if (!IsWallAttachedObject(obj) || obj.InInventory) return;
			GameObject holder = WallLightHolder(obj);
			if (!Alive(holder)) return;
			int want;
			string why;
			bool low;
			float floor;
			bool own = holder == obj;
			if (!PlanWallLevel(obj, holder, out want, out why, out low, out floor))
			{
				if (own) LightWallObject(obj, false, why);
				// Said only of an object hung under its floor, the case looked for.
				if (low && obj.ObjectId != World.HandToolGetObjectHeld()) Log("ETAGE mural laisse " + N(obj) + ": " + why);
				return;
			}
			if (own)
			{
				LightWallObject(obj, true, why);
				// At rest in Buy or Build mode: its own unseen support (WallSupports).
				RequestWallSupport(obj);
				return;
			}
			// Resized: its resize support is raised instead (WallSupports: UpdateScaledWallLifts).
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("ETAGE mural " + N(obj) + ": " + ex.Message); }
	}

	// The floor a wall object filed a floor too low belongs to, or false with the reason.
	// low: its origin (its support's for a resized one) is under the floor above the one it
	// is filed under: hung low. It belongs to the floor above when:
	// - that origin is under that floor (the game filed it below for that reason only);
	// - its model is mostly above that floor: the middle of its box, or, with no box of
	//   some height, an origin at most 1.5 m under it;
	// - in front of it, that floor has a room inside (out of doors both floors light it
	//   alike, and a wall of the floor below stays with it).
	private static bool PlanWallLevel(GameObject obj, GameObject holder, out int want, out string why, out bool low,
		out float floorY)
	{
		want = int.MinValue;
		low = false;
		floorY = float.NaN;
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		Matrix44 holderPose = Objects.GetTransform(holder.ObjectId);
		Vector3 at = new Vector3(holderPose.pos.x, holderPose.pos.y, holderPose.pos.z);
		if (!ValidY(at.y) || !ValidY(pose.pos.y)) { why = "place inconnue"; return false; }
		Lot lot = LotManager.GetLotAtPoint(at);
		if (lot == null || lot.IsWorldLot) { why = "hors terrain"; return false; }
		LotDisplayLevelInfo floors = World.LotGetDisplayLevelInfo(lot.LotId);
		int now = Objects.GetLevel(holder.ObjectId);
		int up = now + 1;
		if (up > floors.mMax) { why = "dernier etage"; return false; }
		// Half a metre in front of the wall, where the object faces.
		float fx = pose.at.x, fz = pose.at.z;
		float length = (float)Math.Sqrt(fx * fx + fz * fz);
		if (!(length > 0.01f)) { why = "sens inconnu"; return false; }
		Vector3 front = new Vector3(pose.pos.x + fx / length * 0.5f, pose.pos.y, pose.pos.z + fz / length * 0.5f);
		float ground = World.GetLevelHeight(front.x, front.z, now);
		float floor = World.GetLevelHeight(front.x, front.z, up);
		if (!ValidY(ground) || !ValidY(floor) || floor - ground < 0.5f || floor - ground > 12f)
		{
			why = "sols inconnus";
			return false;
		}
		float under = floor - at.y;
		if (under <= 0.001f) { why = "au-dessus du sol " + F2(floor); return false; }
		low = true;
		float middle = ModelMiddle(obj, pose, GetContinuousScale(obj));
		bool above = ValidY(middle) ? middle >= floor : under <= 1.5f;
		if (!above)
		{
			why = (ValidY(middle) ? "milieu " + F2(middle) : F2(under) + " m") + " sous le sol " + F2(floor);
			return false;
		}
		LotLocation there = new LotLocation();
		World.GetLotLocationAtFloor(new Vector3(front.x, floor + 0.5f, front.z), ref there, eRoomDefinition.Default);
		if (there.mLevel != up) { why = "devant: etage " + there.mLevel; return false; }
		if (there.mRoom == 0) { why = "devant: dehors"; return false; }
		want = up;
		floorY = floor;
		why = F2(under) + " m sous le sol " + F2(floor) + ", piece " + there.mRoom + " devant";
		return true;
	}

	// ---- Lit as on its own floor.
	// The game lights an object by the room its origin is in. A wall object hangs above its
	// origin (a toilet paper roll by a metre, a poster by 0.14 m): slid low on a wall of a
	// house on a foundation, or of an upper floor, its origin goes under the floor and the
	// game files it under the floor below, in the space under the house: dark. Seen in game
	// (RC58, Ctrl+L): so with the game's own Alt and moveobjects too, while still in the
	// hand. None of the game's calls files it otherwise (tried RC54 to RC57).
	// The game can light an object by a light of its own instead of its room's: an elevator
	// lights the Sims inside it so (ElevatorDoors: "CAS"), and takes it off as they leave
	// (null). A wall object hung low (PlanWallLevel) is lit so, and taken off once it is no
	// longer low. Nothing is moved and nothing is saved: the light is the scene's only. A
	// resized object, shown on its support, is left to the support's own check.
	private const string WallLightRig = "CAS";
	private static readonly Dictionary<GameObject, bool> wallLit = new Dictionary<GameObject, bool>();

	private static void LightWallObject(GameObject obj, bool low, string why)
	{
		if (low == wallLit.ContainsKey(obj)) return;
		World.ObjectSetCustomLightRig(obj.ObjectId, low ? WallLightRig : null);
		if (low) wallLit[obj] = true;
		else wallLit.Remove(obj);
		Log("ETAGE mural " + N(obj) + (low ? " eclaire (lumiere " + WallLightRig + ", " : " lumiere de sa piece (") + why + ")");
	}

	// The floor the game itself gives a wall object it puts down, before Better Build does
	// anything with it (Ctrl+L: MUR pose).
	private static void NoteWallPutDown(World.HandToolEventArgs args)
	{
		try
		{
			World.HandToolEditEventArgs edit = args as World.HandToolEditEventArgs;
			if (continuousScaleSync || edit == null || edit.EditType != World.eEditTypeHandTool.kEditTypePlaced) return;
			GameObject obj = ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>());
			if (!Alive(obj) || !IsWallAttachedObject(obj) || obj.Parent != null) return;
			Matrix44 m = Objects.GetTransform(obj.ObjectId);
			Log("MUR pose " + N(obj) + " par le jeu: etage " + Objects.GetLevel(obj.ObjectId) + " piece "
				+ Objects.GetRoomId(obj.ObjectId) + " y=" + F2(m.pos.y));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("MUR pose: " + ex.Message); }
	}

	// ---- A wall object stays on its wall, above its floor.
	// Better Build's first wall code (until 1 December) stopped the bottom of a wall object's
	// model on the floor it hangs on: slid anywhere on its wall, never into the floor. The
	// placement module's wall move, and the gizmo, had no such stop: a frame slid to the
	// bottom of its wall went on into the floor, its origin far under it, and the game filed
	// it under the floor below (the space under a house on a foundation): dark.
	// Every place Better Build gives a wall object (Alt, the gizmo, an undo) keeps the lowest
	// point of its model on or above the floor in front of it: the highest floor under the
	// middle of the model, so that one hung on an upper floor stops on that floor.
	private static GameObject wallFloorLoggedObj;

	private static Matrix44 KeepWallObjectAboveFloor(GameObject obj, Matrix44 pose)
	{
		try
		{
			if (!IsWallAttachedObject(obj) || IsWindowWithCutout(obj) || !ValidY(pose.pos.y)) return pose;
			BoundingBox b = Objects.GetBoundingBox(obj.ObjectId);
			if (b.min.x > b.max.x || b.min.y > b.max.y || b.min.z > b.max.z) return pose;
			float size = GetContinuousScale(obj);
			if (!PickFinite(size) || size <= 0f) size = 1f;
			float low = pose.right.y * (pose.right.y < 0f ? b.max.x : b.min.x)
				+ pose.up.y * (pose.up.y < 0f ? b.max.y : b.min.y)
				+ pose.at.y * (pose.at.y < 0f ? b.max.z : b.min.z);
			float bottom = pose.pos.y + low * size;
			float middle = pose.pos.y + (pose.right.y * (b.min.x + b.max.x) * 0.5f
				+ pose.up.y * (b.min.y + b.max.y) * 0.5f + pose.at.y * (b.min.z + b.max.z) * 0.5f) * size;
			if (!ValidY(bottom) || !ValidY(middle)) return pose;
			// Half a metre in front of the wall, where the object faces (its room).
			float fx = pose.at.x, fz = pose.at.z;
			float length = (float)Math.Sqrt(fx * fx + fz * fz);
			if (!(length > 0.01f)) return pose;
			Vector3 front = new Vector3(pose.pos.x + fx / length * 0.5f, middle, pose.pos.z + fz / length * 0.5f);
			Lot lot = LotManager.GetLotAtPoint(front);
			if (lot == null || lot.IsWorldLot) return pose;
			LotDisplayLevelInfo floors = World.LotGetDisplayLevelInfo(lot.LotId);
			float floor = float.NaN;
			for (int level = floors.mMin; level <= floors.mMax; level++)
			{
				float height = World.GetLevelHeight(front.x, front.z, level);
				if (ValidY(height) && height <= middle + 0.01f && (!ValidY(floor) || height > floor)) floor = height;
			}
			// (A model drawn a hair into its floor by its maker is left as it is.)
			if (!ValidY(floor) || bottom >= floor - 0.02f) return pose;
			float lift = floor - bottom;
			if (lift > 6f) return pose;
			pose.pos.y += lift;
			if (wallFloorLoggedObj != obj)
			{
				wallFloorLoggedObj = obj;
				Log("MUR au sol " + N(obj) + " remonte de " + F2(lift) + " (sol " + F2(floor) + ")");
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("MUR au sol " + N(obj) + ": " + ex.Message); }
		return pose;
	}

	// The height of the middle of an object's model as it stands, or NaN when its box is not
	// known or has no height to speak of.
	private static float ModelMiddle(GameObject obj, Matrix44 pose, float size)
	{
		BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
		if (bounds.min.x > bounds.max.x || bounds.min.y > bounds.max.y || bounds.min.z > bounds.max.z) return float.NaN;
		if (bounds.max.y - bounds.min.y < 0.3f) return float.NaN;
		return pose.pos.y + (pose.right.y * (bounds.min.x + bounds.max.x) * 0.5f
			+ pose.up.y * (bounds.min.y + bounds.max.y) * 0.5f + pose.at.y * (bounds.min.z + bounds.max.z) * 0.5f) * size;
	}

	// Ctrl+L: what the check says of this object.
	private static string WallLevelReport(GameObject obj)
	{
		if (!IsWallAttachedObject(obj)) return null;
		WallLightSupport wallSupport;
		if (wallSupports.TryGetValue(obj, out wallSupport))
			return "etage mural: support mural" + (wallSupport.wallReady ? ", leve de " + F2(wallSupport.wallLift) : " en preparation");
		GameObject holder = WallLevelHolder(obj);
		if (!Alive(holder)) return "etage mural: sur un support";
		string scaled = holder != obj ? ScaledWallReport(obj) : null;
		if (scaled != null) return scaled + "\nlumiere: " + (wallLit.ContainsKey(obj) ? WallLightRig : "sa piece");
		int want;
		string why;
		bool low;
		float floor;
		bool fix = PlanWallLevel(obj, holder, out want, out why, out low, out floor);
		return "etage mural: " + (fix ? "a ranger etage " + want + " (" + why + ")" : why)
			+ "\nlumiere: " + (wallLit.ContainsKey(obj) ? WallLightRig : "sa piece");
	}

	// The lowest point of a resized object's model, or its origin when that is lower or its
	// box is not known. A wall object's model hangs above its origin, often by more than a
	// metre: enlarged with the model's centre kept in place, its origin goes down, below the
	// floor it hangs on.
	private static float ContinuousBase(GameObject obj, Matrix44 pose, float size)
	{
		float y = pose.pos.y;
		try
		{
			BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
			if (bounds.min.x > bounds.max.x || bounds.min.y > bounds.max.y || bounds.min.z > bounds.max.z) return y;
			float low = pose.right.y * (pose.right.y < 0f ? bounds.max.x : bounds.min.x)
				+ pose.up.y * (pose.up.y < 0f ? bounds.max.y : bounds.min.y)
				+ pose.at.y * (pose.at.y < 0f ? bounds.max.z : bounds.min.z);
			float bottom = y + low * size;
			if (ValidY(bottom) && bottom > y) return bottom;
		}
		catch (ResetException) { throw; }
		catch (Exception) { }
		return y;
	}
}
