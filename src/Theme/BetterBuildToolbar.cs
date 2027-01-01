// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - its toolbar buttons in the style of their native twin, the game's Filter
 * button of the same screen.
 *
 * What the layout gives (tools/theme_toolbar.py): each of our buttons has the text field as
 * its frame, an icon tinted per state, and two parts laid over it, hidden: the icon part and,
 * under it, a neutral white chip (IDs IconPartId and ChipId). The game's Filter buttons are
 * the same toggle: they get the same parts, and a frame part (they have no frame drawing).
 * Create-a-Style's three colour tabs too (tools/theme_cast.py): game buttons whose pictures
 * hold their icon, with no icon drawing; the palette and the wheel have an icon part drawn in
 * its own colours (IconOwnId), the "#" the toolbar's icon part.
 * The parts fill the button by their anchoring: their size is never set here. The layout's
 * colours are the game's own, copied from the twin when the layout was made: what is shown if
 * nothing here runs.
 *
 * What is done here, once per screen, on the first tick of the screen or of one of the
 * windows added, or when Better Build's code sees the screen show a catalog (Up), whichever
 * comes first (nothing while the game builds the screen: that stopped Buy and Build from
 * opening once), for the windows the delta engine added to it (BetterBuildUiDelta), and for
 * no other window of the game:
 *
 *   - the twin's style is read from the layout the game uses for it (the theme's copy when
 *     an interface mod replaces it: Simulator.LoadXMLString): its 8 icon colours and its halo
 *     colours. Nothing is written here: no colour, no palette, no theme name;
 *   - the frame takes the theme's text field (BetterBuildPictures.FieldPicture);
 *   - the icon part draws the icon its layout names (on a game Filter button: Better Build's,
 *     not the game's star) in the twin's colour of the button's state (normal, disabled, under
 *     the mouse, pressed, and the same four when on); the button's own icon is taken off;
 *   - an icon part in its own colours is left white (as drawn), the twin's disabled colour
 *     when the button is disabled; a game button whose pictures hold its icon has them
 *     hidden (its icon part draws it);
 *   - the chip, shown when the button is on, under the icon, is the game's toggle button
 *     when selected (the Filter's menu) as the theme draws it (BetterBuildPictures.Selected),
 *     the icon in the twin's colours of the button off (a selected button is light, as the
 *     field: the game's selected filter shows a dark icon on it); without it (and in
 *     Create-a-Style), a neutral chip shaded with the theme's title colour (borrowed from a
 *     game dialog: BetterBuildThemeText.TitleInk), the icon in the twin's "on" colours;
 *   - the plate behind the catalog's row takes the catalog frame's place and picture
 *     (BetterBuildToolbarPlate);
 *   - the halo under the mouse takes the twin's colours;
 *   - the search boxes take the theme's text field, the magnifier the twin's icon colour;
 *   - every other added window gets the theme's text colours (BetterBuildThemeText.Own:
 *     nothing without a theme), Create-a-Style's cards and slots included.
 *
 * The state follows the button's own events (the mouse coming over it and leaving it, a
 * press, a release, a click), Better Build's code that turns a toggle on or off (Refresh), and
 * the game's list of filters opening or closing (RefreshAll); a click shows the buttons of
 * the same screen again (a radio group: the one clicked is on, the others off): nothing is
 * looked at on every frame. An event is kept by the game by the window's handle,
 * whatever object the game hands out for it later.
 *
 * A screen whose layout in use has no twin (a theme's copy without the game's Filter button)
 * takes the other screen's twin, else the game's colours kept in Better Build's own layout,
 * and is noted in the log (a problem for Buy and Build; Create-a-Style has no
 * Filter button of its own, it takes Buy's). A button is dressed whole or not at all.
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildToolbar
    {
        // The parts of our buttons (tools/theme_toolbar.py).
        private const uint ChipId = 0x0BC5E201U;
        private const uint IconPartId = 0x0BC5E202U;
        private const uint FramePartId = 0x0BC5E203U;   // the game's buttons only
        private const uint IconOwnId = 0x0BC5E204U;     // an icon with colours of its own
        // The native twin: the game's Filter button of the screen's layout.
        private const string TwinControlId = "0x00000426";
        // The search boxes (main toolbar, expanded catalog) and the magnifier in them.
        private const uint SearchBoxId = 0x0BC50000U;
        private const uint GridSearchBoxId = 0x00000203U;
        private const uint MagnifierId = 0x0BC50050U;

        private const int States = 8;      // DrawableBase.ControlStates: kNormal .. kCheckedActive
        private const int MaxDepth = 8;    // our added windows are shallow

        // ------------------------------------------------------------ the twin

        private sealed class Twin
        {
            internal uint[] Colors;   // the 8 state colours of its icon
            internal bool HasGlow;
            internal uint Glow1;
            internal uint Glow2;
        }

        private static readonly Dictionary<string, Twin> sTwins = new Dictionary<string, Twin>();
        // What each layout gave (null: no twin in it), read once a session.
        private static readonly Dictionary<string, Twin> sLayoutTwins = new Dictionary<string, Twin>();

        // Where a screen's twin is looked for when the screen's own layout in use has none (an
        // interface mod's copy of the screen without the game's Filter button): the other
        // screen of the toolbar (the same game button, a theme recolours both alike), then
        // Better Build's own "B" button, whose layout keeps the twin's colours as the game has
        // them (tools/theme_toolbar.py copied them). A button is always dressed: never the
        // layout's white "on" icon on a white field.
        private static readonly string[] OtherScreens = { "Buy", "Build" };
        private const string OwnLayout = "BetterBuild_UiAdd_Build_0";

        // The 8 state colours of the twin's icon (Buy's, else Build's, else the game's kept in
        // Better Build's layout), for Better Build's windows drawn like its toolbar toggles
        // outside a toolbar (the manipulation mode's toolbar). Null: none found.
        internal static uint[] TwinColors()
        {
            try
            {
                Twin twin = TwinOf("Buy");
                return twin != null ? twin.Colors : null;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.TwinColors", bbError);
                return null;
            }
        }

        // The twin of a screen (Buy, Build), found once a session; null: none anywhere.
        private static Twin TwinOf(string screen)
        {
            Twin twin;
            if (sTwins.TryGetValue(screen, out twin))
            {
                return twin;
            }
            string source = screen;
            twin = LayoutTwin(screen, true);
            for (int i = 0; twin == null && i < OtherScreens.Length; i++)
            {
                if (OtherScreens[i] != screen)
                {
                    source = OtherScreens[i];
                    twin = LayoutTwin(source, true);
                }
            }
            if (twin == null)
            {
                source = OwnLayout;
                twin = LayoutTwin(OwnLayout, false);
            }
            sTwins[screen] = twin;
            if (twin == null)
            {
                BetterBuildUiDelta.Problem("Toolbar " + screen + ": the game's Filter button (" + TwinControlId
                    + ") was found in no layout: the toolbar keeps its layout's colours");
                return null;
            }
            if (source != screen && Array.IndexOf(OtherScreens, screen) >= 0)
            {
                BetterBuildUiDelta.Problem("Toolbar " + screen + ": the game's Filter button (" + TwinControlId
                    + ") is not in the screen's layout in use: its style is taken from "
                    + (source == OwnLayout ? "Better Build's layout (the game's colours)" : "the " + source + " screen"));
            }
            return twin;
        }

        // A layout's twin: the game's Filter button in a game layout (the theme's copy when one
        // is installed), or the one icon button of a layout of Better Build's.
        private static Twin LayoutTwin(string layout, bool game)
        {
            Twin twin;
            if (sLayoutTwins.TryGetValue(layout, out twin))
            {
                return twin;
            }
            twin = null;
            try
            {
                string xml = Simulator.LoadXMLString(ResourceKey.CreateUILayoutKey(layout, 0U));
                if (xml != null)
                {
                    twin = game ? ReadTwin(xml) : Style(xml);
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.LayoutTwin " + layout, bbError);
            }
            sLayoutTwins[layout] = twin;
            return twin;
        }

        // The twin's window in the layout's text: from its ControlID to the next window's.
        private static Twin ReadTwin(string xml)
        {
            int at = 0;
            while ((at = xml.IndexOf(TwinControlId, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int name = xml.LastIndexOf("ControlID", at, Math.Min(at + 1, 120), StringComparison.Ordinal);
                int next = xml.IndexOf("ControlID", at, StringComparison.Ordinal);
                if (name < 0)
                {
                    at += TwinControlId.Length;
                    continue;
                }
                Twin twin = Style(xml.Substring(at, (next < 0 ? xml.Length : next) - at));
                if (twin == null)
                {
                    at += TwinControlId.Length;
                    continue;   // another window of that ID, not an icon button
                }
                return twin;
            }
            return null;
        }

        // The icon colours and the halo of the text of one icon button; null: no icon colours.
        private static Twin Style(string window)
        {
            Twin twin = new Twin();
            twin.Colors = Values(window, "StateColors", States);
            if (twin.Colors == null)
            {
                return null;
            }
            int glow = window.IndexOf("GlowModulate", StringComparison.Ordinal);
            if (glow >= 0)
            {
                uint first, second;
                if (Prop(window, glow, "\"Color1\"", out first) && Prop(window, glow, "\"Color2\"", out second))
                {
                    twin.HasGlow = true;
                    twin.Glow1 = first;
                    twin.Glow2 = second;
                }
            }
            return twin;
        }

        // The values of a list property (<value>...</value>, as many as wanted).
        private static uint[] Values(string window, string name, int count)
        {
            int at = window.IndexOf("\"" + name + "\"", StringComparison.Ordinal);
            if (at < 0)
            {
                return null;
            }
            uint[] values = new uint[count];
            for (int i = 0; i < count; i++)
            {
                int open = window.IndexOf("<value>", at, StringComparison.Ordinal);
                int close = open >= 0 ? window.IndexOf("</value>", open, StringComparison.Ordinal) : -1;
                if (close < 0 || !Number(window.Substring(open + 7, close - open - 7), out values[i]))
                {
                    return null;
                }
                at = close;
            }
            return values;
        }

        // A one-value property after 'from' (name="Color1" ... value="...").
        private static bool Prop(string window, int from, string name, out uint value)
        {
            value = 0U;
            int at = window.IndexOf(name, from, StringComparison.Ordinal);
            int start = at >= 0 ? window.IndexOf("value=\"", at, StringComparison.Ordinal) : -1;
            int end = start >= 0 ? window.IndexOf('"', start + 7) : -1;
            return end > start && Number(window.Substring(start + 7, end - start - 7), out value);
        }

        private static bool Number(string text, out uint value)
        {
            text = text.Trim();
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return uint.TryParse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
            }
            return uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        // ------------------------------------------------------------ the windows added

        private sealed class Pending
        {
            internal uint Handle;
            internal WindowBase Root;
            internal string Screen;
            internal readonly List<WindowBase> Windows = new List<WindowBase>();
            internal readonly List<uint> Handles = new List<uint>();
        }

        private static readonly List<Pending> sPending = new List<Pending>();

        /// <summary>
        /// Called by the delta engine for each window it adds to a screen ('screen': Buy,
        /// Build...; 'root': the screen's window). The work is done on the first tick of the
        /// screen's window or of one of the windows added, whichever comes first.
        /// </summary>
        internal static void Added(string screen, WindowBase root, WindowBase window)
        {
            try
            {
                uint handle = BetterBuildBorrow.Handle(root);
                Pending pending = null;
                foreach (Pending known in sPending)
                {
                    if (known.Handle == handle)
                    {
                        pending = known;
                    }
                    else if (known.Screen == screen)
                    {
                        BetterBuildUiDelta.Problem("Toolbar " + screen + ": an earlier window of the screen was never ticked");
                    }
                }
                if (pending == null)
                {
                    pending = new Pending();
                    pending.Handle = handle;
                    pending.Root = root;
                    pending.Screen = screen;
                    sPending.Add(pending);
                    root.Tick += OnFirstTick;
                }
                pending.Windows.Add(window);
                pending.Handles.Add(BetterBuildBorrow.Handle(window));
                window.Tick += OnWindowTick;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.Added", bbError);
            }
        }

        // The screen's window ticks.
        private static void OnFirstTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                sender.Tick -= OnFirstTick;
                uint handle = BetterBuildBorrow.Handle(sender);
                for (int i = 0; i < sPending.Count; i++)
                {
                    if (sPending[i].Handle == handle)
                    {
                        Process(i);
                        return;
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Error("BetterBuildToolbar", bbError);
            }
        }

        // One of the windows added ticks (it is shown): its screen is up.
        private static void OnWindowTick(WindowBase sender, UIEventArgs args)
        {
            try
            {
                sender.Tick -= OnWindowTick;
                uint handle = BetterBuildBorrow.Handle(sender);
                for (int i = 0; i < sPending.Count; i++)
                {
                    if (sPending[i].Handles.Contains(handle))
                    {
                        Process(i);
                        return;
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Error("BetterBuildToolbar", bbError);
            }
        }

        /// <summary>
        /// Better Build's code of a screen that runs once the screen is made and shows a catalog
        /// (Buy's and Build's catalog resize): the windows added to it are dressed now if no
        /// tick did it first. Nothing to do most times: one look at a short list.
        /// </summary>
        internal static void Up(WindowBase root)
        {
            try
            {
                if (root == null || sPending.Count == 0 || !root.InitCalled)
                {
                    return;   // not while the game makes the screen
                }
                uint handle = BetterBuildBorrow.Handle(root);
                for (int i = 0; i < sPending.Count; i++)
                {
                    if (sPending[i].Handle == handle)
                    {
                        Process(i);
                        return;
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Error("BetterBuildToolbar.Up", bbError);
            }
        }

        private static void Process(int index)
        {
            Pending pending = sPending[index];
            sPending.RemoveAt(index);
            pending.Root.Tick -= OnFirstTick;
            foreach (WindowBase window in pending.Windows)
            {
                window.Tick -= OnWindowTick;
            }
            Forget(pending.Screen, pending.Handle);
            if (pending.Screen == "CASCompositor" || pending.Screen == "CABCompositor")
            {
                BetterBuildCastTheme.Forget();   // a new Create-a-Style panel: new windows
            }
            foreach (WindowBase window in pending.Windows)
            {
                // One window that fails (gone since, or anything else) never stops the others.
                try
                {
                    Walk(window, pending.Screen, pending.Handle, 0);
                }
                catch (Exception bbError)
                {
                    Failed(pending.Screen, bbError);
                }
            }
        }

        private static void Walk(WindowBase window, string screen, uint root, int depth)
        {
            if (window == null || window.Disposed || depth > MaxDepth)
            {
                return;
            }
            try
            {
                uint id = window.ID;
                // A part added to a game button (the game's Filter buttons: the button itself is
                // the game's, only its parts were added): the button is dressed from its icon
                // part; the other parts are the button's.
                if (id == IconPartId || id == IconOwnId || id == ChipId || id == FramePartId)
                {
                    Button owner = window.Parent as Button;
                    if ((id == IconPartId || id == IconOwnId) && owner != null)
                    {
                        Dress(owner, screen, root);
                    }
                    return;
                }
                // The plate behind the row: fitted to the row and the catalog's frame.
                if (BetterBuildToolbarPlate.Is(id))
                {
                    BetterBuildToolbarPlate.Fit(window as Window);
                    return;
                }
                // The theme's text colours first: the toolbar's own style below wins.
                BetterBuildThemeText.Own(window);
                Button button = window as Button;
                if (button != null && (button.GetChildByID(IconPartId, false) != null
                    || button.GetChildByID(IconOwnId, false) != null))
                {
                    Dress(button, screen, root);
                    return;   // its parts are its own
                }
                if (id == SearchBoxId || id == GridSearchBoxId)
                {
                    BetterBuildPictures.Frame(window as Window);
                }
                else if (id == MagnifierId)
                {
                    Twin twin = TwinOf(screen);
                    if (twin != null)
                    {
                        window.ShadeColor = new Color(twin.Colors[0]);
                    }
                }
            }
            catch (Exception bbError)
            {
                Failed(screen, bbError);
            }
            for (uint i = 0; ; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null)
                {
                    return;
                }
                Walk(child, screen, root, depth + 1);
            }
        }

        // A window that could not be dressed: in the log (once a kind).
        private static void Failed(string screen, Exception bbError)
        {
            BetterBuildLog.Quiet("BetterBuildToolbar " + screen, bbError);
            BetterBuildUiDelta.Problem("Toolbar " + screen + ": a window could not be dressed ("
                + bbError.GetType().Name + ": " + bbError.Message + ")");
        }

        // ------------------------------------------------------------ one button

        private sealed class Dressed
        {
            internal Button Button;
            internal uint Id;
            internal string Screen;
            internal uint Root;        // the handle of its screen's window
            internal Window Icon;
            internal Window Chip;
            internal uint[] Colors;
            internal bool OwnColours;  // its icon in its own colours: left white
            internal bool Hover;
            internal bool Pressed;
            internal uint Shown;
        }

        // By the button's handle (the game hands out a new object for a window it has not
        // looked up lately).
        private static readonly Dictionary<uint, Dressed> sDressed = new Dictionary<uint, Dressed>();

        private static void Dress(Button button, string screen, uint root)
        {
            MultiDrawable parts = button.Drawable as MultiDrawable;
            IconDrawable own = parts != null ? parts[1U] as IconDrawable : null;
            Window framePart = button.GetChildByID(FramePartId, false) as Window;
            Window icon = button.GetChildByID(IconPartId, false) as Window;
            bool ownColours = false;
            if (icon == null)
            {
                icon = button.GetChildByID(IconOwnId, false) as Window;
                ownColours = icon != null;
            }
            ImageDrawable picture = icon != null ? icon.Drawable as ImageDrawable : null;
            // A game button whose pictures hold its icon (Create-a-Style's colour tabs): no icon
            // drawing of its own; its pictures are hidden, the icon part draws the icon.
            StdDrawable gamePictures = own == null && framePart != null && parts != null ? parts[0U] as StdDrawable : null;
            Twin twin = TwinOf(screen);
            if (twin == null)
            {
                button.Invalidate();
                return;   // as the layout has it, whole (noted by TwinOf)
            }
            // The icon part draws the icon its layout names (the button's own icon: Better
            // Build's, even on a game Filter button that shows the game's star now).
            if (picture != null && picture.Image == null && own != null)
            {
                picture.Image = own.Image;
            }
            if (picture == null || picture.Image == null || (own == null && gamePictures == null))
            {
                BetterBuildUiDelta.Problem("Toolbar " + screen + ": button 0x" + button.ID.ToString("x")
                    + " has no icon to draw: kept as the layout has it");
                button.Invalidate();
                return;   // nothing changed: never half a button
            }

            // The frame, the theme's text field: our own buttons' first drawing; a game Filter
            // button has no frame drawing, its frame is a part.
            if (framePart != null)
            {
                Field(framePart.Drawable as StdDrawable);
                framePart.Visible = true;
            }
            else if (parts != null)
            {
                Field(parts[0U] as StdDrawable);
            }
            if (own != null)
            {
                own.Image = null;   // the icon part draws it, in the state's colour
            }
            else
            {
                for (int state = 0; state < States; state++)
                {
                    gamePictures[(DrawableBase.ControlStates)state] = null;   // as the game does (CAPCCMAdvanced)
                }
            }

            // The chip: the game's toggle button when selected, as the interface mod draws it
            // (Buy and Build), the icon then in the colours of the button off; else, and in
            // Create-a-Style, the neutral chip in the theme's title colour.
            Window chip = button.GetChildByID(ChipId, false) as Window;
            uint[] colors = twin.Colors;
            if (chip != null)
            {
                bool selected = screen != "CASCompositor" && screen != "CABCompositor"
                    && BetterBuildPictures.Selected(chip.Drawable as StdDrawable);
                chip.ShadeColor = new Color(selected ? 0xffffffffU : BetterBuildThemeText.TitleInk().ARGB | 0xff000000U);
                if (selected && colors != null && colors.Length >= States)
                {
                    colors = (uint[])colors.Clone();
                    for (int state = 0; state < States / 2; state++)
                    {
                        colors[States / 2 + state] = colors[state];
                    }
                }
            }

            // The halo under the mouse: the twin's (a game button has its own, the theme's).
            if (twin.HasGlow && framePart == null)
            {
                for (int i = 0; i < button.EffectList.Count; i++)
                {
                    GlowModulateEffect glow = button.EffectList[i] as GlowModulateEffect;
                    if (glow != null)
                    {
                        glow.Color1 = new Color(twin.Glow1);
                        glow.Color2 = new Color(twin.Glow2);
                    }
                }
            }

            Dressed dressed = new Dressed();
            dressed.Button = button;
            dressed.Id = button.ID;
            dressed.Screen = screen;
            dressed.Root = root;
            dressed.Icon = icon;
            dressed.Chip = chip;
            dressed.Colors = colors;
            dressed.OwnColours = ownColours;
            dressed.Shown = 0U;
            uint handle = BetterBuildBorrow.Handle(button);
            bool known = sDressed.ContainsKey(handle);
            sDressed[handle] = dressed;
            if (!known)
            {
                button.FocusAcquired += OnFocusAcquired;
                button.FocusLost += OnFocusLost;
                button.MouseDown += OnMouseDown;
                button.MouseUp += OnMouseUp;
                button.Click += OnClick;
            }
            icon.Visible = true;
            BetterBuildVisualStates.Watch(button, OnVisualStateTick);
            Paint(dressed);
            button.Invalidate();
        }

        // A frame drawn with the theme's text field, in every state.
        private static void Field(StdDrawable frame)
        {
            UIImage field = frame != null ? BetterBuildPictures.FieldPicture() : null;
            if (field == null)
            {
                return;
            }
            for (int state = 0; state < States; state++)
            {
                frame[(DrawableBase.ControlStates)state] = field;
            }
        }

        // The colour of the button's state, and the chip when it is on.
        private static void Paint(Dressed dressed)
        {
            // The colour tabs and the catalog's filters follow their own states.
            if (BetterBuildVisualStates.TryPaint(dressed.Button, dressed.Icon, dressed.Chip, dressed.Colors,
                dressed.OwnColours))
            {
                return;
            }
            Button button = dressed.Button;
            bool selected = button.Selected;
            int index = selected ? 4 : 0;
            if (!button.Enabled)
            {
                index += 1;
            }
            else if (dressed.Pressed)
            {
                index += 3;
            }
            else if (dressed.Hover)
            {
                index += 2;
            }
            uint color = dressed.Colors[index];
            if (dressed.OwnColours)
            {
                // its own colours, as drawn; the twin's disabled colour when disabled
                color = button.Enabled ? 0xffffffffU : color;
            }
            if (color != dressed.Shown)
            {
                dressed.Shown = color;
                dressed.Icon.ShadeColor = new Color(color);
            }
            if (dressed.Chip != null && dressed.Chip.Visible != selected)
            {
                dressed.Chip.Visible = selected;
            }
        }

        private static Dressed Find(WindowBase window)
        {
            Dressed dressed;
            if (window == null || !sDressed.TryGetValue(BetterBuildBorrow.Handle(window), out dressed))
            {
                return null;
            }
            if (dressed.Id != window.ID || dressed.Button.Disposed)
            {
                return null;   // the handle of a window gone, given to another one
            }
            return dressed;
        }

        /// <summary>
        /// Better Build's code turned one of its toolbar toggles on or off (or enabled it):
        /// the button shows it. A button not dressed (yet) is left alone.
        /// </summary>
        internal static void Refresh(Button button)
        {
            try
            {
                Dressed dressed = Find(button);
                if (dressed != null)
                {
                    Paint(dressed);
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.Refresh", bbError);
            }
        }

        /// <summary>
        /// The game turned its Filter buttons on or off (it opens or closes the list of filters,
        /// with no event of the buttons): every dressed button shows its state again.
        /// </summary>
        internal static void RefreshAll()
        {
            try
            {
                foreach (Dressed dressed in sDressed.Values)
                {
                    if (!dressed.Button.Disposed && dressed.Button.ID == dressed.Id)
                    {
                        Paint(dressed);
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.RefreshAll", bbError);
            }
        }

        /// <summary>
        /// The game gave a Filter button its own icon again (CatalogProductFilterChanged). True:
        /// the button is dressed, its icon part draws Better Build's icon, the game's is taken
        /// off. False: not dressed, the caller puts Better Build's icon on the button.
        /// </summary>
        internal static bool TakeIcon(Button button)
        {
            try
            {
                Dressed dressed = Find(button);
                MultiDrawable parts = dressed != null ? button.Drawable as MultiDrawable : null;
                IconDrawable own = parts != null ? parts[1U] as IconDrawable : null;
                if (own == null)
                {
                    return false;
                }
                own.Image = null;
                Paint(dressed);
                button.Invalidate();
                return true;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.TakeIcon", bbError);
                return false;
            }
        }

        private static void Changed(WindowBase sender, int hover, int pressed)
        {
            try
            {
                Dressed dressed = Find(sender);
                if (dressed == null)
                {
                    return;
                }
                if (hover >= 0)
                {
                    dressed.Hover = hover > 0;
                }
                if (pressed >= 0)
                {
                    dressed.Pressed = pressed > 0;
                }
                Paint(dressed);
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.Changed", bbError);
            }
        }

        // The mouse comes over the button (the game's own buttons react to the same events).
        private static void OnFocusAcquired(WindowBase sender, UIFocusChangeEventArgs args)
        {
            Changed(sender, 1, -1);
        }

        private static void OnFocusLost(WindowBase sender, UIFocusChangeEventArgs args)
        {
            Changed(sender, 0, 0);
        }

        private static void OnMouseDown(WindowBase sender, UIMouseEventArgs args)
        {
            if (args.MouseKey == MouseKeys.kMouseLeft)
            {
                Changed(sender, -1, 1);
            }
        }

        private static void OnMouseUp(WindowBase sender, UIMouseEventArgs args)
        {
            Changed(sender, -1, 0);
        }

        // A click: the button, and the others of its screen (a radio group: the one clicked is
        // on now, the others off, with no event of theirs).
        private static void OnClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            Changed(sender, -1, 0);
            try
            {
                Dressed clicked = Find(sender);
                if (clicked == null)
                {
                    return;
                }
                foreach (Dressed dressed in sDressed.Values)
                {
                    if (dressed != clicked && dressed.Root == clicked.Root
                        && !dressed.Button.Disposed && dressed.Button.ID == dressed.Id)
                    {
                        Paint(dressed);
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildToolbar.OnClick", bbError);
            }
        }

        // A screen made again: the buttons of its earlier window are let go.
        private static void Forget(string screen, uint root)
        {
            List<uint> gone = null;
            foreach (KeyValuePair<uint, Dressed> pair in sDressed)
            {
                if (pair.Value.Screen == screen && pair.Value.Root != root)
                {
                    if (gone == null)
                    {
                        gone = new List<uint>();
                    }
                    gone.Add(pair.Key);
                }
            }
            if (gone != null)
            {
                foreach (uint handle in gone)
                {
                    sDressed.Remove(handle);
                }
            }
        }

        // A colour tab or a filter (BetterBuildVisualStates.Watch): its state on each tick.
        private static void OnVisualStateTick(WindowBase sender, UIEventArgs args)
        {
            Refresh(sender as Button);
            BetterBuildVisualStates.FollowColorStrip(sender as Button);
        }

        // The colours of a catalog tab: those of the game's own tab of that kind.
        private static uint[] CatalogGlyphColors(string layout)
        {
            Twin twin = LayoutTwin(layout, false);
            return twin != null ? twin.Colors : null;
        }

        // The catalog's row of tabs (BetterBuildVisualStates.WatchCatalogGlyphs), while shown.
        internal static void OnCatalogGlyphTick(WindowBase sender, UIEventArgs args)
        {
            if (!sender.Visible)
            {
                return;
            }
            WindowBase parent = sender.Parent;
            if (parent != null && parent.Visible)
            {
                BetterBuildVisualStates.RefreshCatalogGlyphs(sender, UIScale.Px(2f),
                    CatalogGlyphColors("TabControl"), CatalogGlyphColors("StoreTabControl"));
            }
        }
    }
}
