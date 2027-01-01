// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;
using Format = Sims3.UI.StyledNotification.Format;
using NotificationStyle = Sims3.UI.StyledNotification.NotificationStyle;
namespace Sims3.BetterBuildPlacement;
public partial class PlacementTools
{
	public static bool ctrlDragActive;

	public static bool ctrlDragInit;

	public static float ctrlStartCursorY;

	public static float ctrlStartX;

	public static float ctrlStartZ;

	public static float ctrlStartY;

	public static Vector3 ctrlStartForward;

	public static Matrix44 ctrlStartMatrix;

	public static GameObject ctrlPoseObj;

	public static Matrix44 postDropMatrix;

	public static float ctrlCurrentY;

	public const float CtrlDragMetersPerPixel = 0.01f;
	private const float DragSmoothing = 0.4f;
	private static bool inputSmoothingTick;

	// ---- The mouse as the height and tilt gestures read it.
	// A pixel of the mouse was a centimetre of height and a quarter of a degree at any
	// speed: too lively for a fine setting (said of both by a player). The gestures now
	// count the mouse's travel by its speed: moved slowly, a pixel counts for a fifth of a
	// tilt's quarter of a degree (0.05 degree); at an ordinary speed for about two fifths;
	// moved fast, for four fifths.
	// So a slow hand sets finely and a quick one still goes far. The travel is counted once
	// per frame, from the cursor's move since the frame before; a frame's length is the
	// mean of the last ones (the clock read here steps by 15 ms).
	// The height is finer still (a player asked for more precision): a millimetre a pixel
	// moved slowly, and its quickest only from a faster hand.
	private const float TravelSlowSpeed = 150f;     // pixels per second, and slower: the finest
	// The tilt, on each of its two axes, starts after this much travel counted: a move
	// along one axis does not lean the object on the other, and coming back near the
	// start puts it back exactly as it was.
	private const float TiltDeadTravel = 3f;
	private sealed class MouseTravel
	{
		public float X, Y, LastX, LastY;
		public bool On;
		// What a pixel counts for at TravelSlowSpeed and slower, at FastSpeed and faster.
		public readonly float SlowGain, FastGain, FastSpeed;
		public MouseTravel(float slowGain, float fastGain, float fastSpeed)
		{
			SlowGain = slowGain; FastGain = fastGain; FastSpeed = fastSpeed;
		}
	}
	private static readonly MouseTravel ctrlTravel = new MouseTravel(0.1f, 0.8f, 1200f);
	private static readonly MouseTravel tiltTravel = new MouseTravel(0.2f, 0.8f, 900f);
	private static int travelFrameTime;
	private static float travelFrameSeconds = 0.025f;

	private static void BeginTravel(MouseTravel travel)
	{
		Vector2 cursor = UIManager.GetCursorPosition();
		travel.X = travel.Y = 0f;
		travel.LastX = cursor.x;
		travel.LastY = cursor.y;
		travel.On = true;
	}

	// Once per frame, before the gestures.
	private static void TickTravelFrame()
	{
		int now = System.Environment.TickCount;
		int elapsed = now - travelFrameTime;
		travelFrameTime = now;
		if (elapsed >= 0 && elapsed < 250)
			travelFrameSeconds += (elapsed / 1000f - travelFrameSeconds) * 0.1f;
	}

	// Counts the cursor's move since the last call (the frame's step only: a gesture is
	// also run on mouse events, which must not count the same move twice).
	private static void CountTravel(MouseTravel travel)
	{
		if (!inputSmoothingTick) return;
		if (!travel.On)
		{
			BeginTravel(travel);
			return;
		}
		Vector2 cursor = UIManager.GetCursorPosition();
		float dx = cursor.x - travel.LastX, dy = cursor.y - travel.LastY;
		travel.LastX = cursor.x;
		travel.LastY = cursor.y;
		float distance = (float)Math.Sqrt(dx * dx + dy * dy);
		if (!(distance > 0f) || float.IsNaN(distance) || float.IsInfinity(distance)) return;
		float speed = distance / Math.Max(0.004f, travelFrameSeconds);
		float quick = Math.Max(0f, Math.Min(1f, (speed - TravelSlowSpeed) / (travel.FastSpeed - TravelSlowSpeed)));
		float gain = travel.SlowGain + (travel.FastGain - travel.SlowGain) * quick;
		travel.X += dx * gain;
		travel.Y += dy * gain;
	}

	private static float TiltTravel(float travel)
	{
		if (travel > TiltDeadTravel) return travel - TiltDeadTravel;
		if (travel < -TiltDeadTravel) return travel + TiltDeadTravel;
		return 0f;
	}

	public const uint CtrlDragCursor = 4104u; // flèche haut/bas (SizeNS)

	public static Dictionary<GameObject, float> ctrlStartHeights = new Dictionary<GameObject, float>();

	public const string ModBuild = "Better Build V4";

	public static List<string> logBuf = new List<string>();

	public static int logSeq;

	public static int logCounter;

	public static string N(GameObject o)
	{
		if (o == null)
		{
			return "null";
		}
		return o.GetType().Name + "#" + (o.ObjectId.Value % 100000);
	}

	public static void Log(string msg)
	{
		logSeq++;
		logBuf.Add(logSeq + " " + msg);
		if (logBuf.Count > 400)
		{
			logBuf.RemoveRange(0, 100);
		}
	}

    // ---- What the game says of where an object stands, shown by Ctrl+L.
    // Asked to find why a wall object slid low on its wall with Alt goes dark (seen in game
    // from about half the wall's height down): the game lights an object by the floor and
    // the room it files it under, and how it files it is the engine's, not in its scripts.
    // The object held, else the last one taken in the hand or slid along a wall.
    private static GameObject reportObj;
    private static string placeReport = "";

    private static string F2(float value)
    {
        return value.ToString("F2");
    }

    // Measured before the log is written to disk, so that the file has it too.
    private static void MeasurePlaceReport()
    {
        placeReport = "";
        GameObject obj = Alive(altHeldObj) ? altHeldObj : reportObj;
        if (!Alive(obj)) return;
        List<string> lines = new List<string>();
        try
        {
            Matrix44 pose = Objects.GetTransform(obj.ObjectId);
            Vector3 at = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
            lines.Add(N(obj));
            lines.Add("y=" + F2(at.y) + " vu=" + F2(GetDecoPosition(obj).y));
            Lot lot = LotManager.GetLotAtPoint(at);
            if (lot != null)
            {
                LotDisplayLevelInfo shown = World.LotGetDisplayLevelInfo(lot.LotId);
                lines.Add("niveaux " + shown.mMin + ".." + shown.mMax + " vu " + shown.mCurrent);
                string floors = "sols";
                for (int level = shown.mMin; level <= shown.mMax && level < shown.mMin + 4; level++)
                    floors += " " + F2(World.GetLevelHeight(at.x, at.z, level));
                lines.Add(floors);
            }
            lines.Add("jeu etage=" + Objects.GetLevel(obj.ObjectId) + " piece=" + Objects.GetRoomId(obj.ObjectId)
                + " h=" + F2(Objects.GetHeightAboveFloor(obj.ObjectId)));
            lines.Add("objet etage=" + (obj.Level == int.MaxValue ? "?" : obj.Level.ToString()) + " piece=" + obj.RoomId);
            LotLocation point = new LotLocation();
            World.GetLotLocation(at, ref point);
            lines.Add("point etage=" + point.mLevel + " piece=" + point.mRoom);
            lines.Add("mural=" + (obj.IsWallObject ? "oui" : "non") + " haut-bas="
                + (World.ObjectCanBeMovedUpAndDownOnWall(obj.ObjectId) ? "oui" : "non"));
            string wallLevel = WallLevelReport(obj);
            if (wallLevel != null) lines.Add(wallLevel);
        }
        catch (ResetException) { throw; }
        catch (Exception ex) { lines.Add("mesure: " + ex.Message); }
        foreach (string line in lines)
        {
            Log("LIEU " + line);
            placeReport += line + "\n";
        }
    }

    public static void ShowLog()
    {
        // The last word of the floor check and of Alt, shown whole (wrapped), above.
        List<string> keys = new List<string>();
        string keyLines = "";
        foreach (string mark in new string[] { " ETAGE ", " MUR pose ", " MUR au sol ", " ALT ", " HAUTEUR " })
        {
            for (int i = logBuf.Count - 1; i >= 0 && i >= logBuf.Count - 400; i--)
            {
                if (logBuf[i].IndexOf(mark) < 0) continue;
                keys.Add(logBuf[i]);
                string line = logBuf[i];
                if (line.Length > 400) line = line.Substring(0, 397) + "...";
                for (int at = 40; at < line.Length; at += 41) line = line.Insert(at, "\n");
                keyLines += line + "\n";
                break;
            }
        }
        string tail = "";
        // The measure's own lines are shown apart, above: the last other lines here.
        List<string> others = new List<string>();
        for (int i = logBuf.Count - 1; i >= 0 && others.Count < 3; i--)
        {
            if (logBuf[i].IndexOf(" LIEU ") < 0 && !keys.Contains(logBuf[i])) others.Insert(0, logBuf[i]);
        }
        foreach (string other in others)
        {
            string line = other;
            if (line.Length > 64) line = line.Substring(0,61) + "...";
            if (line.Length > 32) line = line.Substring(0,32) + "\n" + line.Substring(32);
            tail += line + "\n";
        }
        if (tail.Length == 0 && keyLines.Length == 0) tail = "Aucune action.";
        tail = keyLines + tail;
        SimpleMessageDialog.Show(ModBuild,
            (BBGesturesOn ? "Raccourcis : actifs" : "Raccourcis : inactifs") + "\n" +
            "Objet tenu : " + (Alive(altHeldObj) ? "oui" : "non") + "\n\n" +
            (placeReport.Length != 0 ? placeReport + "\n" : "") + tail +
            "\nJournal complet exporte sur disque.");
    }

	// ---- Verrou d'orientation : l'objet garde son angle tant qu'on ne l'a pas lâché ----
	public static bool rotLockActive;

	public static GameObject rotLockObj;

	public static Matrix44 rotLockMatrix;

	public static int rotLockFrames;

	// Pose de l'objet tenu tant que Ctrl n'est PAS enfoncé (avant que le moteur ne commence à le tourner).
	public static GameObject snapObj;

	public static Matrix44 snapMatrix;

	public static int rotatedEvents;

	// L'orientation choisie survit à la pose et aux reprises de l'objet.
	private static Dictionary<GameObject, Matrix44> objectOrientations = new Dictionary<GameObject, Matrix44>();
	private static GameObject orientationObj;
	private static Matrix44 orientationAtPickup;
	private static int orientationHoldFrames;
	private static int nativeRotationFrames;
	private static Dictionary<GameObject, GameObject> surfaceOwners = new Dictionary<GameObject, GameObject>();
	private static Dictionary<GameObject, Slot> surfaceSlots = new Dictionary<GameObject, Slot>();

	private static void RememberOrientation(GameObject obj, Matrix44 pose)
	{
		if (!Alive(obj) || !ValidY(pose.pos.y))
		{
			return;
		}
		objectOrientations[obj] = pose;
		if (rotLockObj == obj)
		{
			rotLockMatrix = pose;
		}
		if (smoothTiltOp != null && smoothTiltOp.obj == obj && !smoothTiltActive)
		{
			smoothTiltPose = pose;
		}
	}

	private static bool ObserveBeforePickup(object sender, World.HandToolEventArgs args)
	{
		GameObject obj = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		if (init && Alive(obj) && !objectOrientations.ContainsKey(obj))
		{
			RememberOrientation(obj, GetDecoTransform(obj.ObjectId));
		}
		// Observateur en TÊTE : le dernier délégué existant garde la décision d'autorisation.
		return false;
	}

	private static void TrackHeldOrientation(GameObject obj)
	{
		if (!Alive(obj))
		{
			orientationHoldFrames = 30;
			return;
		}
		if (!objectOrientations.ContainsKey(obj))
		{
			RememberOrientation(obj, GetDecoTransform(obj.ObjectId));
		}
		Matrix44 pose;
		if (!objectOrientations.TryGetValue(obj, out pose))
		{
			return;
		}
		orientationObj = obj;
		orientationAtPickup = pose;
		orientationHoldFrames = 30;
		nativeRotationFrames = 0;
		ApplyRememberedOrientation(obj);
		Log("ANGLE reprise " + N(obj));
	}

