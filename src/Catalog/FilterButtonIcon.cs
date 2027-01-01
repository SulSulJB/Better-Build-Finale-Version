// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * The Filter (DLC / CC) button of the catalog toolbar keeps Better Build's icon.
     *
     * At each change of the filters (a box checked or unchecked, "Everything", a reset),
     * the game's CatalogProductFilter.TriggerFiltersChanged gives the button it belongs to
     * (its Tag) the game's own CC filter icon, the small "*" ("glb_i_cc_product_filter",
     * "_ac" while a filter is on), then raises FiltersChanged. Better Build's toolbar draws
     * its own white Filter icon there (BetterBuild_Filter_white, in the layouts): it is put
     * back from FiltersChanged, right after the game's change. Only the picture changes:
     * whether the button is selected (the list open) stays the game's. Once the button is
     * dressed as a toolbar toggle (BetterBuildToolbar), its icon is drawn by a part of it: the
     * game's icon is then only taken off.
     */
    internal static class FilterButtonIcon
    {
        // BetterBuild_Filter_white: the icon of every Filter button of Better Build's layouts.
        private const ulong IconInstance = 0xDF2C9AE8AECABBE0UL;
        private const uint ImageType = 0x2F7D0004U;

        internal static void Restore(Button button)
        {
            try
            {
                if (button == null)
                {
                    return;
                }

                // Dressed as a toolbar toggle: its icon part draws Better Build's icon, the
                // game's is only taken off.
                if (BetterBuildToolbar.TakeIcon(button))
                {
                    return;
                }

                MultiDrawable drawables = button.Drawable as MultiDrawable;
                IconDrawable icon = drawables != null
                    ? drawables[1U] as IconDrawable
                    : null;

                if (icon == null)
                {
                    return;
                }

                UIImage image = UIManager.LoadUIImage(
                    new ResourceKey(IconInstance, ImageType, 0U));

                if (image == null)
                {
                    return;
                }

                icon.Image = image;
                button.Invalidate();
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("FilterButtonIcon.Restore", exception);
            }
        }
    }
}
