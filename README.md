# Better Build

A script and interface mod for **The Sims 3** that makes Buy mode, Build mode and Create-a-Style faster to work in.

*Résumé en français [plus bas](#en-français).*

Current version: **V4.1**.

## What's new in V4.1

- The manipulation mode's buttons and its size handle say what they do, in the game's own tooltip (as the interface mod draws it), in the game's language.
- The quick save menu and the two guides (keys, handles) take the game's own plain panel, as the interface mod draws it, and stay readable.
- The toolbar's buttons, when on, take the look of the game's own selected button; a plate from the game's tabs sits behind the toolbar's row. The manipulation mode's buttons follow the same style.
- The menus open above the toolbar, without covering it.
- In a collection, the game's Organize and Delete collection buttons sit left of Better Build's instead of on them (Buy and Build).
- When choosing the family to play in a world, Better Build no longer keeps the check mark that starts the game greyed out.
- Smaller margins around the catalog.
- Buy mode's family inventory has the catalog's two rows and its large thumbnails, with the count on the thumbnail's corner (the Sims' inventories in Live mode stay the game's).
- Terrain paints: the shortcuts' and the manipulation mode's buttons sit in the toolbar's row.
- Shader and lighting mods that replace the water (Apex, the D3DShaderReplacer ones) keep their water when an object is resized: the invisible support is now made the way the game makes the Sims it dresses in the world, and it is never drawn.
- A lot saved to the Library (or exported with its household, moved to the bin, or moved and turned in Edit Town) keeps its resized and freely hung wall objects in place. Their sizes do not travel with the lot: there they are at their normal size.

## What it does

**Catalog**
- Two full rows of items in Buy and Build mode (Buy's new-items catalog keeps one row), in large 81 px cells. Edit Town's decorations catalog gets the same large cells.
- The catalog runs to the right edge of the screen; items are spaced evenly to fill the width.
- HD thumbnails in Buy mode, and in Build mode for its objects (doors, windows, columns, fireplaces, trees, plants, rocks, pool objects) and its wall and floor patterns (only the cells on view, then a few at a time as the catalog is scrolled); terrain paints, fences, stairs and roofs keep the game's pictures.
- Expanded catalog shows complete rows, without a cut-off last row.
- The catalog stays where it is when an item is clicked: the game no longer scrolls it by itself.

**Search and filters**
- A search bar in Buy and Build mode: it finds the items whose name holds every word typed, and its X button brings back the whole catalog. In Buy mode, a button next to it searches the whole Buy catalog instead of the category on view.
- The game's DLC / custom content filter (its Filter button) sits next to the search bar, with Better Build's icon; its list opens above the toolbar.

**Tools above the catalog**
- MoveObjects toggle.
- Quick save, without leaving Buy or Build mode: the button opens a small menu in the game's panel style, Save or Save as (a new save under another name, asked with the game's own name window; the save in use is left as it is).
- A "B" button that hides or shows the Better Build controls.

**Placement**
- Free placement while holding Alt. Tap Alt once (the mouse still): free placement stays on and the object keeps its height, until Alt is tapped again or the object is put down (not for wall decorations).
- Wall decorations (frames, posters, mirrors, wall lamps, shelves, curtains): hold Alt to slide them anywhere on their wall and up or down, off the wall's tiles. Alt is the same with the placement shortcuts on or off.
- Placement shortcuts, turned on by their keyboard toggle left of the manipulation mode's (see [Shortcuts](#shortcuts)). A right click on that toggle opens the keys guide: Better Build's keys drawn with what they do, in the game's language. A right click on the manipulation mode's toggle opens the handles guide in the same way: each handle and each button of the object's toolbar drawn, with what it does.

**Manipulation mode (Buy and Build modes)**
- A toggle left of MoveObjects. Click a placed object to select it without picking it up: handles drawn over it in 3D move it with the mouse.
- Arrows: slide it along its sides or up and down; the centre disc: slide it freely; the white ring: turn it.
- Turn: three rings to turn and tilt it on every axis.
- The square handle: bigger or smaller, any size, the same on every side, never deformed. A resized object sits on an invisible carrier made by the game's Create-a-Sim tools. A save never holds an object standing on its carrier: while the game writes a save, every resized object is put back in its place at its normal size, and its size is kept apart in the save (given back at loading). Without Better Build, a saved resized object is at its normal size, in its place. A lot saved to the Library keeps it in its place too, at its normal size.
- Straighten, Cancel, OK and Delete buttons next to the object, each with a tooltip saying what it does (Delete sells it the game's own way: the game's undo brings it back; it is not shown while Create-a-Style holds the object). Doors, windows, staircases and lifts are not moved.
- The game's other tools keep their clicks while the mode is on: the sledgehammer, the eyedropper, the wall, floor and terrain tools.
- Every action of the handles and buttons is undone and redone with Ctrl+Z / Ctrl+Y and with the game's undo and redo buttons, in the order it was made among the game's own actions (and among Create-a-Style's own changes while its panel is open).
- With Create-a-Style's tool chosen, a click on an object selects it and opens Create-a-Style on it.

**Create-a-Style**
- A flat, compact panel laid out as cards: my colours, harmonies and "apply to all" on one card, "Choose a texture" on another; the pattern browser on its own card; the colour wheel, its tabs and the buttons below in the same style.
- Pattern browser with pages, mouse-wheel paging and first / last page buttons.
- Pattern and color preview on hover, with an eye button to turn it off.
- Color harmony cards and saved colors for the current session.
- Panel scales down automatically on small screens.

**Other**
- The red pause border stays visible on top of the catalog.
- If a feature of the mod fails, it writes a `BetterBuild_Log_<date>.xml` file to your Sims 3 documents folder and says so in game.
- Translated into 23 languages.

## Interface mods

There is one Better Build package, and it holds no copy of the game's layouts. The game loads its own Buy, Build, Create-a-Style and Edit Town screens, or those of the interface mod you use (a recolor, a dark theme...), and Better Build makes its changes on them by code. No patch is needed.

- Better Build's toolbar buttons take their look from the game's own Filter button as the mod draws it: the icon's colour in each state (normal, under the mouse, pressed, disabled, on), the glow under the mouse, and the mod's text field as their frame. A button that is on takes the look of the game's own selected button.
- The quick save menu, the guides and the manipulation mode's tooltips use the game's own panel and tooltip, as the mod draws them.
- Its texts take the mod's colours. Its Create-a-Style panel is the game's dialog panel with Better Build's cards on it: white veils with no colour of their own, so they are the panel's colour made lighter.
- Without an interface mod, everything looks like the game.
- If a mod has moved or removed a part of a screen that Better Build changes, that change is skipped and the rest works.

How it works: [docs/ui_compat/README.md](docs/ui_compat/README.md).

**Better CAS**: Better Build and Better CAS can be installed together or alone. Neither needs the other, and they never replace the same method of the game.

**Tiny UI Fix** (an interface-scaling mod): Better Build follows its scale. Tiny UI Fix makes scaled copies of the layouts of the mods installed when its script runs, so run its script again after installing or updating Better Build (and after any change to the mods installed).

## Requirements

- The Sims 3.
- **MonoPatcher by LazyDuchess.** This mod depends on it: it will not load without MonoPatcher installed.

## Installation

1. Install MonoPatcher (by LazyDuchess) by following its own instructions.
2. Put the Better Build package in `Documents\Electronic Arts\The Sims 3\Mods\Overrides\Better Build` (create the folder if needed), with or without an interface mod. Keep only one Better Build package in `Mods`.
3. Delete the game's cache files, as after any mod change.

Better Build replaces none of the game's layouts. It may conflict with other script mods that change what the Buy, Build or Create-a-Style screens do. Interface mods that restyle them (pictures, colours, layouts) are followed as described above.

## Shortcuts

While holding an object in Buy or Build mode:

| Key | Action |
|---|---|
| `Alt` (hold) | Place freely, without snapping to slots |
| `Alt` (hold), wall decoration | Slide it anywhere on its wall, and up or down, under the mouse |
| `Alt` (tap once) | Place freely and stay so, keeping the object's height; tap Alt again or put the object down to end it (not for wall decorations) |
| `Ctrl` + `Z` / `Ctrl` + `Y` | Undo / redo, the shortcuts' and the handles' actions included |

These work with the placement shortcuts on or off. `Shift` stays the game's (to place copies).

In game, a right click on the keyboard toggle shows these keys (the keys guide).

With the placement shortcuts on (their keyboard toggle), without holding a mouse button:

| Key | Action |
|---|---|
| `Ctrl` + mouse up / down | Raise or lower the object; it keeps that height when put down |
| `Ctrl` + `Shift` + mouse | Tilt it forward / back and to the sides (not windows or curtains) |
| `<>` (the key next to left Shift) + mouse up / down | Bigger or smaller, never deformed (not windows or doors); also the manipulation mode's selected object |
| `[` and `]` (the two keys right of P; `^` and `ç` on a Canadian keyboard) | Smaller, bigger: a step per tap, on and on while held, also the manipulation mode's selected object; for keyboards without the `<>` key (they stay the game's brush keys with a terrain tool) |
| `Ctrl` + `A` | Give it the height of the last other object put down |

The height and the tilt follow the speed of the mouse: moved slowly it sets finely (1 mm of height, 0.05 degree of tilt a pixel), moved quickly it goes far. The tilt starts after a short move on each axis, so that a move along one axis does not lean the object on the other.

## Reporting a bug

Please include:

1. What you did and what happened.
2. Your game version, your Better Build version, and the interface mod you use, if any.
3. The latest `BetterBuild_Log_...xml` files from `Documents\Electronic Arts\The Sims 3`, if there are any (they are written only when something goes wrong).
4. A screenshot, for anything visual.

## Repository layout

| Folder | Contents |
|---|---|
| `src/` | C# source and the Visual Studio project |
| `src/Core` | Entry point, error log, shared helpers |
| `src/Buy` | Buy mode's patches, and the placement tools of Buy and Build mode: manipulation mode, placement shortcuts, the guides, MoveObjects, free placement |
| `src/Build` | Build mode's patches, and Edit Town's catalog |
| `src/Placement` | The placement module (placement shortcuts, sizes, wall supports, their undo), its own assembly |
| `src/Catalog` | Features shared by Buy and Build: search, spacing, thumbnails, quick save |
| `src/CASt` | Create-a-Style features |
| `src/Theme` | Interface mods: Better Build's changes to the game's screens, made by code, and the style its windows take from the game's controls ([docs/ui_compat](docs/ui_compat/README.md)) |
| `resources/layouts` | Better Build's own layouts; `ui_add`: the windows it adds to the game's screens; `ea`: its edited copies of the game's layouts, the generator's source only (never packaged) |
| `resources/triggers` | Keyboard shortcut files |
| `resources/strings` | Texts changed since the base package, in the 23 languages |
| `resources/icons/white` | Better Build's icons: white pictures, tinted by the game or by the code |
| `resources/pictures` | The catalog's square corner under its first tab (packaged), and Better Build's earlier Create-a-Style panel picture (kept as a reference) |
| `tools/` | Scripts that generate the layouts, the icons and the package, and build the two DLLs (see [tools/README.md](tools/README.md)) |
| `libs/` | `BetterBuild.PlacementFix.dll`, the placement module compiled (committed) |
| `docs/` | How Better Build follows interface mods ([docs/ui_compat](docs/ui_compat/README.md)) |

## Building

1. Create `src/References` and copy these DLLs into it: `MonoPatcher.dll`, and from the game `SimIFace.dll`, `UI.dll`, `Sims3GameplaySystems.dll`, `Sims3GameplayObjects.dll`, `Sims3Metadata.dll`, `Sims3StoreObjects.dll`; for the scripts of `tools/`, also the game's own `mscorlib.dll`, `System.dll` and `System.Xml.dll` (or name their folder in the `BB_REFS` variable). They are not included in this repository.
2. Open `src/BetterBuildByJojobou.csproj` in Visual Studio and build it. The project targets .NET Framework 2.0 and references the placement module, `libs/BetterBuild.PlacementFix.dll` (built from `src/Placement`, see below).
3. The package is made from an earlier Better Build package (the released package players install), whose resources are kept (the texts not in `resources/strings` among them): the two DLLs (each in its own script resource), the layouts of `resources/layouts` and `resources/layouts/ui_add` (not `ea` or `reference`), the triggers, the placement module's resources, the icons, the catalog corner picture and the texts of `resources/strings` are put in, and the resources no longer used are taken out. `sh tools/make_package.sh` does all of it (see below).

The placement module (`src/Placement`: the placement shortcuts, the sizes, their undo) is its own assembly, `BetterBuild.PlacementFix`. It is written in C# 10 and reads members of the game that are not public, so it is compiled with the .NET SDK against copies of the game's DLLs made public, then given the game's clone interface: `sh tools/build_placement.sh` does all of it and writes `libs/BetterBuild.PlacementFix.dll` (committed, so that Visual Studio builds Better Build without this step).

Without Visual Studio, `sh tools/build.sh` compiles Better Build's DLL with Mono's compiler, and `sh tools/make_package.sh OLD.package NEW.package "V4.1"` rebuilds both DLLs and makes a new package from an earlier Better Build package; it needs Mono's `mcs`, the .NET SDK and Python 3 (see [tools/README.md](tools/README.md)). The repository's path, `BB_REFS` and `TMPDIR` must not contain spaces.

A layout must keep one tag per line, as the game's own layouts are written: the game does not load a layout with lines of several hundred characters.

The game ships a reduced `mscorlib`: `System.IO.File`, `Directory`, `Path` and `Environment.GetFolderPath` do not exist at run time, even though Visual Studio compiles them.

## Credits

- MonoPatcher is made by LazyDuchess. It is required and is not included here.
- Interface mods used to test the theme support in game: PrismUI by Veiga Sims, and a Sakura theme.
- **Sinay**: free placement on walls and resizing objects without deforming them. The placement module (`src/Placement`) was first written by Sinay and given to Better Build with its sources (the placement shortcuts, the sizes without deforming, the carrier); it has since been changed and extended in Better Build (its undo, saves, floors, the wall objects' supports). The module's carrier, made by the game's Create-a-Sim tools with its root bone sized, its code and its resources are its author's own.

- Tiny UI Fix is made by just-harry: Better Build follows its scale.
- The Sims 3, its layouts and its names are Electronic Arts'. `resources/layouts/ea` and `resources/layouts/reference` hold copies of the game's layouts, edited by Better Build, used by the generator scripts only (never packaged).

## License

All rights reserved: see [LICENSE](LICENSE). You may download the released package, play with it and read this code to learn from it. Copying, changing and sharing, re-uploading, or using any part of it in another project needs SulSulJB's written permission.

## AI assistance

This mod is AI-assisted. SulSulJB (Jojobou) designs, directs and tests it in game; SulSulJB also decompiled the game's DLLs to study how the game works, and set up the Visual Studio project. Claude, an AI assistant made by Anthropic, helped write the script and its fixes, along with much of the layouts and tools.

---

## En français

Better Build est un mod de script et d'interface pour **Les Sims 3** qui rend le mode Achat, le mode Construction et l'outil Créer un style plus agréables à utiliser.

Version actuelle : **V4.1**.

**Nouveau dans la V4.1**
- Les boutons du mode manipulation et sa poignée de taille disent ce qu'ils font, dans l'infobulle du jeu (telle que le mod d'interface la dessine), dans la langue du jeu.
- Le menu de sauvegarde rapide et les deux guides (touches, poignées) prennent le panneau simple du jeu, tel que le mod d'interface le dessine, et restent lisibles.
- Les boutons allumés de la barre prennent l'apparence du bouton sélectionné du jeu ; un fond tiré des onglets du jeu se place derrière la rangée de boutons. Les boutons du mode manipulation suivent le même style.
- Les menus s'ouvrent au-dessus de la barre, sans la couvrir.
- Dans une collection, les boutons du jeu « organiser » et « supprimer la collection » sont à gauche de ceux de Better Build au lieu d'être posés dessus (Achat et Construction).
- Au choix de la famille à jouer, Better Build ne laisse plus grisée la coche qui lance la partie.
- Marges plus petites autour du catalogue.
- L'inventaire de la famille du mode Achat a les deux rangées et les grandes vignettes du catalogue, avec le nombre sur le coin de la vignette (les inventaires des Sims en mode Vivre restent ceux du jeu).
- Peinture de terrain : les boutons des raccourcis et du mode manipulation sont dans la rangée de la barre.
- Les mods de shaders et d'éclairage qui remplacent l'eau (Apex, ceux de D3DShaderReplacer) gardent leur eau quand un objet est agrandi : le support invisible est maintenant fabriqué comme le jeu fabrique les Sims qu'il habille dans le monde, et il n'est jamais dessiné.
- Un terrain enregistré dans la bibliothèque (ou exporté avec sa famille, rangé, ou déplacé et tourné dans Modifier la ville) garde ses objets redimensionnés et ses objets muraux placés librement à leur place. Leur taille ne suit pas le terrain : ils y sont à leur taille normale.

**Ce que fait le mod**
- Deux rangées complètes dans le catalogue, avec de grandes miniatures HD (Achat ; objets, peintures murales et sols du mode Construction), jusqu'au bord droit de l'écran.
- Barre de recherche en Achat et en Construction ; en Achat, un bouton cherche dans tout le catalogue. Le filtre DLC / contenu personnalisé du jeu est placé à côté de la barre de recherche.
- Boutons MoveObjects, sauvegarde rapide et masquage de l'interface au-dessus du catalogue.
- `Alt` maintenu : placement libre sans accrochage aux slots, et objets muraux déplacés librement sur leur mur ; `Alt` tapé une fois : placement libre qui reste actif et garde la hauteur (pas pour les objets muraux). `Maj` reste celle du jeu (placer des copies).
- Mode manipulation (Achat et Construction) : poignées en 3D à la souris pour déplacer, monter, tourner, incliner sur les 3 axes et agrandir ou rétrécir un objet sans le déformer, et bouton poubelle pour le vendre ; chaque action s'annule et se rétablit avec Ctrl+Z / Ctrl+Y et les boutons du jeu. La massue, la pipette et les outils de murs, sols et terrain gardent leurs clics quand le mode est allumé. Un objet redimensionné repose sur un porteur invisible fait par les outils de Créer un Sim du jeu. Une sauvegarde ne contient jamais un objet posé sur son porteur : pendant que le jeu sauvegarde, chaque objet redimensionné est remis à sa place à sa taille normale, et sa taille est notée à part dans la sauvegarde (rendue au chargement). Sans Better Build, un objet redimensionné sauvegardé est à sa taille normale, à sa place. Un terrain enregistré dans la bibliothèque le garde aussi à sa place, à sa taille normale.
- Raccourcis de placement (bouton clavier) : Ctrl + souris (hauteur), Ctrl + Maj + souris (inclinaison), touche `<>` + souris, ou les deux touches à droite de P (taille), Ctrl+A (copier la hauteur), d'abord écrits par **Sinay** (module `src/Placement`), puis modifiés et enrichis dans Better Build. Merci à Sinay pour le placement libre sur les murs et le changement de taille des objets. `Alt` fonctionne en tout temps, bouton allumé ou éteint.
- Bouton de sauvegarde : petit menu Sauvegarder / Sauvegarder sous.
- Guide des touches : un clic droit sur le bouton clavier affiche les touches de Better Build, dessinées, avec ce que chacune fait, dans la langue du jeu.
- Guide des poignées : un clic droit sur le bouton du mode manipulation affiche chaque poignée et chaque bouton de la barre de l'objet, dessinés, avec ce qu'ils font.
- Créer un style : panneau compact en cartes, navigation par pages, aperçu au survol, cartes d'harmonies de couleurs.
- Traduit en 23 langues.

**Installation** : installez MonoPatcher de LazyDuchess (obligatoire, le mod ne se charge pas sans lui), puis placez le package dans `Documents\Electronic Arts\Les Sims 3\Mods\Overrides\Better Build` (créez le dossier au besoin ; avec ou sans mod d'interface ; un seul package Better Build dans `Mods`), et videz les fichiers de cache du jeu.

**Mods d'interface** : il n'y a qu'une seule version, et elle ne contient aucune copie des layouts du jeu. Le jeu charge ses propres écrans Achat, Construction, Créer un style et Modifier la ville, ou ceux du mod d'interface installé, et Better Build y fait ses changements par le code, sans patch. Les boutons de la barre d'outils prennent l'apparence du bouton Filtre du jeu tel que le mod le dessine (couleur de l'icône dans chaque état, halo au survol, champ de texte du mod comme cadre), et les textes prennent les couleurs du mod. Le menu de sauvegarde, les guides et les infobulles du mode manipulation utilisent le panneau et l'infobulle du jeu tels que le mod les dessine. Sans mod d'interface, tout ressemble au jeu. Si un mod a déplacé ou retiré une partie d'un écran que Better Build modifie, ce changement est sauté et le reste fonctionne.

**Better CAS** : Better Build et Better CAS s'installent ensemble ou séparément. Aucun n'a besoin de l'autre, et ils ne remplacent jamais la même méthode du jeu.

**Tiny UI Fix** (mod qui agrandit l'interface) : Better Build suit son échelle. Tiny UI Fix fait des copies agrandies des layouts des mods installés au moment où son script est lancé : relancez son script après avoir installé ou mis à jour Better Build, et après tout changement dans les mods installés.

**Signaler un bug** : décrivez ce que vous avez fait, indiquez la version du jeu et du mod, et joignez les derniers fichiers `BetterBuild_Log_...xml` de votre dossier de documents Les Sims 3, s'il y en a (ils ne sont écrits que si quelque chose ne va pas).

**Licence** : tous droits réservés (voir [LICENSE](LICENSE)). Vous pouvez télécharger le package, y jouer et lire ce code pour apprendre. Le copier, le modifier pour le partager, le republier ou en reprendre une partie dans un autre projet demande l'autorisation écrite de SulSulJB.

**Assistance par IA** : ce mod est réalisé avec l'aide d'une IA. SulSulJB (Jojobou) le conçoit, le dirige et le teste en jeu ; SulSulJB a aussi décompilé les DLL du jeu pour comprendre son fonctionnement, et monté le projet Visual Studio. Claude, un assistant IA d'Anthropic, a aidé à écrire le script et ses corrections, ainsi qu'une grande partie des layouts et des outils.
