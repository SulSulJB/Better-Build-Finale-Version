// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	private static Dictionary<GameObject, ContinuousScaleCarrier> continuousScales = new Dictionary<GameObject, ContinuousScaleCarrier>();
	private static Dictionary<GameObject, float> continuousQueue = new Dictionary<GameObject, float>();
	private static Dictionary<GameObject, bool> continuousFailures = new Dictionary<GameObject, bool>();
	private static bool continuousWorkerQueued;
	private static bool continuousScaleSync;
	// Shared guard for synchronous native wall placement and free Alt movement.
	private static GameObject continuousWallPlacementTarget;
	private static bool continuousQuitting;
	private static int continuousEpoch;
	private const string ContinuousScaleBone = "b__ROOT__";
	public const uint ContinuousScaleSlot = 0x7D89053Fu; // deco_continuous_root

	private static bool HasContinuousPlacementSlot(ContinuousScaleCarrier carrier)
	{
		Slot[] slots = Slots.GetContainmentSlotNames(carrier.ObjectId);
		if (slots != null)
			foreach (Slot slot in slots) if ((uint)slot == ContinuousScaleSlot) return true;
		return false;
	}

	private static void LogContinuousPlacementCheck(GameObject obj)
	{
		ContinuousScaleCarrier carrier;
		if (!continuousScales.TryGetValue(obj, out carrier) || !Alive(carrier) || obj.Parent != carrier) return;
		try
		{
			bool bone = false;
			Slot slot = Slots.GetParentSlot(obj.ObjectId, ref bone);
			TransformParentingReturnCode result = Slots.CanAttachToSlot(obj.ObjectId, carrier.ObjectId,
				ContinuousScaleSlot, true, false);
			Log("TAILLE controle slot=" + result + " os=" + bone + " nom=" + ((uint)slot).ToString("X8"));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("TAILLE controle: " + ex.Message); }
	}

	private static bool IsContinuousScaleCarrier(GameObject obj)
	{
		ContinuousScaleCarrier carrier = obj as ContinuousScaleCarrier;
		return carrier != null && carrier.continuousCarrier;
	}

	private static GameObject ResolveDecoTarget(GameObject obj)
	{
		ContinuousScaleCarrier carrier = obj as ContinuousScaleCarrier;
		return carrier != null && carrier.continuousCarrier
			? (Alive(carrier.continuousTarget) ? carrier.continuousTarget : null) : obj;
	}

	private static void SetDecoTransform(GameObject obj, Matrix44 pose)
	{
		obj = ResolveDecoTarget(obj);
		if (!Alive(obj) || obj == continuousWallPlacementTarget) return;
		// On its unseen wall support: where it is seen already, or let go of first (WallSupports).
		if (wallSupports.Count > 0 && WallSupportHolds(obj, pose)) return;
		// A wall object: on its wall, never into its floor (DecoLevels).
		pose = KeepWallObjectAboveFloor(obj, pose);
		ContinuousScaleCarrier carrier;
		if (!continuousScaleSync && continuousScales.TryGetValue(obj, out carrier)
			&& Alive(carrier) && carrier.continuousReady)
		{
			SyncContinuousScalePose(obj, pose);
			CheckWallLevelSoon(obj);
			return;
		}
		// Already there: not set again. Each place set makes the game file the object again
		// from its origin; a wall object put down by the game is filed by its wall. Better
		// Build's first wall code (RC18c) set a wall object again after it was put down only
		// when the game had moved it (seen in game: no dark frame then); the module set it
		// again every frame for half a second after a wall move (ApplySmoothTiltPose).
		// A wall object at rest within 2 mm (RC18c's own tolerance), turned the same.
		Matrix44 placedNow = Objects.GetTransform(obj.ObjectId);
		if (SameDecoPlace(placedNow, pose, 0.0005f)) return;
		if (IsWallAttachedObject(obj) && World.HandToolGetObjectHeld() != obj.ObjectId
			&& SameDecoPlace(placedNow, pose, 0.002f)) return;
		int level = DecoLevelBefore(obj);
		Objects.SetTransform(obj.ObjectId, pose);
		KeepDecoLevel(obj, pose, level);
		CheckWallLevelSoon(obj);
	}

	private static bool SameDecoPlace(Matrix44 a, Matrix44 b, float reach)
	{
		const float e = 0.0005f;
		return Math.Abs(a.pos.x - b.pos.x) < reach && Math.Abs(a.pos.y - b.pos.y) < reach && Math.Abs(a.pos.z - b.pos.z) < reach
			&& Math.Abs(a.right.x - b.right.x) < e && Math.Abs(a.right.y - b.right.y) < e && Math.Abs(a.right.z - b.right.z) < e
			&& Math.Abs(a.up.x - b.up.x) < e && Math.Abs(a.up.y - b.up.y) < e && Math.Abs(a.up.z - b.up.z) < e
			&& Math.Abs(a.at.x - b.at.x) < e && Math.Abs(a.at.y - b.at.y) < e && Math.Abs(a.at.z - b.at.z) < e;
	}

	private static Matrix44 OffsetContinuousPose(Matrix44 pose, Vector3 offset, float sign)
	{
		pose.pos.x += sign * (pose.right.x * offset.x + pose.up.x * offset.y + pose.at.x * offset.z);
		pose.pos.y += sign * (pose.right.y * offset.x + pose.up.y * offset.y + pose.at.y * offset.z);
		pose.pos.z += sign * (pose.right.z * offset.x + pose.up.z * offset.y + pose.at.z * offset.z);
		return pose;
	}

	private static Matrix44 GetDecoTransform(ObjectGuid id)
	{
		Matrix44 pose = Objects.GetTransform(id);
		GameObject obj = id.ObjectFromId<GameObject>();
		ContinuousScaleCarrier carrier;
		if (obj != null && continuousScales.TryGetValue(obj, out carrier) && Alive(carrier)
			&& carrier.continuousReady && obj.Parent == carrier)
			pose = OffsetContinuousPose(pose, carrier.continuousOffset, 1f);
		// On its unseen wall support: where it is seen (WallSupports).
		Matrix44 seen;
		if (WallSupportPose(obj, out seen)) pose = seen;
		return pose;
	}

	private static Vector3 GetDecoPosition(GameObject obj)
	{
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		return new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
	}

	private static void SetDecoPosition(GameObject obj, Vector3 position)
	{
		obj = ResolveDecoTarget(obj);
		if (!Alive(obj)) return;
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		pose.pos.x = position.x; pose.pos.y = position.y; pose.pos.z = position.z;
		SetDecoTransform(obj, pose);
	}

	private static float GetContinuousScale(GameObject obj)
	{
		ContinuousScaleCarrier carrier;
		return obj != null && continuousScales.TryGetValue(obj, out carrier) && Alive(carrier)
			? carrier.continuousSize : 1f;
	}

	private static bool HasReadyContinuousScale(GameObject obj)
	{
		ContinuousScaleCarrier carrier;
		return Alive(obj) && continuousScales.TryGetValue(obj, out carrier) && Alive(carrier) && carrier.continuousReady;
	}

	private static bool TryContinuousCarrierPose(GameObject obj, out Matrix44 pose)
	{
		pose = new Matrix44();
		if (!HasReadyContinuousScale(obj)) return false;
		ContinuousScaleCarrier carrier = continuousScales[obj];
		pose = OffsetContinuousPose(Objects.GetTransform(carrier.ObjectId), carrier.continuousOffset, 1f);
		return true;
	}

	private static bool ForwardScaledWallPlacement(UIMouseEventArgs mouse, UserToolUtils.UserToolMouseEventType kind)
	{
		if (mouse == null || mouse.MouseKey != MouseKeys.kMouseLeft || !DecoHandToolInUse()
			|| modCtrl || continuousScaleSync || continuousWallPlacementTarget != null) return false;
		GameObject held = World.HandToolGetObjectHeld().ObjectFromId<GameObject>();
		GameObject obj = ResolveDecoTarget(held);
		ContinuousScaleCarrier carrier;
		if (!Alive(obj) || held != obj || !IsWallAttachedObject(obj) || IsWindowWithCutout(obj) || !continuousScales.TryGetValue(obj, out carrier)
			|| !Alive(carrier) || !carrier.continuousReady) return false;
		if (obj.Parent != null && obj.Parent != carrier) return false;
		// The renderer's private slot is not a wall placement surface. Let the
		// actual native click validate the detached object at its unscaled wall
		// anchor, then restore the visual assembly in the same synchronous call.
		Matrix44 visible = GetDecoTransform(obj.ObjectId);
		Matrix44 native = visible;
		Vector3 offset;
		if (TryWallScaleOffset(obj, visible, carrier.continuousSize, out offset))
			native = WallScalePose(visible, offset, carrier.continuousSize, 1f);
		bool forwarded = false;
		continuousWallPlacementTarget = obj;
		try
		{
			continuousScaleSync = true;
			Slots.DetachFromSlot(obj.ObjectId);
			Objects.SetTransform(obj.ObjectId, native);
			continuousScaleSync = false;
			// Discard the hand tool's cached slot candidate before the click.
			// This is a placement refresh, not a held-left-button rotation drag.
			UserToolUtils.ForwardUserToolMouseEvent(UserToolUtils.UserToolMouseEventType.kUserToolMouseMove,
				mouse.MousePosition.x, mouse.MousePosition.y, (uint)mouse.MouseKey,
				(uint)(mouse.Modifiers & ~Modifiers.kModifierMaskLMB));
			if (!Alive(obj) || ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>()) != obj)
				return true; // A tool transition must not click an unrelated object.
			forwarded = true; // Never send the same click twice, even on exception.
			UserToolUtils.ForwardUserToolMouseEvent(kind, mouse.MousePosition.x, mouse.MousePosition.y,
				(uint)mouse.MouseKey, (uint)mouse.Modifiers);
			Log("MUR pose " + kind + " tenu=" + N(ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>())));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("MUR pose erreur: " + ex.Message); }
		finally
		{
			continuousScaleSync = false;
			continuousWallPlacementTarget = null;
			// A native deletion/world exit owns the object; never resurrect it.
			if (!continuousQuitting && Alive(obj) && Alive(carrier))
			{
				try { SyncContinuousScalePose(obj, visible); }
				catch (ResetException) { throw; }
				catch (Exception ex) { Log("MUR pose restauration: " + ex.Message); }
			}
		}
		return forwarded;
	}

	private static bool ForwardScaledAltMove(UIMouseEventArgs mouse)
	{
		// Rendering support must not constrain EA movement even with shortcuts OFF.
        if (mouse == null || (init && (modCtrl || smoothTiltActive || smoothScaleKeyDown || smoothTiltKeyDown))
            || !DecoHandToolInUse() || continuousScaleSync || continuousWallPlacementTarget != null) return false;
		GameObject held = World.HandToolGetObjectHeld().ObjectFromId<GameObject>();
		GameObject obj = ResolveDecoTarget(held);
		ContinuousScaleCarrier carrier;
		if (!Alive(obj) || held != obj || IsWallAttachedObject(obj)
			|| !continuousScales.TryGetValue(obj, out carrier) || !Alive(carrier) || !carrier.continuousReady
			|| (obj.Parent != null && obj.Parent != carrier)) return false;
		Matrix44 visible = Objects.GetTransform(obj.ObjectId);
		Matrix44 moved = visible;
		bool forwarded = false, restored = false;
		continuousWallPlacementTarget = obj;
		try
		{
			// The private render slot constrains its child even with Alt. Give the
			// native hand tool the detached real object for this one mouse move.
			continuousScaleSync = true;
			Slots.DetachFromSlot(obj.ObjectId);
			Objects.SetTransform(obj.ObjectId, visible);
			continuousScaleSync = false;
			forwarded = true;
			UserToolUtils.ForwardUserToolMouseEvent(UserToolUtils.UserToolMouseEventType.kUserToolMouseMove,
				mouse.MousePosition.x, mouse.MousePosition.y, (uint)mouse.MouseKey, (uint)mouse.Modifiers);
			if (Alive(obj) && World.HandToolGetObjectHeld() == obj.ObjectId)
			{
				moved = Objects.GetTransform(obj.ObjectId);
                // Slot callbacks are suppressed during this atomic move. Adopt the
                // actual native surface before restoring the render carrier, so a
                // stale countertop parent cannot pull the object back afterwards.
                if (obj.Parent != carrier)
                {
                    surfaceOwners[obj] = obj.Parent as GameObject;
                    if (obj.Parent == null) surfaceSlots.Remove(obj);
                }
				// Keep our established free height; X/Z and heading belong to EA.
				if (init && AltOwnsHeight(obj)) moved.pos.y = altHeldY;
			}
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("ALT taille mouvement: " + ex.Message); }
		finally
		{
			continuousScaleSync = false;
			continuousWallPlacementTarget = null;
			if (!continuousQuitting && Alive(obj) && Alive(carrier))
			{
				try { SyncContinuousScalePose(obj, moved); restored = true; }
				catch (ResetException) { throw; }
				catch (Exception ex) { Log("ALT taille restauration: " + ex.Message); }
			}
		}
		if (init && forwarded && restored && World.HandToolGetObjectHeld() == obj.ObjectId)
			OnHandToolMovement(null, new World.HandToolEventArgs(obj.ObjectId.mValue));
		return forwarded; // Never forward this move a second time, including on failure.
	}

	private static void QueueContinuousWorker()
	{
		if (continuousWorkerQueued || continuousQuitting) return;
		continuousWorkerQueued = true;
		try
		{
			Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(new Sims3.Gameplay.Function(RunContinuousScales)));
		}
		catch (ResetException) { continuousWorkerQueued = false; throw; }
		catch (Exception ex)
		{
			continuousWorkerQueued = false;
			FailContinuousQueue("planification", ex);
		}
	}

	private static void FailContinuousQueue(string stage, Exception ex)
	{
		Log("TAILLE ECHEC " + stage + " " + ex.GetType().Name + ": " + ex.Message);
		foreach (GameObject obj in continuousQueue.Keys) continuousFailures[obj] = true;
		continuousQueue.Clear();
	}

	private static void RunContinuousScales()
	{
		// EA's OneShotFunctionTask silently catches exceptions. Keep this entry
		// small so even a failure entering the worker is visible and unlocks it.
		int epoch = continuousEpoch;
		try { WorkContinuousScales(epoch); }
		catch (ResetException) { Log("TAILLE tache interrompue (reset)"); throw; }
		catch (Exception ex)
		{
			if (epoch == continuousEpoch) FailContinuousQueue("tache", ex);
		}
		finally { if (epoch == continuousEpoch) continuousWorkerQueued = false; }
	}

	private static bool EnsureContinuousScale(GameObject obj)
	{
		if (!Alive(obj) || IsWindowWithCutout(obj) || IsContinuousScaleCarrier(obj) || !ValidY(obj.Position.y)
			|| continuousFailures.ContainsKey(obj) || continuousQuitting) return false;
		ContinuousScaleCarrier carrier;
		if (continuousScales.TryGetValue(obj, out carrier) && Alive(carrier)) return carrier.continuousReady;
		// A size already asked for, or read from a save, is kept.
		float wanted;
		if (!continuousQueue.TryGetValue(obj, out wanted))
		{
			Log("TAILLE demande support " + N(obj));
			ContinuousRestore restore;
			wanted = continuousRestore.TryGetValue(obj, out restore) ? restore.size : 1f;
		}
		continuousQueue[obj] = wanted;
		QueueContinuousWorker();
		return false;
	}

	private static void RequestContinuousScale(GameObject obj, float size)
	{
		if (!Alive(obj) || float.IsNaN(size) || float.IsInfinity(size)) return;
		// Off its unseen wall support first (WallSupports): resized, it has the resize one.
		ReleaseWallSupport(obj, "taille");
		size = Math.Max(MinObjectScale, Math.Min(MaxObjectScale, size));
		ContinuousScaleCarrier carrier;
		if (continuousScales.TryGetValue(obj, out carrier) && Alive(carrier))
		{
			carrier.continuousRequestedSize = size;
			if (carrier.continuousSize == size && carrier.continuousReady) return;
		}
		continuousQueue[obj] = size;
		QueueContinuousWorker();
	}

	private static float FinishContinuousScaleGesture(GameObject obj)
	{
		// Stop at the value actually sent to the renderer, without a late catch-up.
		float size = GetContinuousScale(obj);
		continuousQueue.Remove(obj);
		ContinuousScaleCarrier carrier;
		if (continuousScales.TryGetValue(obj, out carrier)) carrier.continuousRequestedSize = size;
		return size;
	}

	// The support's own model is never drawn, the way the game's bunk beds hide their
	// container: what sits in its slots stays drawn. A support drawn as an empty Sim model
	// upset shader mods that replace the water (the ocean vanished, its reflection in the
	// sky). Set again after every model build, in case a build clears it.
	internal static void HideSupportModel(ObjectGuid id)
	{
		try { if (id.IsValid) World.ObjectSetDoNotDrawModel(id, true); }
		catch (ResetException) { throw; }
		catch (Exception e) { Log("TAILLE support non masque: " + e.Message); }
	}

	private static SimBuilder CreateContinuousBuilder()
	{
		SimBuilder builder = new SimBuilder();
		try
		{
			// Set up as the game sets up the builders of the Sims it dresses in the world
			// (compressed, a texture size, a skin tone): the textures of a bare builder were
			// made the way only Create-a-Sim makes them, and shader mods that replace the
			// water lost it at that moment. Small textures: the support is never seen.
			builder.Clear();
			builder.Age = CASAgeGenderFlags.Adult;
			builder.Gender = CASAgeGenderFlags.Male;
			builder.Species = CASAgeGenderFlags.Human;
			builder.UseCompression = true;
			builder.TextureSize = 256u;
			builder.SkinTone = new ResourceKey((ulong)CASSkinTones.HumanSkinTone, 0x0354796Au, 0u);
			builder.SkinToneIndex = 0.5f;
			builder.CacheAtlases = false;
			builder.WaitForTextures = false;
			builder.BuildModel(0);
			return builder;
		}
		catch { builder.Dispose(); throw; }
	}

	private static ContinuousScaleCarrier CreateContinuousCarrier(GameObject target)
	{
		SimBuilder builder = CreateContinuousBuilder();
		ObjectGuid id = ObjectGuid.InvalidObjectGuid;
		ContinuousScaleCarrier carrier = null;
		try
		{
			ResourceKey rig = CASUtils.GetRigKeyForAgeGenderSpecies(CASAgeGenderFlags.Adult | CASAgeGenderFlags.Male | CASAgeGenderFlags.Human);
			System.Collections.Hashtable props = new System.Collections.Hashtable();
			props["modelPtr"] = builder.ModelHandle;
			props["rigKey"] = rig;
			props["enableSimPoseProcessing"] = 1u;
			props["animationRunsInRealtime"] = 1u;
			props["slotKey"] = new ResourceKey(0xD89F455343414C04UL, 0xD3044521u, 0u);
			props["scriptClass"] = "Sims3.BetterBuildPlacement.ContinuousScaleCarrier";
			Simulator.ObjectInitParameters creation = null;
			GlobalFunctions.FillInInitData(target.Position, target.Level, Vector3.UnitZ, ref creation);
			creation.SafeToRefresh = false;
			id = Simulator.CreateObject(GlobalFunctions.CreateProductKey("CASSim"), props, creation);
			if (!id.IsValid) throw new InvalidOperationException("creation support: " + Simulator.sCreateObjectError);
			IScriptProxy proxy = Simulator.GetProxy(id);
			carrier = proxy == null ? null : proxy.Target as ContinuousScaleCarrier;
			if (!Alive(carrier)) throw new InvalidOperationException("script support absent");
			carrier.continuousCarrier = true;
			carrier.continuousTarget = target;
			carrier.continuousSize = carrier.continuousRequestedSize = 1f;
			carrier.continuousBuilder = builder;
			return carrier;
		}
		catch
		{
			try { if (id.IsValid) { World.RemoveObjectFromObjectManager(id); Simulator.DestroyObject(id); } }
			finally { builder.Dispose(); }
			throw;
		}
	}

	private static void InitializeContinuousCarrier(ContinuousScaleCarrier carrier)
	{
		if (carrier.continuousBuilder == null)
		{
			carrier.continuousBuilder = CreateContinuousBuilder();
			// Model handles are runtime data. Rebuild and replace on save reload.
			CASUtils.SetModelInGameObject(carrier.continuousBuilder.ModelHandle, carrier.ObjectId);
		}
		if (!HasContinuousPlacementSlot(carrier)) throw new InvalidOperationException("emplacement prive de taille absent");
		// A CAS prototype can carry a footprint even with an empty mesh.
		// Only the invisible helper loses collisions; keep the real object's
		// placement checks intact. Repeat after model reconstruction on load.
		uint[] footprints = carrier.GetFootprintNameHashes();
		int disabled = 0;
		if (footprints != null)
		{
			foreach (uint footprint in footprints)
			{
				if (!carrier.IsFootprintEnabled(footprint)) continue;
				if (!carrier.DisableFootprint(footprint)) throw new InvalidOperationException("empreinte support non desactivee");
				disabled++;
			}
		}
		Log("TAILLE empreintes support retirees=" + disabled);
		World.ObjectSetOpacity(carrier.ObjectId, 1f, 0f);
		Animation.ForceAnimation(carrier.ObjectId, true);
		carrier.continuousBuilder.AttachToSceneObject(carrier.ObjectId);
		HideSupportModel(carrier.ObjectId);
		carrier.continuousClient = StateMachineClient.Acquire(carrier.ObjectId, "cas", AnimationPriority.kAPDefault, false);
		if (carrier.continuousClient == null) throw new InvalidOperationException("controleur CAS absent");
		carrier.continuousClient.SetActor("x", carrier);
		carrier.continuousClient.EnterState("x", "Enter");
		bool ready = false;
		for (int i = 0; i < 16 && !ready; i++)
		{
			ready = carrier.continuousBuilder.ResetAnimation();
			if (!ready) WaitScaleProbeFrame();
			if (continuousQuitting) throw new InvalidOperationException("monde ferme");
		}
		if (!ready) throw new InvalidOperationException("animation CAS non initialisee");
		// Validate the new ROOT resource before attaching any user object.
		ResourceKey blend = new ResourceKey(0xD89F455343414C01UL, 0x0358B08Au, 0u);
		if (!carrier.continuousBuilder.SetFacialBlend(blend, 0.125f)) throw new InvalidOperationException("FACE racine absente");
		SetContinuousRootOffset(carrier, new Vector3(0.125f, -0.25f, 0.375f));
		carrier.continuousBuilder.BuildModel(0);
		HideSupportModel(carrier.ObjectId);
		// GetBoneDelta reads a cached buffer (+0x214 in the native builder).
		// ApplyBoneDeltas recomputes it; BuildModel alone can leave old zeros.
		// No user object is attached yet, so this validation changes only the
		// empty support. Restore the requested size before marking it ready.
		carrier.continuousBuilder.ApplyBoneDeltas();
		bool rootFound = false;
		Vector3 p = Vector3.Origin, scale = Vector3.Origin;
		Quaternion rotation = new Quaternion();
		for (uint i = 0; i < carrier.continuousBuilder.GetNumBones(); i++)
		{
			string bone = carrier.continuousBuilder.GetBoneDelta(i, ref p, ref rotation, ref scale);
			if (bone != null && ResourceUtils.HashString32(bone) == ResourceUtils.HashString32(ContinuousScaleBone))
			{
				rootFound = true;
				break;
			}
		}
		if (!rootFound) throw new InvalidOperationException("racine absente sur " + carrier.continuousBuilder.GetNumBones() + " os");
		Log("TAILLE racine delta " + scale.x.ToString("F3") + "/" + scale.y.ToString("F3") + "/" + scale.z.ToString("F3"));
		if (!(Math.Abs(scale.x - 0.125f) < 0.0001f && Math.Abs(scale.y - 0.125f) < 0.0001f && Math.Abs(scale.z - 0.125f) < 0.0001f))
			throw new InvalidOperationException("delta racine attendu 0.125 sur XYZ");
		if (!(Math.Abs(p.x - 0.125f) < 0.0001f && Math.Abs(p.y + 0.25f) < 0.0001f && Math.Abs(p.z - 0.375f) < 0.0001f))
			throw new InvalidOperationException("translation racine non valide");
		ApplyContinuousScaleValue(carrier, carrier.continuousRequestedSize);
		carrier.continuousReady = true;
		Log("TAILLE support pret racine " + N(carrier.continuousTarget));
	}

	private static void SetContinuousRootOffset(ContinuousScaleCarrier carrier, Vector3 offset)
	{
		SimBuilder builder = carrier.continuousBuilder;
		if (!builder.SetFacialBlend(new ResourceKey(0xD89F455343414C05UL, 0x0358B08Au, 0u), offset.x)
			|| !builder.SetFacialBlend(new ResourceKey(0xD89F455343414C08UL, 0x0358B08Au, 0u), offset.y)
			|| !builder.SetFacialBlend(new ResourceKey(0xD89F455343414C0BUL, 0x0358B08Au, 0u), offset.z))
			throw new InvalidOperationException("FACE ancrage non chargee");
	}

	private static void ApplyContinuousScaleValue(ContinuousScaleCarrier carrier, float size)
	{
		GameObject target = carrier.continuousTarget;
		Matrix44 wallPose = new Matrix44();
		Vector3 wallOffset = new Vector3();
		float previousSize = carrier.continuousSize;
		Vector3 rootOffset = carrier.continuousOffset;
		bool wall = false;
		if (carrier.continuousReady && previousSize != size && IsWallAttachedObject(target))
		{
			wallPose = GetDecoTransform(target.ObjectId);
			wall = TryWallScaleOffset(target, wallPose, previousSize, out wallOffset);
			if (wall)
			{
				Matrix44 wanted = WallScaleResult(target, wallPose, wallOffset, previousSize, size);
				Matrix44 physical = Objects.GetTransform(target.ObjectId);
				float x = wanted.pos.x - physical.pos.x, y = wanted.pos.y - physical.pos.y, z = wanted.pos.z - physical.pos.z;
				rootOffset = new Vector3(x * physical.right.x + y * physical.right.y + z * physical.right.z,
					x * physical.up.x + y * physical.up.y + z * physical.up.z,
					x * physical.at.x + y * physical.at.y + z * physical.at.z);
			}
		}
		ResourceKey blend = new ResourceKey(0xD89F455343414C01UL, 0x0358B08Au, 0u);
		if (!carrier.continuousBuilder.SetFacialBlend(blend, size - 1f)) throw new InvalidOperationException("FACE racine non chargee");
		SetContinuousRootOffset(carrier, rootOffset);
		// Scale and centre compensation belong to ONE animated ROOT update.
		// No rigid world move races the delayed CAS/render animation anymore.
		carrier.continuousBuilder.BuildModel(0);
		HideSupportModel(carrier.ObjectId);
		carrier.continuousBuilder.ApplyBoneDeltas();
		carrier.continuousSize = size;
		carrier.continuousOffset = rootOffset;
		if (wall)
		{
			RememberWallScaleHeight(target, GetDecoTransform(target.ObjectId));
		}
	}

	private static void AttachContinuousParent(GameObject obj, GameObject owner, Slot slot, bool bone)
	{
		Slots.DetachFromSlot(obj.ObjectId);
		if (!Alive(owner)) return;
		TransformParentingReturnCode result;
		if (bone)
		{
			ISlots api = AppDomain.CurrentDomain.GetData("Slots") as ISlots;
			if (api == null) throw new InvalidOperationException("Slots absent");
			Vector3 offset = Vector3.Origin, axis = Vector3.UnitY;
			result = api.AttachToBone(obj.ObjectId, owner.ObjectId, (uint)slot, false, false, ref offset, ref axis, 0f);
		}
		else result = Slots.AttachToSlot(obj.ObjectId, owner.ObjectId, (uint)slot, true);
		if (!Slots.IsSuccess(result)) throw new InvalidOperationException("parentage taille: " + result);
	}

	private static void SyncContinuousScale(GameObject obj)
	{
		if (Alive(obj)) SyncContinuousScalePose(obj, GetDecoTransform(obj.ObjectId));
	}

	private static bool ContinuousPoseEquals(Matrix44 a, Matrix44 b)
	{
		return a.pos.x == b.pos.x && a.pos.y == b.pos.y && a.pos.z == b.pos.z
			&& a.right.x == b.right.x && a.right.y == b.right.y && a.right.z == b.right.z
			&& a.up.x == b.up.x && a.up.y == b.up.y && a.up.z == b.up.z
			&& a.at.x == b.at.x && a.at.y == b.at.y && a.at.z == b.at.z;
	}

	private static void SyncContinuousScalePose(GameObject obj, Matrix44 pose)
	{
		ContinuousScaleCarrier carrier;
		if (continuousScaleSync || continuousParked || obj == continuousWallPlacementTarget || !Alive(obj)
			|| !continuousScales.TryGetValue(obj, out carrier) || !Alive(carrier) || !carrier.continuousReady) return;
		if (!ValidY(pose.pos.y)) return;
		pose = OffsetContinuousPose(pose, carrier.continuousOffset, -1f);
		GameObject originalParent = obj.Parent as GameObject, originalCarrierParent = carrier.Parent as GameObject;
		bool originalBone = false, originalCarrierBone = false;
		Slot originalSlot = Slots.GetParentSlot(obj.ObjectId, ref originalBone);
		Slot originalCarrierSlot = Slots.GetParentSlot(carrier.ObjectId, ref originalCarrierBone);
		Matrix44 originalCarrierPose = Objects.GetTransform(carrier.ObjectId);
		Matrix44 originalObjectPose = Objects.GetTransform(obj.ObjectId);
		GameObject originalSurface = carrier.continuousSurface;
		Slot originalSurfaceSlot = carrier.continuousSurfaceSlot;
		bool originalSurfaceBone = carrier.continuousSurfaceBone;
		continuousScaleSync = true;
		try
		{
			GameObject parent = originalParent;
			GameObject surface = carrier.continuousSurface;
			if (parent != null && parent != carrier)
			{
				surface = parent;
				bool bone = false;
				carrier.continuousSurfaceSlot = Slots.GetParentSlot(obj.ObjectId, ref bone);
				carrier.continuousSurfaceBone = bone;
			}
			else if (surfaceOwners.ContainsKey(obj))
			{
				surface = surfaceOwners[obj];
				Slot slot;
				if (surfaceSlots.TryGetValue(obj, out slot))
				{
					carrier.continuousSurfaceSlot = slot;
					carrier.continuousSurfaceBone = false;
				}
			}
			else if (parent == null) surface = null;
			if ((modAlt && altHeldObj == obj) || !Alive(surface) || surface == obj || surface == carrier) surface = null;
			if (parent != carrier && parent != null) Slots.DetachFromSlot(obj.ObjectId);
			if (carrier.Parent != surface)
			{
				AttachContinuousParent(carrier, surface, carrier.continuousSurfaceSlot, carrier.continuousSurfaceBone);
			}
			carrier.continuousSurface = surface;
			// Move and rotate the assembly, not just a child constrained to a
			// containment slot. The child's local pose stays identity; ROOT still
			// supplies uniform scale independently of this rigid world pose.
			if (!ContinuousPoseEquals(Objects.GetTransform(carrier.ObjectId), pose))
				Objects.SetTransform(carrier.ObjectId, pose);
			if (obj.Parent != carrier || originalBone || (uint)originalSlot != ContinuousScaleSlot)
			{
				// A real containment slot bound to ROOT retains animated scale AND
				// participates in the hand tool's ordinary slot placement checks.
				// Keep the child's own animation; do not force its bind pose.
				TransformParentingReturnCode result = Slots.AttachToSlot(obj.ObjectId, carrier.ObjectId,
					ContinuousScaleSlot, true, false);
				if (!Slots.IsSuccess(result)) throw new InvalidOperationException("objet/racine: " + result);
			}
			// A rigid pose only; the separate root delta supplies ALL scale.
			// Reapplying an identical pose at every mouse callback and UI tick
			// needlessly restarts native transform feedback around animation updates.
			if (!ContinuousPoseEquals(Objects.GetTransform(obj.ObjectId), pose))
				Objects.SetTransform(obj.ObjectId, pose);
			surfaceOwners[obj] = surface;
			if (surface != null) surfaceSlots[obj] = carrier.continuousSurfaceSlot;
			else surfaceSlots.Remove(obj);
		}
		catch
		{
			// Roll back parenting as well as pose if an attachment fails midway.
			carrier.continuousSurface = originalSurface;
			carrier.continuousSurfaceSlot = originalSurfaceSlot;
			carrier.continuousSurfaceBone = originalSurfaceBone;
			try
			{
				Slots.DetachFromSlot(obj.ObjectId);
				AttachContinuousParent(carrier, originalCarrierParent, originalCarrierSlot, originalCarrierBone);
				Objects.SetTransform(carrier.ObjectId, originalCarrierPose);
				AttachContinuousParent(obj, originalParent, originalSlot, originalBone);
				Objects.SetTransform(obj.ObjectId, originalObjectPose);
			}
			catch (Exception rollback) { Log("TAILLE retour parent: " + rollback.Message); }
			throw;
		}
		finally { continuousScaleSync = false; }
	}

	// ---- The floors.
	// A resized object is shown on its support, and the game no longer hides it with its
	// floor: seen in game, a curtain resized upstairs floated in the air once the ground
	// floor was shown. The module does it for the game: a resized object above the floor
	// shown has its model hidden, and is shown again with its floor.
	// Only while Buy or Build mode is open, and only on the lot being built: there the
	// floor shown is the one the player chose. Everywhere else every resized object is
	// shown: in Live mode, on other lots and after a load, the floor a lot gives as shown
	// is not always what is drawn, and an object hidden by mistake is far worse than one
	// seen from below (players reported objects gone after saving and loading). All of
	// them are shown again when the mode is left.
	private static bool continuousLevelHook;
	private static int continuousLevelTicks;
	private const int ContinuousLevelEvery = 15;

	private static void FollowContinuousLevels()
	{
		if (continuousLevelHook) return;
		World.OnLotLevelInfoChangeCallback -= OnContinuousLevelChange;
		World.OnLotLevelInfoChangeCallback += OnContinuousLevelChange;
		continuousLevelHook = true;
	}

	private static void ForgetContinuousLevels()
	{
		World.OnLotLevelInfoChangeCallback -= OnContinuousLevelChange;
		continuousLevelHook = false;
	}

	private static void OnContinuousLevelChange(object sender, EventArgs args)
	{
		try { UpdateContinuousLevels(); }
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("ETAGE suivi: " + ex.Message); }
	}

	private static void UpdateContinuousLevels()
	{
		if (continuousQuitting || continuousScales.Count == 0) return;
		foreach (KeyValuePair<GameObject, ContinuousScaleCarrier> pair in continuousScales)
		{
			try { UpdateContinuousLevel(pair.Key, pair.Value); }
			catch (ResetException) { throw; }
			catch (Exception ex) { Log("ETAGE " + N(pair.Key) + ": " + ex.Message); }
		}
	}

	// The model is hidden in the scene only (the game's own call), not in the object's saved
	// state: a save made while it is hidden, or Better Build taken out, leaves the object
	// as the game has it.
	private static void UpdateContinuousLevel(GameObject obj, ContinuousScaleCarrier carrier)
	{
		if (!Alive(obj) || !Alive(carrier) || continuousScaleSync || continuousParked || obj == continuousWallPlacementTarget) return;
		bool hide = init && carrier.continuousReady && obj.Parent == carrier
			&& World.HandToolGetObjectHeld() != obj.ObjectId && ContinuousAboveShownLevel(obj, carrier);
		uint flags = World.ObjectGetHiddenFlags(obj.ObjectId);
		bool hidden = (flags & (uint)HiddenFlags.Model) != 0;
		if (hide)
		{
			// Hidden by something else: not the module's to show again later.
			if (hidden && !carrier.continuousLevelHidden) return;
			if (!hidden) World.ObjectSetHiddenFlags(obj.ObjectId, flags | (uint)HiddenFlags.Model);
			carrier.continuousLevelHidden = true;
		}
		else if (carrier.continuousLevelHidden)
		{
			if (hidden) World.ObjectSetHiddenFlags(obj.ObjectId, flags & ~(uint)HiddenFlags.Model);
			carrier.continuousLevelHidden = false;
		}
	}

	// Whether the object stands on a floor above the one its lot shows. Read from where it
	// is: its base at or above the ground of the first floor not shown. Its base is the
	// lowest point of its model when that is above its origin (ContinuousBase): a wall object
	// enlarged upstairs can have its origin below its floor, and would be left in the air
	// from below. (The floor the game gives for a point, World.GetLotLocation, was used first
	// and is not that: seen in game,
	// a plant enlarged on a shelf of the floor shown was hidden once put down. The game's
	// floor number of the object itself is not kept up on a support.) An object standing on
	// a piece of furniture must also have that furniture on a floor above, by the game's
	// own number for it. In any doubt the object is shown: one left visible from below is
	// a small fault, one hidden on its own floor is not.
	private static bool ContinuousAboveShownLevel(GameObject obj, ContinuousScaleCarrier carrier)
	{
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		Vector3 position = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
		if (!ValidY(position.y)) return false;
		Sims3.Gameplay.Core.Lot lot = Sims3.Gameplay.Core.LotManager.GetLotAtPoint(position);
		if (lot == null || lot.IsWorldLot || lot != Sims3.Gameplay.Core.LotManager.sActiveBuildBuyLot) return false;
		LotDisplayLevelInfo shown = World.LotGetDisplayLevelInfo(lot.LotId);
		if (shown.mCurrent >= shown.mMax || shown.mCurrent < shown.mMin) return false;
		float shownGround = World.GetLevelHeight(position.x, position.z, shown.mCurrent);
		float nextGround = World.GetLevelHeight(position.x, position.z, shown.mCurrent + 1);
		if (!ValidY(shownGround) || !ValidY(nextGround)) return false;
		float storey = nextGround - shownGround;
		if (storey < 0.5f || storey > 12f) return false;
		if (ContinuousBase(obj, pose, carrier.continuousSize) < nextGround - 0.05f) return false;
		// On a piece of furniture: that furniture too, by the game's own floor number for it.
		GameObject root = carrier.continuousSurface;
		for (int i = 0; i < 8 && Alive(root) && root.Parent is GameObject; i++) root = (GameObject)root.Parent;
		if (Alive(root) && root.Level != int.MaxValue && root.Level <= shown.mCurrent) return false;
		return true;
	}

	// The module's hiding is undone with the support: the game hides the object itself again.
	private static void ShowContinuousTarget(ContinuousScaleCarrier carrier)
	{
		if (carrier == null || !carrier.continuousLevelHidden) return;
		carrier.continuousLevelHidden = false;
		GameObject target = carrier.continuousTarget;
		// (An object put in an inventory is hidden by the game itself.)
		if (!Alive(target) || target.InInventory) return;
		try
		{
			uint flags = World.ObjectGetHiddenFlags(target.ObjectId);
			if ((flags & (uint)HiddenFlags.Model) != 0)
				World.ObjectSetHiddenFlags(target.ObjectId, flags & ~(uint)HiddenFlags.Model);
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("ETAGE retour: " + ex.Message); }
	}

	private static void ReleaseContinuousCarrier(ContinuousScaleCarrier carrier, bool destroy)
	{
		if (carrier == null) return;
		ShowContinuousTarget(carrier);
		GameObject target = carrier.continuousTarget;
		Matrix44 visible = new Matrix44();
		if (Alive(target) && target.Parent == carrier)
			visible = OffsetContinuousPose(Objects.GetTransform(target.ObjectId), carrier.continuousOffset, 1f);
		carrier.continuousReady = false;
		continuousScaleSync = true;
		try
		{
			if (Alive(target) && target.Parent == carrier)
			{
				Matrix44 pose = visible;
				Slots.DetachFromSlot(target.ObjectId);
				Slots.DetachFromSlot(carrier.ObjectId);
				AttachContinuousParent(target, carrier.continuousSurface, carrier.continuousSurfaceSlot, carrier.continuousSurfaceBone);
				Objects.SetTransform(target.ObjectId, pose);
			}
		}
		finally
		{
			continuousScaleSync = false;
			try { if (carrier.continuousClient != null) carrier.continuousClient.Dispose(); }
			finally
			{
				carrier.continuousClient = null;
				try { if (carrier.continuousBuilder != null) carrier.continuousBuilder.Dispose(); }
				finally { carrier.continuousBuilder = null; }
			}
		}
		if (destroy && Alive(carrier)) DestroyContinuousCarrier(carrier);
	}

	private static void WorkContinuousScales(int epoch)
	{
		try
		{
			// Not while a save is written: the queue is taken up again after it.
			while (continuousQueue.Count > 0 && !continuousQuitting && !continuousParked && epoch == continuousEpoch)
			{
				List<GameObject> batch = new List<GameObject>(continuousQueue.Keys);
				foreach (GameObject obj in batch)
				{
					float size;
					if (!continuousQueue.TryGetValue(obj, out size)) continue;
					continuousQueue.Remove(obj);
					ContinuousScaleCarrier carrier = null;
					try
					{
						if (!Alive(obj) || !ValidY(obj.Position.y)) continue;
						if (!continuousScales.TryGetValue(obj, out carrier) || !Alive(carrier))
						{
							Log("TAILLE creation support " + N(obj));
							carrier = CreateContinuousCarrier(obj);
							// A size read from a save: the support's offset with it (wall objects).
							ContinuousRestore restore;
							if (continuousRestore.TryGetValue(obj, out restore)) carrier.continuousOffset = restore.offset;
							continuousScales[obj] = carrier;
						}
						carrier.continuousRequestedSize = size;
						if (!carrier.continuousReady)
						{
							Log("TAILLE init animation " + N(obj));
							InitializeContinuousCarrier(carrier);
						}
						else ApplyContinuousScaleValue(carrier, size);
						if (epoch != continuousEpoch || continuousQuitting) return;
						SyncNewContinuousScale(obj, carrier);
						// Its support is ready (a size just given, or a world just loaded):
						// hidden at once if its floor is above the one shown.
						try { UpdateContinuousLevel(obj, carrier); }
						catch (ResetException) { throw; }
						catch (Exception level) { Log("ETAGE " + N(obj) + ": " + level.Message); }
					}
					catch (ResetException)
					{
						try { ReleaseContinuousCarrier(carrier, true); }
						catch (Exception cleanup) { Log("TAILLE nettoyage reset: " + cleanup.Message); }
						continuousScales.Remove(obj);
						continuousQueue.Remove(obj);
						throw;
					}
					catch (Exception ex)
					{
						// (A size read from a save stays in continuousRestore: the next save keeps it.)
						continuousFailures[obj] = true;
						continuousQueue.Remove(obj);
						Log("TAILLE ECHEC " + ex.GetType().Name + ": " + ex.Message);
						try { ReleaseContinuousCarrier(carrier, true); }
						catch (Exception cleanup) { Log("TAILLE nettoyage: " + cleanup.Message); }
						continuousScales.Remove(obj);
					}
				}
				Simulator.Sleep(0u);
			}
		}
		finally { if (epoch == continuousEpoch) continuousWorkerQueued = false; }
	}

	private static void TickContinuousScales()
	{
		if (continuousQuitting || TickContinuousParked() || continuousScales.Count == 0) return;
		if (++continuousLevelTicks >= ContinuousLevelEvery)
		{
			continuousLevelTicks = 0;
			UpdateContinuousLevels();
		}
		List<GameObject> targets = new List<GameObject>(continuousScales.Keys);
		foreach (GameObject obj in targets)
		{
			ContinuousScaleCarrier carrier;
			if (!continuousScales.TryGetValue(obj, out carrier)) continue;
			try
			{
				if (!Alive(obj))
				{
					ReleaseContinuousCarrier(carrier, true);
					continuousScales.Remove(obj); continuousQueue.Remove(obj); continuousFailures.Remove(obj);
				}
				else if (carrier.continuousReady) SyncNewContinuousScale(obj, carrier);
			}
			catch (Exception ex)
			{
				Log("TAILLE suivi: " + ex.Message);
				continuousFailures[obj] = true;
				try { ReleaseContinuousCarrier(carrier, true); } catch (Exception cleanup) { Log("TAILLE nettoyage: " + cleanup.Message); }
				continuousScales.Remove(obj); continuousQueue.Remove(obj);
			}
		}
	}

	private static void QuitContinuousScales()
	{
		continuousQuitting = true; continuousEpoch++;
		// World teardown owns native objects; do not detach or destroy saved targets.
		foreach (ContinuousScaleCarrier carrier in continuousScales.Values)
		{
			try { if (carrier.continuousClient != null) carrier.continuousClient.Dispose(); } catch { }
			try { if (carrier.continuousBuilder != null) carrier.continuousBuilder.Dispose(); } catch { }
			carrier.continuousClient = null; carrier.continuousBuilder = null;
		}
		continuousScales.Clear(); continuousQueue.Clear(); continuousFailures.Clear();
		continuousWorkerQueued = false;
		ForgetContinuousSaves();
	}
}
