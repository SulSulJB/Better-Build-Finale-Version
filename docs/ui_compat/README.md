# Interface mods: how Better Build stays compatible

Better Build ships **no copy of a game layout**. The game loads its own layouts for Buy, Build, Create-a-Style, Edit Town, the catalog grids and the catalog cells, or the copies of the interface mod installed (Cloud UI, PrismUI, a recolor...), with all their pictures and colours. Better Build changes those screens by code, after the game has made them.

## The rules

1. Never replace a game layout, and never bring one back.
2. No colour written in the code or the layouts for a theme: no palette, no theme name, no colour picked for one theme.
3. No native memory written by hand.
4. Every window Better Build adds takes its style from a game control of the same kind and place (its *twin*), as the layout in use has it.
5. Without an interface mod, the game looks as it does without one.
6. Nothing counts as working before it has been seen in game.

For a new picture, in this order: clone a game control, borrow a game control, copy the twin's values from the layout in use. Never a picture with a colour of its own.

## The pieces

| Piece | Where | What it does |
|---|---|---|
| Generator | `tools/ui_delta_build.py` | Compares Better Build's edited copies (`resources/layouts/ea`, kept only as its source) with the game's layouts (`UI.package`). Writes the operations (`src/Theme/BetterBuildUiDeltaData.cs`), the windows Better Build adds (`resources/layouts/ui_add`) and `delta_report.md` |
| Delta engine | `src/Theme/BetterBuildUiDelta.cs` | Applies a screen's operations to the windows the game made. Windows are found by their path of ControlIDs, never by their place. A window the layout in use does not have: that operation is skipped and noted, nothing else stops |
| Hooks | `src/Theme/BetterBuildUiDeltaHooks.cs` | When the engine runs: at the start of each screen's Init (see below) |
| Toolbar | `src/Theme/BetterBuildToolbar.cs` | Better Build's toolbar buttons in the style of their twin, the game's Filter button (ControlID `0x426`) of the same screen |
| Theme colours | `src/Theme/BetterBuildThemeText.cs`, `BetterBuildBorrow.cs` | The text and title colours, read from two game dialogs the themes recolour |
| Text field | `src/Theme/BetterBuildPictures.cs` | The game's text field (from its text dialog), as the theme draws it: the frame of the toolbar buttons, the search boxes, the menus |

## Drawing order

The game draws a window's first child in front of the next ones: a layout lists a panel's background last. The delta engine keeps the order of Better Build's copy: the brothers listed before the added windows are in front of them, windows that came last in the copy go behind all their brothers (`*`), and windows that came first go in front of all of them (the catalog's "B" button, the pause border). A button's parts are listed icon first, then the chip, then the frame.

## The hooks

Each replaces one game method that runs only for Better Build's screens:

| Screen | Method replaced |
|---|---|
| Buy | `BuyController.InitBuyPuck` |
| Build | `BBCompositorManager.Load` |
| Create-a-Style (objects and Create-a-Sim) | `CASCompositorController.Load` |
| Edit Town, the catalog cells | `ItemGrid.AddItem` (it does the game's steps for every grid; Better Build's changes reach only the grids of the screens above) |

None is virtual. **None is a method Better CAS replaces**: Better Build and Better CAS patch no type in common, so neither can replace the other's hook (MonoPatcher keeps the last patch of a method, it does not chain them). Each mod works alone. Better CAS reads a few members of Better Build by name when both are installed (the Create-a-Style "eye" button and its colour cards): `BetterCASTPatternHoverPreview` (`sUserEnabled`, `sColorTag`, `sColorValue`, `sColorStamp`, `sQuietUntil`) and `BetterCASTColorCards.PollHover`. Keep those names.

## The style of Better Build's windows

Done once per screen, on the screen's first tick or when Better Build's code sees the screen show a catalog (`BetterBuildToolbar.Up`, from Buy's and Build's catalog resize), whichever comes first (never while the game builds the screen: Buy and Build once failed to open because of it), for the windows the delta engine added, and for no other window of the game. Nothing runs on every frame.

- **The twin.** The game's Filter button of the screen is read from the layout in use (`Simulator.LoadXMLString`: the theme's copy when one is installed): its 8 icon colours and its halo colours. A theme's copy of the screen without that button: the other screen's (Buy, Build), else the game's colours Better Build's own "B" layout keeps. A button is dressed whole or not at all.
- **Toolbar buttons.** The frame is the theme's text field. The icon is drawn by a part of the button in the twin's colour of the button's state. The "on" chip is a white picture shaded with the theme's title colour. The halo under the mouse takes the twin's colours. The state follows the button's own events (mouse over, mouse out, press, release, click) and Better Build's code that turns a toggle on or off (`BetterBuildToolbar.Refresh`).
- **The game's Filter buttons** are the same toggle: they get the same parts, plus a frame part (they have no frame drawing). Their own icon (the game's star) is taken off, also when the game puts it back after a change of the filters; they are repainted when the list of filters opens or closes (`RefreshAll`). Their halo stays the game's.
- **Create-a-Style's three colour tabs** (palette, wheel, "#") are the same toggle: game buttons whose pictures hold their icon, with no icon drawing. They keep the game's drawing in the layout (what shows if the code does not run) and get the toolbar's parts (`tools/theme_cast.py`); the code hides the game's pictures. The palette and the wheel have an icon part in their own colours (`0x0BC5E204`, left white, the twin's disabled colour when disabled); the "#" the toolbar's icon part. Create-a-Style has no Filter button of its own: it takes Buy's twin. A click repaints the buttons of the same screen (a radio group: the one clicked is on, the others off).
- **Parts fill their button by their anchoring** (all four edges, area 0,0,0,0). Never set the area of an anchored window from the code: the game adds it to the anchoring.
- **How the game reads an area.** A window with no anchoring (no `SimpleLayout`): in its parent's frame. An anchored edge: counted from that edge of the parent (right, bottom: negative values). An axis with no anchor on it (anchoring `bottom` only, for example): counted from the parent's own place in its parent. Create-a-Style's Favorites..Save buttons (anchored at the bottom) are at x 209..300 in a panel placed at x 109: they sit at 100..191 in the panel. The generator (`tools/ui_delta.py`, `to_parent`) writes each area the way the game's layout reads it.
- **Texts and Create-a-Style's cards.** Under a theme, Better Build's texts take the theme's text and title colours, and Create-a-Style's empty slots and veils its tone (`BetterBuildThemeText.Own`). Without a theme nothing is touched.

The 8 states of a control: Normal, Disabled, Hover, Pressed, Selected, Selected + Disabled, Selected + Hover, Selected + Pressed.

## Testing a change

1. The game without any interface mod first, then at least two themes (Cloud UI, PrismUI).
2. Buy, Build, Create-a-Style (objects and Create-a-Sim), Edit Town.
3. Each control in its 8 states: icon, text, background, border.
4. Look for a `BetterBuild_Log` file in the documents folder (written only when something goes wrong).
5. One Better Build package in `Mods`, nothing else of Better Build.

## Rebuilding the layouts

```bash
python3 -I tools/theme_toolbar.py "C:/The Sims 3/Game/Bin/UI/UI.package"
```

```bash
python3 -I tools/theme_cast.py "C:/The Sims 3/Game/Bin/UI/UI.package"
```

```bash
python3 -I tools/ui_delta_build.py "C:/The Sims 3/Game/Bin/UI/UI.package"
```

Then `sh tools/make_package.sh OLD.package NEW.package "V4.1"` (see [tools/README.md](../../tools/README.md)). The package must hold no layout of the game: `make_package.sh` takes out the copies earlier packages held.