	private static void ApplyRememberedOrientation(GameObject obj)
	{
		Matrix44 pose;
		if (!init || !Alive(obj) || !AllowsDecoTilt(obj) || (obj == orientationObj && nativeRotationFrames > 0)
			|| !objectOrientations.TryGetValue(obj, out pose))
		{
			return;
		}
		// For a second after , or . the game's turn is taken, however many frames it lasts.
		if (KeyRotationRecent() && (obj == orientationObj || obj == altHeldObj))
		{
			RememberNativeOrientation(obj);
			return;
		}
		Matrix44 current = GetDecoTransform(obj.ObjectId);
		if (OrientationChanged(current, pose))
		{
			int steps = GameTurnSteps(current, pose);
			if (steps != 0)
			{
				pose = KeepGameTurn(obj, pose, steps);
				if (!OrientationChanged(current, pose)) return;
			}
			pose.pos = current.pos;
			SetDecoTransform(obj, pose);
		}
	}

	// ---- The game's own turn: , and . (45 degrees a press) ----
	// Those keys belong to the hand tool's trigger map, which takes them before anything
	// else: Better Build never sees them. The turn is known by its result instead: the
	// object's heading moved by a whole number of eighths of a turn (a key press, or the game
	// facing it to another wall: its own decision either way). The remembered pose, tilt
	// included, is turned the same way and kept, instead of the game's turn being undone.
	private const float GameTurnStep = (float)(Math.PI / 4.0);
	private const float GameTurnTolerance = (float)(4.0 * Math.PI / 180.0);

	// Eighths of a turn (with their sign) between two poses about the vertical, or 0.
	private static int GameTurnSteps(Matrix44 current, Matrix44 remembered)
	{
		float a = Heading(current);
		float b = Heading(remembered);
		if (float.IsNaN(a) || float.IsNaN(b)) return 0;
		double d = a - b;
		while (d > Math.PI) d -= 2.0 * Math.PI;
		while (d <= -Math.PI) d += 2.0 * Math.PI;
		int steps = (int)Math.Round(d / GameTurnStep);
		if (steps == 0 || Math.Abs(d - steps * GameTurnStep) > GameTurnTolerance) return 0;
		return steps;
	}

	private static Matrix44 KeepGameTurn(GameObject obj, Matrix44 pose, int steps)
	{
		pose = TurnedAboutVertical(pose, steps * GameTurnStep);
		RememberOrientation(obj, pose);
		Log("ROTATION jeu gardee " + (steps * 45) + " " + N(obj));
		return pose;
	}

	// Angle of a pose about the vertical, its tilt left aside: the twist of a swing-twist
	// split of the rotation (right, up and at are the object's axes in the world).
	private static float Heading(Matrix44 m)
	{
		float rx = m.right.x, ry = m.right.y, rz = m.right.z;
		float ux = m.up.x, uy = m.up.y, uz = m.up.z;
		float ax = m.at.x, ay = m.at.y, az = m.at.z;
		// Axes of the other hand: made a rotation first (both poses compared alike).
		float det = rx * (uy * az - uz * ay) - ry * (ux * az - uz * ax) + rz * (ux * ay - uy * ax);
		if (det < 0f) { rx = -rx; ry = -ry; rz = -rz; }
		float w, y, s;
		float trace = rx + uy + az;
		if (trace > 0f) { s = 2f * (float)Math.Sqrt(1f + trace); w = 0.25f * s; y = (ax - rz) / s; }
		else if (rx > uy && rx > az) { s = 2f * (float)Math.Sqrt(1f + rx - uy - az); w = (uz - ay) / s; y = (ux + ry) / s; }
		else if (uy > az) { s = 2f * (float)Math.Sqrt(1f + uy - rx - az); w = (ax - rz) / s; y = 0.25f * s; }
		else { s = 2f * (float)Math.Sqrt(1f + az - rx - uy); w = (ry - ux) / s; y = (ay + uz) / s; }
		if (float.IsNaN(w) || float.IsNaN(y) || Math.Abs(w) + Math.Abs(y) < 0.0001f) return float.NaN;
		return 2f * (float)Math.Atan2(y, w);
	}

	private static Matrix44 TurnedAboutVertical(Matrix44 m, float angle)
	{
		float c = (float)Math.Cos(angle);
		float s = (float)Math.Sin(angle);
		m.right = TurnedAboutVertical(m.right, c, s);
		m.up = TurnedAboutVertical(m.up, c, s);
		m.at = TurnedAboutVertical(m.at, c, s);
		return m;
	}

	private static Vector4 TurnedAboutVertical(Vector4 v, float c, float s)
	{
		float x = v.x * c + v.z * s;
		float z = v.z * c - v.x * s;
		v.x = x;
		v.z = z;
		return v;
	}

	private static void TickHeldOrientation()
	{
		if (!Alive(orientationObj))
		{
			orientationObj = null;
			return;
		}
		if (nativeRotationFrames > 0)
		{
			RememberNativeOrientation(orientationObj);
			nativeRotationFrames--;
		}
		if (altHeldObj != orientationObj && --orientationHoldFrames <= 0)
		{
			orientationObj = null;
			return;
		}
		ApplyRememberedOrientation(orientationObj);
		ApplySurfaceHeight(orientationObj);
	}

	private static bool HasSurfaceSlot(GameObject obj)
	{
		if (!Alive(obj))
		{
			return false;
		}
		GameObject owner;
		if (surfaceOwners.TryGetValue(obj, out owner))
		{
			return Alive(owner);
		}
		return obj.Parent != null && !IsContinuousScaleCarrier(obj.Parent as GameObject);
	}

	private static bool UsesSurfaceHeight(GameObject obj)
	{
		return !modAlt && HasSurfaceSlot(obj)
			&& !(ctrlDragActive && ctrlPoseObj == obj)
			&& !(smoothTiltActive && smoothTiltOp != null && smoothTiltOp.obj == obj);
	}

	private static void ApplySurfaceHeight(GameObject obj)
	{
		GameObject owner;
		Slot slot;
		if (!UsesSurfaceHeight(obj) || !surfaceOwners.TryGetValue(obj, out owner) || !Alive(owner)
			|| !surfaceSlots.TryGetValue(obj, out slot))
		{
			return;
		}
		float y = owner.GetPositionOfSlot(slot).y;
		if (!ValidY(y))
		{
			return;
		}
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		if (Math.Abs(pose.pos.y - y) > 0.0005f)
		{
			pose.pos.y = y;
			SetDecoTransform(obj, pose);
		}
	}

	private static void OnSurfaceMovement(object sender, World.HandToolEventArgs args)
	{
		if (continuousScaleSync || continuousWallPlacementTarget != null) return;
		World.HandToolSlotEventArgs slot = args as World.HandToolSlotEventArgs;
		GameObject obj = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		if (slot == null || !Alive(obj))
		{
			return;
		}
		GameObject owner = slot.ObjectWithSlotId.ObjectFromId<GameObject>();
		if (IsContinuousScaleCarrier(owner)) return;
		bool entering = !surfaceOwners.ContainsKey(obj) || surfaceOwners[obj] != owner;
		surfaceOwners[obj] = owner;
		surfaceSlots[obj] = slot.SlotToQuery;
		TrackAltObject(obj);
		ApplyRememberedOrientation(obj);
		ApplySurfaceHeight(obj);
		if (entering)
		{
			Log("SLOT entrée " + N(obj) + " libre=" + GetObjectHeight(obj));
		}
	}

	private static void OnSurfacePlacement(object sender, World.HandToolEventArgs args)
	{
		World.HandToolSlotEventArgs attachment = args as World.HandToolSlotEventArgs;
		if (continuousScaleSync
			|| (attachment != null && IsContinuousScaleCarrier(attachment.ObjectWithSlotId.ObjectFromId<GameObject>())))
		{
			// EA also sends Changed(InvalidObjectGuid) after this slot callback.
			// An internal reattachment is not a user drop.
			placementValidityRefresh = true;
			return;
		}
		OnSurfaceMovement(sender, args);
		GameObject obj = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		if (smoothTiltActive && smoothTiltOp != null && smoothTiltOp.obj == obj)
		{
			EndSmoothTilt();
			smoothTiltWaitRelease = AnySmoothGestureKeyDown();
		}
		NoteDragPlacement(obj);
		nativePlacementSeen = true;
		ApplySurfaceHeight(obj);
	}

	private static void OnSurfaceExit(object sender, World.HandToolEventArgs args)
	{
		if (continuousScaleSync || continuousWallPlacementTarget != null) return;
		World.HandToolSlotEventArgs attachment = args as World.HandToolSlotEventArgs;
		if (attachment != null && IsContinuousScaleCarrier(attachment.ObjectWithSlotId.ObjectFromId<GameObject>())) return;
		GameObject obj = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		if (!Alive(obj) || IsContinuousScaleCarrier(obj))
		{
			return;
		}
		// Le parent natif peut encore être renseigné pendant ce callback.
		surfaceOwners[obj] = null;
		surfaceSlots.Remove(obj);
		TrackAltObject(obj);
		float y;
		if (objectHeights.TryGetValue(obj, out y) && ValidY(y))
		{
			Matrix44 pose = GetDecoTransform(obj.ObjectId);
			pose.pos.y = y;
			SetDecoTransform(obj, pose);
			heightHoldObj = obj;
			heightHoldY = y;
			heightHoldFrames = 30;
		}
		ApplyRememberedOrientation(obj);
		Log("SLOT sortie " + N(obj) + " libre=" + GetObjectHeight(obj));
	}

	private static void AttachPlacementHooks()
	{
		placementValidityRefresh = false;
		World.OnHandToolPlacementValidityChangedCallback -= OnPlacementValidityChanged;
		World.OnHandToolPlacementValidityChangedCallback += OnPlacementValidityChanged;
		World.HandToolAllowUserPickupCallback -= ObserveBeforePickup;
		World.HandToolAllowUserPickupCallback = (World.HandToolQueryEventHandler)Delegate.Combine(
			new World.HandToolQueryEventHandler(ObserveBeforePickup), World.HandToolAllowUserPickupCallback);
		World.OnHandToolMovementInSlotCallback -= OnSurfaceMovement;
		World.OnHandToolMovementInSlotCallback += OnSurfaceMovement;
		World.OnHandToolPlacementInSlotCallback -= OnSurfacePlacement;
		World.OnHandToolPlacementInSlotCallback += OnSurfacePlacement;
		World.OnHandToolUnslottedCallback -= OnSurfaceExit;
		World.OnHandToolUnslottedCallback += OnSurfaceExit;
	}

	private const float SmoothTiltDegreesPerPixel = 0.25f;
	private const uint SmoothScaleTrigger = 0x5343414C;
	private const float SmoothScaleLogPerPixel = 0.005f;
	private const float MinObjectScale = 0.01f;
	private const float MaxObjectScale = 100f;
	// User reference: laundry teddy at 0.063, longest side 0.40586565 m.
	private const float MinObjectExtent = 0.02557f;
	private static bool smoothScaleKeyDown;
	private static float smoothScaleLog;
	private static float smoothScaleMinimum;
	private static bool smoothTiltKeyDown;
	private static bool smoothTiltActive;
	private static bool smoothTiltWaitRelease;
	private static DecoUndoOp smoothTiltOp;
	private static Matrix44 smoothTiltPose;
	private static float smoothTiltStartX;
	private static float smoothTiltStartY;
	private static int smoothTiltHoldFrames;
	// Size is now a separate CAS bone channel, never an object matrix scale.
	private const bool SmoothScaleBackendReady = true;
	private static void RememberNativeOrientation(GameObject obj)
	{
		Matrix44 current = GetDecoTransform(obj.ObjectId);
		RememberOrientation(obj, current);
	}

	private static void SetSmoothScaleKey(bool down)
	{
		if (down && !smoothScaleKeyDown && IsWindowWithCutout(altHeldObj))
		{
			Log("FENETRE taille suspendue: ouverture native non synchronisee");
			StyledNotification.Show(new Format("Fenêtres : le redimensionnement est suspendu tant que l'ouverture dans le mur ne suit pas le cadre. Les rideaux restent redimensionnables.", (NotificationStyle)2));
		}
		if (smoothScaleKeyDown != down) Log(down ? "TAILLE touche appui" : "TAILLE touche relache");
		smoothScaleKeyDown = down;
		if (!down)
		{
			if (!AnySmoothGestureKeyDown()) smoothTiltWaitRelease = false;
			if (smoothTiltActive && smoothTiltOp.scaleOnly) EndSmoothTilt();
			if (altHeldObj != null) continuousFailures.Remove(altHeldObj);
			return;
		}
		nativeRotationFrames = 0;
		if (Alive(altHeldObj)) EnsureContinuousScale(altHeldObj);
		HandleSmoothTilt();
	}

