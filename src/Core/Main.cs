// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using MonoPatcherLib;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    [Plugin]
    public class Main
    {
        private const string StartupAlarmName =
            "BetterBuildByJojobou Startup";

        private const string LoadedNotificationKey =
            "Jojobou/BetterBuild/Main:Loaded";

        private static bool sInitialized;

        public Main()
        {
            if (sInitialized)
            {
                return;
            }

            sInitialized = true;

            // NOTE: no explicit MonoPatcher.PatchAll() here.
            // [Plugin] already applies every [TypePatch] automatically
            // (ApplyPatchesAutomatically defaults to true), so calling it
            // again would patch everything twice.

            // Display the startup notification once the world UI is available.
            World.OnWorldLoadFinishedEventHandler -=
                OnWorldLoadFinished;

            World.OnWorldLoadFinishedEventHandler +=
                OnWorldLoadFinished;

            World.OnWorldQuitEventHandler -=
                OnWorldQuit;

            World.OnWorldQuitEventHandler +=
                OnWorldQuit;
        }

        private static void OnWorldQuit(
            object sender,
            EventArgs e)
        {
            // Resized objects: what the game's Create-a-Sim tools made for their carriers.
            ObjectSizer.OnWorldQuit();
        }

        private static void OnWorldLoadFinished(
            object sender,
            EventArgs e)
        {
            // Alt tap = free placement locked at the current height.
            FreePlacementLock.Init();

            // Resized objects of the lots loaded: their carriers made ready again.
            ObjectSizer.OnWorldLoaded();

            AlarmManager.Global.AddAlarm(
                1f,
                TimeUnit.Seconds,
                new AlarmTimerCallback(OnDelayedStartup),
                StartupAlarmName,
                AlarmType.NeverPersisted,
                null
            );
        }

        private static void OnDelayedStartup()
        {
            string loadedNotification =
                Localization.LocalizeString(
                    LoadedNotificationKey,
                    new object[0]
                );

            // Every package says which one is installed (its stamp, e.g. "V4.1 RC4"): with two
            // copies in Mods, the one the game runs is seen at once.
            try
            {
                string stamp = Localization.LocalizeString(
                    "Jojobou/BetterBuild/Package:Stamp", new object[0]);
                if (!string.IsNullOrEmpty(stamp) && stamp.IndexOf("Package:Stamp") < 0)
                {
                    loadedNotification += " (" + stamp + ")";
                }
            }
            catch (Exception)
            {
            }

            StyledNotification.Show(
                new StyledNotification.Format(
                    loadedNotification,
                    StyledNotification.NotificationStyle
                        .kGameMessagePositive
                )
            );

            // An older copy of the placement module loaded in place of this package's: said.
            ObjectSizer.CheckModule();
        }
    }
}