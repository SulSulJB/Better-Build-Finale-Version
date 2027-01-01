// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * The save button's menu: Save, and Save as (a new save under another name), one above
     * the other over the button.
     *
     * One shape: a small panel drawn like the game's text panels (its tooltip's panel, the
     * interface mod's if there is one; else the search box's field) with two flat rows inside it and a fine line between
     * them. A row has no box of its own: a button whose frames are a veil under the mouse
     * and nothing at rest, and inside it a text for its caption and a small picture for its
     * icon (layout BetterBuildSaveMenu, tools/make_save_menu_layout.py). The captions are
     * the game's own texts; text, icon, veil and line take the interface theme's colour.
     * The menu closes when a row is chosen, when the save button is clicked again, on a
     * click in the scene, when Buy or Build mode is left, or by itself after a while. If it
     * cannot be shown, the save button saves as before.
     */
    internal static class SaveMenu
    {
        private const string LayoutName = "BetterBuildSaveMenu";
        private const uint SaveID = 0x0BC50071U;
        private const uint SaveAsID = 0x0BC50072U;
        private const uint PanelID = 0x0BC50073U;
        private const uint SaveTextID = 0x0BC50074U;
        private const uint SaveAsTextID = 0x0BC50075U;
        private const uint SaveIconID = 0x0BC50076U;
        private const uint SaveAsIconID = 0x0BC50077U;
        private const uint RuleID = 0x0BC50078U;

        // Frames the menu stays open without the mouse over it.
        private const int IdleFrames = 360;

        // Loaded once and kept (hidden while closed); loaded again if the game destroyed it.
        private static Layout sLayout;
        private static WindowBase sRoot;
        private static bool sOpen;
        private static WindowBase sAnchor;
        private static Sims3.Gameplay.Function sSave;
        private static Sims3.Gameplay.Function sSaveAs;
        private static int sIdle;

        internal static bool IsOpen
        {
            get { return sOpen && sRoot != null && !sRoot.Disposed; }
        }

        // Opens the menu over a button, or closes it if it is open. False: it could not be
        // shown (the caller saves at once, as before).
        internal static bool Toggle(WindowBase anchor, Sims3.Gameplay.Function save, Sims3.Gameplay.Function saveAs)
        {
            if (IsOpen)
            {
                Close();
                Mark(anchor, false);
                return true;
            }

            // The button is a toggle (the game turned it on or off at the click): it is on
            // while its menu is open, and only then.
            Mark(anchor, false);

            if (anchor == null || save == null || saveAs == null)
            {
                return false;
            }

            try
            {
                Window top = UIManager.GetUITopWindow();

                if (top == null)
                {
                    return false;
                }

                if (sRoot == null || sRoot.Disposed)
                {
                    sLayout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(LayoutName, 0U));
                    sRoot = sLayout != null ? sLayout.GetWindowByExportID(1) : null;

                    if (sRoot == null)
                    {
                        return false;
                    }

                    sRoot.Visible = false;
                    top.AddChild(sRoot);
                }

                Button first = sRoot.GetChildByID(SaveID, true) as Button;
                Button second = sRoot.GetChildByID(SaveAsID, true) as Button;

                if (first == null || second == null)
                {
                    return false;
                }

                Label(first, SaveTextID, SaveIconID,
                    Localization.LocalizeString("Ui/Caption/Options:Save", new object[0]));
                Label(second, SaveAsTextID, SaveAsIconID,
                    Localization.LocalizeString("Ui/Caption/Options:SaveAs", new object[0]));
                BetterBuildPanels.Tint(sRoot.GetChildByID(RuleID, true));

                // Its panel: the game's tooltip panel, its rows the "…" menu's, as the
                // interface mod draws them; else the search box's field.
                Window panel = sRoot.GetChildByID(PanelID, true) as Window;
                if (!BetterBuildPanels.MenuLook(panel, new Button[] { first, second },
                    new WindowBase[] { sRoot.GetChildByID(SaveTextID, true), sRoot.GetChildByID(SaveAsTextID, true) },
                    new WindowBase[] { sRoot.GetChildByID(SaveIconID, true), sRoot.GetChildByID(SaveAsIconID, true),
                        sRoot.GetChildByID(RuleID, true) }))
                {
                    BetterBuildPictures.Frame(panel);
                }
                first.Enabled = true;
                second.Enabled = true;
                first.Click -= OnSave;
                first.Click += OnSave;
                second.Click -= OnSaveAs;
                second.Click += OnSaveAs;

                sAnchor = anchor;
                sSave = save;
                sSaveAs = saveAs;
                sIdle = 0;

                // Over the button, its right side in line with the button's, kept on screen.
                if (!BetterBuildPanels.PlaceOver(sRoot, anchor, true))
                {
                    return false;
                }

                sRoot.Visible = true;
                sRoot.MoveToFront();
                sRoot.Tick -= OnTick;
                sRoot.Tick += OnTick;
                sOpen = true;
                Mark(anchor, true);
                return true;
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("SaveMenu.Toggle", exception);
                Close();
                return false;
            }
        }

        // A row's caption and icon: its own text and picture, in the theme's colour, as the
        // veil the row gets under the mouse (the row's own shade).
        private static void Label(Button row, uint textId, uint iconId, string caption)
        {
            Text text = row.GetChildByID(textId, true) as Text;

            if (text != null)
            {
                text.Caption = caption;
            }

            BetterBuildPanels.Ink(text);
            BetterBuildPanels.Tint(row.GetChildByID(iconId, true));
            BetterBuildPanels.Tint(row);
        }

        internal static void Close()
        {
            sOpen = false;
            Mark(sAnchor, false);
            sAnchor = null;
            sSave = null;
            sSaveAs = null;

            try
            {
                if (sRoot != null && !sRoot.Disposed)
                {
                    sRoot.Tick -= OnTick;
                    sRoot.Visible = false;
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("SaveMenu.Close", exception);
            }
        }

        // The menu's button shows whether the menu is open (its "on" chip: BetterBuildToolbar).
        private static void Mark(WindowBase anchor, bool open)
        {
            try
            {
                Button button = anchor as Button;
                if (button == null || button.Disposed)
                {
                    return;
                }
                if (button.Selected != open)
                {
                    button.Selected = open;
                }
                BetterBuildToolbar.Refresh(button);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("SaveMenu.Mark", exception);
            }
        }

        // A click in the scene closes it (FreePlacementLock's mouse handler).
        internal static void OnSceneMouse(UIMouseEventArgs args)
        {
            if (sOpen && args != null && args.Type == 6U)
            {
                Close();
            }
        }

        private static void OnSave(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            Choose(sSave, eventArgs);
        }

        private static void OnSaveAs(WindowBase sender, UIButtonClickEventArgs eventArgs)
        {
            Choose(sSaveAs, eventArgs);
        }

        private static void Choose(Sims3.Gameplay.Function action, UIButtonClickEventArgs eventArgs)
        {
            if (eventArgs != null)
            {
                eventArgs.Handled = true;
            }

            Close();

            try
            {
                if (action != null)
                {
                    action();
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error("SaveMenu.Choose", exception);
            }
        }

        // Gone with its button (the mode left), or after a while with the mouse elsewhere.
        private static void OnTick(WindowBase sender, UIEventArgs eventArgs)
        {
            try
            {
                if (!sOpen || sRoot == null)
                {
                    return;
                }

                if (sAnchor == null || sAnchor.Disposed || !sAnchor.Visible)
                {
                    Close();
                    return;
                }

                Vector2 mouse = sRoot.ScreenToWindow(UIManager.GetCursorPosition());
                Rect area = sRoot.Area;
                bool over = mouse.x >= 0f && mouse.y >= 0f && mouse.x <= area.Width && mouse.y <= area.Height;
                sIdle = over ? 0 : sIdle + 1;

                if (sIdle > IdleFrames)
                {
                    Close();
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("SaveMenu.OnTick", exception);
                Close();
            }
        }
    }
}
