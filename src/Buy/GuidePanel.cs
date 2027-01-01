// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build's guides: small panels over the catalog's toolbar that show, drawn, what
     * is used and what it does.
     *
     * - the keys guide (GuideTables.Keys): every key of Better Build. A right click on the
     *   placement shortcuts' button opens and closes it;
     * - the handles guide (GuideTables.Gizmo): the handles and the round buttons of the
     *   manipulation mode. A right click on that mode's button opens and closes it.
     * Each button's tooltip says so. One guide is shown at a time, always at the same
     * place: from the left side of the toolbar's first button to the right end of the
     * search box. Its cross closes it, as do a click in the scene and leaving Buy or Build
     * mode.
     *
     * A guide is drawn like the search box (the game's text field, the interface mod's if
     * there is one). A row shows at the left what is used (keys drawn like the toolbar's
     * buttons, a handle, a round button) and at the right what it does, in two short lines
     * (layouts BetterBuildKeysGuide and BetterBuildGizmoGuide, tools/make_guide_layouts.py,
     * which also writes GuideTables: the texts and the windows to colour). The texts are in
     * the game's language; texts, white pictures and keys take the interface theme's
     * colours and field.
     */
    internal static class GuidePanel
    {
        private static GuideTable sOpen;
        private static WindowBase sAnchor;

        internal static bool IsOpen(GuideTable guide)
        {
            return guide != null && object.ReferenceEquals(sOpen, guide) && guide.Root != null && !guide.Root.Disposed;
        }

        // Opens a guide over the toolbar of a button, or closes it if it is open. Another
        // guide that is open is closed.
        internal static void Toggle(GuideTable guide, WindowBase anchor)
        {
            if (guide == null)
            {
                return;
            }

            if (IsOpen(guide))
            {
                Close();
                return;
            }

            Close();

            if (anchor == null)
            {
                return;
            }

            try
            {
                Window top = UIManager.GetUITopWindow();

                if (top == null)
                {
                    return;
                }

                if (guide.Root == null || guide.Root.Disposed)
                {
                    guide.Loaded = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(guide.Layout, 0U));
                    guide.Root = guide.Loaded != null ? guide.Loaded.GetWindowByExportID(1) : null;

                    if (guide.Root == null)
                    {
                        return;
                    }

                    guide.Root.Visible = false;
                    top.AddChild(guide.Root);

                    // The keys: the same field as the search box's (the panel: below).
                    foreach (uint id in guide.Keys)
                    {
                        BetterBuildPictures.Frame(guide.Root.GetChildByID(id, true) as Window);
                    }
                }

                Fill(guide);
                Dress(guide);

                Button close = guide.Root.GetChildByID(guide.CloseID, true) as Button;

                if (close != null)
                {
                    close.Enabled = true;
                    close.Click -= OnClose;
                    close.Click += OnClose;
                }

                // Over the toolbar, from the left side of its first button (the shortcuts'),
                // whichever button asked: the guides are all shown at the same place.
                WindowBase bar = anchor.Parent;
                WindowBase first = bar != null ? bar.GetChildByID(PlacementShortcuts.ButtonID, false) : null;

                if (!BetterBuildPanels.PlaceOver(guide.Root, first != null && first.Visible ? first : anchor, false))
                {
                    return;
                }

                sAnchor = anchor;
                sOpen = guide;
                guide.Root.Visible = true;
                guide.Root.MoveToFront();
                guide.Root.Tick -= OnTick;
                guide.Root.Tick += OnTick;
                Audio.StartSound("ui_secondary_button");
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("GuidePanel.Toggle", exception);
                Close();
            }
        }

        // The texts, in the game's language, and the theme's colours.
        private static void Fill(GuideTable guide)
        {
            for (int i = 0; i < guide.TextIds.Length; i++)
            {
                Text text = guide.Root.GetChildByID(guide.TextIds[i], true) as Text;

                if (text == null)
                {
                    continue;
                }

                string caption = guide.TextCaptions[i];

                text.Caption = caption.StartsWith("@")
                    ? Localization.LocalizeString(guide.Strings + caption.Substring(1), new object[0])
                    : caption;

                if (guide.TextTitles[i])
                {
                    BetterBuildPanels.Title(text);
                }
                else
                {
                    BetterBuildPanels.Ink(text);
                }
            }

            foreach (uint id in guide.Tinted)
            {
                BetterBuildPanels.Tint(guide.Root.GetChildByID(id, true));
            }
        }

        // The panel in the look of the game's tooltip panel, as the interface mod draws it,
        // its texts, icons and lines in that panel's text colour (the keys keep the
        // field and their texts their colour); else the search box's field.
        private static void Dress(GuideTable guide)
        {
            List<WindowBase> texts = new List<WindowBase>();
            foreach (uint id in guide.TextIds)
            {
                WindowBase text = guide.Root.GetChildByID(id, true);
                if (text != null && (text.Parent == null || Array.IndexOf(guide.Keys, text.Parent.ID) < 0))
                {
                    texts.Add(text);
                }
            }
            List<WindowBase> marks = new List<WindowBase>();
            foreach (uint id in guide.Tinted)
            {
                WindowBase mark = guide.Root.GetChildByID(id, true);
                if (mark != null)
                {
                    marks.Add(mark);
                }
            }
            Window panel = guide.Root.GetChildByID(guide.PanelID, true) as Window;
            if (!BetterBuildPanels.MenuLook(panel, new Button[0], texts.ToArray(), marks.ToArray()))
            {
                BetterBuildPictures.Frame(panel);
            }
        }

        internal static void Close()
        {
            GuideTable guide = sOpen;
            sOpen = null;
            sAnchor = null;

            try
            {
                if (guide != null && guide.Root != null && !guide.Root.Disposed)
                {
                    guide.Root.Tick -= OnTick;
                    guide.Root.Visible = false;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("GuidePanel.Close", exception);
            }
        }

        // A right click on a toolbar button: its guide (as the game's own right click on a
        // Sim's portrait: the button's MouseDown with the right key). True if it was one.
        internal static bool OnButtonMouseDown(GuideTable guide, WindowBase sender, UIMouseEventArgs eventArgs)
        {
            if (eventArgs == null || eventArgs.MouseKey != MouseKeys.kMouseRight)
            {
                return false;
            }

            eventArgs.Handled = true;
            Toggle(guide, sender);
            return true;
        }

        // A click in the scene closes it (FreePlacementLock's mouse handler).
        internal static void OnSceneMouse(UIMouseEventArgs args)
        {
            if (sOpen != null && args != null && args.Type == 6U)
            {
                Close();
            }
        }

        private static void OnClose(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }

            Close();
        }

        // Gone with its button (the mode left, the catalog hidden).
        private static void OnTick(WindowBase sender, UIEventArgs eventArgs)
        {
            try
            {
                if (sOpen != null && (sAnchor == null || sAnchor.Disposed || !sAnchor.Visible))
                {
                    Close();
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("GuidePanel.OnTick", exception);
                Close();
            }
        }
    }
}
