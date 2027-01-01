// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using Sims3.BetterBuildPlacement;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    public static class BetterBuildPlacementControls
    {
        /*
         * Better Build's part of Buy mode's placement:
         *
         * Alt = the placement module's free placement (src/Placement, PlacementTools), at all times;
         * Alt (tapped once) = that free placement locked at the current height (FreePlacementLock);
         * Shift alone, . and , = the game's own (Shift to place copies, . and , to turn);
         * Ctrl (height), Ctrl + Shift (tilt) with the mouse, <> and Ctrl+A = the module's too,
         *         on with the placement shortcuts' toggle.
         *
         * The keys 8 and 9 are the game's own again (Better Build no longer binds them).
         */

        // True while the placement module refuses slots under Alt itself (whenever it is bound,
        // in Buy and Build modes): FreePlacementLock then leaves EA's
        // disableSnappingToSlotsOnAlt command alone.
        internal static bool AltSnapCommandActive
        {
            get { return PlacementTools.BBEnabled; }
        }

        public static void Attach(
            BuyController controller)
        {
            // Alt tap = free placement locked. Hooked here because Buy mode is the one entry
            // point that is certain to run (the world-load event can fire before
            // Better Build starts).
            FreePlacementLock.Init();
        }
    }
}
