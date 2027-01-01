// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * The states shown by the catalog's tabs and Create-a-Style's colour tabs.
     *
     *  - Catalog tabs (Buy and Build): each tab's icon is drawn by a window of Better Build
     *    over it (BetterBuild_UiAdd_CatalogGlyph), shaded with the colours of the game's own
     *    TabControl (or StoreTabControl) in each of its states; the game's icon is let go.
     *  - The catalog's corner under the first tab: without a known interface theme, the
     *    frame's rounded corner is drawn square (BetterBuild_UiAdd_CatalogCorner), so the
     *    catalog's left edge goes on straight into the tab.
     *  - Create-a-Style's three colour tabs: one strip under the three
     *    (BetterBuild_UiAdd_CAStColorStrip, drawn with the tabs' own frame picture) instead of
     *    a frame each, and the tab of the mode shown is the selected one.
     *  - The catalog's filter buttons follow their state the same way.
     */
    internal static class BetterBuildVisualStates
    {
        private const uint FramePartId = 0x0BC5E203U;
        private const uint ColorStripId = 0x0BC5E205U;
        private const uint CatalogCornerId = 0x0BC5E208U;
        private const uint CatalogGlyphId = 0x0BC5E209U;

        // The catalog's frame (its rounded corners are pictures of a StdDrawable).
        private const uint CatalogBorderId = 0x00000301U;

        // Create-a-Style: the colour tabs, the colour picker and the patterns' panel.
        private const uint PresetsTabId = 0x00012006U;
        private const uint WheelTabId = 0x00012007U;
        private const uint PatternsTabId = 0x0001200FU;
        private const uint ColorPickerId = 0x0001200BU;
        private const uint PatternsPanelId = 0x00012005U;

        // The catalogs' filter buttons (Buy, Buy's functions, the game's Filter).
        private const uint BuyFilterId = 0x00002201U;
        private const uint FunctionFilterId = 0x00002202U;
        private const uint GameFilterId = 0x00000426U;

        // A catalog grid's row of tabs: its id, the grid's and its parent's ids (Buy's
        // functions, then Build's catalogs). 0 when the grid has none.
        private static uint CatalogTabs(uint grid, uint parent)
        {
            switch (grid)
            {
                case 0x2102U: return parent == 0x2001U ? 0x2302U : 0U;
                case 0x0323U: return parent == 0x0320U ? 0x0322U : 0U;
                case 0x0343U: return parent == 0x0340U ? 0x0342U : 0U;
                case 0x03E2U: return parent == 0x03E0U ? 0x03F2U : 0U;
                case 0x03B3U: return parent == 0x03B0U ? 0x03B2U : 0U;
                case 0x0353U: return parent == 0x0350U ? 0x0352U : 0U;
                case 0x0383U: return parent == 0x0384U ? 0x0387U : 0U;
                case 0x0393U: return parent == 0x0390U ? 0x0392U : 0U;
                case 0x03A3U: return parent == 0x03A0U ? 0x03A2U : 0U;
                default: return 0U;
            }
        }

        private static WindowBase CatalogTabRow(ExpandableCatalogGrid grid)
        {
            WindowBase parent = grid.Parent;
            uint id = parent != null ? CatalogTabs(grid.ID, parent.ID) : 0U;
            WindowBase row = id != 0U ? parent.GetChildByID(id, false) : null;
            if (row == null || row.GetType().FullName != "Sims3.UI.TabContainer")
            {
                return null;
            }
            return row;
        }

        // The tabs' icons follow their state on each tick of their row (refresh: the toolbar's).
        internal static void WatchCatalogGlyphs(ExpandableCatalogGrid grid, UIEventHandler<UIEventArgs> refresh)
        {
            WindowBase row = CatalogTabRow(grid);
            if (row != null)
            {
                row.Tick -= refresh;
                row.Tick += refresh;
            }
        }

        internal static void RefreshCatalogGlyphs(WindowBase tabs, float lift, uint[] normalColors, uint[] storeColors)
        {
            for (uint index = 0U; ; index++)
            {
                WindowBase child = tabs.GetChildByIndex(index);
                if (child == null)
                {
                    break;
                }
                TabControl tab = child as TabControl;
                if (tab == null || !tab.Visible)
                {
                    continue;
                }
                Type type = tab.GetType();
                uint[] colors = type == typeof(TabControl) ? normalColors
                    : type.FullName == "Sims3.UI.StoreTabControl" ? storeColors : null;
                if (colors != null && colors.Length == 8)
                {
                    RefreshCatalogGlyph(tab, lift, colors);
                }
            }
        }

        private static void RefreshCatalogGlyph(TabControl tab, float lift, uint[] colors)
        {
            Button button = tab.Button;
            MultiDrawable parts = button != null ? button.Drawable as MultiDrawable : null;
            IconDrawable icon = parts != null ? parts[1U] as IconDrawable : null;
            if (icon == null)
            {
                return;
            }
            Rect area = button.Area;
            if (area.Width <= 0f || area.Height <= lift)
            {
                return;
            }
            UIImage image = icon.Image;
            Window glyph = button.GetChildByID(CatalogGlyphId, false) as Window;
            if (glyph == null && image != null)
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey("BetterBuild_UiAdd_CatalogGlyph", 0U));
                glyph = layout != null ? layout.GetWindowByExportID(1) as Window : null;
                if (glyph == null || glyph.ID != CatalogGlyphId || !(glyph.Drawable is ImageDrawable))
                {
                    if (layout != null)
                    {
                        layout.Shutdown();
                    }
                    return;
                }
                glyph.IgnoreMouse = true;
                button.AddChild(glyph);
                glyph.MoveToFront();
            }
            ImageDrawable drawing = glyph != null ? glyph.Drawable as ImageDrawable : null;
            if (drawing == null)
            {
                return;
            }
            Rect shown = glyph.Area;
            if (shown.TopLeft.y != -lift || shown.Width != area.Width || shown.Height != area.Height)
            {
                glyph.Area = new Rect(0f, -lift, area.Width, area.Height - lift);
            }
            int state = !button.Enabled ? 1 : button.Depressed ? 3 : button.Highlighted ? 2 : 0;
            uint color = colors[(button.Selected ? 4 : 0) + state];
            if (glyph.ShadeColor.ARGB != color)
            {
                glyph.ShadeColor = new Color(color);
            }
            if (image != null)
            {
                // The game's icon moves to the glyph, drawn the same way.
                drawing.FixedWidth = icon.FixedWidth;
                drawing.FixedHeight = icon.FixedHeight;
                drawing.Scale = icon.Scale;
                drawing.HorizontalAligmnent = (ImageDrawable.HorizontalAlignments)icon.HorizontalAligmnent;
                drawing.VerticalAligmnent = (ImageDrawable.VerticalAlignments)icon.VerticalAligmnent;
                drawing.Image = image;
                icon.Image = null;
                button.Invalidate();
                glyph.Invalidate();
                glyph.Visible = true;
            }
        }

        // The catalog's frame, when the grid has a row of tabs and its corner is not added yet.
        internal static Window CatalogCornerHost(ExpandableCatalogGrid grid)
        {
            if (CatalogTabRow(grid) == null)
            {
                return null;
            }
            Window border = grid.GetChildByID(CatalogBorderId, true) as Window;
            if (border == null || !(border.Drawable is StdDrawable) || border.GetChildByID(CatalogCornerId, false) != null)
            {
                return null;
            }
            return border;
        }

        internal static void AddCatalogCorner(Window border, float scale)
        {
            Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey("BetterBuild_UiAdd_CatalogCorner", 0U));
            Window corner = layout != null ? layout.GetWindowByExportID(1) as Window : null;
            ImageDrawable drawing = corner != null ? corner.Drawable as ImageDrawable : null;
            if (drawing == null || drawing.Image == null || corner.ID != CatalogCornerId)
            {
                return;
            }
            float size = 10f * scale;
            corner.IgnoreMouse = true;
            drawing.Scale = scale;
            border.AddChild(corner);
            corner.Area = new Rect(0f, 0f, size, size);
            corner.MoveToFront();
            corner.Visible = true;
        }

        private static bool IsColorTab(uint id)
        {
            return id == PresetsTabId || id == WheelTabId || id == PatternsTabId;
        }

        private static bool IsCatalogFilter(uint id)
        {
            return id == BuyFilterId || id == FunctionFilterId || id == GameFilterId;
        }

        // A button of the toolbar just dressed: the colour tabs and the filters follow their
        // state on each of their ticks (refresh: the toolbar's).
        internal static void Watch(Button button, UIEventHandler<UIEventArgs> refresh)
        {
            if (IsColorTab(button.ID))
            {
                ApplyColorStrip(button);
            }
            if (IsColorTab(button.ID) || IsCatalogFilter(button.ID))
            {
                button.Tick -= refresh;
                button.Tick += refresh;
            }
        }

        // One strip under the three colour tabs, when they are side by side in one row.
        private static void ApplyColorStrip(Button button)
        {
            WindowBase parent = button.Parent;
            Window strip = parent != null ? parent.GetChildByID(ColorStripId, false) as Window : null;
            Window frame = button.GetChildByID(FramePartId, false) as Window;
            if (strip == null || frame == null)
            {
                return;
            }
            if (strip.Visible)
            {
                frame.Visible = false;
                return;
            }
            WindowBase first = parent.GetChildByID(PresetsTabId, false);
            WindowBase second = parent.GetChildByID(WheelTabId, false);
            WindowBase third = parent.GetChildByID(PatternsTabId, false);
            if (first == null || second == null || third == null)
            {
                return;
            }
            Rect a = first.Area;
            Rect b = second.Area;
            Rect c = third.Area;
            Rect panel = parent.Area;
            if (!SameRow(a, b) || !SameRow(b, c) || a.TopLeft.x < 0f || c.BottomRight.x > panel.Width
                || a.Height > panel.Height / 8f)
            {
                return;
            }
            StdDrawable tabFrame = frame.Drawable as StdDrawable;
            StdDrawable stripFrame = strip.Drawable as StdDrawable;
            if (tabFrame == null || stripFrame == null)
            {
                return;
            }
            UIImage picture = tabFrame[DrawableBase.ControlStates.kNormal];
            if (picture == null)
            {
                return;
            }
            strip.Area = new Rect(a.TopLeft, c.BottomRight);
            strip.IgnoreMouse = true;
            for (int state = 0; state < 8; state++)
            {
                stripFrame[(DrawableBase.ControlStates)state] = picture;
            }
            strip.Visible = true;
            HideFrame(first);
            HideFrame(second);
            HideFrame(third);
        }

        // The strip kept under the three tabs, on screen, on each tick of the first one. A window
        // is not placed from the same point by its area whether a side of it is anchored or not:
        // in a Create-a-Style panel reduced to fit the screen, the strip and the tabs were a tab
        // apart. So the strip is moved by what is seen, not by the tabs' numbers.
        internal static void FollowColorStrip(Button button)
        {
            if (button == null || button.ID != PresetsTabId || !button.Visible)
            {
                return;
            }
            WindowBase parent = button.Parent;
            Window strip = parent != null ? parent.GetChildByID(ColorStripId, false) as Window : null;
            WindowBase third = parent != null ? parent.GetChildByID(PatternsTabId, false) : null;
            if (strip == null || !strip.Visible || third == null)
            {
                return;
            }
            Rect s = strip.Area;
            Rect c = third.Area;
            Vector2 start = button.WindowToScreen(new Vector2(0f, 0f));
            Vector2 end = third.WindowToScreen(new Vector2(c.Width, c.Height));
            Vector2 from = strip.WindowToScreen(new Vector2(0f, 0f));
            Vector2 to = strip.WindowToScreen(new Vector2(s.Width, s.Height));
            if (Math.Abs(start.x - from.x) <= 0.5f && Math.Abs(start.y - from.y) <= 0.5f
                && Math.Abs(end.x - to.x) <= 0.5f && Math.Abs(end.y - to.y) <= 0.5f)
            {
                return;
            }
            Vector2 a0 = parent.ScreenToWindow(start), a1 = parent.ScreenToWindow(from);
            Vector2 b0 = parent.ScreenToWindow(end), b1 = parent.ScreenToWindow(to);
            strip.Area = new Rect(s.TopLeft.x + a0.x - a1.x, s.TopLeft.y + a0.y - a1.y,
                s.BottomRight.x + b0.x - b1.x, s.BottomRight.y + b0.y - b1.y);
        }

        // b right after a, the same size, on the same line.
        private static bool SameRow(Rect a, Rect b)
        {
            return a.Width > 0f && b.Width > 0f && a.Height > 0f && b.Height > 0f
                && Math.Abs(a.Width - b.Width) < 1f
                && Math.Abs(a.BottomRight.x - b.TopLeft.x) < 1f
                && Math.Abs(a.TopLeft.y - b.TopLeft.y) < 1f
                && Math.Abs(a.BottomRight.y - b.BottomRight.y) < 1f;
        }

        private static void HideFrame(WindowBase tab)
        {
            WindowBase frame = tab.GetChildByID(FramePartId, false);
            if (frame != null)
            {
                frame.Visible = false;
            }
        }

        // The colour tab of the mode shown: the presets or the wheel (the colour picker), or
        // the patterns.
        private static uint ActiveColorTab(WindowBase parent)
        {
            if (parent != null)
            {
                ColorPicker picker = parent.GetChildByID(ColorPickerId, true) as ColorPicker;
                if (picker != null && picker.Visible)
                {
                    return picker.PresetsVisible ? PresetsTabId : WheelTabId;
                }
                WindowBase patterns = parent.GetChildByID(PatternsPanelId, true);
                if (patterns != null && patterns.Visible)
                {
                    return PatternsTabId;
                }
            }
            return WheelTabId;
        }

        // The toolbar's colours for a colour tab or a filter (false: another button, painted
        // by the toolbar itself).
        internal static bool TryPaint(Button button, Window icon, Window chip, uint[] colors, bool ownColors)
        {
            uint id = button.ID;
            bool colorTab = IsColorTab(id);
            if (!colorTab && !IsCatalogFilter(id))
            {
                return false;
            }
            bool enabled = button.Enabled;
            bool selected = colorTab ? id == ActiveColorTab(button.Parent) : button.Selected;
            int state = (int)(button.DrawState & 3U);
            if (!enabled)
            {
                state = 1;
            }
            else if (state == 1)
            {
                state = 0;
            }
            uint color = enabled && ownColors ? 0xffffffffU : colors[(selected ? 4 : 0) + state];
            if (icon.ShadeColor.ARGB != color)
            {
                icon.ShadeColor = new Color(color);
            }
            if (chip != null)
            {
                if (colorTab)
                {
                    // the chip of a colour tab: full when selected, fainter when pressed or under
                    // the mouse; its own colour kept
                    uint alpha = selected ? 0xffU : state == 3 ? 0x56U : 0x26U;
                    uint shade = (chip.ShadeColor.ARGB & 0x00ffffffU) | (alpha << 24);
                    if (chip.ShadeColor.ARGB != shade)
                    {
                        chip.ShadeColor = new Color(shade);
                    }
                }
                bool shown = selected || (colorTab && enabled && state >= 2);
                if (chip.Visible != shown)
                {
                    chip.Visible = shown;
                }
            }
            return true;
        }
    }
}
