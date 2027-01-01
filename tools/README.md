# Tools

Python and shell scripts that generate the layouts, the icons and the package. Run them from the repository root unless noted.

## Layouts

The game's layouts as Better Build edits them are in `resources/layouts/ea`, made from the game's own layouts in steps. Each script reads a layout and writes the result. They are never packaged: `ui_delta_build.py` (last step) turns them into what is packaged.

| Step | Script | What it does |
|---|---|---|
| 1 | `raise_catalog.py` | Raises the catalog grid to two full rows, ends the bar with the grid box, and moves the search bar, toggles and tabs with it |
| 2 | `pause_border.py` | Adds a copy of the red pause border's bottom and right strips on top of the catalog |
| 3 | `theme_toolbar.py` | Makes the catalog toolbar from the native twin of its buttons, the game's Filter button: its 8 icon colours and its halo, read from the game's `UI.package`; Better Build's own buttons framed with the game's text field, with a chip part and an icon part the code draws (`src/Theme/BetterBuildToolbar.cs`); the game's Filter buttons get Better Build's picture only |
| 4 | `theme_cast.py` | Draws and lays out Create-a-Style: the game's dialog panel for the panel and the pattern column's box, Better Build's cards, flat and round buttons, the tabs' bar, the three colour tabs as toggles of the toolbar (the game's tab drawing kept, the toolbar's parts over it: it reads the game's `CASCompositor` from `UI.package`), the title; every control at its place of the design, the panel 110 pixels shorter than before |

```bash
python3 tools/raise_catalog.py buy   Buy.xml                        Buy.xml
python3 tools/raise_catalog.py build Build.xml                      Build.xml
python3 tools/raise_catalog.py grid  BuyExpandableCatalogGrid.xml   BuyExpandableCatalogGrid.xml
python3 tools/raise_catalog.py gridplain BuildExpandableCatalogGrid.xml BuyCollectionExpandableCatalogGrid.xml
python3 tools/raise_catalog.py grid  BuildExpandableCatalogGrid.xml BuildExpandableCatalogGrid.xml
python3 tools/pause_border.py resources/layouts/reference/HUDBorderTreatments.xml Buy.xml Buy.xml
python3 tools/pause_border.py resources/layouts/reference/HUDBorderTreatments.xml Build.xml Build.xml
```

```bash
python3 -I tools/theme_toolbar.py "C:/The Sims 3/Game/Bin/UI/UI.package"
```

```bash
python3 -I tools/theme_cast.py "C:/The Sims 3/Game/Bin/UI/UI.package"
```

Last, `ui_delta_build.py` compares the copies of `resources/layouts/ea` with the game's and writes what is packaged: `resources/layouts/ui_add` and `src/Theme/BetterBuildUiDeltaData.cs` (see [docs/ui_compat](../docs/ui_compat/README.md)). Edit the copies in `ea`, never the files it writes.

```bash
python3 -I tools/ui_delta_build.py "C:/The Sims 3/Game/Bin/UI/UI.package"
```

The family inventory (`0x2002`/`0x2103` in `Buy.xml`) is raised by hand, not by `raise_catalog.py`: panel `0,-1,604,158`, grid `129,-20,-35,-17`, two rows, `BuyExpandableCatalogGrid`. Keep it if `Buy.xml` is remade.

`raise_catalog.py` must be given the **original** layout, not one it has already processed. The others change `resources/layouts/ea` in place and can be run again safely.

Notes:

- `BuyCollectionExpandableCatalogGrid.xml` is `BuildExpandableCatalogGrid.xml` processed with `gridplain`. Buy mode collections use it so that Build mode keeps its own copy.
- `BuyOneRowExpandableCatalogGrid.xml` is the unprocessed Buy grid layout. The new-items catalog uses it and stays on one row.
- The household inventory uses the catalog grid (two rows, like the function catalog), and `HUDInventoryItemWin.xml` puts its cell's thumbnail at the catalog's size with the count on its corner.
- Pixel values that are tuned by eye are constants at the top of `raise_catalog.py`.
- `pause_border.py` only applies to `Buy.xml` and `Build.xml`.
- A layout is written one tag per line. The game does not load a layout with lines of several hundred characters (seen in game: the Buy and Build screens did not open).

## Icons

`make_glyphs.py` (needs Pillow and the DejaVu Sans Bold font at its Linux path) draws Better Build's icons as white pictures in `resources/icons/white`, and the pieces of Create-a-Style: the card, the flat and round buttons, the category list (white veils with a fine edge, no colour of their own), their versions for a dark interface, and the filled frame of a toolbar toggle that is on.

```bash
python3 tools/make_glyphs.py
```

## DLL and package

`build.sh` compiles Better Build's DLL with Mono's compiler (`mcs`), from the files the Visual Studio project lists. It needs the game's DLLs and `MonoPatcher.dll` in `src/References` (or in the folder the `BB_REFS` variable names), and the placement module, `libs/BetterBuild.PlacementFix.dll`.

`build_placement.sh` compiles the placement module (`src/Placement`) into `libs/BetterBuild.PlacementFix.dll`. It needs the .NET SDK: the module is written in C# 10 and reads members of the game that are not public, so `tools/placement/Program.cs` first copies the game's DLLs with everything made public, the SDK's compiler compiles the module against the copies, and the same tool adds the game's clone interface to the module's carrier. `tools/placement/scale_resources.py` writes the module's size resources, and `placement_resources.py` hands them and the trigger tables of `resources/triggers` to the package.

`panel_parts.py` holds the pieces Better Build's own small panels are made of, each written as it is seen to work in game: a field (the game's text field, the search box's picture), a text, a white picture tinted by its shade colour, and a flat button (no box: a veil under the mouse). It also holds the field's soft edge, measured in game, so that a panel is designed by what is seen of it.

`make_save_menu_layout.py` writes the save button's menu (`BetterBuildSaveMenu.xml`): one panel drawn like the search box, two flat rows and a fine line between them.

`make_guide_layouts.py` writes the two guides, the panels a right click on a toolbar button opens: the keys guide on the placement shortcuts' button (`BetterBuildKeysGuide.xml`) and the handles guide on the manipulation mode's (`BetterBuildGizmoGuide.xml`). It also writes `src/Buy/GuideTables.cs`, the tables that tell the code which text goes where. Their texts are in `resources/strings/KeysGuide.json` and `GizmoGuide.json`.

```bash
sh tools/build.sh
```

`make_package.sh` builds the two DLLs (`build_placement.sh`, then `build.sh`) and makes a new package from an earlier Better Build package (the released package): the two DLLs, the layouts of `resources/layouts` and `resources/layouts/ui_add` (stored compressed), the trigger tables, the placement module's size resources, the icons and the texts of `resources/strings` are put in, and the pictures no longer used are taken out. A file of `resources/strings` holds the full text of each key in the 23 languages (`package_update.py --strings`).

```bash
sh tools/make_package.sh OLD.package NEW.package "stamp"
```

Other files: `package_update.py` (what `make_package.sh` calls), `dbpf.py` and `refpack.py` (reading packages, compression), `test_refpack.py` (checks the compression on every layout), `layout_blocks.py` (for a layout stored uncompressed), `csproj_files.py` (the project's file list).
