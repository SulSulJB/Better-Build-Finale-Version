// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.BetterBuildPlacement;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - manipulation mode (Buy and Build modes): an object moved, turned on its
     * three axes, raised and resized with the mouse, through handles drawn over it in 3D (in
     * the spirit of inZOI and Planet Zoo).
     *
     * A toggle left of MoveObjects (in every catalog of Buy and Build modes) turns the mode on.
     * A click on a placed object then selects it without picking it up; the handles appear
     * over it, with a small toolbar above, drawn like Better Build's toolbar toggles (the
     * interface mod's text field as the frame, the icons in the colours of the game's Filter
     * button, the mode in use on a chip of the theme's title colour): Delete on its own at the
     * left, then Move, Turn and Straighten, then Cancel and OK at the right:
     *
     *   Move:
     *     - red and blue arrows: slide along the object's own sides (left / right, front /
     *       back); green arrow: up and down;
     *     - the disc in the middle of its base: slide it freely (on the floor; on the wall for
     *       an object hung on a wall);
     *     - the white ring: turn it (round the vertical; on the wall for a wall object);
     *   Turn: three rings, one per axis: green turns it, red tilts it forward
     *     and back, blue tilts it to the side;
     *   the square handle (both modes): bigger or smaller, the same on every side, any size
     *     (ObjectSizer: the placement module seats the object on an invisible carrier whose
     *     root bone has the size);
     *   toolbar: Straighten (upright again, at its own size), Cancel (back as it was when
     *     selected, its size too), OK.
     *   Turning snaps on the 15 degree steps when close to one.
     *
     * Doors, windows, staircases and lifts are not selected (parts of the walls and routes).
     *
     * How it is drawn. The game cannot turn a picture: a ring or an arrow seen in perspective
     * is drawn as a chain of short pieces put one after another along the curve seen on screen
     * (each piece drawn in 32 directions, each arrowhead in 64: tools/make_glyphs.py). The
     * pictures are windows of one layout (BetterBuildGizmo, tools/make_gizmo_layout.py) added
     * to the scene window, so they are drawn over the 3D view and under the panels. They
     * ignore the mouse: which handle is under it is worked out from their shapes.
     *
     * How the mouse is taken. FreePlacementLock's mouse handler runs before the scene
     * window's own and calls OnSceneMouse first. For an event used here the scene window's
     * "ignore the mouse" flag is set for that one event (so the game's hand tool and camera do
     * not see it), then put back as it was. While a handle is dragged the mouse is captured by
     * the scene window, so the drag goes on over the panels.
     *
     * Moving and turning are written through the placement module (BBSetTransform: a resized
     * object's carrier goes with it). A wall object is moved and turned like
     * any other one, so it is no longer held to the wall's fixed places.
     *
     * World.GetScreenSpacePos (a point of the world on screen) is used nowhere in the game's
     * scripts: the unit of what it gives is found at the click that selects the first object
     * (the point clicked is where the mouse is).
     */
    internal static class ObjectManipulator
    {
        // ================================================================= toolbar toggle

        private const uint RoomWindowID = 0x00002000U;
        private const uint FunctionWindowID = 0x00002001U;
        private const uint CollectionWindowID = 0x00000410U;

        internal const uint ButtonID = 0x0BC50060U;

        // The controller in use (Buy or Build mode) and the toggles of its catalogs.
        private static WindowBase sController;
        private static readonly List<Button> sToggles = new List<Button>();
        private static bool sEnabled;

        private static string Localize(string key)
        {
            return Localization.LocalizeString(
                "Jojobou/BetterBuild/ObjectManipulator:" + key,
                new object[0]);
        }

        // Buy mode: the toggles of its three catalogs.
        public static void Attach(BuyController controller)
        {
            if (controller == null)
            {
                return;
            }

            try
            {
                Use(controller);
                Bind(controller.GetChildByID(RoomWindowID, true));
                Bind(controller.GetChildByID(FunctionWindowID, true));
                Bind(controller.GetChildByID(CollectionWindowID, true));
                SyncToggles();
                HookScene();
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("ObjectManipulator.Attach", exception);
            }

            // The placement shortcuts' toggle, left of this one.
            PlacementShortcuts.Attach(controller);

            // The undo and redo buttons also undo and redo what the handles did.
            PlacementHistoryButtons.Attach(controller, 95163661U, 95163662U, "OnUndoButtonClick", "OnRedoButtonClick");
        }

        // Build mode: the toggle of the catalog shown (each of its catalogs has its own).
        public static void Attach(BuildController controller, WindowBase catalog)
        {
            if (controller == null)
            {
                return;
            }

            try
            {
                Use(controller);
                Bind(catalog);
                SyncToggles();
                HookScene();
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("ObjectManipulator.Attach (Build)", exception);
            }

            // The placement shortcuts' toggle, left of this one.
            PlacementShortcuts.Attach(controller, catalog);

            // The undo and redo buttons also undo and redo what the handles did.
            PlacementHistoryButtons.Attach(controller, 738U, 739U, "OnUndoClick", "OnRedoClick");
        }

        private static void Use(WindowBase controller)
        {
            if (object.ReferenceEquals(sController, controller))
            {
                return;
            }

            Detach();
            sController = controller;
            sController.Detach -= OnControllerDetach;
            sController.Detach += OnControllerDetach;

            // Carriers left empty since the last time (their object sold or deleted).
            ObjectSizer.Sweep();
        }

        private static void Bind(WindowBase catalog)
        {
            Button button = catalog != null
                ? catalog.GetChildByID(ButtonID, true) as Button
                : null;

            if (button == null)
            {
                return;
            }

            for (int i = sToggles.Count - 1; i >= 0; i--)
            {
                if (sToggles[i] == null || sToggles[i].Disposed)
                {
                    sToggles.RemoveAt(i);
                }
                else if (object.ReferenceEquals(sToggles[i], button))
                {
                    return;
                }
            }

            button.Click -= OnToggleClick;
            button.Click += OnToggleClick;
            button.MouseDown -= OnToggleMouseDown;
            button.MouseDown += OnToggleMouseDown;
            sToggles.Add(button);
        }

        // A right click on the toggle: the handles guide.
        private static void OnToggleMouseDown(WindowBase sender, UIMouseEventArgs eventArgs)
        {
            GuidePanel.OnButtonMouseDown(GuideTables.Gizmo, sender, eventArgs);
        }

        private static void OnToggleClick(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            sEnabled = eventArgs.ButtonSelected;

            if (!sEnabled)
            {
                Deselect();
            }

            SyncToggles();
            PlacementTools.BBSetGizmoEnabled(sEnabled);
        }

        private static void SyncToggles()
        {
            string tooltip = Localize("Tooltip");

            foreach (Button button in sToggles)
            {
                if (button == null || button.Disposed)
                {
                    continue;
                }

                button.Selected = sEnabled;
                button.TooltipText = tooltip;
                BetterBuildToolbar.Refresh(button);
            }
        }

        private static void OnControllerDetach(WindowBase sender, UIEventArgs eventArgs)
        {
            Detach();
        }

        private static void Detach()
        {
            PlacementTools.BBGizmoDetach();

            try
            {
                Deselect();

                if (sController != null)
                {
                    sController.Detach -= OnControllerDetach;
                }

                foreach (Button button in sToggles)
                {
                    if (button != null)
                    {
                        button.Click -= OnToggleClick;
                        button.MouseDown -= OnToggleMouseDown;
                    }
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.Detach", exception);
            }

            sToggles.Clear();
            sController = null;
            TipOff();
        }

        // ================================================================= the handles

        private enum Mode
        {
            Move,
            Turn
        }

        private enum Part
        {
            None,
            // Move
            MoveSide,
            MoveFront,
            Lift,
            Free,
            Spin,
            // Turn
            TurnUp,
            TiltSide,
            TiltFront,
            // both
            Size,
            // toolbar
            ButtonMove,
            ButtonTurn,
            ButtonLevel,
            ButtonCancel,
            ButtonOk,
            ButtonDelete
        }

        // The toolbar, left to right, in three groups: Delete (the object sold, as with the
        // game's sledgehammer) on its own, left out while Create-a-Style holds the object; the
        // modes and Straighten; Cancel, then OK last, where the game puts its OK.
        private static readonly Part[] ToolbarParts = new Part[]
        {
            Part.ButtonDelete, Part.ButtonMove, Part.ButtonTurn, Part.ButtonLevel, Part.ButtonCancel, Part.ButtonOk
        };

        private static readonly Part[] ToolbarPartsDesign = new Part[]
        {
            Part.ButtonMove, Part.ButtonTurn, Part.ButtonLevel, Part.ButtonCancel, Part.ButtonOk
        };

        // The icon of each button of ToolbarParts (same order).
        private static readonly string[] ToolbarIcons = new string[]
        {
            "Delete", "Move", "Turn", "Level", "Cancel", "Ok"
        };

        private static Mode sMode = Mode.Move;
        private static Part sHover = Part.None;
        private static Part sDrag = Part.None;

        // Colours of the handles: the axes in soft red, green and blue; white; the mark on a
        // light disc; the game's blue where there is no theme. The toolbar has none of its own:
        // it takes the theme's (ToolbarColors).
        private const uint Red = 0xFFFF6363U;
        private const uint Green = 0xFF40CD8CU;
        private const uint Blue = 0xFF409CFFU;
        private const uint White = 0xFFFFFFFFU;
        private const uint DarkMark = 0xFF2D2D37U;
        private const uint GameBlue = 0xFF4267B6U;

        // Sizes, in pixels of the usual interface (times UIScale).
        private const float SegmentStep = 12f;        // make_glyphs.py SEGMENT
        private const float SegmentPicture = 24f;
        private const float HeadPicture = 44f;
        private const float HeadReach = 17f;          // the tip, from where the shaft ends
        private const float KnobPicture = 16f;
        private const float DiscPicture = 44f;
        private const float DiscRadius = 18f;
        private const float ButtonPicture = 32f;      // the toolbar's buttons, square
        private const float SizeGap = 8f;             // between the ring and the size handle
        private const float ButtonGap = 4f;           // as between the toolbar toggles
        private const float GroupGap = 14f;           // between the toolbar's three groups
        private const float StrokeHit = 11f;          // half a stroke and a little more
        private const float SmallestRing = 72f;
        private const float LargestRing = 165f;

        private const float SnapStep = (float)(Math.PI / 12.0);   // 15 degrees

        // The size handle (ObjectSizer's carrier).
        private static readonly bool SizeHandleShown = true;

        // ================================================================= the object

        private static ObjectGuid sSelected = ObjectGuid.InvalidObjectGuid;
        private static Matrix44 sOriginal;

        // Its turn when the handles' axes were last taken from it (or a drag last ended).
        private static Matrix44 sFramed;
        private static bool sOnWall;

        // The handles' own axes, kept while the object is selected: on the floor, along the
        // object's sides. They turn with the object, not with its tilt.
        private static Vector3 sSide;
        private static Vector3 sFront;

        private static readonly Vector3 WorldUp = new Vector3(0f, 1f, 0f);

        // What the last drawing found, for the mouse.
        private static Vector3 sBase;       // the object's position (the middle of its base)
        private static Vector3 sCentre;     // the middle of its box
        private static float sRing;         // the rings' radius, in metres
        private static bool sDrawn;

        private sealed class Stroke
        {
            internal Part Part;
            internal Vector2[] Points;
            internal Vector3[] World;
        }

        private struct Spot
        {
            internal Part Part;
            internal Vector2 Centre;
            internal float Radius;
        }

        private static readonly List<Stroke> sStrokes = new List<Stroke>();
        private static Vector2[] sSeenWork = new Vector2[96];
        private static float[] sAlongWork = new float[96];
        private static readonly List<Spot> sSpots = new List<Spot>();

        // ================================================================= the mouse

        private static readonly FieldInfo IgnoreMouseField =
            typeof(SceneMgrWindow).GetField(
                "mbIgnoreMouseFromCamera",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static SceneMgrWindow sScene;
        private static SceneMgrWindow sIgnoreScene;
        private static bool sIgnoreSaved;
        private static bool sIgnoreSet;
        private static bool sSwallowUp;
        private static bool sCaptured;

        // A drag, as it began.
        private static Vector2 sDragMouse;
        private static Matrix44 sDragStart;
        private static Vector3 sDragSide;
        private static Vector3 sDragFront;
        private static Vector3 sDragAxis;
        private static Vector3 sDragPivot;
        private static Vector2 sDragPivotSeen;
        private static Vector2 sDragScreenAxis;    // move: pixels per metre; tilt: per radian
        private static Vector2 sDragPlaneA;        // the turn's or slide's plane, pixels per metre
        private static Vector2 sDragPlaneB;
        private static Vector3 sDragPlaneAWorld;
        private static Vector3 sDragPlaneBWorld;
        private static float sDragAngle;
        private static float sDragSign;
        private static float sDragDistance;

        // ================================================================= screen projection

        private enum Projection
        {
            Unknown,
            Pixels,
            Unit,
            UnitUp,
            Centred
        }

        private static Projection sProjection = Projection.Unknown;

        // ================================================================= scene

        private static void HookScene()
        {
            SceneMgrWindow scene = UIManager.GetSceneWindow();

            // The placement module on this scene window (its Alt, its resized objects, its
            // history).
            ObjectSizer.Hook(scene);

            if (scene != null && !object.ReferenceEquals(scene, sScene))
            {
                if (sScene != null)
                {
                    sScene.Tick -= OnTick;
                    TipOff();
                    sTipBroken = false;
                }

                // A new scene window (a new world): the pictures went with the old one.
                sScene = scene;
                sScene.Tick -= OnTick;
                sScene.Tick += OnTick;
                ForgetPictures();
            }

            PlacementTools.BBSetGizmoEnabled(sEnabled);
        }

        // Called by FreePlacementLock's mouse handler, before the scene window's own. True:
        // the event was used here (the game's hand tool and camera do not get it).
        internal static bool OnSceneMouse(SceneMgrWindow scene, UIMouseEventArgs args)
        {
            // The selected object sized with the <> key held: the mouse is the module's.
            if (PlacementTools.BBKeyboardOwnsMouse)
            {
                Ignore(scene);
                return true;
            }

            RestoreIgnore();

            if (!sEnabled || scene == null || args == null || sController == null)
            {
                return false;
            }

            try
            {
                uint type = args.Type;
                Vector2 mouse = UIManager.GetCursorPosition();

                if (sDrag != Part.None)
                {
                    if (type == 8U)
                    {
                        DragTo(mouse);
                    }
                    else if (type == 7U && args.MouseKey == MouseKeys.kMouseLeft)
                    {
                        EndDrag(true);
                    }
                    else if (type != 6U && type != 7U)
                    {
                        return false;
                    }

                    Ignore(scene);
                    return true;
                }

                if (type == 8U)
                {
                    if (sSelected != ObjectGuid.InvalidObjectGuid)
                    {
                        Part over = HitTest(mouse);

                        if (over != sHover)
                        {
                            sHover = over;
                            Update(true);
                        }
                    }

                    return false;
                }

                if (args.MouseKey != MouseKeys.kMouseLeft)
                {
                    return false;
                }

                if (type == 7U)
                {
                    if (sSwallowUp)
                    {
                        sSwallowUp = false;
                        Ignore(scene);
                        return true;
                    }

                    return false;
                }

                if (type != 6U)
                {
                    return false;
                }

                sSwallowUp = false;

                // The sledgehammer, the eyedropper, a wall, floor or terrain tool in use: the
                // click is that tool's (the object is let go of here).
                if (PlacementTools.BBGameToolOwnsClicks())
                {
                    if (sSelected != ObjectGuid.InvalidObjectGuid)
                    {
                        Deselect();
                    }

                    return false;
                }

                // A handle or a button of the toolbar.
                if (sSelected != ObjectGuid.InvalidObjectGuid)
                {
                    Part part = HitTest(mouse);

                    if (part != Part.None)
                    {
                        Press(part, mouse);
                        sSwallowUp = sDrag == Part.None;
                        Ignore(scene);
                        return true;
                    }
                }

                // An object in the hand: the game's way.
                if (World.HandToolGetObjectHeld() != ObjectGuid.InvalidObjectGuid)
                {
                    return false;
                }

                ScenePickArgs pick = scene.GetPickArgs();
                ObjectGuid id = new ObjectGuid(pick.mObjectId);

                if (!Selectable(id))
                {
                    // A click on the floor or elsewhere: done with the object.
                    Deselect();
                    return false;
                }

                Calibrate(pick.mWorldPos, mouse);

                if (id != sSelected)
                {
                    Select(id);
                }

                // Create-a-Style's tool: the object is selected here, and the click is the
                // tool's too (its panel opens on the object).
                if (DesignToolActive())
                {
                    return false;
                }

                sSwallowUp = true;
                Ignore(scene);
                return true;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("ObjectManipulator.OnSceneMouse", exception);
                EndDrag(false);
            }

            return false;
        }

        // Buy and Build modes' Create-a-Style tool chosen (the brush of the tools' puck).
        private static bool DesignToolActive()
        {
            try
            {
                BBCompositorManager compositor = BBCompositorManager.Instance;
                return compositor != null && compositor.CompositorEnabled;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.DesignToolActive", exception);
                return false;
            }
        }

        private static void Ignore(SceneMgrWindow scene)
        {
            if (IgnoreMouseField == null)
            {
                return;
            }

            if (!sIgnoreSet)
            {
                sIgnoreScene = scene;
                sIgnoreSaved = (bool)IgnoreMouseField.GetValue(scene);
            }

            IgnoreMouseField.SetValue(scene, true);
            sIgnoreSet = true;
        }

        // The flag is only ever set for one event: given back at the next event or frame.
        private static void RestoreIgnore()
        {
            if (!sIgnoreSet)
            {
                return;
            }

            sIgnoreSet = false;

            try
            {
                if (sIgnoreScene != null && IgnoreMouseField != null)
                {
                    IgnoreMouseField.SetValue(sIgnoreScene, sIgnoreSaved);
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.RestoreIgnore", exception);
            }

            sIgnoreScene = null;
        }

        // An object of the lot: not a Sim, not a door, a window, a staircase or a lift (parts of
        // the walls and the routes).
        private static bool Selectable(ObjectGuid id)
        {
            if (id == ObjectGuid.InvalidObjectGuid || !Objects.IsValid(id))
            {
                return false;
            }

            GameObject obj = GameObject.GetObject(id);

            if (obj == null || obj is Sim || obj is RoomConnectionObject || obj is ContinuousScaleCarrier)
            {
                return false;
            }

            string type = obj.GetType().FullName ?? string.Empty;

            if (type.IndexOf("Stair") >= 0 || type.IndexOf("Elevator") >= 0)
            {
                return false;
            }

            Lot lot = LotManager.ActiveLot;

            if (lot != null && obj.LotCurrent != null && obj.LotCurrent != lot)
            {
                return false;
            }

            return true;
        }

        private static GameObject SelectedObject()
        {
            return sSelected != ObjectGuid.InvalidObjectGuid ? GameObject.GetObject(sSelected) : null;
        }

        // What places the selected object: its support when it is resized, or itself.
        private static ObjectGuid Placed()
        {
            GameObject obj = SelectedObject();
            return obj != null ? ObjectSizer.PlacedBy(obj) : sSelected;
        }

        private static void Select(ObjectGuid id)
        {
            EndDrag(false);
            sSelected = id;
            sHover = Part.None;
            sOriginal = PlacementTools.BBGetTransform(Placed());
            sOnWall = IsOnWall(id);
            Frame(sOriginal);
            Update(true);

            // As it is now (its place and its exact size): what Cancel gives back.
            PlacementTools.BBRememberSelection(SelectedObject());
        }

        // The handles' own axes from the object's turn: its front and its side on the floor.
        private static void Frame(Matrix44 m)
        {
            Vector3 at = Xyz(m.at);
            Vector3 right = Xyz(m.right);

            sFront = Flat(at, Flat(Cross(right, WorldUp), new Vector3(0f, 0f, 1f)));
            Vector3 flatRight = new Vector3(right.x, 0f, right.z);
            Vector3 side = Sub(flatRight, Scale(sFront, Dot(flatRight, sFront)));
            Vector3 square = new Vector3(sFront.z, 0f, -sFront.x);

            if (Length(side) < 0.001f)
            {
                side = Dot(square, right) >= 0f ? square : Scale(square, -1f);
            }

            sSide = Unit(side);
            sFramed = m;
        }

        // Turned by something else than a handle (an undo, a redo, a shortcut): the axes anew.
        private static void Reframe()
        {
            if (sDrag != Part.None)
            {
                return;
            }

            Matrix44 m = PlacementTools.BBGetTransform(Placed());
            float moved =
                Math.Abs(m.at.x - sFramed.at.x) + Math.Abs(m.at.y - sFramed.at.y) + Math.Abs(m.at.z - sFramed.at.z) +
                Math.Abs(m.right.x - sFramed.right.x) + Math.Abs(m.right.y - sFramed.right.y) + Math.Abs(m.right.z - sFramed.right.z);

            if (moved > 0.0005f)
            {
                Frame(m);
            }
        }

        private static bool IsOnWall(ObjectGuid id)
        {
            try
            {
                GameObject obj = GameObject.GetObject(id);

                if (obj != null && obj.Product != null && obj.Product.IsWallObject)
                {
                    return true;
                }

                return World.ObjectCanBeMovedUpAndDownOnWall(id);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.IsOnWall", exception);
                return false;
            }
        }

        private static void Deselect()
        {
            EndDrag(false);
            sSelected = ObjectGuid.InvalidObjectGuid;
            sHover = Part.None;
            sStrokes.Clear();
            sSpots.Clear();
            HidePictures();
            ObjectSizer.Sweep();
            PlacementTools.BBRememberSelection(null);
        }

        // ================================================================= every frame

        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            RestoreIgnore();
            Tip();

            if (sSelected == ObjectGuid.InvalidObjectGuid)
            {
                return;
            }

            try
            {
                if (!sEnabled ||
                    sController == null ||
                    !Objects.IsValid(sSelected) ||
                    World.HandToolGetObjectHeld() == sSelected)
                {
                    Deselect();
                    return;
                }

                Reframe();
                Update(false);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("ObjectManipulator.OnTick", exception);
                Deselect();
            }
        }

        // ================================================================= tooltips

        // The toolbar's buttons and the size handle say what they do, in the game's own text
        // tooltip (its SimpleTextTooltip layout: the interface mod's look), shown here over the
        // button. The game's tooltips never look at the gizmo (drawn over the scene, it lets
        // the mouse through, and the scene window has no tooltip of its own). Shown after the
        // game's own delay, or at once from one button to the next within the game's
        // transition time, as the game's tooltips.
        private static SimpleTextTooltip sTooltip;
        private static string sTip;            // the text asked (null: none)
        private static bool sTipQuick;         // shown at once (another one was just seen)
        private static bool sTipShown;
        private static bool sTipBroken;        // the game's tooltip could not be had: not retried
        private static StopWatch sTipAsked;    // since the text asked changed
        private static StopWatch sTipHidden;   // since a tooltip was last hidden
        private static Vector2 sTipAt = new Vector2(float.MinValue, float.MinValue);
        private static float sTipStart = -1f;
        private static float sTipTransition;
        private const float TipGap = 4f;       // between the button and its tooltip (layout pixels)

        private static void Tip()
        {
            try
            {
                string want = null;
                if (sEnabled && sDrag == Part.None && sSelected != ObjectGuid.InvalidObjectGuid && sDrawn)
                {
                    want = TipText(sHover);
                    if (want != null && !MouseOnGizmo())
                    {
                        want = null;     // the mouse left the scene (a panel, a dialog, the catalog)
                    }
                }
                if (want != sTip)
                {
                    bool quick = sTipShown || (sTipHidden != null && sTipHidden.GetElapsedTimeFloat() < TipTimes(false));
                    HideTip();
                    sTip = want;
                    sTipQuick = quick;
                    if (sTipAsked == null)
                    {
                        sTipAsked = StopWatch.Create(StopWatch.TickStyles.Seconds);
                        sTipAsked.Start();
                    }
                    sTipAsked.Restart();
                }
                if (want == null || sTipBroken)
                {
                    return;
                }
                if (sTipShown)
                {
                    if (!PlaceTip())
                    {
                        HideTip();
                    }
                    return;
                }
                if (sTipQuick || sTipAsked.GetElapsedTimeFloat() >= TipTimes(true))
                {
                    ShowTip(want);
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.Tip", exception);
                TipOff();
                sTipBroken = true;       // not tried again before the next world
            }
        }

        // Whether the window under the mouse is the scene, the gizmo, or our tooltip: asked only
        // while a button is under the mouse.
        private static bool MouseOnGizmo()
        {
            WindowBase at = UIManager.GetWindowFromPoint(UIManager.GetCursorPosition());
            WindowBase tip = sTooltip != null ? sTooltip.TooltipWindow : null;
            for (int depth = 0; at != null && depth < 64; depth++)
            {
                if (at == sScene || at == sRoot || (tip != null && at == tip))
                {
                    return true;
                }
                at = at.Parent;
            }
            return false;
        }

        // The game's own tooltip times (TooltipManager): the delay before one shows, and the
        // time after one was hidden during which the next shows at once.
        private static float TipTimes(bool start)
        {
            if (sTipStart < 0f)
            {
                sTipStart = 1.5f;
                sTipTransition = 1.5f;
                try
                {
                    System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static
                        | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    FieldInfo first = typeof(TooltipManager).GetField("TOOLTIP_DEFAULT_START_TIME", flags);
                    FieldInfo next = typeof(TooltipManager).GetField("TOOLTIP_DEFAULT_TRANSITION_TIME", flags);
                    if (first != null)
                    {
                        sTipStart = (float)first.GetValue(null);
                    }
                    if (next != null)
                    {
                        sTipTransition = (float)next.GetValue(null);
                    }
                }
                catch (Exception exception)
                {
                    BetterBuildLog.Quiet("ObjectManipulator.TipTimes", exception);
                }
            }
            return start ? sTipStart : sTipTransition;
        }

        private static void ShowTip(string text)
        {
            if (sTooltip == null || sTooltip.TooltipWindow == null || sTooltip.TooltipWindow.Disposed)
            {
                if (sTooltip != null)
                {
                    sTooltip.Dispose();
                    sTooltip = null;
                }
                sTooltip = new SimpleTextTooltip(text);
            }
            else
            {
                sTooltip.TooltipText = text;
            }
            WindowBase window = sTooltip.TooltipWindow;
            if (window == null)
            {
                sTipBroken = true;
                return;
            }
            sTipAt = new Vector2(float.MinValue, float.MinValue);
            if (!PlaceTip())
            {
                return;          // the button is not drawn: shown once it is
            }
            // the game fades its tooltips out by their colour's alpha: seen in full
            window.ShadeColor = new Color(window.ShadeColor.ARGB | 0xff000000U);
            window.Visible = true;
            sTipShown = true;
        }

        // Over the button, centred on it, kept on the screen; under it if there is no room.
        private static bool PlaceTip()
        {
            WindowBase window = sTooltip != null ? sTooltip.TooltipWindow : null;
            if (window == null || window.Parent == null)
            {
                return false;
            }
            Spot spot = new Spot();
            bool found = false;
            foreach (Spot each in sSpots)
            {
                if (each.Part == sHover)
                {
                    spot = each;
                    found = true;
                }
            }
            if (!found)
            {
                return false;
            }
            Rect screen = UIManager.ScreenArea;
            Rect area = window.Area;
            float width = area.Width;
            float height = area.Height;
            float gap = TipGap * UIScale.Factor;
            float x = spot.Centre.x - width / 2f;
            float y = spot.Centre.y - spot.Radius - gap - height;
            if (y < screen.TopLeft.y + gap)
            {
                y = spot.Centre.y + spot.Radius + gap;
            }
            x = Math.Max(screen.TopLeft.x + gap, Math.Min(screen.BottomRight.x - gap - width, x));
            Vector2 at = new Vector2((float)Math.Round(x), (float)Math.Round(y));
            if (at.x != sTipAt.x || at.y != sTipAt.y)
            {
                sTipAt = at;
                window.Position = window.Parent.ScreenToWindow(at);
            }
            return true;
        }

        private static void HideTip()
        {
            if (!sTipShown)
            {
                return;
            }
            sTipShown = false;
            if (sTipHidden == null)
            {
                sTipHidden = StopWatch.Create(StopWatch.TickStyles.Seconds);
                sTipHidden.Start();
            }
            sTipHidden.Restart();
            if (sTooltip != null && sTooltip.TooltipWindow != null && !sTooltip.TooltipWindow.Disposed)
            {
                sTooltip.TooltipWindow.Visible = false;
            }
        }

        private static void TipOff()
        {
            sTip = null;
            try
            {
                HideTip();
                if (sTooltip != null)
                {
                    sTooltip.Dispose();
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.TipOff", exception);
            }
            sTooltip = null;
        }

        private static string TipText(Part part)
        {
            string key;
            switch (part)
            {
                case Part.ButtonDelete: key = "TipDelete"; break;
                case Part.ButtonMove: key = "TipMove"; break;
                case Part.ButtonTurn: key = "TipTurn"; break;
                case Part.ButtonLevel: key = "TipStraighten"; break;
                case Part.ButtonCancel: key = "TipCancel"; break;
                case Part.ButtonOk: key = "TipOk"; break;
                case Part.Size: key = "TipSize"; break;
                default: return null;
            }
            string text = Localization.LocalizeString("Jojobou/BetterBuild/ObjectManipulator:" + key, new object[0]);
            return string.IsNullOrEmpty(text) || text.IndexOf("ObjectManipulator:") >= 0 ? null : text;
        }

        // The last drawing's key values: nothing is redrawn while they stay the same.
        private static readonly float[] sLastLook = new float[17];
        private static readonly float[] sLook = new float[17];

        private static void Update(bool force)
        {
            if (sSelected == ObjectGuid.InvalidObjectGuid || sScene == null)
            {
                return;
            }

            if (!MakePictures())
            {
                return;
            }

            Matrix44 m = PlacementTools.BBGetTransform(Placed());
            Vector3 position = Xyz(m.pos);
            Vector2 a, b, c;

            if (!ToScreen(position, out a) ||
                !ToScreen(Add(position, sSide), out b) ||
                !ToScreen(Add(position, WorldUp), out c))
            {
                HidePictures();
                return;
            }

            sLook[0] = a.x; sLook[1] = a.y; sLook[2] = b.x; sLook[3] = b.y; sLook[4] = c.x; sLook[5] = c.y;
            sLook[6] = m.right.x; sLook[7] = m.right.y; sLook[8] = m.right.z;
            sLook[9] = m.up.x; sLook[10] = m.at.z; sLook[11] = m.at.x;
            sLook[12] = (float)sMode; sLook[13] = (float)sHover; sLook[14] = (float)sDrag; sLook[15] = UIScale.Factor;
            sLook[16] = ObjectSizer.PercentOf(SelectedObject());

            if (!force && sDrawn)
            {
                // Six positions on screen (pixels: less than a third of one does not show, and a
                // camera or an object that quivers by a hair must not redraw some two hundred
                // pictures at every frame), six parts of the object's turn, five states.
                bool same = true;

                for (int i = 0; i < sLook.Length; i++)
                {
                    float least = i < 6 ? 0.34f : i < 12 ? 0.002f : 0.0001f;

                    if (Math.Abs(sLook[i] - sLastLook[i]) > least)
                    {
                        same = false;
                        break;
                    }
                }

                if (same)
                {
                    return;
                }
            }

            Array.Copy(sLook, sLastLook, sLook.Length);
            Draw(m);
        }

        // ================================================================= drawing

        private static void Draw(Matrix44 m)
        {
            float ui = UIScale.Factor;
            BeginPictures();
            sStrokes.Clear();
            sSpots.Clear();
            sDrawn = false;

            // The placing transform's axes at the object's size (a support's are of length 1).
            float objectSize = ObjectSizer.PercentOf(SelectedObject()) / 100f;
            Vector3 right = Scale(Xyz(m.right), objectSize);
            Vector3 up = Scale(Xyz(m.up), objectSize);
            Vector3 at = Scale(Xyz(m.at), objectSize);
            Vector3 origin = Xyz(m.pos);

            BoundingBox box = Objects.GetBoundingBox(sSelected);
            Vector3 low = box.min;
            Vector3 high = box.max;

            if (!Sane(low) || !Sane(high))
            {
                low = new Vector3(-0.25f, 0f, -0.25f);
                high = new Vector3(0.25f, 0.5f, 0.25f);
            }

            Vector3 middle = new Vector3((low.x + high.x) / 2f, (low.y + high.y) / 2f, (low.z + high.z) / 2f);
            Vector3 centre = Add(origin, Add(Add(Scale(right, middle.x), Scale(up, middle.y)), Scale(at, middle.z)));
            float halfDiagonal = 0.5f * (float)Math.Sqrt(
                Square((high.x - low.x) * Length(right)) +
                Square(sOnWall ? (high.y - low.y) * Length(up) : (high.z - low.z) * Length(at)));

            if (float.IsNaN(halfDiagonal) || halfDiagonal > 20f)
            {
                halfDiagonal = 0.5f;
            }

            // The support's plane: the floor, or the wall (along the wall and up).
            Vector3 planeA = sSide;
            Vector3 planeB = sOnWall ? WorldUp : sFront;
            Vector3 hub = sOnWall ? centre : origin;

            float pixels = Math.Max(PixelsPerMetre(centre, planeA), PixelsPerMetre(centre, planeB));

            if (pixels <= 0.5f)
            {
                HidePictures();
                return;
            }

            float ring = Math.Max(halfDiagonal * 1.15f + 0.08f, 0.28f);
            float seen = Math.Max(SmallestRing * ui, Math.Min(LargestRing * ui, ring * pixels));
            ring = seen / pixels;

            sBase = origin;
            sCentre = centre;
            sRing = ring;

            float top = float.MaxValue;

            if (sMode == Mode.Move)
            {
                // The ring of the support's plane: two arcs, a gap at each side of the screen.
                Vector3[] circle = Circle(hub, planeA, planeB, ring);
                Vector2[] circleSeen = new Vector2[circle.Length];

                if (Project(circle, circleSeen))
                {
                    int left = 0;
                    int rightmost = 0;

                    for (int i = 1; i < circle.Length; i++)
                    {
                        if (circleSeen[i].x < circleSeen[left].x) left = i;
                        if (circleSeen[i].x > circleSeen[rightmost].x) rightmost = i;
                    }

                    const int gap = 4;
                    StrokeOf(Part.Spin, Arc(circle, left + gap, rightmost - gap), White, false, true, true, ref top);
                    StrokeOf(Part.Spin, Arc(circle, rightmost + gap, left - gap), White, false, true, true, ref top);
                }

                // The arrows.
                float reach = ring * 1.3f;
                Arrow(Part.MoveSide, origin, sSide, reach, Red, ref top);
                Arrow(Part.MoveFront, origin, sFront, reach, Blue, ref top);
                Arrow(Part.Lift, origin, WorldUp, reach, Green, ref top);

                // The disc, in the middle of the base (of the frame, on a wall).
                Disc(hub, ref top);
            }
            else
            {
                StrokeOf(Part.TurnUp, Circle(centre, sSide, sFront, ring), Green, true, false, false, ref top);
                StrokeOf(Part.TiltSide, Circle(centre, sFront, WorldUp, ring), Red, true, false, false, ref top);
                StrokeOf(Part.TiltFront, Circle(centre, sSide, WorldUp, ring), Blue, true, false, false, ref top);
            }

            // The size handle: outside the ring, at the corner nearest the bottom right of the
            // screen.
            Vector2 sizeAt = new Vector2(0f, 0f);
            bool sizeFound = false;

            for (int i = 0; i < 4 && SizeHandleShown; i++)
            {
                Vector3 diagonal = Unit(Add(
                    Scale(planeA, (i & 1) == 0 ? 1f : -1f),
                    Scale(planeB, (i & 2) == 0 ? 1f : -1f)));
                Vector2 point;

                if (ToScreen(Add(hub, Scale(diagonal, ring * 1.3f)), out point) &&
                    (!sizeFound || point.x + point.y > sizeAt.x + sizeAt.y))
                {
                    sizeAt = point;
                    sizeFound = true;
                }
            }

            if (sizeFound)
            {
                float button = ButtonPicture * ui;

                // Clear of the ring and its arrowheads: pushed out from the object's centre,
                // on the screen, by half the button and a gap (resizing goes by the mouse's
                // distance to the centre: where the handle sits does not change it).
                Vector2 hubSeen;
                if (ToScreen(hub, out hubSeen))
                {
                    float away = Distance(sizeAt, hubSeen);
                    if (away > 1f)
                    {
                        float push = button * 0.5f + SizeGap * ui;
                        sizeAt = new Vector2(sizeAt.x + (sizeAt.x - hubSeen.x) / away * push,
                                             sizeAt.y + (sizeAt.y - hubSeen.y) / away * push);
                    }
                }

                // Drawn like the toolbar's buttons: the theme's field, the sign in the icon
                // colours of its toolbar toggles (pressed while it is dragged, disabled while
                // another handle is).
                uint[] sizeColors = ToolbarColors();
                int state = sDrag == Part.Size ? 3 : sDrag != Part.None ? 1 : sHover == Part.Size ? 2 : 0;
                uint frame = sDrag != Part.None && sDrag != Part.Size ? Faded(White) : White;
                Place(sSizeFrame, null, sizeAt, button, frame);
                // under the mouse, on the light frame: its colour at rest (see the toolbar)
                Place(sSize, sSizeImage, sizeAt, button, sizeColors[state == 2 ? 0 : state]);
                AddSpot(Part.Size, sizeAt, button * 0.5f);
                top = Math.Min(top, sizeAt.y - button * 0.5f);
            }

            // The toolbar, above everything.
            Vector2 middleSeen;
            if (!ToScreen(centre, out middleSeen))
            {
                middleSeen = sizeAt;
            }

            Rect screen = UIManager.ScreenArea;
            float size = ButtonPicture * ui;
            float spacing = ButtonGap * ui;
            float group = GroupGap * ui;
            Part[] parts = DesignToolActive() ? ToolbarPartsDesign : ToolbarParts;
            float[] offsets = new float[parts.Length];
            float width = 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    width += GroupStartsAt(parts[i]) ? group : spacing;
                }
                offsets[i] = width;
                width += size;
            }
            float x0 = Math.Max(screen.TopLeft.x + 10f, Math.Min(screen.BottomRight.x - 10f - width, middleSeen.x - width / 2f));
            float y = Math.Max(screen.TopLeft.y + 10f + size / 2f, (top == float.MaxValue ? middleSeen.y : top) - 28f * ui);
            uint[] colors = ToolbarColors();
            // the mode in use: the game's toggle button when selected (white: its own colours;
            // light, the icon in the colours of a button off), else the chip in the theme's
            // title colour (the icon in the "on" colours)
            uint chip = sChipsSelected ? White : BetterBuildThemeText.TitleInk().ARGB | 0xFF000000U;

            for (int i = 0; i < parts.Length; i++)
            {
                Part part = parts[i];
                int icon = Array.IndexOf(ToolbarParts, part);
                Vector2 at2 = new Vector2(x0 + offsets[i] + size / 2f, y);
                bool on = (part == Part.ButtonMove && sMode == Mode.Move) ||
                          (part == Part.ButtonTurn && sMode == Mode.Turn);

                // The state, as a toolbar toggle shows it: 0 normal, 1 disabled (while a
                // handle is dragged), 2 under the mouse; on: the same plus 4.
                int state = sDrag != Part.None ? 1 : part == sHover ? 2 : 0;
                // Under the mouse, on the light frame: the icon keeps its colour (the twin's
                // colour under the mouse is made for the game's darker button, it would not be
                // seen) and the chip shows faded behind it.
                bool hovered = state == 2 && !on;
                uint mark = colors[(on && !sChipsSelected ? 4 : 0) + (hovered ? 0 : state)];
                uint frame = sDrag != Part.None ? Faded(White) : White;

                Place(sFrames[i], null, at2, size, frame);
                if (on || hovered)
                {
                    Place(sChips[i], null, at2, size, sDrag != Part.None || hovered ? Faded(chip) : chip);
                }
                Place(sMarks[i], sIconImages[icon], at2, size, mark);
                AddSpot(part, at2, size * 0.5f);
            }

            EndPictures();
            sDrawn = true;
        }

        // The disc of free sliding (in the support's plane), with its four-way mark.
        private static void Disc(Vector3 hub, ref float top)
        {
            float ui = UIScale.Factor;
            Vector2 disc;

            if (!ToScreen(hub, out disc))
            {
                return;
            }

            Color accent = Accent();
            uint fill = Tint(Part.Free, accent.ARGB);
            uint edge = Tint(Part.Free, White);
            uint mark = Tint(Part.Free, BetterBuildCastTheme.Light(accent) ? DarkMark : White);
            Place(sDiscFill, sDiscFillImage, disc, DiscPicture * ui, fill);
            Place(sDiscEdge, sDiscEdgeImage, disc, DiscPicture * ui, edge);
            Place(sDiscMark, sDiscMarkImage, disc, DiscPicture * ui, mark);
            AddSpot(Part.Free, disc, DiscRadius * ui);
            top = Math.Min(top, disc.y - DiscRadius * ui);
        }

        private static void Arrow(Part part, Vector3 from, Vector3 axis, float reach, uint colour, ref float top)
        {
            float ui = UIScale.Factor;
            float per = PixelsPerMetre(from, axis);

            // Seen end-on (its axis towards the camera): too short to be used.
            if (per * reach < 44f * ui)
            {
                return;
            }

            float start = 21f * ui / per;
            StrokeOf(part, new Vector3[] { Add(from, Scale(axis, start)), Add(from, Scale(axis, reach)) },
                colour, false, false, true, ref top);
        }

        // A curve of the world drawn as a chain of pieces; its round start under them, its
        // arrowhead over them.
        private static void StrokeOf(Part part, Vector3[] world, uint colour, bool closed, bool knob, bool head, ref float top)
        {
            if (world == null || world.Length < 2)
            {
                return;
            }

            float ui = UIScale.Factor;
            int count = closed ? world.Length + 1 : world.Length;

            // Kept from one drawing to the next (a stroke is drawn many times a second while
            // the camera moves): what is seen of this stroke goes to its own table at the end.
            if (sSeenWork.Length < count)
            {
                sSeenWork = new Vector2[count + 16];
                sAlongWork = new float[count + 16];
            }

            Vector2[] seen = sSeenWork;

            for (int i = 0; i < count; i++)
            {
                if (!ToScreen(world[i % world.Length], out seen[i]))
                {
                    return;
                }
            }

            float total = 0f;
            float[] along = sAlongWork;
            along[0] = 0f;

            for (int i = 1; i < count; i++)
            {
                total += Distance(seen[i - 1], seen[i]);
                along[i] = total;
            }

            if (total < 2f)
            {
                return;
            }

            int pieces = (int)Math.Ceiling(total / (SegmentStep * ui));
            int free = SegmentCount - sSegmentsUsed;

            if (free <= 0)
            {
                return;
            }

            if (pieces > free)
            {
                pieces = free;
            }

            uint shade = Tint(part, colour);

            if (knob && sKnobsUsed < KnobCount)
            {
                Place(sKnobs[sKnobsUsed++], sKnobImage, seen[0], KnobPicture * ui, shade);
            }

            Vector2 previous = seen[0];
            Vector2 before = seen[0];
            int index = 1;

            for (int k = 1; k <= pieces; k++)
            {
                float s = total * k / pieces;

                while (index < count - 1 && along[index] < s)
                {
                    index++;
                }

                float span = along[index] - along[index - 1];
                float t = span <= 0.0001f ? 0f : (s - along[index - 1]) / span;
                t = Math.Max(0f, Math.Min(1f, t));
                Vector2 point = new Vector2(
                    seen[index - 1].x + (seen[index].x - seen[index - 1].x) * t,
                    seen[index - 1].y + (seen[index].y - seen[index - 1].y) * t);

                double angle = Math.Atan2(point.y - previous.y, point.x - previous.x) * 180.0 / Math.PI;
                angle = ((angle % 180.0) + 180.0) % 180.0;
                int direction = (int)Math.Round(angle / (180.0 / SegmentSteps)) % SegmentSteps;
                Vector2 mid = new Vector2((point.x + previous.x) / 2f, (point.y + previous.y) / 2f);
                Place(sSegments[sSegmentsUsed++], sSegmentImages[direction], mid, SegmentPicture * ui, shade);
                before = previous;
                previous = point;
            }

            bool headed = head && sHeadsUsed < HeadCount;
            Vector2[] hit = new Vector2[headed ? count + 1 : count];
            Array.Copy(seen, hit, count);

            if (headed)
            {
                double angle = Math.Atan2(previous.y - before.y, previous.x - before.x);
                double degrees = ((angle * 180.0 / Math.PI) % 360.0 + 360.0) % 360.0;
                int direction = (int)Math.Round(degrees / (360.0 / HeadSteps)) % HeadSteps;
                Place(sHeads[sHeadsUsed++], sHeadImages[direction], previous, HeadPicture * ui, shade);

                hit[count] = new Vector2(
                    previous.x + (float)Math.Cos(angle) * HeadReach * ui,
                    previous.y + (float)Math.Sin(angle) * HeadReach * ui);
            }

            Stroke stroke = new Stroke();
            stroke.Part = part;
            stroke.Points = hit;
            stroke.World = world;
            sStrokes.Add(stroke);

            foreach (Vector2 point in hit)
            {
                top = Math.Min(top, point.y - 10f * ui);
            }
        }

        private static void AddSpot(Part part, Vector2 centre, float radius)
        {
            Spot spot = new Spot();
            spot.Part = part;
            spot.Centre = centre;
            spot.Radius = radius;
            sSpots.Add(spot);
        }

        // The colour of a handle: lighter under the mouse; while one is dragged, it lighter
        // and the others faded.
        private static uint Tint(Part part, uint colour)
        {
            if (sDrag != Part.None)
            {
                return part == sDrag ? Lighten(colour, 0.35f) : Faded(colour);
            }

            return part == sHover ? Lighten(colour, 0.45f) : colour;
        }

        private static uint Lighten(uint colour, float amount)
        {
            uint a = colour & 0xFF000000U;
            uint r = (colour >> 16) & 0xFF;
            uint g = (colour >> 8) & 0xFF;
            uint b = colour & 0xFF;
            r = (uint)(r + (255 - r) * amount);
            g = (uint)(g + (255 - g) * amount);
            b = (uint)(b + (255 - b) * amount);
            return a | (r << 16) | (g << 8) | b;
        }

        private static uint Faded(uint colour)
        {
            return (colour & 0x00FFFFFFU) | 0x46000000U;
        }

        // Where a new group of the toolbar begins (a wider gap before it): the modes after
        // Delete, Cancel and OK after Straighten.
        private static bool GroupStartsAt(Part part)
        {
            return part == Part.ButtonMove || part == Part.ButtonCancel;
        }

        // The 8 state colours of the toolbar's icons: those of the game's Filter button as the
        // interface mod in use draws it, like Better Build's toolbar toggles. With none found,
        // the theme's text colour, and white on the chip.
        private static uint[] ToolbarColors()
        {
            uint[] colors = BetterBuildToolbar.TwinColors();
            if (colors != null && colors.Length >= 8)
            {
                return colors;
            }
            uint ink = BetterBuildThemeText.Ink().ARGB | 0xFF000000U;
            uint faded = Faded(ink);
            return new uint[] { ink, faded, ink, ink, White, Faded(White), White, White };
        }

        private static Color Accent()
        {
            try
            {
                if (BetterBuildThemeText.Themed())
                {
                    Color title = BetterBuildThemeText.TitleInk();

                    if (title.Alpha != 0)
                    {
                        return new Color(title.ARGB | 0xFF000000U);
                    }
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.Accent", exception);
            }

            return new Color(GameBlue);
        }

        // ================================================================= hit test

        private static Part HitTest(Vector2 mouse)
        {
            // The round spots first (the toolbar is over everything), then the strokes: the
            // nearest one.
            for (int i = sSpots.Count - 1; i >= 0; i--)
            {
                Spot spot = sSpots[i];

                if (Distance(mouse, spot.Centre) <= spot.Radius)
                {
                    return spot.Part;
                }
            }

            float best = StrokeHit * UIScale.Factor;
            Part found = Part.None;

            foreach (Stroke stroke in sStrokes)
            {
                Vector2[] points = stroke.Points;

                for (int i = 1; i < points.Length; i++)
                {
                    float d = DistanceToSegment(mouse, points[i - 1], points[i]);

                    if (d < best)
                    {
                        best = d;
                        found = stroke.Part;
                    }
                }
            }

            return found;
        }

        // ================================================================= press and drag

        private static void Press(Part part, Vector2 mouse)
        {
            switch (part)
            {
                case Part.ButtonMove:
                    sMode = Mode.Move;
                    sHover = Part.None;
                    Update(true);
                    return;

                case Part.ButtonTurn:
                    sMode = Mode.Turn;
                    sHover = Part.None;
                    Update(true);
                    return;

                case Part.ButtonLevel:
                    Straighten();
                    return;

                case Part.ButtonCancel:
                    RestoreOriginal();
                    Deselect();
                    return;

                case Part.ButtonOk:
                    Deselect();
                    return;

                case Part.ButtonDelete:
                    DeleteSelected();
                    return;
            }

            BeginDrag(part, mouse);
        }

        // Sold the game's own way (the money back, the game's undo bringing it back): the
        // placement module takes it in the hand and gives the game its delete key.
        private static void DeleteSelected()
        {
            GameObject obj = SelectedObject();
            Deselect();

            if (obj != null && !PlacementTools.BBDeleteObject(obj))
            {
                Audio.StartSound("ui_error");
            }
        }

        // Back as it was when selected: its size and its place (the placement module keeps both).
        private static void RestoreOriginal()
        {
            PlacementTools.BBRestoreSelection(SelectedObject());
        }

        // Upright again, facing where it faces, at its own size (also an object made bigger or
        // smaller by an earlier test build, through its transform).
        private static void Straighten()
        {
            // One operation of the history (undone with Ctrl+Z).
            PlacementTools.BBGizmoBegin(SelectedObject(), (int)Part.None);

            ObjectGuid placed = Placed();
            Matrix44 m = PlacementTools.BBGetTransform(placed);
            m.right = new Vector4(sSide.x, sSide.y, sSide.z, m.right.w);
            m.up = new Vector4(0f, 1f, 0f, m.up.w);
            m.at = new Vector4(sFront.x, sFront.y, sFront.z, m.at.w);
            PlacementTools.BBSetTransform(placed, m);

            GameObject obj = SelectedObject();

            if (obj != null && ObjectSizer.PercentOf(obj) != 100)
            {
                ObjectSizer.SetPercent(obj, 100);
            }

            PlacementTools.BBGizmoEnd(true);
            Update(true);
        }

        private static void BeginDrag(Part part, Vector2 mouse)
        {
            // The size handle is the placement module's gesture (its exact size, its undo).
            PlacementTools.BBGizmoBegin(SelectedObject(), (int)part);

            Matrix44 m = PlacementTools.BBGetTransform(Placed());
            sDrag = part;
            sDragMouse = mouse;
            sDragStart = m;
            sDragSide = sSide;
            sDragFront = sFront;

            Vector3 planeA = sSide;
            Vector3 planeB = sOnWall ? WorldUp : sFront;
            Vector3 hub = sOnWall ? sCentre : sBase;

            switch (part)
            {
                case Part.MoveSide:
                case Part.MoveFront:
                case Part.Lift:
                    {
                        sDragAxis = part == Part.MoveSide ? sSide : part == Part.MoveFront ? sFront : WorldUp;
                        sDragScreenAxis = ScreenAxis(sBase, sDragAxis);
                        break;
                    }

                case Part.Free:
                    {
                        sDragPlaneAWorld = planeA;
                        sDragPlaneBWorld = planeB;
                        sDragPlaneA = ScreenAxis(hub, planeA);
                        sDragPlaneB = ScreenAxis(hub, planeB);
                        break;
                    }

                case Part.Spin:
                case Part.TurnUp:
                    {
                        // Round the support's normal (the vertical; the wall's way out), by the
                        // mouse's angle round the middle, measured in the plane of the turn.
                        bool spin = part == Part.Spin;
                        sDragPivot = spin ? hub : sCentre;
                        sDragAxis = spin && sOnWall ? sFront : WorldUp;
                        sDragPlaneAWorld = sSide;
                        sDragPlaneBWorld = spin && sOnWall ? WorldUp : sFront;
                        sDragPlaneA = ScreenAxis(sDragPivot, sDragPlaneAWorld);
                        sDragPlaneB = ScreenAxis(sDragPivot, sDragPlaneBWorld);
                        ToScreen(sDragPivot, out sDragPivotSeen);
                        sDragAngle = PlaneAngle(mouse);

                        // Which way a positive turn goes in that plane.
                        Vector3 turned = Turn(sDragPlaneAWorld, sDragAxis, 0.1f);
                        sDragSign = Dot(turned, sDragPlaneBWorld) >= 0f ? 1f : -1f;
                        break;
                    }

                case Part.TiltSide:
                case Part.TiltFront:
                    {
                        // Along the ring, from where it was taken: how many pixels a turn of one
                        // radian moves that point of the ring on screen.
                        sDragPivot = sCentre;
                        sDragAxis = part == Part.TiltSide ? sSide : sFront;
                        Vector3 point = NearestOnRing(part, mouse);
                        Vector2 seen, moved;

                        if (!ToScreen(point, out seen) ||
                            !ToScreen(Add(sDragPivot, Turn(Sub(point, sDragPivot), sDragAxis, 0.05f)), out moved))
                        {
                            sDrag = Part.None;
                            return;
                        }

                        Vector2 tangent = new Vector2((moved.x - seen.x) / 0.05f, (moved.y - seen.y) / 0.05f);
                        float least = 40f * UIScale.Factor;
                        float length = (float)Math.Sqrt(tangent.x * tangent.x + tangent.y * tangent.y);

                        if (length < least)
                        {
                            tangent = length < 0.001f
                                ? new Vector2(0f, -least)
                                : new Vector2(tangent.x * least / length, tangent.y * least / length);
                        }

                        sDragScreenAxis = tangent;
                        break;
                    }

                case Part.Size:
                    {
                        Vector2 seen;
                        ToScreen(hub, out seen);
                        sDragPivotSeen = seen;
                        sDragDistance = Math.Max(8f, Distance(mouse, seen));
                        break;
                    }
            }

            try
            {
                UIManager.SetCaptureTarget(InputContext.kICMouse, sScene);
                sCaptured = true;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectManipulator.Capture", exception);
            }

            Update(true);
        }

        private static void DragTo(Vector2 mouse)
        {
            // The size handle: the module sizes the object from how far the mouse is from the
            // pivot, against how far it was when the drag began.
            if (PlacementTools.BBGizmoMove(SelectedObject(), (int)sDrag, mouse, sDragPivotSeen, sDragDistance))
            {
                Update(true);
                return;
            }

            if (sSelected == ObjectGuid.InvalidObjectGuid)
            {
                EndDrag(false);
                return;
            }

            Matrix44 m = sDragStart;
            float dx = mouse.x - sDragMouse.x;
            float dy = mouse.y - sDragMouse.y;

            switch (sDrag)
            {
                case Part.MoveSide:
                case Part.MoveFront:
                case Part.Lift:
                    {
                        Vector2 d = sDragScreenAxis;
                        float metres = (dx * d.x + dy * d.y) / Math.Max(1f, d.x * d.x + d.y * d.y);
                        metres = Math.Max(-60f, Math.Min(60f, metres));
                        Vector3 position = Add(Xyz(m.pos), Scale(sDragAxis, metres));
                        m.pos = new Vector4(position.x, position.y, position.z, m.pos.w);
                        break;
                    }

                case Part.Free:
                    {
                        Vector2 a = sDragPlaneA;
                        Vector2 b = sDragPlaneB;
                        float det = a.x * b.y - a.y * b.x;

                        if (Math.Abs(det) < 1f)
                        {
                            return;
                        }

                        float u = (dx * b.y - dy * b.x) / det;
                        float v = (a.x * dy - a.y * dx) / det;
                        u = Math.Max(-60f, Math.Min(60f, u));
                        v = Math.Max(-60f, Math.Min(60f, v));
                        Vector3 position = Add(Xyz(m.pos), Add(Scale(sDragPlaneAWorld, u), Scale(sDragPlaneBWorld, v)));
                        m.pos = new Vector4(position.x, position.y, position.z, m.pos.w);
                        break;
                    }

                case Part.Spin:
                case Part.TurnUp:
                    {
                        float angle = Wrap(PlaneAngle(mouse) - sDragAngle) * sDragSign;
                        angle = SnapTurn(sDragAxis, angle);
                        TurnFrame(ref m, sDragAxis, angle, sDragPivot);

                        // The handles turn with the object round the vertical; a turn round a
                        // wall's way out leaves them as they were.
                        if (Math.Abs(Dot(sDragAxis, WorldUp)) > 0.9f)
                        {
                            sSide = Turn(sDragSide, sDragAxis, angle);
                            sFront = Turn(sDragFront, sDragAxis, angle);
                        }

                        break;
                    }

                case Part.TiltSide:
                case Part.TiltFront:
                    {
                        Vector2 d = sDragScreenAxis;
                        float angle = (dx * d.x + dy * d.y) / Math.Max(1f, d.x * d.x + d.y * d.y);
                        angle = Snap(angle, (float)(1.5 * Math.PI / 180.0));
                        TurnFrame(ref m, sDragAxis, angle, sDragPivot);
                        break;
                    }
            }

            PlacementTools.BBSetTransform(Placed(), m);
            Update(true);
        }

        private static void EndDrag(bool done)
        {
            PlacementTools.BBGizmoEnd(done);

            Part was = sDrag;
            sDrag = Part.None;

            if (sCaptured)
            {
                sCaptured = false;

                try
                {
                    if (sScene != null)
                    {
                        UIManager.ReleaseCapture(InputContext.kICMouse, sScene);
                    }
                }
                catch (Exception)
                {
                }
            }

            // Its turn as the drag left it: the handles' axes stay the drag's.
            if (was != Part.None && sSelected != ObjectGuid.InvalidObjectGuid)
            {
                sFramed = PlacementTools.BBGetTransform(Placed());
            }

            if (done && was != Part.None && sSelected != ObjectGuid.InvalidObjectGuid)
            {
                Update(true);
            }
        }

        // The mouse's angle round the pivot, in the plane of the turn (seen in perspective: the
        // pixels are brought back to that plane's metres first).
        private static float PlaneAngle(Vector2 mouse)
        {
            Vector2 a = sDragPlaneA;
            Vector2 b = sDragPlaneB;
            float dx = mouse.x - sDragPivotSeen.x;
            float dy = mouse.y - sDragPivotSeen.y;
            float det = a.x * b.y - a.y * b.x;

            if (Math.Abs(det) < 0.001f)
            {
                return (float)Math.Atan2(dy, dx);
            }

            float u = (dx * b.y - dy * b.x) / det;
            float v = (a.x * dy - a.y * dx) / det;
            return (float)Math.Atan2(v, u);
        }

        // A turn round the vertical stops on the 15 degree steps of the object's own heading;
        // any other on the steps of the turn itself.
        private static float SnapTurn(Vector3 axis, float angle)
        {
            if (Math.Abs(Dot(axis, WorldUp)) < 0.9f)
            {
                return Snap(angle, (float)(1.5 * Math.PI / 180.0));
            }

            Vector3 front = Turn(sDragFront, axis, angle);
            Vector3 further = Turn(sDragFront, axis, angle + 0.01f);
            float heading = (float)Math.Atan2(front.x, front.z);
            float next = (float)Math.Atan2(further.x, further.z);
            float rate = Wrap(next - heading) / 0.01f;

            if (Math.Abs(rate) < 0.5f)
            {
                return angle;
            }

            float nearest = (float)Math.Round(heading / SnapStep) * SnapStep;
            float off = Wrap(nearest - heading);

            if (Math.Abs(off) < (float)(2.0 * Math.PI / 180.0))
            {
                return angle + off / rate;
            }

            return angle;
        }

        private static float Snap(float angle, float within)
        {
            float nearest = (float)Math.Round(angle / SnapStep) * SnapStep;
            return Math.Abs(angle - nearest) < within ? nearest : angle;
        }

        // The point of a ring nearest to the mouse on screen.
        private static Vector3 NearestOnRing(Part part, Vector2 mouse)
        {
            foreach (Stroke stroke in sStrokes)
            {
                if (stroke.Part != part || stroke.World == null)
                {
                    continue;
                }

                Vector3 best = stroke.World[0];
                float bestDistance = float.MaxValue;

                foreach (Vector3 point in stroke.World)
                {
                    Vector2 seen;

                    if (ToScreen(point, out seen))
                    {
                        float d = Distance(seen, mouse);

                        if (d < bestDistance)
                        {
                            bestDistance = d;
                            best = point;
                        }
                    }
                }

                return best;
            }

            return Add(sDragPivot, Scale(WorldUp, sRing));
        }

        // ================================================================= the object's frame

        // The object turned round an axis through a pivot: its three axes and its position.
        private static void TurnFrame(ref Matrix44 m, Vector3 axis, float angle, Vector3 pivot)
        {
            Vector3 right = Turn(Xyz(m.right), axis, angle);
            Vector3 up = Turn(Xyz(m.up), axis, angle);
            Vector3 at = Turn(Xyz(m.at), axis, angle);
            Vector3 position = Add(pivot, Turn(Sub(Xyz(m.pos), pivot), axis, angle));
            m.right = new Vector4(right.x, right.y, right.z, m.right.w);
            m.up = new Vector4(up.x, up.y, up.z, m.up.w);
            m.at = new Vector4(at.x, at.y, at.z, m.at.w);
            m.pos = new Vector4(position.x, position.y, position.z, m.pos.w);
        }

        // ================================================================= pictures

        private const string GizmoLayout = "BetterBuildGizmo";
        private const uint FirstPictureID = 0x0BC5F000U;

        // In the layout's order (tools/make_gizmo_layout.py).
        private const int KnobCount = 4;
        private const int SegmentCount = 272;
        private const int HeadCount = 8;
        private const int SegmentSteps = 32;
        private const int HeadSteps = 64;
        private const uint ImageType = 0x2F7D0004U;

        private sealed class Picture
        {
            internal Window Window;
            internal ImageDrawable Drawable;   // null for a frame or a chip
            internal StdDrawable Std;          // a frame or a chip
            internal UIImage Image;
            internal float Scale;
            internal Rect Area;
            internal uint Shade;
            internal bool Shown;
            internal bool Used;
        }

        private static Layout sLayout;
        private static Window sRoot;
        private static bool sPicturesFailed;
        private static Picture[] sKnobs;
        private static Picture[] sSegments;
        private static Picture[] sHeads;
        private static Picture sDiscFill;
        private static Picture sDiscEdge;
        private static Picture sDiscMark;
        private static Picture sSize;
        private static Picture sSizeFrame;
        private static Picture[] sFrames;
        private static Picture[] sChips;
        private static bool sChipsSelected;   // the chips show the game's selected tab
        private static Picture[] sMarks;
        private static readonly List<Picture> sAll = new List<Picture>();

        private static readonly UIImage[] sSegmentImages = new UIImage[SegmentSteps];
        private static readonly UIImage[] sHeadImages = new UIImage[HeadSteps];
        private static readonly UIImage[] sIconImages = new UIImage[6];
        private static UIImage sKnobImage;
        private static UIImage sDiscFillImage;
        private static UIImage sDiscEdgeImage;
        private static UIImage sDiscMarkImage;
        private static UIImage sSizeImage;

        private static int sKnobsUsed;
        private static int sSegmentsUsed;
        private static int sHeadsUsed;
        private static Vector2 sOffset;

        private static bool MakePictures()
        {
            if (sRoot != null && !sRoot.Disposed)
            {
                return true;
            }

            if (sPicturesFailed || sScene == null)
            {
                return false;
            }

            try
            {
                sAll.Clear();
                sLayout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(GizmoLayout, 0U));
                sRoot = sLayout != null ? sLayout.GetWindowByExportID(1) as Window : null;

                if (sRoot == null)
                {
                    throw new Exception("Layout " + GizmoLayout + " not found.");
                }

                uint id = FirstPictureID;
                sKnobs = TakePictures(ref id, KnobCount);
                sSegments = TakePictures(ref id, SegmentCount);
                sHeads = TakePictures(ref id, HeadCount);
                Picture[] disc = TakePictures(ref id, 3);
                sDiscFill = disc[0];
                sDiscEdge = disc[1];
                sDiscMark = disc[2];
                // The size handle's frame, last in the layout, is taken first: drawn under it.
                uint framed = id + 1 + 2 * (uint)ToolbarParts.Length;   // after the marks (V4.1)
                uint sizeFramed = framed + 2 * (uint)ToolbarParts.Length;
                sSizeFrame = TakeFramed(ref sizeFramed, 1)[0];
                sSize = TakePictures(ref id, 1)[0];
                id += (uint)ToolbarParts.Length;      // the round discs of V4, not drawn any more
                sFrames = TakeFramed(ref framed, ToolbarParts.Length);
                sChips = TakeFramed(ref framed, ToolbarParts.Length);
                sMarks = TakePictures(ref id, ToolbarParts.Length);

                // The frames: the interface mod's text field, as on the toolbar toggles (the
                // layout's own picture, the game's field, when none is found).
                UIImage field = BetterBuildPictures.FieldPicture();
                if (field != null)
                {
                    foreach (Picture frame in sFrames)
                    {
                        frame.Std[DrawableBase.ControlStates.kNormal] = field;
                    }
                    sSizeFrame.Std[DrawableBase.ControlStates.kNormal] = field;
                }

                // The chips (the mode in use): the game's selected catalog tab, as the
                // interface mod draws it, like the toolbar toggles that are on.
                sChipsSelected = true;
                foreach (Picture chip in sChips)
                {
                    sChipsSelected &= BetterBuildPictures.Selected(chip.Std);
                }

                // Drawn in this order, each over the ones before it: round stroke ends, stroke
                // pieces, arrowheads, the disc (its fill, edge, mark), the size handle (its
                // frame, its sign), the toolbar's frames, chips and marks. (The layout's order alone is not the order
                // the game draws them in: seen in game, the marks were under their discs.)
                foreach (Picture picture in sAll)
                {
                    picture.Window.MoveToFront();
                }

                for (int i = 0; i < SegmentSteps; i++)
                {
                    sSegmentImages[i] = LoadPicture(string.Format("BetterBuild_GizmoSeg{0:00}_white", i));
                }

                for (int i = 0; i < HeadSteps; i++)
                {
                    sHeadImages[i] = LoadPicture(string.Format("BetterBuild_GizmoHead{0:00}_white", i));
                }

                for (int i = 0; i < ToolbarIcons.Length; i++)
                {
                    sIconImages[i] = LoadPicture("BetterBuild_GizmoIcon" + ToolbarIcons[i] + "_white");
                }

                sKnobImage = LoadPicture("BetterBuild_GizmoKnob_white");
                sDiscFillImage = LoadPicture("BetterBuild_GizmoDotFill_white");
                sDiscEdgeImage = LoadPicture("BetterBuild_GizmoDotEdge_white");
                sDiscMarkImage = LoadPicture("BetterBuild_GizmoDotMark_white");
                sSizeImage = LoadPicture("BetterBuild_GizmoIconSize_white");

                WindowBase from = sRoot.Parent;
                if (from != null)
                {
                    from.RemoveChild(sRoot);
                }

                sScene.AddChild(sRoot);
                BetterBuildBorrow.IgnoreMouse(sRoot);
                Rect area = sScene.Area;
                sRoot.Area = new Rect(0f, 0f, area.Width, area.Height);
                sRoot.Visible = false;

                return true;
            }
            catch (Exception exception)
            {
                // Not again for this world: the mode stays off.
                BetterBuildLog.Error("ObjectManipulator.MakePictures", exception);
                ForgetPictures();
                sPicturesFailed = true;
                sEnabled = false;
                sSelected = ObjectGuid.InvalidObjectGuid;
                SyncToggles();
                return false;
            }
        }

        private static Picture[] TakePictures(ref uint id, int count)
        {
            Picture[] pictures = new Picture[count];

            for (int i = 0; i < count; i++, id++)
            {
                Window window = sRoot.GetChildByID(id, false) as Window;
                ImageDrawable drawable = window != null ? window.Drawable as ImageDrawable : null;

                if (drawable == null)
                {
                    throw new Exception(string.Format("Picture 0x{0:X8} of {1} not found.", id, GizmoLayout));
                }

                drawable.FixedWidth = true;
                drawable.FixedHeight = true;
                window.Visible = false;

                Picture picture = new Picture();
                picture.Window = window;
                picture.Drawable = drawable;
                picture.Scale = -1f;
                picture.Shade = 0xFFFFFFFFU;
                pictures[i] = picture;
                sAll.Add(picture);
            }

            return pictures;
        }

        // The toolbar's frames and chips: 9-sliced drawings of the layout, only placed and shaded.
        private static Picture[] TakeFramed(ref uint id, int count)
        {
            Picture[] pictures = new Picture[count];

            for (int i = 0; i < count; i++, id++)
            {
                Window window = sRoot.GetChildByID(id, false) as Window;
                StdDrawable drawable = window != null ? window.Drawable as StdDrawable : null;

                if (drawable == null)
                {
                    throw new Exception(string.Format("Frame 0x{0:X8} of {1} not found.", id, GizmoLayout));
                }

                window.Visible = false;

                Picture picture = new Picture();
                picture.Window = window;
                picture.Std = drawable;
                picture.Scale = -1f;
                picture.Shade = 0xFFFFFFFFU;
                pictures[i] = picture;
                sAll.Add(picture);
            }

            return pictures;
        }

        private static UIImage LoadPicture(string name)
        {
            UIImage image = UIManager.LoadUIImage(new ResourceKey(ResourceUtils.HashString64(name), ImageType, 0U));

            if (image == null)
            {
                throw new Exception("Picture " + name + " not found.");
            }

            return image;
        }

        private static void BeginPictures()
        {
            sKnobsUsed = 0;
            sSegmentsUsed = 0;
            sHeadsUsed = 0;

            foreach (Picture picture in sAll)
            {
                picture.Used = false;
            }

            if (!sRoot.Visible)
            {
                Rect area = sScene.Area;
                sRoot.Area = new Rect(0f, 0f, area.Width, area.Height);
                sRoot.Visible = true;
            }

            // Screen pixels to the root's own (the root covers the scene window).
            sOffset = sRoot.ScreenToWindow(new Vector2(0f, 0f));
        }

        private static void EndPictures()
        {
            foreach (Picture picture in sAll)
            {
                if (!picture.Used && picture.Shown)
                {
                    picture.Window.Visible = false;
                    picture.Shown = false;
                }
            }
        }

        // A picture drawn at its own size times the interface's scale, its middle on a point
        // of the screen. Only what changed is given to the game.
        private static void Place(Picture picture, UIImage image, Vector2 centre, float size, uint shade)
        {
            if (picture == null)
            {
                return;
            }

            float scale = UIScale.Factor;

            // A frame or a chip (a 9-sliced drawing of the layout) keeps its picture.
            if (picture.Drawable != null && !object.ReferenceEquals(picture.Image, image))
            {
                picture.Drawable.Image = image;
                picture.Image = image;
            }

            if (picture.Drawable != null && picture.Scale != scale)
            {
                picture.Drawable.Scale = scale;
                picture.Scale = scale;
            }

            float x = centre.x + sOffset.x;
            float y = centre.y + sOffset.y;
            float half = size / 2f;
            Rect area = new Rect(x - half, y - half, x + half, y + half);

            if (!picture.Shown || picture.Area != area)
            {
                picture.Window.Area = area;
                picture.Area = area;
            }

            if (picture.Shade != shade)
            {
                picture.Window.ShadeColor = new Color(shade);
                picture.Shade = shade;
            }

            if (!picture.Shown)
            {
                picture.Window.Visible = true;
                picture.Shown = true;
            }

            picture.Used = true;
        }

        private static void HidePictures()
        {
            sDrawn = false;

            try
            {
                if (sRoot != null && !sRoot.Disposed)
                {
                    sRoot.Visible = false;
                }
            }
            catch (Exception)
            {
            }
        }

        // The scene window changed (a new world): its windows went with it.
        private static void ForgetPictures()
        {
            sLayout = null;
            sRoot = null;
            sKnobs = null;
            sSegments = null;
            sHeads = null;
            sDiscFill = null;
            sDiscEdge = null;
            sDiscMark = null;
            sSize = null;
            sSizeFrame = null;
            sFrames = null;
            sChips = null;
            sMarks = null;
            sAll.Clear();
            sDrawn = false;
            sPicturesFailed = false;
        }

        // ================================================================= screen

        // The first click tells the unit of World.GetScreenSpacePos: the point clicked is
        // where the mouse is.
        private static void Calibrate(Vector3 clicked, Vector2 mouse)
        {
            if (sProjection != Projection.Unknown)
            {
                return;
            }

            Vector2 raw;
            if (!World.GetScreenSpacePos(clicked, out raw))
            {
                return;
            }

            Projection best = Projection.Pixels;
            float bestDistance = float.MaxValue;

            foreach (Projection kind in new Projection[] { Projection.Pixels, Projection.Unit, Projection.UnitUp, Projection.Centred })
            {
                float d = Distance(Convert(raw, kind), mouse);

                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = kind;
                }
            }

            sProjection = best;
        }

        private static Vector2 Convert(Vector2 raw, Projection kind)
        {
            Rect area = UIManager.ScreenArea;
            float left = area.TopLeft.x;
            float top = area.TopLeft.y;
            float width = Math.Max(1f, area.Width);
            float height = Math.Max(1f, area.Height);

            switch (kind)
            {
                case Projection.Unit:
                    return new Vector2(left + raw.x * width, top + raw.y * height);
                case Projection.UnitUp:
                    return new Vector2(left + raw.x * width, top + (1f - raw.y) * height);
                case Projection.Centred:
                    return new Vector2(left + (raw.x + 1f) * 0.5f * width, top + (1f - raw.y) * 0.5f * height);
                default:
                    return raw;
            }
        }

        // A point of the world on screen, in screen pixels.
        private static bool ToScreen(Vector3 world, out Vector2 screen)
        {
            Vector2 raw;
            screen = new Vector2(0f, 0f);

            if (!World.GetScreenSpacePos(world, out raw))
            {
                return false;
            }

            screen = Convert(raw, sProjection);
            return !float.IsNaN(screen.x) && !float.IsNaN(screen.y) &&
                   !float.IsInfinity(screen.x) && !float.IsInfinity(screen.y);
        }

        private static bool Project(Vector3[] world, Vector2[] seen)
        {
            for (int i = 0; i < world.Length; i++)
            {
                if (!ToScreen(world[i], out seen[i]))
                {
                    return false;
                }
            }

            return true;
        }

        // Pixels on screen per metre along an axis, near a point.
        private static float PixelsPerMetre(Vector3 at, Vector3 axis)
        {
            Vector2 a, b;

            if (!ToScreen(at, out a) || !ToScreen(Add(at, Scale(axis, 0.25f)), out b))
            {
                return 0f;
            }

            return Distance(a, b) * 4f;
        }

        // An axis seen on screen near a point: pixels per metre, as a vector.
        private static Vector2 ScreenAxis(Vector3 at, Vector3 axis)
        {
            Vector2 a, b;

            if (!ToScreen(at, out a) || !ToScreen(Add(at, Scale(axis, 0.25f)), out b))
            {
                return new Vector2(0f, 0f);
            }

            return new Vector2((b.x - a.x) * 4f, (b.y - a.y) * 4f);
        }

        private static Vector3[] Circle(Vector3 centre, Vector3 a, Vector3 b, float radius)
        {
            Vector3[] points = new Vector3[72];

            for (int i = 0; i < points.Length; i++)
            {
                double t = i * 2.0 * Math.PI / points.Length;
                points[i] = Add(centre, Add(
                    Scale(a, radius * (float)Math.Cos(t)),
                    Scale(b, radius * (float)Math.Sin(t))));
            }

            return points;
        }

        // The points of a circle from one index to another, going up (round the end).
        private static Vector3[] Arc(Vector3[] circle, int from, int to)
        {
            int n = circle.Length;
            from = ((from % n) + n) % n;
            to = ((to % n) + n) % n;
            int count = ((to - from) % n + n) % n + 1;
            Vector3[] points = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                points[i] = circle[(from + i) % n];
            }

            return points;
        }

        // ================================================================= small maths

        private static Vector3 Xyz(Vector4 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }

        private static Vector3 Add(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        }

        private static Vector3 Sub(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        }

        private static Vector3 Scale(Vector3 v, float s)
        {
            return new Vector3(v.x * s, v.y * s, v.z * s);
        }

        private static float Dot(Vector3 a, Vector3 b)
        {
            return a.x * b.x + a.y * b.y + a.z * b.z;
        }

        private static Vector3 Cross(Vector3 a, Vector3 b)
        {
            return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        }

        private static float Length(Vector3 v)
        {
            return (float)Math.Sqrt(Dot(v, v));
        }

        private static Vector3 Unit(Vector3 v)
        {
            float length = Length(v);
            return length > 0.0001f ? Scale(v, 1f / length) : new Vector3(0f, 0f, 1f);
        }

        // A direction laid on the floor (or the fallback when it stands upright).
        private static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            return Length(flat) > 0.05f ? Unit(flat) : fallback;
        }

        // A vector turned round an axis (a unit vector) by an angle.
        private static Vector3 Turn(Vector3 v, Vector3 axis, float angle)
        {
            float c = (float)Math.Cos(angle);
            float s = (float)Math.Sin(angle);
            return Add(Add(Scale(v, c), Scale(Cross(axis, v), s)), Scale(axis, Dot(axis, v) * (1f - c)));
        }

        private static float Wrap(float angle)
        {
            while (angle > Math.PI)
            {
                angle -= (float)(2.0 * Math.PI);
            }

            while (angle < -Math.PI)
            {
                angle += (float)(2.0 * Math.PI);
            }

            return angle;
        }

        private static float Square(float v)
        {
            return v * v;
        }

        private static bool Sane(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
                   Math.Abs(v.x) < 50f && Math.Abs(v.y) < 50f && Math.Abs(v.z) < 50f;
        }

        private static float Distance(Vector2 a, Vector2 b)
        {
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            float vx = b.x - a.x;
            float vy = b.y - a.y;
            float lengthSquared = vx * vx + vy * vy;
            float t = lengthSquared <= 0.0001f ? 0f : ((p.x - a.x) * vx + (p.y - a.y) * vy) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            return Distance(p, new Vector2(a.x + vx * t, a.y + vy * t));
        }
    }
}