	private static float GetMinimumObjectScale(GameObject obj)
	{
		try
		{
			BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
			float x = bounds.max.x - bounds.min.x;
			float y = bounds.max.y - bounds.min.y;
			float z = bounds.max.z - bounds.min.z;
			if (float.IsNaN(x) || float.IsInfinity(x) || x < 0f
				|| float.IsNaN(y) || float.IsInfinity(y) || y < 0f
				|| float.IsNaN(z) || float.IsInfinity(z) || z < 0f) return 1f;
			float extent = Math.Max(x, Math.Max(y, z));
			if (extent <= 0.000001f) return 1f;
			// Local bounds are unscaled and independent of camera/orientation.
			// Naturally tiny objects keep their original size as their floor.
			return Math.Max(MinObjectScale, Math.Min(1f, MinObjectExtent / extent));
		}
		catch (ResetException) { throw; }
		catch (Exception ex) { Log("TAILLE limite dimensions: " + ex.Message); return 1f; }
	}

	private static bool OrientationChanged(Matrix44 before, Matrix44 after)
	{
		return Math.Abs(before.right.x - after.right.x) + Math.Abs(before.right.y - after.right.y)
			+ Math.Abs(before.right.z - after.right.z) + Math.Abs(before.up.x - after.up.x)
			+ Math.Abs(before.up.y - after.up.y) + Math.Abs(before.up.z - after.up.z)
			+ Math.Abs(before.at.x - after.at.x) + Math.Abs(before.at.y - after.at.y)
			+ Math.Abs(before.at.z - after.at.z) > 0.00001f;
	}

	private static void SetSmoothTiltKey(bool down)
	{
		smoothTiltKeyDown = down;
		if (down)
		{
			nativeRotationFrames = 0;
		}
		if (!down)
		{
			if (!AnySmoothGestureKeyDown()) smoothTiltWaitRelease = false;
			if (smoothTiltActive && !smoothTiltOp.scaleOnly && !IsPlaneMove(smoothTiltOp)) EndSmoothTilt();
			return;
		}
		HandleSmoothTilt();
	}

	private static void EndSmoothTilt()
	{
		if (!smoothTiltActive)
		{
			return;
		}
		if (smoothTiltOp.scaleOnly)
		{
			smoothTiltOp.scaleAfter = FinishContinuousScaleGesture(smoothTiltOp.obj);
			if (smoothTiltOp.wallScale)
			{
				smoothTiltPose = WallScalePose(smoothTiltOp.before, smoothTiltOp.wallScaleOffset,
					smoothTiltOp.scaleBefore, smoothTiltOp.scaleAfter);
				smoothTiltOp.after = smoothTiltPose;
				SetDecoTransform(smoothTiltOp.obj, smoothTiltPose);
				RememberWallScaleHeight(smoothTiltOp.obj, smoothTiltPose);
			}
			Log("TAILLE " + smoothTiltOp.scaleBefore.ToString("F3") + " -> " + smoothTiltOp.scaleAfter.ToString("F3"));
			if (smoothTiltOp.wallScale) ReportWallScaleMeasure();
		}
		if (IsPlaneMove(smoothTiltOp) || smoothTiltOp.wallScale)
		{
			wallPositionHold = true;
			wallReleaseX = UIManager.GetCursorPosition().x;
			wallReleaseY = UIManager.GetCursorPosition().y;
			// These gestures move the object without a native Movement callback.
			// Ctrl must start here, not at the pickup snapshot from before Alt/size.
			if (altHeldObj == smoothTiltOp.obj && Alive(smoothTiltOp.obj))
			{
				snapObj = smoothTiltOp.obj;
				snapMatrix = smoothTiltPose;
			}
		}
		smoothTiltActive = false;
		smoothTiltHoldFrames = 30;
		if (pendingOp == smoothTiltOp)
		{
			FinalizePendingOp();
		}
		Log((smoothTiltOp.scaleOnly ? "TAILLE fin " : smoothTiltOp.freeMove ? "ALT taille fin " : smoothTiltOp.wallMove ? "MUR fin " : "ROTATION fin ") + N(smoothTiltOp.obj));
	}

	private static bool HandleSmoothTilt()
	{
		GameObject obj = altHeldObj;
		bool scaling = smoothScaleKeyDown;
		bool movingWall = WallMoveRequested();
		bool movingFree = ScaledFreeMoveRequested();
		bool movingPlane = movingWall || movingFree;
		if ((scaling && (!SmoothScaleBackendReady || IsWindowWithCutout(obj)))
			|| (!scaling && !movingPlane && !AllowsDecoTilt(obj)))
		{
			EndSmoothTilt();
			return false;
		}
		if (!init || (!smoothTiltKeyDown && !scaling && !movingPlane) || smoothTiltWaitRelease
			|| modCtrl || (modAlt && !movingPlane) || !Alive(obj))
		{
			EndSmoothTilt();
			return false;
		}
		if (scaling && !EnsureContinuousScale(obj)) return false;
		if (!smoothTiltActive || smoothTiltOp.obj != obj || smoothTiltOp.scaleOnly != scaling
			|| smoothTiltOp.wallMove != movingWall || smoothTiltOp.freeMove != movingFree)
		{
			EndSmoothTilt();
			if (ctrlDragActive)
			{
				EndCtrlDrag(false);
			}
			FinishNativeReplay();
			FinalizePendingOp();
			ApplyRememberedOrientation(obj);
			Matrix44 before = GetDecoTransform(obj.ObjectId);
			float height = UsesSurfaceHeight(obj) ? before.pos.y : GetObjectHeight(obj);
			if (!ValidY(before.pos.y) || !ValidY(height))
			{
				return false;
			}
			float size = GetContinuousScale(obj);
			if (scaling && (float.IsNaN(size) || float.IsInfinity(size) || size <= 0.00001f))
			{
				return false;
			}
			before.pos.y = height;
			DecoUndoOp previousTilt = smoothTiltOp;
			smoothTiltOp = new DecoUndoOp();
			smoothTiltOp.obj = obj;
			smoothTiltOp.before = before;
			smoothTiltOp.after = before;
			smoothTiltOp.snapBefore = nUndo;
			smoothTiltOp.rotationOnly = true;
			smoothTiltOp.scaleOnly = scaling;
			smoothTiltOp.scaleBefore = size;
			smoothTiltOp.scaleAfter = size;
			if (movingWall && !BeginWallMove(smoothTiltOp))
			{
				smoothTiltOp = previousTilt;
				return false;
			}
			if (movingFree && !BeginScaledFreeMove(smoothTiltOp))
			{
				smoothTiltOp = previousTilt;
				return false;
			}
			if (scaling)
				smoothTiltOp.wallScale = TryWallScaleOffset(obj, before, size, out smoothTiltOp.wallScaleOffset);
			if (smoothTiltOp.wallScale) BeginWallScaleMeasure();
			if (!IsPlaneMove(smoothTiltOp)) wallPositionHold = false;
			if (previousTilt != null && previousTilt.obj == obj && !previousTilt.placedAfterCopy
				&& previousTilt.snapBefore == nUndo && undoOps.Contains(previousTilt))
			{
				smoothTiltOp.previousTilt = previousTilt;
			}
			pendingOp = smoothTiltOp;
			smoothTiltPose = before;
			smoothTiltStartX = UIManager.GetCursorPosition().x;
			smoothTiltStartY = UIManager.GetCursorPosition().y;
			BeginTravel(tiltTravel);
			smoothScaleLog = 0f;
			// Do not jump an old undersized object up merely on key press; it can
			// grow again but cannot shrink below its starting size in this gesture.
			smoothScaleMinimum = scaling ? Math.Min(size, GetMinimumObjectScale(obj)) : MinObjectScale;
			smoothTiltActive = true;
			rotLockActive = false;
			postDropFrames = 0;
			heightHoldFrames = 0;
			Log((scaling ? "TAILLE début " : smoothTiltOp.freeMove ? "ALT taille debut libre " : smoothTiltOp.wallMove ? "MUR debut ALT " : "ROTATION début ") + N(obj));
			if (scaling) Log("TAILLE minimum " + smoothScaleMinimum.ToString("F3"));
			if (smoothTiltOp.wallScale) Log("TAILLE ancrage mur " + PickVector(smoothTiltOp.wallScaleOffset));
		}
		if (scaling)
		{
			float startScale = smoothTiltOp.scaleBefore;
			float mouseY = UIManager.GetCursorPosition().y;
			float targetLog = (smoothTiltStartY - mouseY) * SmoothScaleLogPerPixel;
			float boundedLog = Math.Max((float)Math.Log(smoothScaleMinimum / startScale), Math.Min((float)Math.Log(MaxObjectScale / startScale), targetLog));
			// Discard motion beyond a limit: reversing the mouse works immediately,
			// without having to travel back through the excess distance.
			if (boundedLog != targetLog) smoothTiltStartY = mouseY + boundedLog / SmoothScaleLogPerPixel;
			targetLog = boundedLog;
			if (inputSmoothingTick) smoothScaleLog += (targetLog - smoothScaleLog) * DragSmoothing;
			smoothTiltPose = smoothTiltOp.before;
			smoothTiltOp.scaleAfter = Math.Max(smoothScaleMinimum, Math.Min(MaxObjectScale, startScale * (float)Math.Exp(smoothScaleLog)));
			RequestContinuousScale(obj, smoothTiltOp.scaleAfter);
			if (smoothTiltOp.wallScale)
				smoothTiltPose = WallScalePose(smoothTiltOp.before, smoothTiltOp.wallScaleOffset, startScale, GetContinuousScale(obj));
		}
		else if (IsPlaneMove(smoothTiltOp)) UpdateWallMove(smoothTiltOp);
		else
		{
			CountTravel(tiltTravel);
			float pitch = -TiltTravel(tiltTravel.Y) * SmoothTiltDegreesPerPixel;
			float roll = TiltTravel(tiltTravel.X) * SmoothTiltDegreesPerPixel;
			smoothTiltPose = RotateRoll(RotatePitch(smoothTiltOp.before, pitch), roll);
		}
		if (!IsPlaneMove(smoothTiltOp) && !smoothTiltOp.wallScale) smoothTiltPose.pos = smoothTiltOp.before.pos;
		smoothTiltOp.after = smoothTiltPose;
		if ((OrientationChanged(smoothTiltOp.before, smoothTiltPose)
			|| (IsPlaneMove(smoothTiltOp) && (Math.Abs(smoothTiltPose.pos.x - smoothTiltOp.before.pos.x)
				+ Math.Abs(smoothTiltPose.pos.y - smoothTiltOp.before.pos.y) + Math.Abs(smoothTiltPose.pos.z - smoothTiltOp.before.pos.z) > 0.00001f))
			|| (scaling && Math.Abs(smoothTiltOp.scaleAfter - smoothTiltOp.scaleBefore) > 0.00001f)) && copiedHeightDrag != smoothTiltOp)
		{
			ForgetDragPlacement();
			copiedHeightDrag = smoothTiltOp;
		}
		if (!HasSurfaceSlot(obj) || modAlt)
		{
			objectHeights[obj] = smoothTiltPose.pos.y;
		}
		SetDecoTransform(obj, smoothTiltPose);
		SyncContinuousScale(obj);
		RememberOrientation(obj, smoothTiltPose);
		return true;
	}

	private static void ApplySmoothTiltPose()
	{
		if (smoothTiltOp == null)
		{
			return;
		}
		if (!Alive(smoothTiltOp.obj))
		{
			smoothTiltActive = false;
			smoothTiltOp = null;
			return;
		}
		if (!smoothTiltActive && altHeldObj != smoothTiltOp.obj && smoothTiltHoldFrames <= 0)
		{
			smoothTiltOp = null;
			return;
		}
		Matrix44 pose = smoothTiltPose;
		if (smoothTiltActive && smoothTiltOp.wallScale)
		{
			pose = WallScalePose(smoothTiltOp.before, smoothTiltOp.wallScaleOffset,
				smoothTiltOp.scaleBefore, GetContinuousScale(smoothTiltOp.obj));
			smoothTiltPose = pose;
			smoothTiltOp.after = pose;
		}
		if (!smoothTiltActive && !((IsPlaneMove(smoothTiltOp) || smoothTiltOp.wallScale) && wallPositionHold))
		{
			Matrix44 current = GetDecoTransform(smoothTiltOp.obj.ObjectId);
			if (!AllowsDecoTilt(smoothTiltOp.obj)) pose = current;
			else pose.pos = current.pos;
		}
		SetDecoTransform(smoothTiltOp.obj, pose);
	}

