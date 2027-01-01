#!/bin/sh
# Builds the DLLs and makes a new Better Build package from an earlier one.
#   sh tools/make_package.sh BASE.package NEW.package "V4.1"
# BASE is a Better Build package (Classic): every resource of it is kept, then the two DLLs
# (Better Build's and the placement module's), every layout of resources/layouts and
# resources/layouts/ui_add (stored compressed), the white icons of resources/icons/white, the trigger tables of
# resources/triggers and the placement module's size resources are put in, and the
# resources no longer used are taken out.
set -e
root="$(cd "$(dirname "$0")/.." && pwd)"
sh "$root/tools/build_placement.sh"
sh "$root/tools/build.sh" "$root/src/bin/BB_release.dll"
# The trigger tables (the game finds one by the hash of its name) and the placement
# module's size resources (tools/placement/scale_resources.py writes them).
work="${TMPDIR:-/tmp}/betterbuild-package"
rm -rf "$work"
mkdir -p "$work"
extra="$(python3 "$root/tools/placement_resources.py" "$root" "$work")"
# Better Build's own layouts, and the windows it adds to the game's screens (ui_add, written
# by tools/ui_delta_build.py). No copy of a game layout: resources/layouts/ea holds Better
# Build's copies only as the generator's source (docs/ui_compat/README.md).
layouts=""
for f in "$root"/resources/layouts/*.xml "$root"/resources/layouts/ui_add/*.xml; do
    name="$(basename "$f" .xml)"
    layouts="$layouts --layout $name=$f"
done
# The texts changed since the base package (resources/strings: one file per group of keys,
# the full text in each of the 23 languages).
strings=""
for f in "$root"/resources/strings/*.json; do
    [ -e "$f" ] || continue
    strings="$strings --strings $f"
done
icons=""
for f in "$root"/resources/icons/white/*.png; do
    [ -e "$f" ] || continue
    name="$(basename "$f" .png)"
    icons="$icons --icon $name=$f"
done
# The catalog's square corner under its first tab (BetterBuild_UiAdd_CatalogCorner, shown
# without a known interface theme), stored under the instance its layout names.
icons="$icons --icon-instance 19B043C0FA37D3E2=$root/resources/pictures/BetterBuild_CatalogCorner.png"
# The pictures of the earlier packages no layout uses any more: the toolbar's and
# Create-a-Style's controls are now the game's own pieces with white icons (theme_toolbar.py,
# theme_cast.py).
# (4AF768E30A5BD4CD: Better Build's own Create-a-Style panel picture; the panel is drawn with
# the game's picture now. Its source stays in resources/pictures. 3F09F1F9B175BC51, the palette,
# is kept: it is on the "Choose a texture" card. 5AAE63D9F81F97E1: the blue "on" chip; the chip
# is the white one now, shaded.)
retired="--remove-icon 4AF768E30A5BD4CD --remove-icon 5AAE63D9F81F97E1"
# (V4.1: the round dark buttons of the manipulation toolbar and their copies in its guide;
# the toolbar is drawn like the toolbar toggles now, the guide shows its icons. The size
# handle's square picture and its copy in the guide: it is drawn like those buttons too.)
retired="$retired --remove-icon CD1A9C630F247DF3 --remove-icon 816E3162E4EDCC51 --remove-icon 3AC4454CC51ED916 --remove-icon 2C77D9C0A796586A --remove-icon 9615E929F5D6AEA2 --remove-icon 2D2E5CB133079F4D --remove-icon EA3428133B6CB574 --remove-icon 2427525EA9F99E2E --remove-icon 0B8D00DF465F6DBD"
# The small layouts the icon copies over the game's buttons were read from (the copies are
# gone: the toolbar follows the game's Filter button, BetterBuildToolbar).
for name in BetterBuildIconCopy0 BetterBuildIconCopy4 BetterBuildIconCopy6 BetterBuildIconCopy8 \
    BetterBuildIconCopy9 BetterBuildIconCopy10 BetterBuildIconCopy14; do
    retired="$retired --remove-layout-name $name"
done
# The copies of the game's layouts the earlier packages held (and Better Build's renamed
# copies of the catalog grids, and an unused one): the game's own (or the interface mod's)
# are loaded now, and Better Build's changes are made by the code (BetterBuildUiDelta).
for name in Buy Build CASCompositor CABCompositor EditTownNeighborhoodPloppablesPanel \
    BuyExpandableCatalogGrid BuildExpandableCatalogGrid BuyCatalogItem BuildCatalogItem \
    BuildCatalogPatternItem BuildCatalogTerrainPaintItem MaterialsGridItem \
    BuyCollectionExpandableCatalogGrid BuyOneRowExpandableCatalogGrid BuildTerrainPaints; do
    retired="$retired --remove-layout-name $name"
done
for instance in 0BC5CA5700000002 0BC5CA5700000004 0BC5CA5700000006 0BC5CA5700000007 \
    0BC5CA570000000A 0BC5CA5700000008 0BC5CA5700000009 7D634861974205C3 \
    0BC5A5E000000001 0BC5C1EA00000001 0BC5B04000000001 0BC5CA5700000111 \
    0BC5CA5700000112 0BC5CA5700000113 0BC5CA5700000114 0BC5CA5700000115 \
    0BC5CA5700000121 0BC5CA5700000122 0BC5CA5700000123 0BC5CA5700000124 \
    0BC5CA5700000125 0BC5CA5700000131 0BC5CA5700000132 0BC5CA5700000133 \
    0BC5CA5700000134 0BC5CA5700000135; do
    retired="$retired --remove-icon $instance"
done
python3 "$root/tools/package_update.py" "$1" "$2" --stamp "$3" \
    --names \
    --name 6548C2E6426D26FF=BetterBuild.PlacementFix \
    --name 0BC5CA5700000001=BetterBuild_SlotPicture_white \
    --script "7F4C9D196AE77695=$root/src/bin/BB_release.dll" \
    --script "6548C2E6426D26FF=$root/libs/BetterBuild.PlacementFix.dll" \
    --compress-layouts $layouts $icons $strings $extra \
    --remove 0358B08A:00000000:B9EF891110FA9A06 \
    --remove 736884F1:00000000:AD71F810C0DDF63E \
    --remove 0355E0A6:00000000:965BF010FC90DF92 \
    --remove-icon 30D00F358A1F6816 \
    $retired \
    --remove-layout EF195C18BCF15920
