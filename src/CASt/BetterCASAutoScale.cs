// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better CASt - automatic scale of the "Create a Style" panel.
     *
     * The panel (window 0x00012011) is designed for 1920x1080. On a smaller
     * screen every window of the panel, every picture and the pattern column
     * next to it are resized by one factor, so the whole panel fits on screen
     * and keeps its Full HD look. At 1920x1080 or more nothing is touched.
     *
     * The panel keeps its right edge and its (scaled) distance from the top of
     * the screen. The pattern column and the transfer dialog are separate
     * windows anchored on the right of the screen: their area is counted from
     * that edge, so they are shifted from their own layout values by how much
     * the panel moved.
     *
     * The game may place some windows again after a change, and the resolution
     * can change while the panel is open: a few short checks after each change
     * and a light watch while the panel exists put everything back.
     *
     * A window's area is not read from the same place for every window: one with
     * a side anchored is counted from that side of the panel, one with no anchor
     * on an axis from where the panel itself stands. Reduced, the panel moves
     * (it keeps its right edge), so scaling areas alone left some windows off
     * their place: seen in game under Tiny UI Fix, the three colour tabs were
     * one tab to the left, the first one out of the panel. So each window right
     * inside the panel is also put, on screen, where it was before the panel was
     * reduced, scaled with it (AlignToScreen).
     */
    public static class BetterCASTAutoScale
    {
        private const float ReferenceHeight = 1080f;
        private const float BackgroundWidth = 350f;
        private const float Margin = 8f;
        private const float MinFactor = 0.25f;
        private const float Tolerance = 0.75f;

        // Buttons drawn with a stretched centre (rounded corners and shadow of a fixed size)
        // keep that way of drawing on a reduced panel, and their corners shrink with it
        // (the drawable's scale amount is multiplied by the panel's factor). The button is then
        // the same picture as at 1920x1080, only smaller: a clean rectangle, not a deformed
        // one. Stretching the whole picture into the smaller window would deform the corners
        // and the shadow, and so would keeping their full size in a smaller window.
        // Below these limits the whole picture is stretched, as for everything else.
        private const float CenterStretchMinFactor = 0.35f;
        private const float CenterStretchMinSize = 16f;

        // Delays (milliseconds) of the checks made after each change.
        private static readonly float[] VerifyDelays = { 100f, 200f, 500f, 1000f, 2000f };

        // Light watch while the panel exists.
        private const float WatchDelay = 400f;
        private const float WatchDelaySlow = 2000f;

        // Distance of the panel from the right and top edges of the screen (Full HD).
        private const float DockRightDesign = 1f;
        // Create-a-Style's panel is centred on a 1080 pixels high screen (876 high, 102 above and
        // below); the Create-a-Bot one is at 20 from the top: its place is measured (AttachCore).
        private const float DockTopDesign = 102f;
        private const float DockTopTolerance = 100f;

        // Pattern column: horizontal distance from the panel's left edge (Full HD). Its
        // vertical distance from the panel's top is its layout top less the panel's (sDockTop).
        private const float SkewerOffsetX = 30f;

        // Layout area of the pattern column and of the transfer dialog (Full HD): Create-a-Style's
        // (its panel shorter and centred: tools/theme_cast.py), then the Create-a-Bot one's.
        private const float SatLeft = -320f, SatRight = -259f, SatHeight = 244f;
        private static readonly float[] SatTops = { 474f, 465f };

        private const uint PanelID = 0x00012011U;
        private const uint SkewerID = 0x00013000U;
        private const uint TransferID = 0x00014000U;
        private const uint ColorDragID = 0x0001200EU;

        // The round selector of the colour wheel (inside EA's ColorPicker). The game
        // moves it while the player drags: it must never be put back by the checks.
        private const uint WheelSelectorID = 0x72C62D15U;

        // Better Build's strip under the three colour tabs: it follows the tabs on screen
        // (BetterBuildVisualStates.FollowColorStrip), never a size of its own here.
        private const uint ColorStripID = 0x0BC5E205U;

        // How far a window of the panel may be from its place on screen before it is moved.
        private const float ScreenTolerance = 0.75f;

        private static WindowBase sBackground;
        private static WindowBase sBin;
        private static WindowBase sScreen;
        private static Node sRoot;
        private static readonly List<GridState> sGrids = new List<GridState>();
        private static readonly List<Satellite> sSatellites = new List<Satellite>();

        private static float sLoadedScale = 1f;
        private static float sFactor = 1f;
        private static bool sApplying;
        private static bool sWasScaled;
        private static float sScreenWidth = -1f, sScreenHeight = -1f;
        private static float sDockRight, sDockTop;
        private static Rect sExpectedRoot;

        private static int sVerifyToken;
        private static int sWatchToken;
        private static int sWatchCorrections;

        // A window outside the panel which belongs to it (pattern column, transfer dialog).
        private sealed class Satellite
        {
            internal WindowBase Window;
            internal Node Root;
            internal float OffX, OffY;
            internal Rect Expected;
            internal Rect Design;
        }

        // Current scale of the panel (1 at Full HD).
        public static float EffectiveScale
        {
            get
            {
                return sBackground != null && !sBackground.Disposed ? sLoadedScale * sFactor : 1f;
            }
        }

        // How many of its pixels a window has for one pixel of the Full HD layout at the
        // usual interface scale. For a window of the panel: the panel's scale (its loaded
        // scale, Tiny UI Fix's included, times its reduction). For anything else: the
        // interface's scale (UIScale: 1 without Tiny UI Fix). Without Tiny UI Fix and at
        // Full HD this is 1, as before. Used by the colour wheel, whose maths is written
        // in Full HD pixels.
        public static float ScaleFor(WindowBase window)
        {
            float outside = UIScale.Factor;
            try
            {
                if (window == null || sBackground == null || sBackground.Disposed) return outside;
                float scale = EffectiveScale;
                if (scale <= 0f) return outside;
                if (scale == outside) return scale;
                WindowBase p = window;
                for (int i = 0; p != null && i < 24; i++)
                {
                    if (p.Equals(sBackground)) return scale;
                    p = p.Parent;
                }
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.ScaleFor", bbLogged);
            }
            return outside;
        }

        public static float CalculateFactor(float width, float height, float loadedScale,
            float contentWidth, float contentHeight)
        {
            return CalculateFactor(width, height, loadedScale, contentWidth, contentHeight, DockTopDesign * loadedScale);
        }

        // dockTop: the panel's distance from the top of the screen, in screen pixels.
        public static float CalculateFactor(float width, float height, float loadedScale,
            float contentWidth, float contentHeight, float dockTop)
        {
            if (width <= 0f || height <= 0f || loadedScale <= 0f ||
                contentWidth <= 0f || contentHeight <= 0f) return 1f;
            if (height >= ReferenceHeight * loadedScale && width >= contentWidth + 2f * Margin)
                return 1f;
            return Math.Max(MinFactor, Math.Min(1f,
                Math.Min(height / (ReferenceHeight * loadedScale),
                Math.Min(Math.Max(1f, width - 2f * Margin) / contentWidth,
                         Math.Max(1f, height - Margin) / (contentHeight + dockTop)))));
        }

        // ------------------------------------------------------------
        // ATTACH / DETACH
        // ------------------------------------------------------------

        public static void Attach(WindowBase materialsBin)
        {
            try
            {
                AttachCore(materialsBin);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.Attach", bbLogged);

                // The scale must never stop the CASt.
            }
        }

        private static void AttachCore(WindowBase materialsBin)
        {
            if (materialsBin == null || materialsBin.Disposed) return;
            WindowBase background = materialsBin.GetChildByID(PanelID, true);
            if (background == null || background.Disposed) return;

            if (IsSameScaledPanel(background))
            {
                // Already captured and reduced: never capture it a second time.
                Apply(true);
                return;
            }

            if (IsSameUnscaledPanel(background, materialsBin))
            {
                // Same panel at full size (1080p and up): nothing to scale and
                // the handlers are already in place. Re-capturing the whole
                // window tree on every material pick was pure overhead.
                return;
            }

            Detach();
            sBackground = background;
            sBin = materialsBin;
            // Measure the loaded layout (it may already be scaled by another mod).
            sLoadedScale = background.Area.Width / BackgroundWidth;
            if (sLoadedScale <= 0f) sLoadedScale = 1f;
            sRoot = Capture(background);
            sRoot.MeasureOffsets(background);

            sDockRight = DockRightDesign * sLoadedScale;
            sDockTop = DockTopDesign * sLoadedScale;
            try
            {
                // The slide-in is horizontal: the vertical position can be read.
                Vector2 o = background.WindowToScreen(new Vector2(0f, 0f));
                float measured = o.y - UIManager.ScreenArea.TopLeft.y;
                if (Math.Abs(measured - sDockTop) <= DockTopTolerance * sLoadedScale) sDockTop = measured;
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.AttachCore", bbLogged);
            }

            CaptureSatellite(background, materialsBin, SkewerID);
            CaptureSatellite(background, materialsBin, TransferID);

            sBackground.VisibilityChange += OnVisibilityChange;
            sBin.VisibilityChange += OnVisibilityChange;
            sBin.EffectFinished += OnEffectFinished;
            sScreen = UIManager.GetUITopWindow();
            if (sScreen != null) sScreen.AreaChange += OnScreenAreaChange;

            sWatchCorrections = 0;
            ScheduleWatch(++sWatchToken);
            Apply(false);
        }

        // True when this is the panel already captured and reduced (same native window).
        private static bool IsSameScaledPanel(WindowBase background)
        {
            if (sBackground == null || sBackground.Disposed || sRoot == null) return false;
            if (sFactor == 1f) return false;
            return background.Equals(sBackground);
        }

        // True when this exact panel is already captured and no reduction is needed.
        private static bool IsSameUnscaledPanel(WindowBase background, WindowBase materialsBin)
        {
            if (sBackground == null || sBackground.Disposed || sRoot == null) return false;
            if (sBin == null || sBin.Disposed) return false;
            if (sFactor != 1f || sWasScaled) return false;
            return background.Equals(sBackground) && materialsBin.Equals(sBin);
        }

        private static void Detach()
        {
            sVerifyToken++;
            sWatchToken++;
            if (sBackground != null && !sBackground.Disposed)
                sBackground.VisibilityChange -= OnVisibilityChange;
            if (sScreen != null && !sScreen.Disposed)
                sScreen.AreaChange -= OnScreenAreaChange;
            if (sBin != null && !sBin.Disposed)
            {
                sBin.VisibilityChange -= OnVisibilityChange;
                sBin.EffectFinished -= OnEffectFinished;
            }
            foreach (GridState grid in sGrids)
                if (!grid.Grid.Disposed) grid.Grid.ItemRowsChanged -= OnGridRowsChanged;
            sGrids.Clear();
            foreach (Satellite s in sSatellites)
            {
                if (s.Window != null && !s.Window.Disposed)
                {
                    s.Window.VisibilityChange -= OnVisibilityChange;
                    s.Window.EffectFinished -= OnEffectFinished;
                }
            }
            sSatellites.Clear();
            sWasScaled = false;
            sBackground = null; sScreen = null; sBin = null; sRoot = null;
            sFactor = 1f; sScreenWidth = sScreenHeight = -1f;
        }

        private static void OnVisibilityChange(WindowBase sender, UIEventArgs args) { Apply(true); }
        private static void OnScreenAreaChange(WindowBase sender, UIAreaChangeEventArgs args) { Apply(true); }
        private static void OnEffectFinished(WindowBase sender, UIHandledEventArgs args) { Apply(true); }

        private static void OnGridRowsChanged()
        {
            if (sApplying || sFactor == 1f) return;
            sApplying = true;
            try
            {
                foreach (GridState grid in sGrids) grid.ApplyItems(sFactor);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.OnGridRowsChanged", bbLogged);
            }
            finally
            {
                sApplying = false;
            }
        }

        private static Node Capture(WindowBase window)
        {
            Node node = new Node(window);
            if (window.ID == ColorStripID) node.KeepArea = true;
            ItemGrid itemGrid = window as ItemGrid;
            if (itemGrid != null)
            {
                node.Grid = new GridState(itemGrid);
                sGrids.Add(node.Grid);
                itemGrid.ItemRowsChanged += OnGridRowsChanged;
                // The grid lays out its own cells and scrollbars.
                return node;
            }
            for (uint i = 0; ; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null) break;
                node.Children.Add(Capture(child));
            }
            return node;
        }

        // ------------------------------------------------------------
        // APPLY
        // ------------------------------------------------------------

        private static void Apply(bool force)
        {
            try
            {
                if (ApplyCore(force)) ScheduleVerify(++sVerifyToken, 0);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.Apply", bbLogged);
            }
        }

        // Returns true when something was applied.
        private static bool ApplyCore(bool force)
        {
            if (sApplying || sBackground == null || sBackground.Disposed || sRoot == null) return false;
            Rect screen = UIManager.ScreenArea;
            if (screen.Width <= 0f || screen.Height <= 0f) return false;
            if (!force && screen.Width == sScreenWidth && screen.Height == sScreenHeight) return false;

            bool applied = false;
            sApplying = true;
            try
            {
                Rect orig = sRoot.Area;
                float next = CalculateFactor(screen.Width, screen.Height, sLoadedScale,
                    orig.Width, orig.Height, sDockTop);
                // Full HD: strict no-op as long as nothing was scaled before.
                if (next != 1f || sFactor != 1f)
                {
                    sFactor = next;

                    // Placement in the holder's coordinates (the holder is never touched).
                    float newRight = orig.BottomRight.x;
                    float newLeft = newRight - orig.Width * next;
                    float newTop = orig.TopLeft.y + sDockTop * (next - 1f);
                    float newBottom = newTop + orig.Height * next;

                    WindowBase holder = sBackground.Parent;
                    float holderTopScreen = 0f;
                    if (holder != null) holderTopScreen = holder.WindowToScreen(new Vector2(0f, 0f)).y;
                    float restLeft = screen.BottomRight.x - sDockRight * next - orig.Width * next;

                    // Keep the panel inside the screen.
                    float dx = 0f, dy = 0f;
                    if (next != 1f)
                    {
                        float topAbs = holderTopScreen + newTop;
                        float bottomAbs = topAbs + orig.Height * next;
                        if (topAbs < screen.TopLeft.y + Margin)
                            dy = screen.TopLeft.y + Margin - topAbs;
                        else if (bottomAbs > screen.BottomRight.y - Margin)
                            dy = screen.BottomRight.y - Margin - bottomAbs;

                        float rightAbs = restLeft + orig.Width * next;
                        if (restLeft < screen.TopLeft.x + Margin)
                            dx = screen.TopLeft.x + Margin - restLeft;
                        else if (rightAbs > screen.BottomRight.x)
                            dx = screen.BottomRight.x - rightAbs;
                    }

                    Rect panelArea = new Rect(newLeft + dx, newTop + dy, newRight + dx, newBottom + dy);
                    if (next != 1f) panelArea = SnapOnScreen(holder, panelArea);
                    sBackground.Area = panelArea;
                    sRoot.ApplyInner(next);
                    foreach (GridState grid in sGrids) grid.ApplyItems(next);
                    sExpectedRoot = sBackground.Area;

                    ApplySatellites(next, newLeft + dx - orig.TopLeft.x, newTop + dy - orig.TopLeft.y);
                    // (Placed on screen by the checks that follow: the game may lay the panel
                    // out only at its next frame, and a window read now could be where it was.)
                    if (next != 1f) sWasScaled = true;
                    applied = true;
                }
                sScreenWidth = screen.Width;
                sScreenHeight = screen.Height;
            }
            finally
            {
                sApplying = false;
            }
            return applied;
        }

        // ------------------------------------------------------------
        // WINDOWS OUTSIDE THE PANEL
        // ------------------------------------------------------------

        private static WindowBase FindAbove(WindowBase start, uint id)
        {
            WindowBase p = start.Parent;
            for (int i = 0; p != null && i < 6; i++)
            {
                WindowBase found = p.GetChildByID(id, true);
                if (found != null && !found.Disposed) return found;
                p = p.Parent;
            }
            return null;
        }

        private static void CaptureSatellite(WindowBase background, WindowBase bin, uint id)
        {
            try
            {
                WindowBase window = FindAbove(bin, id);
                if (window == null || window.Disposed || window.Parent == null) return;
                if (object.ReferenceEquals(window, background)) return;

                Satellite s = new Satellite();
                s.Window = window;
                s.Root = Capture(window);
                s.Expected = window.Area;

                // Its layout area: from the window when it agrees with one of the layout files.
                Rect have = window.Area;
                Rect design = SatelliteDesign(SatTops[0]);
                foreach (float top in SatTops)
                {
                    Rect known = SatelliteDesign(top);
                    if (Math.Abs(have.TopLeft.x - known.TopLeft.x) <= 2f &&
                        Math.Abs(have.TopLeft.y - known.TopLeft.y) <= 2f &&
                        Math.Abs(have.Width - known.Width) <= 2f &&
                        Math.Abs(have.Height - known.Height) <= 2f)
                    {
                        design = have;
                        break;
                    }
                }
                s.Design = design;
                s.OffX = SkewerOffsetX * sLoadedScale;
                s.OffY = design.TopLeft.y - sDockTop;

                window.VisibilityChange += OnVisibilityChange;
                window.EffectFinished += OnEffectFinished;
                sSatellites.Add(s);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.CaptureSatellite", bbLogged);
            }
        }

        private static Rect SatelliteDesign(float top)
        {
            return new Rect(SatLeft * sLoadedScale, top * sLoadedScale,
                SatRight * sLoadedScale, (top + SatHeight) * sLoadedScale);
        }

        // panelMoveX/Y: how far the panel moved from its own place, in pixels.
        private static void ApplySatellites(float factor, float panelMoveX, float panelMoveY)
        {
            if (sBackground == null || sBackground.Disposed) return;
            foreach (Satellite s in sSatellites)
            {
                try
                {
                    if (s.Window == null || s.Window.Disposed) continue;
                    Rect d = s.Design;
                    if (factor == 1f)
                    {
                        s.Window.Area = d;
                    }
                    else
                    {
                        float x = d.TopLeft.x + panelMoveX + s.OffX * (factor - 1f);
                        float y = d.TopLeft.y + panelMoveY + s.OffY * (factor - 1f);
                        s.Window.Area = SnapOnScreen(s.Window.Parent, new Rect(x, y, x + d.Width * factor, y + d.Height * factor));
                    }
                    s.Root.ApplyInner(factor);
                    s.Expected = s.Window.Area;
                }
                catch (System.Exception bbLogged)
                {
                    BetterBuildLog.Quiet("BetterCASTAutoScale.ApplySatellites", bbLogged);
                }
            }
        }

        // ------------------------------------------------------------
        // LIGHT WATCH (while the panel exists)
        // ------------------------------------------------------------

        private static void ScheduleWatch(int token)
        {
            ScheduleWatch(token, sWatchCorrections > 6 ? WatchDelaySlow : WatchDelay);
        }

        private static void ScheduleWatch(int token, float delay)
        {
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(
                    delegate
                    {
                        try { RunWatch(token); }
                        catch (System.Exception bbLogged) { BetterBuildLog.Quiet("BetterCASTAutoScale.ScheduleWatch#1", bbLogged); }
                    },
                    StopWatch.TickStyles.Milliseconds,
                    delay));
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.ScheduleWatch#2", bbLogged);
            }
        }

        // True while the CASt panel is closed (hidden but still loaded).
        private static bool PanelHidden()
        {
            try
            {
                if (sBin != null && !sBin.Disposed && !sBin.Visible) return true;
                return sBackground != null && !sBackground.Disposed && !sBackground.Visible;
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.PanelHidden", bbLogged);

                return false;
            }
        }

        // The pattern cells of the reduced panel: a cell the game filled or changed since the
        // last pass is scaled (its rows announced or not).
        private static void RefreshGrids()
        {
            if (sApplying) return;
            sApplying = true;
            try
            {
                foreach (GridState grid in sGrids) grid.ApplyItems(sFactor, true);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.RefreshGrids", bbLogged);
            }
            finally
            {
                sApplying = false;
            }
        }

        // The windows right inside the reduced panel put back where they stood on screen
        // (see the top of this file). True when one was moved.
        private static bool AlignToScreen()
        {
            if (sRoot == null || sBackground == null || sBackground.Disposed) return false;
            try
            {
                return sRoot.AlignChildren(sBackground, sFactor);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.AlignToScreen", bbLogged);
                return false;
            }
        }

        private static bool HasMismatch()
        {
            int bad = sRoot.CountMismatches(sFactor, true, sExpectedRoot);
            foreach (Satellite s in sSatellites)
                if (!s.Window.Disposed)
                    bad += s.Root.CountMismatches(sFactor, true, s.Expected);
            return bad > 0;
        }

        private static void RunWatch(int token)
        {
            // Stops by itself when the panel is gone or replaced.
            if (token != sWatchToken || sBackground == null || sRoot == null)
                return;
            if (sBackground.Disposed)
            {
                // The CASt layout was unloaded: release the captured window
                // tree and the screen handler instead of keeping them.
                Detach();
                return;
            }

            // CASt closed: nothing to check. Showing it again re-applies
            // everything (OnVisibilityChange), so only keep a slow heartbeat
            // instead of walking the whole panel every 400 ms.
            if (PanelHidden())
            {
                sWatchCorrections = 0;
                ScheduleWatch(token, WatchDelaySlow);
                return;
            }

            bool corrected = false;
            if (!sApplying)
            {
                Rect screen = UIManager.ScreenArea;
                if (screen.Width > 0f && screen.Height > 0f)
                {
                    if (screen.Width != sScreenWidth || screen.Height != sScreenHeight)
                    {
                        // New resolution: scale again from the original sizes.
                        Apply(true);
                        corrected = true;
                    }
                    else if ((sFactor != 1f || sWasScaled) && HasMismatch())
                    {
                        // The game moved something: put it back.
                        ApplyCore(true);
                        corrected = true;
                    }
                    else if (sFactor != 1f || sWasScaled)
                    {
                        corrected = AlignToScreen();
                        if (sFactor != 1f) RefreshGrids();
                    }
                }
            }
            sWatchCorrections = corrected ? sWatchCorrections + 1 : 0;
            ScheduleWatch(token);
        }

        // ------------------------------------------------------------
        // CHECKS AFTER A CHANGE
        // ------------------------------------------------------------

        private static void ScheduleVerify(int token, int step)
        {
            if (step >= VerifyDelays.Length) return;
            try
            {
                Simulator.AddObject(new OneShotFunctionTask(
                    delegate
                    {
                        try { RunVerify(token, step); }
                        catch (System.Exception bbLogged) { BetterBuildLog.Quiet("BetterCASTAutoScale.ScheduleVerify#1", bbLogged); }
                    },
                    StopWatch.TickStyles.Milliseconds,
                    VerifyDelays[step]));
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.ScheduleVerify#2", bbLogged);
            }
        }

        private static void RunVerify(int token, int step)
        {
            if (token != sVerifyToken || sBackground == null || sBackground.Disposed || sRoot == null)
                return;
            if (sFactor != 1f && HasMismatch()) ApplyCore(true);
            else if (sFactor != 1f || sWasScaled) AlignToScreen();
            ScheduleVerify(token, step + 1);
        }

        private static Rect Scale(Rect r, float factor)
        {
            return new Rect(r.TopLeft.x * factor, r.TopLeft.y * factor,
                r.BottomRight.x * factor, r.BottomRight.y * factor);
        }

        // Whole pixels on a reduced panel. A text drawn between two pixels has its letters out
        // of line (seen in game under Tiny UI Fix: "Créer un style", "TEXTURE"): every area
        // the reduction gives is rounded, the panel and the pattern column on the screen
        // itself, so that each window inside them starts on a pixel too.
        private static float Round(float v)
        {
            return (float)Math.Floor(v + 0.5f);
        }

        private static Rect Snap(Rect r)
        {
            return new Rect(Round(r.TopLeft.x), Round(r.TopLeft.y), Round(r.BottomRight.x), Round(r.BottomRight.y));
        }

        // An area in its parent's coordinates, put on whole pixels of the screen.
        private static Rect SnapOnScreen(WindowBase parent, Rect r)
        {
            float px = 0f, py = 0f;
            if (parent != null && !parent.Disposed)
            {
                Vector2 o = parent.WindowToScreen(new Vector2(0f, 0f));
                px = o.x; py = o.y;
            }
            return new Rect(Round(px + r.TopLeft.x) - px, Round(py + r.TopLeft.y) - py,
                Round(px + r.BottomRight.x) - px, Round(py + r.BottomRight.y) - py);
        }

        private static bool Near(Rect a, Rect b)
        {
            return Math.Abs(a.TopLeft.x - b.TopLeft.x) <= Tolerance &&
                Math.Abs(a.TopLeft.y - b.TopLeft.y) <= Tolerance &&
                Math.Abs(a.BottomRight.x - b.BottomRight.x) <= Tolerance &&
                Math.Abs(a.BottomRight.y - b.BottomRight.y) <= Tolerance;
        }

        // ------------------------------------------------------------
        // PICTURES OF A WINDOW
        // ------------------------------------------------------------

        // One picture of a window, with what it held before any scale.
        private sealed class DrawState
        {
            internal DrawableBase Base;
            internal StdDrawable Std;
            internal ImageDrawable Image;
            internal IconDrawable Icon;
            internal StdDrawable.ScalingType StdType;
            internal UIHitMask StdMask;
            internal bool OnButton;
            // The window of the picture: the Create-a-Style panel and the buttons' outlines
            // keep their stretched centre like a button (BetterBuildCastTheme.KeepsCenter).
            internal WindowBase Owner;
            internal Vector2 StdAmount;
            internal float OriginalScale;
            internal bool FixedSize;

            // True when this picture keeps its stretched-centre drawing on a reduced panel.
            internal bool KeepsCenterStretch(float factor, float width, float height)
            {
                return (OnButton || BetterBuildCastTheme.KeepsCenter(Owner)) &&
                    StdType == StdDrawable.ScalingType.StretchCenter &&
                    factor >= CenterStretchMinFactor &&
                    Math.Min(width, height) >= CenterStretchMinSize;
            }

            internal void Apply(float factor, float width, float height)
            {
                if (Std != null)
                {
                    // The picture fills the window exactly like its hit area, except for
                    // the buttons above, which keep their corners and shadow as designed.
                    bool keeps = factor == 1f || KeepsCenterStretch(factor, width, height);
                    Std.ScaleType = keeps ? StdType : StdDrawable.ScalingType.StretchImage;
                    // The corners of a stretched-centre button have a fixed size: they follow the
                    // factor, so the reduced button is the full-size one, smaller.
                    if ((OnButton || BetterBuildCastTheme.KeepsCenter(Owner)) && StdType == StdDrawable.ScalingType.StretchCenter)
                    {
                        Std.ScaleAmount = keeps && factor != 1f
                            ? new Vector2(StdAmount.x * factor, StdAmount.y * factor)
                            : StdAmount;
                    }
                    // A bitmap hit mask does not follow a resized picture: use the rectangle.
                    Std.HitMask = factor == 1f ? StdMask : null;
                }
                else if (Image != null)
                {
                    // Without a fixed size the picture already follows the window.
                    if (FixedSize) Image.Scale = OriginalScale * factor;
                }
                else if (Icon != null)
                {
                    if (FixedSize) Icon.Scale = OriginalScale * factor;
                }
            }
        }

        private static readonly Dictionary<Type, PropertyInfo> sDrawableProperties =
            new Dictionary<Type, PropertyInfo>();

        private static DrawableBase ReadDrawable(WindowBase window)
        {
            try
            {
                // One reflection lookup per window type instead of one per window.
                Type type = window.GetType();
                PropertyInfo prop;
                if (!sDrawableProperties.TryGetValue(type, out prop))
                {
                    prop = type.GetProperty("Drawable", BindingFlags.Public | BindingFlags.Instance);
                    sDrawableProperties[type] = prop;
                }
                return prop == null ? null : prop.GetValue(window, null) as DrawableBase;
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.ReadDrawable", bbLogged);

                return null;
            }
        }

        // Every picture found behind a drawable (an icon button holds several).
        private static void CollectDrawables(DrawableBase drawable, List<DrawState> list, int depth)
        {
            if (drawable == null || depth > 3) return;
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Base != null && list[i].Base.Equals(drawable)) return;
                }

                StdDrawable std = drawable as StdDrawable;
                if (std != null)
                {
                    DrawState state = new DrawState();
                    state.Base = drawable;
                    state.Std = std;
                    state.StdType = std.ScaleType;
                    state.StdMask = std.HitMask;
                    state.StdAmount = std.ScaleAmount;
                    list.Add(state);
                    return;
                }

                ImageDrawable image = drawable as ImageDrawable;
                if (image != null)
                {
                    DrawState state = new DrawState();
                    state.Base = drawable;
                    state.Image = image;
                    state.OriginalScale = image.Scale;
                    state.FixedSize = image.FixedWidth || image.FixedHeight;
                    list.Add(state);
                    return;
                }

                IconDrawable icon = drawable as IconDrawable;
                if (icon != null)
                {
                    DrawState state = new DrawState();
                    state.Base = drawable;
                    state.Icon = icon;
                    state.OriginalScale = icon.Scale;
                    state.FixedSize = icon.FixedWidth || icon.FixedHeight;
                    list.Add(state);
                    return;
                }

                MultiDrawable multi = drawable as MultiDrawable;
                if (multi != null)
                {
                    for (uint i = 0; i < 8; i++)
                    {
                        DrawableBase inner = null;
                        try
                        {
                            inner = multi[i];
                        }
                        catch (System.Exception bbLogged)
                        {
                            BetterBuildLog.Quiet("BetterCASTAutoScale.CollectDrawables#1", bbLogged);

                            break;
                        }
                        // An icon alone has no first picture: the icon comes second.
                        if (inner == null)
                        {
                            if (i >= 2) break;
                            continue;
                        }
                        CollectDrawables(inner, list, depth + 1);
                    }
                }
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("BetterCASTAutoScale.CollectDrawables#2", bbLogged);
            }
        }

        // ------------------------------------------------------------
        // WINDOW TREE
        // ------------------------------------------------------------

        private sealed class Node
        {
            internal readonly WindowBase Window;
            internal readonly Rect Area;
            internal readonly List<Node> Children = new List<Node>();
            internal GridState Grid;
            private readonly List<DrawState> Drawables = new List<DrawState>();
            private readonly Rect TextBorder;
            private readonly bool IsButton;
            private DrawableBase mDrawable;

            // A window the game places itself while the panel is open (wheel selector):
            // it follows the scale from where it is, never from its first area.
            private readonly bool Dynamic;
            private float mLastFactor = 1f;

            // Its area is someone else's (the colour strip): only its pictures are scaled.
            internal bool KeepArea;

            // A window right inside the panel: where it stood on screen from the panel's
            // corner before any reduction, and how far it was moved to stand there again
            // at the factor it was moved for.
            private bool HasOffset;
            private float OffsetX, OffsetY;
            private float ShiftX, ShiftY;
            private float ShiftFactor = -1f;

            internal Node(WindowBase window)
            {
                Window = window;
                Area = window.Area;
                Dynamic = window.ID == WheelSelectorID;
                mDrawable = ReadDrawable(window);
                CollectDrawables(mDrawable, Drawables, 0);
                // (A drop-down list's frame is a button's: stretched as one picture on a reduced
                // panel, its rounded ends turned into an oval, seen in game under Tiny UI Fix.)
                bool isButton = window is Button || window is ComboBox;
                if (!isButton)
                {
                    string typeName = window.GetType().Name;
                    isButton = typeName != null && (typeName.IndexOf("Button") >= 0 || typeName.IndexOf("Combo") >= 0);
                }
                IsButton = isButton;
                foreach (DrawState drawable in Drawables)
                {
                    drawable.OnButton = isButton;
                    drawable.Owner = window;
                }
                Text text = window as Text;
                if (text != null) TextBorder = text.TextBorder;
            }

            // A picture the game gave the window since it was taken (a pattern's thumbnail
            // loaded late): taken again, at its own size, so that it is scaled too.
            internal void RefreshDrawables()
            {
                if (Window.Disposed) return;
                DrawableBase now = ReadDrawable(Window);
                if (now != null && (mDrawable == null || !now.Equals(mDrawable)))
                {
                    mDrawable = now;
                    Drawables.Clear();
                    CollectDrawables(now, Drawables, 0);
                    foreach (DrawState drawable in Drawables)
                    {
                        drawable.OnButton = IsButton;
                        drawable.Owner = Window;
                    }
                }
                foreach (Node child in Children) child.RefreshDrawables();
            }

            internal void Apply(float factor)
            {
                if (Window.Disposed) return;
                if (Dynamic)
                {
                    float ratio = factor / mLastFactor;
                    if (ratio != 1f) Window.Area = Scale(Window.Area, ratio);
                    mLastFactor = factor;
                }
                else if (!KeepArea)
                {
                    Window.Area = Wanted(factor);
                }
                ApplyInner(factor);
            }

            private Rect Wanted(float factor)
            {
                Rect r = Scale(Area, factor);
                if (factor != 1f) r = Snap(r);
                if (ShiftFactor != factor) return r;
                return new Rect(r.TopLeft.x + ShiftX, r.TopLeft.y + ShiftY,
                    r.BottomRight.x + ShiftX, r.BottomRight.y + ShiftY);
            }

            // Where each window right inside the panel stands, from the panel's corner on
            // screen. Read once, when the panel is taken, before any reduction.
            internal void MeasureOffsets(WindowBase panel)
            {
                Rect size = panel.Area;
                if (size.Width <= 0f || size.Height <= 0f) return;
                Vector2 corner = panel.WindowToScreen(new Vector2(0f, 0f));
                foreach (Node child in Children)
                {
                    if (child.Window.Disposed) continue;
                    Vector2 at = child.Window.WindowToScreen(new Vector2(0f, 0f));
                    float x = at.x - corner.x, y = at.y - corner.y;
                    // A place read far outside the panel is not trusted: the window is left
                    // to its area alone.
                    if (x < -size.Width || x > 2f * size.Width || y < -size.Height || y > 2f * size.Height) continue;
                    child.OffsetX = x;
                    child.OffsetY = y;
                    child.HasOffset = true;
                }
            }

            // Puts each window right inside the panel back where it stood on screen, scaled
            // with the panel. True when one was moved.
            internal bool AlignChildren(WindowBase panel, float factor)
            {
                bool moved = false;
                Vector2 corner = panel.WindowToScreen(new Vector2(0f, 0f));
                foreach (Node child in Children)
                {
                    if (!child.HasOffset || child.Dynamic || child.KeepArea || child.Window.Disposed
                        || child.Window.ID == ColorDragID) continue;
                    Vector2 want = new Vector2(corner.x + child.OffsetX * factor, corner.y + child.OffsetY * factor);
                    Vector2 now = child.Window.WindowToScreen(new Vector2(0f, 0f));
                    if (Math.Abs(want.x - now.x) <= ScreenTolerance && Math.Abs(want.y - now.y) <= ScreenTolerance) continue;
                    Vector2 a = panel.ScreenToWindow(want);
                    Vector2 b = panel.ScreenToWindow(now);
                    float dx = a.x - b.x, dy = a.y - b.y;
                    // Whole pixels (see Snap): a move of less than half a pixel is none.
                    if (factor != 1f)
                    {
                        dx = Round(dx); dy = Round(dy);
                        if (dx == 0f && dy == 0f) continue;
                    }
                    // Never a jump of more than half the panel: something else is wrong then,
                    // and the window is left where its area puts it.
                    Rect size = panel.Area;
                    if (Math.Abs(dx) > size.Width * 0.5f || Math.Abs(dy) > size.Height * 0.5f) continue;
                    if (child.ShiftFactor != factor)
                    {
                        child.ShiftX = child.ShiftY = 0f;
                        child.ShiftFactor = factor;
                    }
                    child.ShiftX += dx;
                    child.ShiftY += dy;
                    Rect r = child.Window.Area;
                    child.Window.Area = new Rect(r.TopLeft.x + dx, r.TopLeft.y + dy, r.BottomRight.x + dx, r.BottomRight.y + dy);
                    moved = true;
                }
                return moved;
            }

            // Everything except the window's own area.
            internal void ApplyInner(float factor)
            {
                if (Window.Disposed) return;
                Rect now = Window.Area;
                foreach (DrawState drawable in Drawables) drawable.Apply(factor, now.Width, now.Height);
                Text text = Window as Text;
                if (text != null) text.TextBorder = factor == 1f ? TextBorder : Snap(Scale(TextBorder, factor));
                if (Grid != null) Grid.Apply(factor);
                foreach (Node child in Children) child.Apply(factor);
            }

            // Number of windows whose area is not the one we gave them.
            internal int CountMismatches(float factor, bool isRoot, Rect rootExpected)
            {
                // The colour being dragged is moved by the game itself.
                if (Window.Disposed || Window.ID == ColorDragID) return 0;
                int bad = 0;
                Rect want = isRoot ? rootExpected : Wanted(factor);
                if (!Dynamic && !KeepArea && !Near(want, Window.Area)) bad++;
                foreach (Node child in Children)
                    bad += child.CountMismatches(factor, false, rootExpected);
                return bad;
            }
        }

        private sealed class GridState
        {
            internal readonly ItemGrid Grid;
            private readonly Vector2 CellArea;
            private readonly Rect CellPadding, Padding, ClipGutter;
            private readonly bool Stretch;
            private readonly Dictionary<WindowBase, Node> Items = new Dictionary<WindowBase, Node>();

            internal GridState(ItemGrid grid)
            {
                Grid = grid;
                CellArea = grid.CellArea;
                CellPadding = grid.CellPadding;
                Padding = grid.GridPadding;
                ClipGutter = grid.GridClipGutter;
                Stretch = grid.StretchCellWindows;
            }

            internal void Apply(float factor)
            {
                if (Grid.Disposed) return;
                Grid.CellPadding = factor == 1f ? CellPadding : Snap(Scale(CellPadding, factor));
                Grid.GridPadding = factor == 1f ? Padding : Snap(Scale(Padding, factor));
                Grid.GridClipGutter = factor == 1f ? ClipGutter : Snap(Scale(ClipGutter, factor));
                // Whole-pixel cells, so no column or row is lost.
                Grid.CellArea = factor == 1f ? CellArea :
                    new Vector2(Math.Max(1f, (float)Math.Floor(CellArea.x * factor)),
                        Math.Max(1f, (float)Math.Floor(CellArea.y * factor)));
                Grid.StretchCellWindows = factor == 1f ? Stretch : true;
            }

            internal void ApplyItems(float factor)
            {
                ApplyItems(factor, false);
            }

            // refresh: the light watch's pass, which also takes again the pictures the game
            // changed in a cell already scaled.
            internal void ApplyItems(float factor, bool refresh)
            {
                if (Grid.Disposed) return;
                List<WindowBase> dead = new List<WindowBase>();
                foreach (WindowBase item in Items.Keys) if (item.Disposed) dead.Add(item);
                foreach (WindowBase item in dead) Items.Remove(item);
                foreach (ItemGridCellItem cell in Grid.Items)
                {
                    if (cell.mWin == null || cell.mWin.Disposed) continue;
                    Node node;
                    if (!Items.TryGetValue(cell.mWin, out node))
                    {
                        node = Capture(cell.mWin);
                        Items.Add(cell.mWin, node);
                    }
                    else if (refresh)
                    {
                        node.RefreshDrawables();
                    }
                    // The grid places each cell: scale only what is inside.
                    foreach (Node child in node.Children) child.Apply(factor);
                }
            }
        }
    }
}