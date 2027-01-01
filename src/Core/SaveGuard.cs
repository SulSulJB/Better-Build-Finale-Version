// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.SimIFace.CustomContent;

namespace BetterBuildByJojobou
{
    /*
     * Resized objects and saved games (the placement module's ContinuousSave.cs says why).
     *
     * Every save the game writes goes through LoadSaveManager.SaveGame (the game's menu, its
     * save on quitting, Better Build's save button, NRaas Saver, a move to another world) or
     * LoadSaveManager.SaveTravel (a trip). Better Build's copies of both do what the game's
     * do (SimIFace, LoadSaveManager), and tell the module just before the save is written and
     * just after: for that time every resized object is off its invisible support, so a save
     * never holds one standing on it.
     *
     * A lot written out of the world goes through DownloadContent.StoreLotContents (saved to
     * the Library, a household exported with its lot, a lot moved to the bin, Edit Town's move
     * and rotate of a lot): the game writes each object where it stands, and an object on an
     * invisible support (resized, or hung freely on a wall) has no place of its own on the
     * lot: placed elsewhere, it landed at the lot's corner by the street. So the same is done
     * around it. (The sizes do not travel with the lot: the objects come back at their normal
     * size, each in its place.)
     *
     * Whatever happens on Better Build's side, the save itself is written as the game would.
     */
    public static class SaveGuard
    {
        // The game's own error number when it has no save manager.
        private const uint NoLoadSaveManager = 14u;

        [ReplaceMethod(typeof(LoadSaveManager), "SaveGame")]
        public static uint SaveGame(LoadSaveFileInfo info, bool bIsTravelling)
        {
            ILoadSaveManager manager = Manager();

            if (manager == null)
            {
                return NoLoadSaveManager;
            }

            bool told = Before();

            try
            {
                return manager.SaveGame(info, bIsTravelling);
            }
            finally
            {
                After(told);
            }
        }

        [ReplaceMethod(typeof(LoadSaveManager), "SaveTravel")]
        public static uint SaveTravel()
        {
            ILoadSaveManager manager = Manager();

            if (manager == null)
            {
                return NoLoadSaveManager;
            }

            bool told = Before();

            try
            {
                return manager.SaveTravel();
            }
            finally
            {
                After(told);
            }
        }

        [ReplaceMethod(typeof(DownloadContent), "StoreLotContents")]
        public static ulong StoreLotContents(IExportableContent lot, ulong lotId)
        {
            IDownloadContent content = AppDomain.CurrentDomain.GetData("DownloadContent") as IDownloadContent;

            if (content == null)
            {
                return 0uL;
            }

            bool told = Before();

            try
            {
                return content.StoreLotContents(lot, lotId);
            }
            finally
            {
                After(told);
            }
        }

        // The game's save manager, where the game's LoadSaveManager finds it.
        private static ILoadSaveManager Manager()
        {
            return AppDomain.CurrentDomain.GetData("LoadSaveManager") as ILoadSaveManager;
        }

        // (An older placement module, without these calls, must not stop a save: the calls
        // are made inside a try.)
        private static bool Before()
        {
            try
            {
                ObjectSizer.BeforeSave();
                return true;
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("SaveGuard.Before", exception);
                return false;
            }
        }

        private static void After(bool told)
        {
            if (!told)
            {
                return;
            }

            try
            {
                ObjectSizer.AfterSave();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("SaveGuard.After", exception);
            }
        }
    }
}
