// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.Hud;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - red pause border above the catalog
     *
     * EA draws the red "paused" frame in a UI layer that sits BELOW the
     * Buy / Build bar, so the catalog hides its bottom and right sides.
     * The Buy and Build layouts carry a copy of those two strips (same EA
     * images) as their top-most children; this class shows them exactly
     * while the real pause border is visible.
     *
     * No timer: synced whenever the catalog is resized / repopulated.
     */
    public static class PauseBorderOverlay
    {
        private const uint BottomStripID = 0x0BC5B0D1U;
        private const uint RightStripID = 0x0BC5B0D2U;
        private const uint PauseBorderWinID = 114544642U;

        private static readonly FieldInfo InstanceField =
            typeof(BorderTreatmentsController).GetField(
                "sInstance",
                BindingFlags.Static |
                BindingFlags.NonPublic |
                BindingFlags.Public);

        private static WindowBase sOwner;
        private static WindowBase sBottom;
        private static WindowBase sRight;
        private static WindowBase sPauseBorder;

        public static void Sync(WindowBase controller)
        {
            try
            {
                if (controller == null)
                {
                    return;
                }

                if (!object.ReferenceEquals(sOwner, controller))
                {
                    sOwner = controller;
                    sBottom = controller.GetChildByID(BottomStripID, false);
                    sRight = controller.GetChildByID(RightStripID, false);
                    sPauseBorder = null;
                }

                if (sBottom == null &&
                    sRight == null)
                {
                    // Layout without the strips (original layouts).
                    return;
                }

                bool paused = IsPauseBorderVisible();

                if (paused && sPauseBorder != null)
                {
                    // Same tint as the real border, whatever an interface
                    // mod made of it (EA's is red).
                    Color tint = sPauseBorder.ShadeColor;

                    if (sBottom != null && sBottom.ShadeColor != tint)
                    {
                        sBottom.ShadeColor = tint;
                    }

                    if (sRight != null && sRight.ShadeColor != tint)
                    {
                        sRight.ShadeColor = tint;
                    }
                }

                if (sBottom != null &&
                    sBottom.Visible != paused)
                {
                    sBottom.Visible = paused;
                }

                if (sRight != null &&
                    sRight.Visible != paused)
                {
                    sRight.Visible = paused;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet(
                    "PauseBorderOverlay.Sync",
                    exception
                );
            }
        }

        private static bool IsPauseBorderVisible()
        {
            if (sPauseBorder == null ||
                sPauseBorder.Disposed)
            {
                sPauseBorder = null;

                if (InstanceField == null)
                {
                    return false;
                }

                WindowBase instance =
                    InstanceField.GetValue(null) as WindowBase;

                if (instance == null)
                {
                    return false;
                }

                sPauseBorder =
                    instance.GetChildByID(PauseBorderWinID, true);
            }

            return
                sPauseBorder != null &&
                sPauseBorder.Visible;
        }
    }
}
