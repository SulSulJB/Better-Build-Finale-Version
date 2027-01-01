// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.BetterBuildPlacement;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * An object's size, the same on every side, without deforming it: the manipulation
     * mode's side of the placement module (src/Placement, PlacementTools).
     *
     * The engine cannot show an object bigger or smaller by its own transform
     * (Objects.SetTransform keeps a rotation only: seen in game, a plant pinched on its
     * sides). The module seats a resized object on an invisible carrier made by the game's
     * Create-a-Sim tools, whose root bone is given the size by a blend, any size (not steps).
     * Its carrier, its work in the background, its following of the game's own moves, its
     * saving and its undo are the module's; the manipulation mode asks through here.
     */
    internal static class ObjectSizer
    {
        // The object whose transform places the object (the module moves its carrier with it).
        internal static ObjectGuid PlacedBy(GameObject obj)
        {
            return PlacementTools.BBPlacedBy(obj);
        }

        // The object's size in per cent (rounded: the module's size is not in steps).
        internal static int PercentOf(GameObject obj)
        {
            return PlacementTools.BBPercentOf(obj);
        }

        // Where the object stands.
        internal static Matrix44 PlaceOf(GameObject obj)
        {
            return PlacementTools.BBGetPose(obj);
        }

        // The object put at a place.
        internal static void Place(GameObject obj, Matrix44 place)
        {
            PlacementTools.BBSetPose(obj, place);
        }

        // The object at a size (shown a few frames later the first time); false: not possible.
        internal static bool SetPercent(GameObject obj, int percent)
        {
            return PlacementTools.BBSetPercent(obj, percent);
        }

        // The scene window of Buy or Build mode: the module follows its resized objects there.
        internal static void Hook(SceneMgrWindow scene)
        {
            PlacementTools.BBGizmoAttach(scene);
        }

        // Carriers whose object is gone go.
        internal static void Sweep()
        {
            PlacementTools.BBSweep();
        }

        // A save about to be written, and just written (SaveGuard): every resized object off
        // its carrier for that time.
        internal static void BeforeSave()
        {
            PlacementTools.BBBeforeSave();
        }

        internal static void AfterSave()
        {
            PlacementTools.BBAfterSave();
        }

        // A world loaded: its saved carriers made ready again, at their sizes.
        internal static void OnWorldLoaded()
        {
            PlacementTools.BBWorldLoaded();
        }

        // The world left: what the Create-a-Sim tools made is let go.
        internal static void OnWorldQuit()
        {
            PlacementTools.BBWorldQuit();
        }

        // What this build of Better Build expects of the placement module (its BBApiVersion).
        private const int ModuleVersion = 27;
        private static bool sModuleChecked;

        // The placement module is a script of its own in the package. Another Better Build
        // file left in the Mods folder can have the game load an older copy of it in place of
        // this one: Better Build's newer features then do nothing. Said once in game. (Read by
        // reflection: a constant read the usual way is copied into this DLL when it is built.)
        internal static void CheckModule()
        {
            if (sModuleChecked)
            {
                return;
            }

            sModuleChecked = true;

            try
            {
                FieldInfo field = typeof(PlacementTools).GetField(
                    "BBApiVersion", BindingFlags.Public | BindingFlags.Static);
                object value = field != null ? field.GetValue(null) : null;

                if (value is int && (int)value >= ModuleVersion)
                {
                    return;
                }

                StyledNotification.Show(
                    new StyledNotification.Format(
                        Localization.LocalizeString("Jojobou/BetterBuild/Placement:OldModule", new object[0]),
                        StyledNotification.NotificationStyle.kSystemMessage));
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("ObjectSizer.CheckModule", exception);
            }
        }
    }
}