	private static void FinishSmoothTiltPlacement(World.HandToolEventArgs args)
	{
		World.HandToolEditEventArgs edit = args as World.HandToolEditEventArgs;
		if (smoothTiltOp == null || edit == null || ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>()) != smoothTiltOp.obj)
		{
			return;
		}
		if (edit.EditType == World.eEditTypeHandTool.kEditTypePlaced)
		{
			ApplySmoothTiltPose();
			EndSmoothTilt();
			smoothTiltHoldFrames = 30;
			smoothTiltWaitRelease = AnySmoothGestureKeyDown();
		}
		else
		{
			if (pendingOp == smoothTiltOp)
			{
				pendingOp = null;
			}
			if (edit.EditType == World.eEditTypeHandTool.kEditTypeCancelled
				|| edit.EditType == World.eEditTypeHandTool.kEditTypeDeleted)
			{
				undoOps.Remove(smoothTiltOp);
				redoOps.Remove(smoothTiltOp);
				wallPositionHold = false;
				if (smoothTiltOp.scaleOnly && edit.EditType == World.eEditTypeHandTool.kEditTypeCancelled)
					RequestContinuousScale(smoothTiltOp.obj, smoothTiltOp.scaleBefore);
			}
			smoothTiltActive = false;
			smoothTiltWaitRelease = AnySmoothGestureKeyDown();
			smoothTiltOp = null;
		}
	}

	private static void BeginNativeMouseRotation()
	{
		GameObject obj = altHeldObj;
		if (!init || !Alive(obj) || !modLmb || modCtrl || ctrlDragActive || smoothTiltKeyDown || smoothScaleKeyDown || smoothTiltActive)
		{
			return;
		}
		// Le mouvement souris arrive avant le moteur ; sa notification de rotation
		// peut n'arriver qu'au relâchement. Ouvrir la fenêtre dès le geste volontaire.
		FinalizePendingOp();
		ForgetDragPlacement();
		if (smoothTiltOp != null && smoothTiltOp.obj == obj)
		{
			smoothTiltOp = null;
		}
		if (rotLockObj == obj)
		{
			rotLockActive = false;
		}
		if (postDropObj == obj)
		{
			postDropFrames = 0;
		}
		if (nativeRotationFrames == 0)
		{
			Log("ANGLE souris " + N(obj));
		}
		nativeRotationFrames = 3;
	}

	// The game's rotation keys (, and .) when they reach the scene (the hand tool's own map
	// normally takes them first: GameTurnSteps then knows the turn by its result). That turn
	// is the player's: it is remembered, never put back to the angle held before.
	private const int KeyRotationFrames = 20;
	private const int KeyRotationMs = 1000;
	private static int keyRotationTick;
	private static bool keyRotationSeen;

	private static void NoteKeyRotation()
	{
		// (Once per press: a key held down repeats.)
		if (!KeyRotationRecent())
		{
			keyRotationSeen = false;
			Log("ROTATION touche, tenu=" + N(altHeldObj));
		}
		keyRotationTick = System.Environment.TickCount;
		if (keyRotationTick == 0) keyRotationTick = 1;
		nativeRotationFrames = KeyRotationFrames;
	}

	private static bool KeyRotationRecent()
	{
		return keyRotationTick != 0 && unchecked(System.Environment.TickCount - keyRotationTick) < KeyRotationMs;
	}

	public static void OnHandToolRotatedEvt(object sender, World.HandToolEventArgs e)
	{
		GameObject rotatedObj = ResolveDecoTarget(e.ObjectId.ObjectFromId<GameObject>());
		if (continuousWallPlacementTarget != null && rotatedObj == continuousWallPlacementTarget) return;
		if (!Alive(rotatedObj))
		{
			return;
		}
		if (KeyRotationRecent() && (orientationObj == rotatedObj || altHeldObj == rotatedObj))
		{
			if (!keyRotationSeen) Log("ROTATION jeu gardee " + N(rotatedObj));
			keyRotationSeen = true;
			nativeRotationFrames = Math.Max(nativeRotationFrames, 3);
			RememberNativeOrientation(rotatedObj);
			return;
		}
		if (altHeldObj == rotatedObj)
		{
			BeginNativeMouseRotation();
		}
		if (orientationObj == rotatedObj && nativeRotationFrames > 0)
		{
			RememberNativeOrientation(rotatedObj);
			return;
		}
		RestoreHeldAngle(e);
	}

	private static void OnHandToolRotateToMoveEvt(object sender, World.HandToolEventArgs e)
	{
		// Le retour au déplacement n'est pas une nouvelle rotation volontaire,
		// sauf juste après une touche de rotation : son angle est gardé.
		if (orientationObj != null && ResolveDecoTarget(e.ObjectId.ObjectFromId<GameObject>()) == orientationObj)
		{
			if (KeyRotationRecent())
			{
				nativeRotationFrames = Math.Max(nativeRotationFrames, 3);
				RememberNativeOrientation(orientationObj);
				return;
			}
			nativeRotationFrames = 0;
		}
		RestoreHeldAngle(e);
	}

	private static void RestoreHeldAngle(World.HandToolEventArgs e)
	{
		ApplyRememberedOrientation(ResolveDecoTarget(e.ObjectId.ObjectFromId<GameObject>()));
		if (smoothTiltOp != null && ResolveDecoTarget(e.ObjectId.ObjectFromId<GameObject>()) == smoothTiltOp.obj)
		{
			ApplySmoothTiltPose();
			return;
		}
		rotatedEvents++;
		if (rotatedEvents <= 6)
		{
			Log("ROTATED evt lock=" + rotLockActive + " ctrlActive=" + ctrlDragActive);
		}
		if (rotLockActive)
		{
			ApplyRotLock();
		}
	}

	private static void UpdateFreeSnapshot()
	{
		if (handObj == null || !Alive(handObj) || ctrlDragActive || smoothTiltActive)
		{
			return;
		}
		bool ctrl = false;
		try
		{
			ctrl = keyApiOk && (GetAsyncKeyState(17) & 0x8000) != 0;
		}
		catch (Exception)
		{
		}
		if (!ctrl)
		{
			ApplyRememberedOrientation(handObj);
			snapObj = handObj;
			snapMatrix = GetDecoTransform(handObj.ObjectId);
		}
	}

	private static void FinalizePendingOp()
	{
		if (pendingOp == null)
		{
			return;
		}
		DecoUndoOp op = pendingOp;
		pendingOp = null;
		if (!Alive(op.obj))
		{
			return;
		}
		if (!ValidY(op.before.pos.y) || !ValidY(op.after.pos.y))
		{
			Log("OP ignorée (hauteur invalide)");
			return;
		}
		if (Math.Abs(op.after.pos.y - op.before.pos.y) > 0.0005f
			|| (IsPlaneMove(op) && Math.Abs(op.after.pos.x - op.before.pos.x) + Math.Abs(op.after.pos.z - op.before.pos.z) > 0.00001f)
			|| (op.rotationOnly && OrientationChanged(op.before, op.after))
			|| (op.scaleOnly && Math.Abs(op.scaleAfter - op.scaleBefore) > 0.00001f)
			|| (op.fullPose && (OrientationChanged(op.before, op.after)
				|| Math.Abs(op.after.pos.x - op.before.pos.x) + Math.Abs(op.after.pos.z - op.before.pos.z) > 0.00001f
				|| Math.Abs(op.scaleAfter - op.scaleBefore) > 0.00001f)))
		{
			if (!op.placedAfterCopy)
			{
				op.snapAfter = nUndo;
				op.rec = !op.rotationOnly && nUndo > op.snapBefore;
			}
			op.groupId = ++groupCounter;
			op.designAfter = BBDesignDepth();
			undoOps.Add(op);
			redoOps.Clear();
			if (undoOps.Count > 50)
			{
				undoOps.RemoveAt(0);
			}
			Log("OP enregistrée " + N(op.obj) + " y " + Math.Round(op.before.pos.y, 3) + " -> " + Math.Round(op.after.pos.y, 3) + " snap=" + op.snapAfter + " rec=" + op.rec);
		}
		else
		{
			Log("OP ignorée (hauteur inchangée)");
		}
	}

	private static void ApplyRotLock()
	{
		if (!rotLockActive || !Alive(rotLockObj) || AltDown())
		{
			return;
		}
		Matrix44 cur = GetDecoTransform(rotLockObj.ObjectId);
		Matrix44 m = rotLockMatrix;
		// The game's turn (, or .) is the player's: the lock follows it.
		int steps = GameTurnSteps(cur, m);
		if (steps != 0) m = KeepGameTurn(rotLockObj, m, steps);
		rotLockMatrix = m;
		m.pos = cur.pos;
		SetDecoTransform(rotLockObj, m);
	}

	// ---- Historique annuler / rétablir (Ctrl+Z / Ctrl+Y) des montées et descentes ----
	public class DecoUndoOp
	{
		public GameObject obj;

		public Matrix44 before;

		public Matrix44 after;

		public int snapAfter;

		public int snapBefore;

		public int groupId;

		public bool rec;

		public bool startsAtCopiedHeight;

		public bool placedAfterCopy;

		public bool rotationOnly;

		public bool scaleOnly;

		// Better Build's manipulation mode (its handles other than the size one, its Straighten
		// and Cancel buttons): the object's whole pose and size, before and after.
		public bool fullPose;

		// How deep Create-a-Style's own history was when this was made (-1: its panel closed).
		public int designAfter = -1;

		public bool wallMove, wallScale, freeMove;

		public Vector3 wallPoint, wallNormal, wallMouseStart, wallScaleOffset;

		public float scaleBefore = 1f;

		public float scaleAfter = 1f;

		public DecoUndoOp previousTilt;
	}

	public static List<DecoUndoOp> undoOps = new List<DecoUndoOp>();

	public static List<DecoUndoOp> redoOps = new List<DecoUndoOp>();

	public static int nUndo;

	public static int nRedo;

	public static DecoUndoOp pendingOp;

	public static int lmbUpFrames;

	public static int redoTriggerFrames;

	public static int deferredApplyFrames;

	public static int restoreFwdFrames;

	public static bool fwdPrev;

	// La pose en mode achat et le changement de longueur de la pile native
	// arrivent séparément. Seul le glisser de l'objet réellement posé est associé.
	private static DecoUndoOp copiedHeightDrag;
	private static int placementCountFrames;
	private static bool nativePlacementSeen;
	private static List<GameObject> lastCopyTargets = new List<GameObject>();
	private static float lastCopyY;

	private static void ForgetDragPlacement()
	{
		copiedHeightDrag = null;
		placementCountFrames = 0;
		nativePlacementSeen = false;
	}

	private static void NoteDragPlacement(GameObject obj)
	{
		if (copiedHeightDrag == null || copiedHeightDrag.obj != obj || !Alive(obj))
		{
			return;
		}
		copiedHeightDrag.placedAfterCopy = true;
		copiedHeightDrag.rec = false;
		copiedHeightDrag.snapAfter = nUndo;
		UpdateTiltPlacementCounter(nUndo);
		placementCountFrames = 35;
		Log("POSE opération " + N(obj) + " pile=" + nUndo + " rotation=" + copiedHeightDrag.rotationOnly);
	}

	private static void UpdateTiltPlacementCounter(int depth)
	{
		// Several tilt gestures (Ctrl+Shift) can come before one native drop.
		DecoUndoOp op = copiedHeightDrag;
		int remaining = 50;
		while (op != null && op.rotationOnly && remaining-- > 0)
		{
			op.snapAfter = depth;
			op.placedAfterCopy = true;
			op = op.previousTilt;
		}
	}

	private static void OnHandToolEdit(object sender, World.HandToolEventArgs args)
	{
		World.HandToolEditEventArgs wallEdit = args as World.HandToolEditEventArgs;
		FinishCtrlPlacement(wallEdit);
		if (wallEdit != null && wallEdit.EditType == World.eEditTypeHandTool.kEditTypePlaced)
			CorrectScaledWallPlacement(ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>()));
		FinishSmoothTiltPlacement(args);
		GameObject editedObj = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		World.HandToolEditEventArgs orientationEdit = args as World.HandToolEditEventArgs;
		if (orientationEdit != null && Alive(editedObj))
		{
			if (orientationEdit.EditType == World.eEditTypeHandTool.kEditTypeCancelled && editedObj == orientationObj)
			{
				RememberOrientation(editedObj, orientationAtPickup);
				surfaceOwners.Remove(editedObj);
				surfaceSlots.Remove(editedObj);
			}
			else if (orientationEdit.EditType == World.eEditTypeHandTool.kEditTypeDeleted)
			{
				objectOrientations.Remove(editedObj);
				surfaceOwners.Remove(editedObj);
				surfaceSlots.Remove(editedObj);
			}
			else if (orientationEdit.EditType == World.eEditTypeHandTool.kEditTypeUndone
				|| orientationEdit.EditType == World.eEditTypeHandTool.kEditTypeRedone)
			{
				orientationObj = editedObj;
				nativeRotationFrames = 5;
				surfaceOwners.Remove(editedObj);
				surfaceSlots.Remove(editedObj);
			}
			orientationHoldFrames = 30;
			ApplyRememberedOrientation(editedObj);
			ApplySurfaceHeight(editedObj);
		}
		NoteDropHeightEdit(args);
		FinishAltPlacement(args);
		if (copiedHeightDrag == null)
		{
			return;
		}
		World.HandToolEditEventArgs edit = args as World.HandToolEditEventArgs;
		if (edit != null && edit.EditType == World.eEditTypeHandTool.kEditTypePlaced && Alive(copiedHeightDrag.obj)
			&& editedObj == copiedHeightDrag.obj)
		{
			nativePlacementSeen = true;
			NoteDragPlacement(copiedHeightDrag.obj);
		}
		else
		{
			ForgetDragPlacement();
		}
	}

	public static void OnUndoRedoChanged(object sender, EventArgs e)
	{
		World.UndoRedoStateChangeEventArgs a = e as World.UndoRedoStateChangeEventArgs;
		if (a == null)
		{
			return;
		}
		int newUndo = (int)a.UndoListLen;
		int newRedo = (int)a.RedoListLen;
		Log("NATIF undo=" + newUndo + " redo=" + newRedo + " (avant " + nUndo + "/" + nRedo + ")");
		if (newUndo == 0 && newRedo == 0)
		{
			// The game emptied its list (Buy and Build modes left, a lot changed): the
			// journal's operations stood among records that are gone. Kept, they would
			// come before the game's new ones for ever (seen in game: Ctrl+Z doing
			// nothing any more).
			if (undoOps.Count != 0 || redoOps.Count != 0) Log("JOURNAL vide avec la liste du jeu");
			undoOps.Clear();
			redoOps.Clear();
			deferredApplyOps.Clear();
		}
		else if (newUndo > nUndo && newRedo == 0)
		{
			// A new record of the game on top of fewer records than some operations of the
			// journal were made over (the game's own undone since, theirs left): those
			// operations belong to a history that is no more.
			for (int i = undoOps.Count - 1; i >= 0; i--)
			{
				if (undoOps[i].snapAfter > nUndo && undoOps[i] != copiedHeightDrag && undoOps[i] != pendingOp)
				{
					undoOps.RemoveAt(i);
				}
			}
		}
		if (newUndo > nUndo && redoTriggerFrames <= 0)
		{
			redoOps.Clear();
		}
		if (newUndo < nUndo || newRedo > nRedo)
		{
			ForgetDragPlacement();
		}
		else if (placementCountFrames > 0 && newUndo > nUndo && newRedo == 0)
		{
			copiedHeightDrag.snapAfter = newUndo;
			UpdateTiltPlacementCounter(newUndo);
		}
		nUndo = newUndo;
		nRedo = newRedo;
	}

	private static void SuppressNativeForward()
	{
		SceneMgrWindow sw = UIManager.GetSceneWindow();
		if (restoreFwdFrames <= 0)
		{
			fwdPrev = sw.mbForwardEventsToUserTools;
		}
		sw.mbForwardEventsToUserTools = false;
		restoreFwdFrames = 3;
	}

	private static void RestoreNativeForward()
	{
		if (restoreFwdFrames > 0)
		{
			UIManager.GetSceneWindow().mbForwardEventsToUserTools = fwdPrev;
			restoreFwdFrames = 0;
		}
	}

	private static void ApplyOpTransform(DecoUndoOp op, bool useAfter)
	{
		if (!Alive(op.obj))
		{
			return;
		}
		if (op.obj == dropHeightObj) StopHeightAtDrop();
		Matrix44 m = useAfter ? op.after : op.before;
		if (!ValidY(m.pos.y))
		{
			return;
		}
		if (IsPlaneMove(op))
		{
			m.pos = GetDecoTransform(op.obj.ObjectId).pos;
			float sign = useAfter ? 1f : -1f;
			m.pos.x += (op.after.pos.x - op.before.pos.x) * sign;
			m.pos.y += (op.after.pos.y - op.before.pos.y) * sign;
			m.pos.z += (op.after.pos.z - op.before.pos.z) * sign;
			wallPositionHold = false;
		}
		else if (op.rotationOnly)
		{
			m.pos = GetDecoTransform(op.obj.ObjectId).pos;
		}
		else if (op.placedAfterCopy)
		{
			// Annuler la hauteur sans défaire le placement horizontal ni l'achat.
			float height = m.pos.y;
			m = GetDecoTransform(op.obj.ObjectId);
			m.pos.y = height;
		}
		if (postDropObj == op.obj)
		{
			postDropFrames = 0;
		}
		if (heightHoldObj == op.obj)
		{
			heightHoldFrames = 0;
		}
		if (rotLockObj == op.obj)
		{
			rotLockActive = false;
		}
		float restoredHeight = m.pos.y;
		if (!op.fullPose && UsesSurfaceHeight(op.obj))
		{
			m.pos.y = GetDecoTransform(op.obj.ObjectId).pos.y;
		}
		SetDecoTransform(op.obj, m);
		if (op.scaleOnly || (op.fullPose && Math.Abs(op.scaleAfter - op.scaleBefore) > 0.00001f))
			RequestContinuousScale(op.obj, useAfter ? op.scaleAfter : op.scaleBefore);
		SyncContinuousScale(op.obj);
		RememberOrientation(op.obj, m);
		if (smoothTiltOp != null && smoothTiltOp.obj == op.obj)
		{
			smoothTiltPose = m;
		}
		if (!op.rotationOnly || IsPlaneMove(op))
		{
			objectHeights[op.obj] = restoredHeight;
		}
		if (altHeightActive && altHeldObj == op.obj)
		{
			altHeldY = m.pos.y;
		}
		if (placedHeights.ContainsKey(op.obj))
		{
			placedHeights[op.obj] = m.pos.y;
		}
	}

	public static int groupCounter;

	// The operations of objects that are gone (sold, deleted) taken out: one of them on top
	// used up an undo for nothing, and kept the game's own from its turn.
	private static void PruneHistory(List<DecoUndoOp> list)
	{
		for (int i = list.Count - 1; i >= 0; i--)
		{
			if (!Alive(list[i].obj))
			{
				list.RemoveAt(i);
			}
		}
	}

	private static void PrepareHistoryReplay()
	{
		nativeRotationFrames = 0;
		EndSmoothTilt();
		wallPositionHold = false;
		smoothTiltWaitRelease = AnySmoothGestureKeyDown();
		ForgetDragPlacement();
		FinishNativeReplay();
		RestoreNativeForward();
		if (ctrlDragActive)
		{
			EndCtrlDrag(false);
		}
		FinalizePendingOp();
		// Le Ctrl du raccourci peut rester enfoncé avec le clic après l'annulation.
		waitForDragRelease = modCtrl;
	}

	public static void HandleUndoTrigger()
	{
		PrepareHistoryReplay();
		PruneHistory(undoOps);
		Log("HUT pend=" + (pendingOp != null) + " ops=" + undoOps.Count + " nUndo=" + nUndo + " hand=" + N(handObj));
		if (undoOps.Count == 0)
		{
			Log("UNDO: rien à faire côté deco (main=" + N(handObj) + " ops=" + undoOps.Count + ")");
			return;
		}
		DecoUndoOp op = undoOps[undoOps.Count - 1];
		if (handObj != null && handObj != op.obj)
		{
			Log("UNDO natif: un autre objet en main " + N(handObj));
			return;
		}
		// Its turn only when the game's list is exactly as long as when it was made: longer,
		// the game's own operations made since come first; shorter, the game's turn too.
		if (nUndo != op.snapAfter)
		{
			Log("UNDO natif " + N(op.obj) + " pile=" + nUndo + " snap=" + op.snapAfter + " poseCopie=" + op.placedAfterCopy);
			return;
		}
		int gid = op.groupId;
		int count = 0;
		while (undoOps.Count > 0 && undoOps[undoOps.Count - 1].groupId == gid)
		{
			DecoUndoOp o = undoOps[undoOps.Count - 1];
			undoOps.RemoveAt(undoOps.Count - 1);
			ApplyOpTransform(o, false);
			if (o.rec)
			{
				deferredApplyOps.Add(o);
			}
			redoOps.Add(o);
			count++;
		}
		Log("UNDO deco " + N(op.obj) + " y=" + Math.Round(op.before.pos.y, 3) + " groupe=" + gid + " objets=" + count + " rec=" + op.rec);
		if (op.rec)
		{
			deferredUseAfter = false;
			deferredApplyFrames = 5;
		}
		else
		{
			SuppressNativeForward();
		}
	}

	public static void HandleRedoTrigger()
	{
		PrepareHistoryReplay();
		PruneHistory(redoOps);
		redoTriggerFrames = 10;
		if (redoOps.Count == 0)
		{
			return;
		}
		DecoUndoOp op = redoOps[redoOps.Count - 1];
		if (handObj != null && handObj != op.obj)
		{
			return;
		}
		int expected = op.rec ? op.snapAfter - 1 : op.snapAfter;
		if (nUndo != expected)
		{
			Log("REDO natif (nUndo=" + nUndo + " attendu=" + expected + ")");
			return;
		}
		int gid = op.groupId;
		int count = 0;
		while (redoOps.Count > 0 && redoOps[redoOps.Count - 1].groupId == gid)
		{
			DecoUndoOp o = redoOps[redoOps.Count - 1];
			redoOps.RemoveAt(redoOps.Count - 1);
			undoOps.Add(o);
			ApplyOpTransform(o, true);
			if (op.rec)
			{
				deferredApplyOps.Add(o);
			}
			count++;
		}
		if (op.rec)
		{
			deferredUseAfter = true;
			deferredApplyFrames = 5;
		}
		else
		{
			SuppressNativeForward();
		}
		Log("REDO deco groupe=" + gid + " objets=" + count + " rec=" + op.rec);
	}

	public static List<DecoUndoOp> deferredApplyOps = new List<DecoUndoOp>();

	private static bool deferredUseAfter;

	private static void FinishNativeReplay()
	{
		foreach (DecoUndoOp op in deferredApplyOps)
		{
			ApplyOpTransform(op, deferredUseAfter);
		}
		deferredApplyOps.Clear();
		deferredApplyFrames = 0;
	}

	// Enregistre dans l'historique annuler/rétablir les déplacements faits par un raccourci du mod.
	public static void RecordHotkeyDiffs(List<GameObject> targets, List<Matrix44> before, string label)
	{
		int gid = 0;
		for (int i = 0; i < targets.Count; i++)
		{
			if (!Alive(targets[i]))
			{
				continue;
			}
			Matrix44 after = GetDecoTransform(targets[i].ObjectId);
			RememberOrientation(targets[i], after);
			Matrix44 b = before[i];
			if (!ValidY(b.pos.y) || !ValidY(after.pos.y))
			{
				continue;
			}
			if (Math.Abs(after.pos.x - b.pos.x) + Math.Abs(after.pos.y - b.pos.y) + Math.Abs(after.pos.z - b.pos.z) + Math.Abs(after.right.x - b.right.x) + Math.Abs(after.right.z - b.right.z) + Math.Abs(after.up.x - b.up.x) + Math.Abs(after.up.y - b.up.y) + Math.Abs(after.at.x - b.at.x) + Math.Abs(after.at.z - b.at.z) < 0.0005f)
			{
				continue;
			}
			if (gid == 0)
			{
				gid = ++groupCounter;
			}
			DecoUndoOp op = new DecoUndoOp();
			op.obj = targets[i];
			op.before = b;
			op.after = after;
			op.snapAfter = nUndo;
			op.rec = false;
			op.groupId = gid;
			undoOps.Add(op);
		}
		if (gid != 0)
		{
			if (smoothTiltOp != null && Alive(smoothTiltOp.obj))
			{
				smoothTiltPose = GetDecoTransform(smoothTiltOp.obj.ObjectId);
			}
			ForgetDragPlacement();
			redoOps.Clear();
			while (undoOps.Count > 80)
			{
				undoOps.RemoveAt(0);
			}
			Log("OP raccourci " + label + " groupe=" + gid + " snap=" + nUndo);
		}
	}

	// Appelé à chaque image : finalise l'opération quand le clic est relâché depuis un moment.
	private static void TickUndoJournal()
	{
		TickWallLevels();
		if (!smoothTiltActive && smoothTiltHoldFrames > 0 && (smoothTiltOp == null || altHeldObj != smoothTiltOp.obj))
		{
			smoothTiltHoldFrames--;
		}
		if (placementCountFrames > 0)
		{
			placementCountFrames--;
		}
		if (redoTriggerFrames > 0)
		{
			redoTriggerFrames--;
		}
		if (carrying && !ctrlDragActive && Alive(carryObj) && objectHeights.ContainsKey(carryObj) && !carryObj.IsOnWall
			&& !UsesSurfaceHeight(carryObj) && !AltOwnsHeight(carryObj))
		{
			float carryY = objectHeights[carryObj];
			Matrix44 cm = GetDecoTransform(carryObj.ObjectId);
			if (ValidY(carryY) && Math.Abs(cm.pos.y - carryY) > 0.001f)
			{
				cm.pos.y = carryY;
				SetDecoTransform(carryObj, cm);
			}
		}
		if (heightHoldFrames > 0)
		{
			heightHoldFrames--;
			if (Alive(heightHoldObj) && !ctrlDragActive && ValidY(heightHoldY) && !UsesSurfaceHeight(heightHoldObj))
			{
				Matrix44 hm = GetDecoTransform(heightHoldObj.ObjectId);
				if (Math.Abs(hm.pos.y - heightHoldY) > 0.001f)
				{
					hm.pos.y = heightHoldY;
					SetDecoTransform(heightHoldObj, hm);
				}
			}
		}
		if (restoreFwdFrames == 1)
		{
			RestoreNativeForward();
		}
		else if (restoreFwdFrames > 1)
		{
			restoreFwdFrames--;
		}
		if (deferredApplyFrames > 0)
		{
			deferredApplyFrames--;
			if (deferredApplyFrames == 0)
			{
				FinishNativeReplay();
			}
		}
		bool lmb = true;
		try
		{
			lmb = LmbDown();
		}
		catch (Exception)
		{
		}
		if (lmb)
		{
			lmbUpFrames = 0;
		}
		else
		{
			lmbUpFrames++;
		}
		if (rotLockActive)
		{
			if (lmb || ctrlDragActive)
			{
				rotLockFrames = 0;
			}
			else
			{
				rotLockFrames++;
			}
			if (!Alive(rotLockObj) || rotLockFrames > 30)
			{
				rotLockActive = false;
				rotLockObj = null;
			}
			else
			{
				ApplyRotLock();
			}
		}
		if (pendingOp != null && !ctrlDragActive && !smoothTiltActive && !lmb && lmbUpFrames >= 35)
		{
			FinalizePendingOp();
		}
	}

	// Hauteur plausible ? (un objet pas encore posé a y = -20000 : ne jamais la mémoriser ni l'imposer)
	public static bool ValidY(float y)
	{
		return !float.IsNaN(y) && y > -5000f && y < 5000f;
	}

	public static bool Alive(GameObject o)
	{
		try
		{
			return o != null && !o.HasBeenDestroyed;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static int purgeTick;

	// Retire des listes les objets supprimés (sinon ils font échouer les accès suivants).
	public static void PurgeDead()
	{
		List<GameObject> stalePoses = new List<GameObject>();
		foreach (GameObject obj in objectOrientations.Keys)
		{
			if (!Alive(obj))
			{
				stalePoses.Add(obj);
			}
		}
		foreach (GameObject obj in surfaceOwners.Keys)
		{
			if (!Alive(obj) && !stalePoses.Contains(obj))
			{
				stalePoses.Add(obj);
			}
		}
		foreach (GameObject obj in stalePoses)
		{
			objectOrientations.Remove(obj);
			surfaceOwners.Remove(obj);
			surfaceSlots.Remove(obj);
		}
		if (!Alive(altHeldObj))
		{
			TrackAltObject(null);
		}
		if (!Alive(handObj))
		{
			handObj = null;
		}
		if (carryObj != null && !Alive(carryObj))
		{
			carryObj = null;
			carrying = false;
		}
		if (!Alive(lastTouchedObj))
		{
			lastTouchedObj = null;
		}
		if (!Alive(lastMovedObj))
		{
			lastMovedObj = null;
		}
		if (!Alive(selectedObject))
		{
			selectedObject = null;
		}
		if (ctrlPoseObj != null && !Alive(ctrlPoseObj))
		{
			ctrlPoseObj = null;
			ctrlDragActive = false;
			ctrlDragInit = false;
			ctrlStartHeights.Clear();
		}
		if (!Alive(ctrlLastObj))
		{
			ctrlLastObj = null;
		}
		if (!Alive(postDropObj))
		{
			postDropObj = null;
			postDropFrames = 0;
		}
		if (!Alive(pendingRecordObj))
		{
			pendingRecordObj = null;
			pendingRecordFrames = 0;
		}
		for (int i = selectedObjects.Count - 1; i >= 0; i--)
		{
			if (!Alive(selectedObjects[i]))
			{
				selectedObjects.RemoveAt(i);
			}
		}
		for (int j = placedHistory.Count - 1; j >= 0; j--)
		{
			if (!Alive(placedHistory[j]))
			{
				placedHeights.Remove(placedHistory[j]);
				placedHistory.RemoveAt(j);
			}
		}
		List<GameObject> deadKeys = new List<GameObject>();
		foreach (KeyValuePair<GameObject, float> kv in objectHeights)
		{
			if (!Alive(kv.Key))
			{
				deadKeys.Add(kv.Key);
			}
		}
		foreach (KeyValuePair<GameObject, float> kvBad in objectHeights)
		{
			if (!ValidY(kvBad.Value) && !deadKeys.Contains(kvBad.Key))
			{
				deadKeys.Add(kvBad.Key);
			}
		}
		foreach (GameObject dk in deadKeys)
		{
			objectHeights.Remove(dk);
		}
		List<GameObject> deadStart = new List<GameObject>();
		foreach (KeyValuePair<GameObject, float> kv2 in ctrlStartHeights)
		{
			if (!Alive(kv2.Key))
			{
				deadStart.Add(kv2.Key);
			}
		}
		foreach (GameObject ds in deadStart)
		{
			ctrlStartHeights.Remove(ds);
		}
	}

	public static void Dbg(string msg) { Log(msg); }

	// ---- Ctrl + A : reprendre la hauteur du dernier objet posé ----
	public const int CopyLastHeightTrigger = 1279349588; // 0x4C415354

	public static List<GameObject> placedHistory = new List<GameObject>();

	public static Dictionary<GameObject, float> placedHeights = new Dictionary<GameObject, float>();

	public static GameObject lastMovedObj;

	public static GameObject lastTouchedObj;

	public static GameObject pendingRecordObj;

	public static int pendingRecordFrames;

	private static void RecordPlaced(GameObject obj)
	{
		if (obj == null)
		{
			return;
		}
		if (!ValidY(GetDecoPosition(obj).y))
		{
			return;
		}
		placedHistory.Remove(obj);
		placedHistory.Insert(0, obj);
		placedHeights[obj] = GetDecoPosition(obj).y;
		while (placedHistory.Count > 20)
		{
			placedHeights.Remove(placedHistory[placedHistory.Count - 1]);
			placedHistory.RemoveAt(placedHistory.Count - 1);
		}
	}

    private static List<GameObject> CopyHeightTargets()
    {
        List<GameObject> targets = new List<GameObject>();
        if (selectedObjects.Count > 0)
        {
            foreach (GameObject item in selectedObjects)
            {
                GameObject obj = ResolveDecoTarget(item);
                if (Alive(obj) && !targets.Contains(obj)) targets.Add(obj);
            }
        }
        else
        {
            GameObject obj = ResolveDecoTarget(World.HandToolGetObjectHeld().ObjectFromId<GameObject>());
            if (!Alive(obj)) obj = altHeldObj;
            if (!Alive(obj) && bbGizmoEnabled) obj = bbSelection;
            if (!Alive(obj)) obj = ResolveDecoTarget(lastTouchedObj);
            if (!Alive(obj)) obj = ResolveDecoTarget(selectedObject);
            if (Alive(obj)) targets.Add(obj);
        }
        return targets;
    }

    public static void CopyLastPlacedHeight()
    {
        List<GameObject> targets = CopyHeightTargets();
		if (targets.Count == 0)
		{
			StyledNotification.Show(new Format("Aucun objet sélectionné", (NotificationStyle)2));
			return;
		}
		// Référence = le dernier objet posé qui n'est PAS l'un des objets visés.
		GameObject reference = null;
		foreach (GameObject candidate in placedHistory)
		{
			if (Alive(candidate) && !targets.Contains(candidate))
			{
				reference = candidate;
				break;
			}
		}
		if (reference == null)
		{
			StyledNotification.Show(new Format("Aucun autre objet posé à copier", (NotificationStyle)2));
			return;
		}
		float refY;
        if (!placedHeights.TryGetValue(reference, out refY)) return;
		Log("CTRL+A (cible y=" + Math.Round(GetDecoPosition(targets[0]).y, 2) + ") held=" + N(World.HandToolGetObjectHeld().ObjectFromId<GameObject>()) + " hand=" + N(handObj) + " last=" + N(lastTouchedObj) + " sel=" + selectedObjects.Count + " targets=" + targets.Count + " first=" + N(targets[0]) + " ref=" + N(reference) + " refY=" + refY + " hist=" + placedHistory.Count);
		if (!ValidY(refY))
		{
			return;
		}
		bool resumeDrag = ctrlDragActive && handObj != null && targets.Contains(handObj);
		if (resumeDrag)
		{
			EndCtrlDrag(false);
			FinalizePendingOp();
		}
		ForgetDragPlacement();
		lastCopyTargets.Clear();
		lastCopyY = refY;
		foreach (GameObject target in targets)
		{
			objectHeights[target] = refY;
			SetDecoPosition(target, new Vector3(GetDecoPosition(target).x, refY, GetDecoPosition(target).z));
			if (altHeightActive && altHeldObj == target)
			{
				altHeldY = refY;
			}
			lastCopyTargets.Add(target);
			if (postDropObj == target)
			{
				postDropMatrix.pos.y = refY;
			}
			if (heightHoldObj == target)
			{
				heightHoldY = refY;
			}
			if (placedHeights.ContainsKey(target))
			{
				placedHeights[target] = refY;
			}
		}
		if (resumeDrag)
		{
			// Le clic peut rester enfoncé pendant Ctrl+A : le prochain delta part de la copie.
			HandleCtrlDrag();
		}
		StyledNotification.Show(new Format("Hauteur copiée : " + Math.Round(refY, 2) + " m", (NotificationStyle)2));
	}

	// P/Invoke user32 impossible dans ce runtime (EntryPointNotFoundException) :
	// l'état Ctrl/Alt/clic gauche vient des modificateurs des événements souris du jeu.
	public static bool modCtrl;

	public static bool modAlt;

	public static bool modLmb;

	// Alt keeps the held object's Y.
	private static GameObject altHeldObj;
	private static float altHeldY;
	private static bool altHeightActive;
	private static bool altSlotLogged;

	private static bool IsAltTrigger(uint code)
	{
		return code == 0x02551012u || code == 0x02551014u || code == 0x02551015u || code == 0x02551016u;
	}

	private static void TrackAltObject(GameObject obj)
	{
		obj = ResolveDecoTarget(obj);
		if (!init || !Alive(obj))
		{
			altHeldObj = null;
			altHeightActive = false;
			return;
		}
		if (altHeldObj != obj)
		{
			TrackHeldOrientation(obj);
			altHeldObj = obj;
			altHeightActive = false;
		}
		else if (Alive(obj) && orientationObj != obj)
		{
			TrackHeldOrientation(obj);
		}
		// Wall Alt moves vertically as well as horizontally; the ordinary
		// floor-object Alt height lock must not pull it back every frame.
		if (modAlt && IsWallAttachedObject(obj))
		{
			altHeightActive = false;
			if (ctrlDragActive) EndCtrlDrag(false);
			return;
		}
		if (!modAlt || altHeightActive)
		{
			return;
		}
		float y = GetObjectHeight(obj);
		if (!ValidY(y))
		{
			return; // Un objet neuf peut encore avoir la hauteur provisoire -20000.
		}
		if (ctrlDragActive)
		{
			EndCtrlDrag(false);
		}
		altHeldY = y;
		altHeightActive = true;
		altSlotLogged = false;
		if (postDropObj == obj)
		{
			postDropFrames = 0;
		}
		if (heightHoldObj == obj)
		{
			heightHoldFrames = 0;
		}
		Log("ALT libre " + N(obj) + " y=" + Math.Round(y, 3));
	}

	private static void SetAltState(bool down)
	{
		bool changed = modAlt != down;
		modAlt = down;
		if (!down)
		{
			if (smoothTiltActive && IsPlaneMove(smoothTiltOp)) EndSmoothTilt();
			altHeightActive = false;
			if (!AnySmoothGestureKeyDown()) smoothTiltWaitRelease = false;
			return;
		}
		if (changed && init)
		{
			wallStartFailed = false;
			AttachAltSlotFilter();
		}
		TrackAltObject(altHeldObj);
		HandleSmoothTilt();
	}

	// Alt keeps the height of this object (wall objects move freely instead).
	private static bool AltOwnsHeight(GameObject obj)
	{
		return modAlt && altHeightActive && obj != null && obj == altHeldObj && Alive(obj) && !IsWallAttachedObject(obj);
	}

	private static bool ApplyAltHeight()
	{
		if (!AltOwnsHeight(altHeldObj))
		{
			return false;
		}
		Matrix44 pose = GetDecoTransform(altHeldObj.ObjectId);
		if (Math.Abs(pose.pos.y - altHeldY) > 0.0005f || !ValidY(pose.pos.y))
		{
			pose.pos.y = altHeldY;
			SetDecoTransform(altHeldObj, pose);
		}
		return true;
	}

	private static bool placementValidityRefresh;

	private static void OnPlacementValidityChanged(object sender, World.HandToolEventArgs args)
	{
		// EA World.OnHandToolPlacementValidityChanged immediately sends
		// OnHandToolChanged(InvalidObjectGuid), even while the object is held.
		// Consume that one refresh notification without treating it as a drop.
		placementValidityRefresh = true;
		World.HandToolPlacementValidityEventArgs validity = args as World.HandToolPlacementValidityEventArgs;
		GameObject obj = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		if (validity != null && Alive(obj) && (smoothScaleKeyDown || GetContinuousScale(obj) != 1f))
		{
			Log("TAILLE placement valide=" + validity.Valid + " taille=" + GetContinuousScale(obj).ToString("F3")
				+ " parent=" + N(obj.Parent as GameObject));
			if (validity.Valid == 0) LogContinuousPlacementCheck(obj);
		}
	}

	private static void OnAltHandToolChanged(object sender, World.HandToolEventArgs args)
	{
		// Ignore only our synchronous preparation/reattachment, never the
		// native click's actual placed/changed notification in between.
		if (continuousScaleSync) return;
		bool refresh = placementValidityRefresh;
		placementValidityRefresh = false;
		GameObject next = ResolveDecoTarget(args.ObjectId.ObjectFromId<GameObject>());
		if (refresh && !Alive(next)) return;
		if (ctrlDragActive && next != ctrlPoseObj) EndCtrlDrag(false);
		if (smoothTiltActive && next != smoothTiltOp.obj)
		{
			EndSmoothTilt();
		}
		TrackAltObject(next);
	}

	private static void FinishAltPlacement(World.HandToolEventArgs args)
	{
		World.HandToolEditEventArgs edit = args as World.HandToolEditEventArgs;
		if (edit == null || !Alive(altHeldObj) || ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>()) != altHeldObj)
		{
			return;
		}
		if (edit.EditType == World.eEditTypeHandTool.kEditTypePlaced && ApplyAltHeight())
		{
			objectHeights[altHeldObj] = altHeldY;
			heightHoldObj = altHeldObj;
			heightHoldY = altHeldY;
			heightHoldFrames = 30;
			Log("ALT posé " + N(altHeldObj) + " y=" + Math.Round(altHeldY, 3));
		}
		TrackAltObject(null);
	}

	private static bool FilterAltSlot(object sender, World.HandToolEventArgs args)
	{
		World.HandToolSlotEventArgs slot = args as World.HandToolSlotEventArgs;
		if (slot == null)
		{
			return true;
		}
		// Le moteur lit Result. Le booléen du délégué ne décide pas du placement.
		// Réévaluer aussi les slots déjà valides quand Alt vient d'être enfoncé.
		slot.Result |= SlotPlacementCheckResults.DoNotCacheResult;
		// The private resize attachment is not a surface snap. Preserve the
		// carrier's own target/root check, including any native rejection.
		if (IsContinuousScaleCarrier(slot.ObjectWithSlotId.ObjectFromId<GameObject>()))
			return (slot.Result & SlotPlacementCheckResults.Valid) != 0;
		if (init && modAlt)
		{
			TrackAltObject(slot.ObjectId.ObjectFromId<GameObject>());
			slot.Result = SlotPlacementCheckResults.Invalid | SlotPlacementCheckResults.DoNotCacheResult;
			if (!altSlotLogged)
			{
				Log("ALT slot refusé " + N(altHeldObj));
				altSlotLogged = true;
			}
		}
		return (slot.Result & SlotPlacementCheckResults.Valid) != 0;
	}

	private static void AttachAltSlotFilter()
	{
		// Passer après les contrôles du jeu et garder leurs résultats hors Alt.
		World.HandToolAllowPlacementInSlotCallback -= FilterAltSlot;
		World.HandToolAllowPlacementInSlotCallback += FilterAltSlot;
	}

	// StateCtrl dans la ressource EA des outils de construction/achat.
	private const uint StateCtrlTrigger = 0x02551010;
	private const uint StateShiftTrigger = 0x02551011;
	// Ctrl + Shift (Shift with Ctrl held, or Ctrl with Shift held): the tilt.
	private const uint StateCtrlShiftTrigger = 0x02551013;
	private static bool waitForDragRelease;
	private static UIMouseEventArgs tiltFilteredMouseEvent;
	private static Modifiers tiltOriginalMouseModifiers;
	private static bool nativeTiltShiftSuppressed;

	private static Modifiers GestureModifiers(UIMouseEventArgs args)
	{
		return args == tiltFilteredMouseEvent ? tiltOriginalMouseModifiers : args.Modifiers;
	}

	private static void RestoreNativeTiltShift(bool down)
	{
		if (!nativeTiltShiftSuppressed) return;
		nativeTiltShiftSuppressed = false;
		if (down) UserToolUtils.ForwardUserToolTriggerEvent(UserToolUtils.TriggerAction.kTypeTriggerDown, StateShiftTrigger);
	}

	private static void FilterTiltMouseEvent(UIMouseEventArgs args)
	{
		if (args == null) return;
		Modifiers physical = GestureModifiers(args);
		bool shift = (physical & Modifiers.kModifierMaskShift) != 0;
		bool ctrl = (physical & Modifiers.kModifierMaskControl) != 0;
		// Only Ctrl + Shift is the tilt: Shift alone stays the game's (to place copies).
		bool tilt = init && bbGestures && shift && ctrl && !modAlt
			&& (Alive(altHeldObj) || (nativeTiltShiftSuppressed && smoothTiltWaitRelease));
		if (!tilt)
		{
			RestoreNativeTiltShift(shift);
			return;
		}
		if (!nativeTiltShiftSuppressed)
		{
			// Shift may have reached the native tool before this object was picked up.
			UserToolUtils.ForwardUserToolTriggerEvent(UserToolUtils.TriggerAction.kTypeTriggerUp, StateShiftTrigger);
			nativeTiltShiftSuppressed = true;
			Log("CTRL+MAJ inclinaison sans copie " + N(altHeldObj));
		}
		tiltFilteredMouseEvent = args;
		tiltOriginalMouseModifiers = physical;
		// SceneMgrWindow forwards the original event object after its pick handlers.
		// Keep the click and every other modifier; Shift is the tilt's while Ctrl is held with it.
		args.mArg3 = (int)(physical & ~Modifiers.kModifierMaskShift);
	}

	public static bool OnSceneUserToolButton(WindowBase w, ref ScenePickArgs args)
	{
		if (args.mMouseEvent != null) UpdateMods(GestureModifiers(args.mMouseEvent));
		FilterTiltMouseEvent(args.mMouseEvent);
		return false;
	}

	private static short GetAsyncKeyState(int vKey)
	{
		bool down = (vKey == 17 && modCtrl) || (vKey == 18 && modAlt) || (vKey == 1 && modLmb);
		return (short)(down ? -32768 : 0);
	}

	public static void UpdateMods(Modifiers m)
	{
		bool ctrl = (m & Modifiers.kModifierMaskControl) != Modifiers.kModifierMaskNone;
		bool shift = (m & Modifiers.kModifierMaskShift) != Modifiers.kModifierMaskNone;
		SetCtrlKeys(ctrl, shift);
		modLmb = (m & Modifiers.kModifierMaskLMB) != Modifiers.kModifierMaskNone;
		// Better Build's Alt tap counts as Alt held (BBSetAltLatch).
		SetAltState(bbAltLatch || (m & Modifiers.kModifierMaskAlt) != Modifiers.kModifierMaskNone);
		SetSmoothTiltKey(bbGestures && ctrl && shift);
	}

	// Ctrl alone with the mouse: the height. Ctrl + Shift: the tilt. Shift alone stays the
	// game's (to place copies). The shortcuts off: Ctrl and Shift are the game's alone (Alt
	// stays the module's).
	private static void SetCtrlKeys(bool ctrl, bool shift)
	{
		bool ctrlWasDown = modCtrl;
		bool wasTilting = smoothTiltKeyDown;
		modCtrl = bbGestures && ctrl && !shift;
		if (modCtrl)
		{
			nativeRotationFrames = 0;
			// Shift let go first after a tilt: no height before Ctrl is let go too.
			if (wasTilting && !ctrlWasDown) waitForDragRelease = true;
			return;
		}
		waitForDragRelease = false;
		if (ctrlWasDown && ctrlDragActive)
		{
			EndCtrlDrag(false);
		}
	}

	private static void OnCtrlTriggerUp(WindowBase sender, UITriggerEventArgs args)
	{
		if (args.TriggerCode == SmoothScaleTrigger)
		{
			SetSmoothScaleKey(false);
		}
		if (args.TriggerCode == StateShiftTrigger || args.TriggerCode == StateCtrlShiftTrigger)
		{
			// One of the two is let go: the tilt ends. Which one is still held, the next
			// mouse event tells; a Ctrl still held waits to be let go before the height.
			if (smoothTiltKeyDown)
			{
				modCtrl = false;
				waitForDragRelease = true;
			}
			SetSmoothTiltKey(false);
			if (args.TriggerCode == StateShiftTrigger) RestoreNativeTiltShift(false);
		}
		if (IsAltTrigger(args.TriggerCode))
		{
			SetAltState(bbAltLatch);
		}
		if (args.TriggerCode == StateCtrlTrigger)
		{
			if (smoothTiltKeyDown) SetSmoothTiltKey(false);
			modCtrl = false;
			waitForDragRelease = false;
			if (ctrlDragActive)
			{
				EndCtrlDrag(altHeldObj != ctrlPoseObj);
			}
		}
	}

	public static bool OnSceneUserToolMove(WindowBase w, ref ScenePickArgs args)
	{
		ReleaseWallPositionOnMouseMove();
		UIMouseEventArgs me = args.mMouseEvent;
		if (me != null)
		{
			UpdateMods(GestureModifiers(me));
		}
		FilterTiltMouseEvent(me);
		if (modLmb && smoothTiltActive && smoothTiltOp.freeMove) EndSmoothTilt();
		// A contained object need not produce a free-movement World callback.
		// Mouse/tick input must also be able to begin Ctrl on the tracked target.
		if (modLmb && Alive(altHeldObj)) handObj = altHeldObj;
		HandleSmoothTilt();
		HandleCtrlDrag();
		BeginNativeMouseRotation();
		return false;
	}

	public static bool keyApiOk = true;

	// Objet réellement tenu, donné par les événements du jeu (plus fiable que HandToolGetObjectHeld).
	public static GameObject handObj;

	public static bool ctrlMouseFlag;

	private static bool CtrlHeightRequested()
	{
		return init && !waitForDragRelease && modCtrl && !modAlt && Alive(altHeldObj);
	}

	private static bool AltDown()
	{
		try
		{
			return keyApiOk && (GetAsyncKeyState(18) & 0x8000) != 0;
		}
		catch (Exception)
		{
			keyApiOk = false;
			return false;
		}
	}

	private static bool LmbDown()
	{
		return (GetAsyncKeyState(1) & 0x8000) != 0;
	}

	public static void OnCtrlMouseDown(WindowBase sender, UIMouseEventArgs args)
	{
		if (args.MouseKey != MouseKeys.kMouseLeft) CancelScaledPick();
		Log("MOUSEDOWN key=" + args.MouseKey + " mods=" + args.Modifiers);
		UpdateMods(GestureModifiers(args));
		if (args.MouseKey == MouseKeys.kMouseLeft)
		{
			placementCountFrames = 0;
			if (nativePlacementSeen)
			{
				ForgetDragPlacement();
			}
			FinishNativeReplay();
			if (!ctrlDragActive && !smoothTiltActive)
			{
				FinalizePendingOp();
			}
			downWhileCarrying = carrying;
			sawMoveWhileDown = false;
			if (!carrying)
			{
				carrying = true;
			}
			modLmb = true;
			ctrlMouseFlag = bbGestures && (args.Modifiers & Modifiers.kModifierMaskControl) != 0;
		}
	}

	// Ctrl alone edits the actual held target; no mouse button is required.
	public static void UpdateCtrlState()
	{
		bool want;
		bool lmb = true;
		if (keyApiOk)
		{
			try
			{
				want = CtrlHeightRequested();
				lmb = LmbDown();
			}
			catch (Exception)
			{
				keyApiOk = false;
				want = ctrlMouseFlag;
			}
		}
		else
		{
			want = ctrlMouseFlag;
		}
		if (want)
		{
			handObj = altHeldObj;
		}
		else if (!lmb)
		{
			handObj = null;
		}
		if (want && !ctrlDragActive)
		{
			if (handObj != null)
			{
				ctrlDragActive = true;
				ctrlDragInit = false;
			}
		}
		else if (!want && ctrlDragActive)
		{
			EndCtrlDrag(altHeldObj != ctrlPoseObj);
		}
	}

	public static void EndCtrlDrag(bool dropped)
	{
		if (!ctrlDragActive)
		{
			return;
		}
		Log("END y=" + Math.Round(ctrlCurrentY, 3) + " dropped=" + dropped + " pose=" + N(ctrlPoseObj));
		if (dropped && ctrlDragInit && ctrlLastObj != null && ctrlLastObj == ctrlPoseObj
			&& pendingOp != null && ValidY(ctrlStartMatrix.pos.y) && ValidY(pendingOp.after.pos.y))
		{
			postDropObj = ctrlLastObj;
			postDropY = ctrlCurrentY;
			postDropMatrix = pendingOp.after;
			postDropFrames = 30;
		}
		ctrlDragActive = false;
		ctrlDragInit = false;
		ctrlStartHeights.Clear();
		UIManager.GetSceneWindow().CursorID = 0u;
	}

	private static void FinishCtrlPlacement(World.HandToolEditEventArgs edit)
	{
		if (edit == null || ResolveDecoTarget(edit.ObjectId.ObjectFromId<GameObject>()) != ctrlPoseObj
			|| (!ctrlDragActive && (pendingOp == null || pendingOp.obj != ctrlPoseObj || pendingOp.rotationOnly))) return;
		if (edit.EditType == World.eEditTypeHandTool.kEditTypePlaced)
		{
			EndCtrlDrag(true);
			// Changed(null) can arrive before this edit and already end the gesture.
			// Keep its final height even in that native notification order.
			if (pendingOp != null && ValidY(pendingOp.after.pos.y))
			{
				heightHoldObj = ctrlPoseObj;
				heightHoldY = pendingOp.after.pos.y;
				heightHoldFrames = 30;
			}
			waitForDragRelease = modCtrl;
		}
		else if (edit.EditType == World.eEditTypeHandTool.kEditTypeCancelled
			|| edit.EditType == World.eEditTypeHandTool.kEditTypeDeleted)
		{
			EndCtrlDrag(false);
			pendingOp = null;
			ForgetDragPlacement();
			rotLockActive = false;
			postDropFrames = heightHoldFrames = 0;
			objectHeights.Remove(ctrlPoseObj);
			snapObj = null;
			waitForDragRelease = modCtrl;
		}
	}

	public static GameObject ctrlLastObj;

	// Objet porté (clic pour prendre, clic pour poser, ou glisser) : sa hauteur mémorisée est ré-imposée à chaque image.
	public static bool carrying;

	public static GameObject carryObj;

	public static bool downWhileCarrying;

	public static bool sawMoveWhileDown;

	public static GameObject heightHoldObj;

	public static float heightHoldY;

	public static int heightHoldFrames;

	public static GameObject postDropObj;

	public static float postDropY;

	public static int postDropFrames;

	public static void OnCtrlMouseUp(WindowBase sender, UIMouseEventArgs args)
	{
		UpdateMods(GestureModifiers(args));
		if (args.MouseKey != MouseKeys.kMouseLeft)
		{
			return;
		}
		Log("MOUSEUP handObj=" + N(handObj) + " mods=" + args.Modifiers);
		if (lastMovedObj != null && (ctrlDragActive || downWhileCarrying || sawMoveWhileDown))
		{
			NoteDragPlacement(lastMovedObj);
		}
		modLmb = false;
		if (!modCtrl) waitForDragRelease = false;
		if (downWhileCarrying || sawMoveWhileDown)
		{
			carrying = false;
		}
		ctrlMouseFlag = false;
		handObj = null;
		if (AltOwnsHeight(lastMovedObj) && ValidY(altHeldY)) objectHeights[lastMovedObj] = altHeldY;
		if (!ctrlDragActive && Alive(lastMovedObj) && objectHeights.ContainsKey(lastMovedObj) && ValidY(objectHeights[lastMovedObj]))
		{
			heightHoldObj = lastMovedObj;
			heightHoldY = objectHeights[lastMovedObj];
			heightHoldFrames = 30;
			Log("HOLD hauteur " + N(heightHoldObj) + " y=" + Math.Round(heightHoldY, 3));
		}
		if (lastMovedObj != null)
		{
			pendingRecordObj = lastMovedObj;
			pendingRecordFrames = 12;
			lastMovedObj = null;
		}
		if (!(modCtrl && Alive(altHeldObj) && altHeldObj == ctrlPoseObj)) EndCtrlDrag(true);
	}

	public static void OnCtrlTick(WindowBase sender, UIEventArgs args)
	{
		MaintainSceneMouseHooks();
		try
		{
			MeasureWallScaleFrame();
			TickUndoJournal();
		}
		catch (Exception exJ)
		{
			Log("ERREUR journal: " + exJ.GetType().Name + " " + exJ.Message);
		}
		if (++purgeTick >= 30)
		{
			purgeTick = 0;
			try
			{
				PurgeDead();
			}
			catch (Exception exPurge)
			{
				Log("ERREUR purge: " + exPurge.GetType().Name + " " + exPurge.Message);
			}
		}
		if (pendingRecordFrames > 0)
		{
			pendingRecordFrames--;
			if (pendingRecordFrames == 0 && pendingRecordObj != null)
			{
				RecordPlaced(pendingRecordObj);
				pendingRecordObj = null;
			}
		}
		try
		{
			inputSmoothingTick = true;
			TickTravelFrame();
			UpdateFreeSnapshot();
			HandleSmoothTilt();
			if (modLmb && Alive(altHeldObj)) handObj = altHeldObj;
			UpdateCtrlState();
			if (ctrlDragActive)
			{
				HandleCtrlDrag();
			}
		}
		catch (Exception ex2)
		{
			Dbg("ERREUR tick: " + ex2.GetType().Name + " " + ex2.Message);
			ctrlDragActive = false;
			ctrlDragInit = false;
		}
		finally
		{
			inputSmoothingTick = false;
		}
		if (false)
		{
		}
		else if (postDropFrames > 0)
		{
			postDropFrames--;
			if (Alive(postDropObj) && !UsesSurfaceHeight(postDropObj))
			{
				SetDecoTransform(postDropObj, postDropMatrix);
			}
		}
		ApplyAltHeight();
		ApplySmoothTiltPose();
		TickHeldOrientation();
		TickContinuousScales();
		TickScaledHover();
		TickHeightAtDrop();
	}

	// Mémorise la position/rotation EXACTES de l'objet au moment de la prise.
	private static void CaptureCtrlPose(GameObject heldObj)
	{
		EndSmoothTilt();
		smoothTiltOp = null;
		FinishNativeReplay();
		FinalizePendingOp();
		if (postDropObj == heldObj)
		{
			postDropFrames = 0;
		}
		if (heightHoldObj == heldObj)
		{
			heightHoldFrames = 0;
		}
		ctrlDragInit = true;
		ctrlPoseObj = heldObj;
		ApplyRememberedOrientation(heldObj);
		ctrlStartCursorY = UIManager.GetCursorPosition().y;
		BeginTravel(ctrlTravel);
		ctrlStartX = GetDecoPosition(heldObj).x;
		ctrlStartZ = GetDecoPosition(heldObj).z;
		ctrlStartY = GetObjectHeight(heldObj);
		ctrlCurrentY = ctrlStartY;
		ctrlStartForward = heldObj.ForwardVector;
		ctrlStartMatrix = GetDecoTransform(heldObj.ObjectId);
		if (snapObj == heldObj && ValidY(snapMatrix.pos.y))
		{
			ctrlStartMatrix = snapMatrix;
			ctrlStartX = snapMatrix.pos.x;
			ctrlStartZ = snapMatrix.pos.z;
			Log("capture: pose AVANT Ctrl utilisée, y=" + Math.Round(snapMatrix.pos.y, 3));
		}
		else
		{
			Log("capture: pas de pose avant Ctrl (snap=" + N(snapObj) + ")");
		}
		Matrix44 remembered;
		if (objectOrientations.TryGetValue(heldObj, out remembered))
		{
			// The pose snapshot can come before the last tilt gesture (Ctrl+Shift).
			remembered.pos = ctrlStartMatrix.pos;
			ctrlStartMatrix = remembered;
		}
		rotLockObj = heldObj;
		rotLockMatrix = ctrlStartMatrix;
		rotLockActive = true;
		rotLockFrames = 0;
		pendingOp = new DecoUndoOp();
		pendingOp.obj = heldObj;
		pendingOp.before = ctrlStartMatrix;
		// La prise peut présenter brièvement l'objet au sol. Le glisser démarre à sa hauteur mémorisée.
		pendingOp.before.pos.y = ctrlStartY;
		pendingOp.after = pendingOp.before;
		pendingOp.snapBefore = nUndo;
		pendingOp.startsAtCopiedHeight = lastCopyTargets.Contains(heldObj) && Math.Abs(ctrlStartY - lastCopyY) < 0.0005f;
		lmbUpFrames = 0;
		ctrlStartHeights.Clear();
		foreach (GameObject sel in selectedObjects)
		{
			ctrlStartHeights[sel] = GetDecoPosition(sel).y;
		}
		UIManager.GetSceneWindow().CursorID = CtrlDragCursor;
		Dbg("capture " + heldObj.GetType().Name + "#" + heldObj.ObjectId.Value % 10000 + " y=" + Math.Round(ctrlStartY, 2) + " sel=" + selectedObjects.Count);
	}

	private static bool HandleCtrlDrag()
	{
		UpdateCtrlState();
		if (!ctrlDragActive)
		{
			return false;
		}
		GameObject heldObj = handObj;
		if (!Alive(heldObj))
		{
			return false;
		}
		selectedObject = heldObj;
		ctrlLastObj = heldObj;
		if (!ctrlDragInit || ctrlPoseObj != heldObj)
		{
			CaptureCtrlPose(heldObj);
		}
		if (!ValidY(ctrlStartY) || !ValidY(ctrlStartMatrix.pos.y))
		{
			return false;
		}
		CountTravel(ctrlTravel);
		float delta = -ctrlTravel.Y * CtrlDragMetersPerPixel;
		float newY = ctrlStartY + delta;
		logCounter++;
		if (false)
		{
		}
		if (float.IsNaN(newY) || float.IsInfinity(newY) || newY < -50f || newY > 500f)
		{
			return true;
		}
		// Un seul pas de lissage par image ; les événements souris ne changent pas sa vitesse.
		newY = inputSmoothingTick ? ctrlCurrentY + (newY - ctrlCurrentY) * DragSmoothing : ctrlCurrentY;
		delta = newY - ctrlStartY;
		Matrix44 m = ctrlStartMatrix;
		m.pos.x = ctrlStartX;
		m.pos.y = newY;
		m.pos.z = ctrlStartZ;
		if (Math.Abs(newY - ctrlCurrentY) > 0.0005f && copiedHeightDrag != pendingOp)
		{
			ForgetDragPlacement();
			// Ctrl without a button has no native undo entry until placement.
			copiedHeightDrag = pendingOp;
		}
		SetDecoTransform(heldObj, m);
		ctrlCurrentY = newY;
		objectHeights[heldObj] = newY;
		RememberOrientation(heldObj, m);
		pendingOp.after = m;
		foreach (KeyValuePair<GameObject, float> kv in ctrlStartHeights)
		{
			if (kv.Key != heldObj && kv.Key != null)
			{
				float y = kv.Value + delta;
				objectHeights[kv.Key] = y;
				SetDecoPosition(kv.Key, new Vector3(GetDecoPosition(kv.Key).x, y, GetDecoPosition(kv.Key).z));
			}
		}
		return true;
	}

}
