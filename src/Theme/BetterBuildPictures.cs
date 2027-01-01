// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - the game's text field, as the interface mod in use has it, on Better Build's
 * own controls drawn as a field (the search boxes, the toolbar buttons' frames, the save
 * button's menu, the guides).
 *
 * The game keeps the pictures of each of its layouts on one sheet per layout, and an
 * interface mod restyles them in its own copies of the layouts: a picture asked from another
 * layout (one of Better Build's) is drawn as the game's own. The field is borrowed from the
 * game's text dialog, loaded once and kept (never shown): it comes as the mod restyled it.
 * Without any mod it is the picture the layouts already name.
 * The same for the game's toggle button of the Filter's menu: its selected picture is the
 * "on" of the toggles; and for that menu's panel, the panel of the save button's menu.
 */
using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildPictures
    {
        // The game's text dialog and the window of its field.
        private const string FieldDialog = "StringInputDialog";
        private const int FieldDialogExport = 0x1000;
        private const uint FieldWindowId = 6U;

        private static Layout sFieldLayout;
        private static WindowBase sFieldDialog;
        private static UIImage sFieldPicture;

        // The game's toggle button of the Filter's menu (a cell of Buy's catalog filters:
        // layout CatalogProductFilterCell, its button 1), loaded once and kept, never shown:
        // its picture when selected is the "on" of Better Build's toggles. (The catalog's tabs
        // are drawn by the game itself, with no picture to borrow.)
        private const string ToggleLayout = "CatalogProductFilterCell";
        private const uint ToggleButtonId = 1U;
        private const int ToggleExport = 0x0B4FC0D1;      // the cell's export (the game's kExportGuid)
        private static bool sToggleLive;                 // read from the Filter's menu's own button
        private static Layout sToggleLayout;
        private static WindowBase sToggleCell;
        private static UIImage sToggleOn;

        // The Filter's menu in Buy (the game's), and its panel (its window with a picture).
        private const uint FilterMenuId = 0x0B4EF550U;

        // A window of Better Build's own drawn as a text field (the search boxes, the save
        // button's menu, the guides): the interface mod's field if there is one.
        internal static void Frame(Window panel)
        {
            try
            {
                Field(panel);
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildPictures.Frame", bbError);
            }
        }

        // The search box drawn with the theme's text field. False: kept as the layout has it.
        private static bool Field(Window box)
        {
            StdDrawable own = box != null ? box.Drawable as StdDrawable : null;
            UIImage picture = own != null ? FieldPicture() : null;
            if (picture == null)
            {
                return false;
            }
            own[DrawableBase.ControlStates.kNormal] = picture;
            box.Invalidate();
            return true;
        }

        // The theme's text field (the field of the game's text dialog, loaded once and kept).
        internal static UIImage FieldPicture()
        {
            if (sFieldPicture != null && sFieldDialog != null && !sFieldDialog.Disposed)
            {
                return sFieldPicture;
            }
            sFieldPicture = null;
            sFieldDialog = null;
            sFieldLayout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(FieldDialog, 0U));
            WindowBase dialog = sFieldLayout != null ? sFieldLayout.GetWindowByExportID(FieldDialogExport) : null;
            Window field = dialog != null ? dialog.GetChildByID(FieldWindowId, true) as Window : null;
            StdDrawable drawable = field != null ? field.Drawable as StdDrawable : null;
            UIImage picture = drawable != null ? drawable[DrawableBase.ControlStates.kNormal] : null;
            if (picture == null)
            {
                // not the dialog expected (a theme with another layout of it): let go
                if (sFieldLayout != null)
                {
                    sFieldLayout.Shutdown();
                }
                sFieldLayout = null;
                return null;
            }
            // The dialog stays loaded, never shown: its picture is kept alive with it.
            dialog.Visible = false;
            sFieldDialog = dialog;
            sFieldPicture = picture;
            return picture;
        }

        // The "on" of a toggle (its chip): the game's toggle button when selected, as the
        // interface mod has it (the Filter's menu). False: none found, the chip is left as it is.
        internal static bool Selected(StdDrawable chip)
        {
            try
            {
                UIImage on = chip != null ? ToggleOn() : null;
                if (on == null)
                {
                    return false;
                }
                // The chip keeps its own slicing (its corners a third of the picture each way),
                // as the game's button has it.
                for (int state = 0; state < 8; state++)
                {
                    chip[(DrawableBase.ControlStates)state] = on;
                }
                return true;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildPictures.Selected", bbError);
                return false;
            }
        }

        // The game's toggle button when selected: read from the Filter's menu's own buttons
        // when it has some (made the first time it opens), else from the menu's cell layout,
        // loaded once and kept in the interface, hidden (a window alone is not drawn: its
        // pictures may not be there).
        private static UIImage ToggleOn()
        {
            bool kept = sToggleOn != null && sToggleCell != null && !sToggleCell.Disposed;
            if (kept && sToggleLive)
            {
                return sToggleOn;
            }
            string why = null;
            try
            {
                Window top = UIManager.GetUITopWindow();
                WindowBase menu = top != null ? top.GetChildByID(FilterMenuId, true) : null;
                Button live = menu != null ? menu.GetChildByID(ToggleButtonId, true) as Button : null;
                UIImage on = live != null ? CheckedPicture(live) : null;
                if (on != null)
                {
                    sToggleCell = live;
                    sToggleOn = on;
                    sToggleLive = true;
                    return on;
                }
                if (kept)
                {
                    return sToggleOn;    // the layout's, until the Filter's menu has its buttons
                }
                sToggleOn = null;
                sToggleCell = null;
                if (sToggleLayout == null)
                {
                    sToggleLayout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(ToggleLayout, 0U));
                }
                if (sToggleLayout == null)
                {
                    why = "not loaded";
                }
                int[] exports = new int[] { ToggleExport, 1, 2, 3, 4 };
                for (int at = 0; at < exports.Length && sToggleLayout != null && on == null; at++)
                {
                    WindowBase cell = sToggleLayout.GetWindowByExportID(exports[at]);
                    if (cell == null)
                    {
                        continue;
                    }
                    if (cell.Parent == null && top != null)
                    {
                        cell.Visible = false;
                        top.AddChild(cell);
                    }
                    Button button = cell as Button;
                    if (button == null)
                    {
                        button = cell.GetChildByID(ToggleButtonId, true) as Button;
                    }
                    on = button != null ? CheckedPicture(button) : null;
                    why = button == null ? "no button 1 in " + cell.GetType().Name
                        : "button " + (button.Drawable == null ? "without drawing" : button.Drawable.GetType().Name + " without its selected picture");
                    if (on != null)
                    {
                        sToggleCell = cell;
                        sToggleOn = on;
                        sToggleLive = false;
                    }
                }
                if (on == null)
                {
                    BetterBuildUiDelta.Problem("Selected look: nothing in " + ToggleLayout + " (" + (why ?? "no window") + ")");
                }
                return on;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildPictures.ToggleOn", bbError);
                return null;
            }
        }

        // A drawing cut as another: the way its picture is stretched (its corners kept, the
        // middle stretched) and how much of each side is a corner. A picture of the game's
        // drawn with another drawing's cut shows its corners stretched or cut off.
        internal static void CutAs(StdDrawable drawing, StdDrawable model)
        {
            if (drawing == null || model == null)
            {
                return;
            }
            try
            {
                drawing.ScaleType = model.ScaleType;
                drawing.ScaleArea = model.ScaleArea;
                drawing.ScaleAmount = model.ScaleAmount;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildPictures.CutAs", bbError);
            }
        }

        // A toggle button's picture when selected: its first drawing (a picture per state).
        private static UIImage CheckedPicture(Button button)
        {
            DrawableBase whole = button.Drawable;
            MultiDrawable layers = whole as MultiDrawable;
            StdDrawable look = layers != null ? layers[0U] as StdDrawable : whole as StdDrawable;
            if (look == null)
            {
                return null;
            }
            UIImage on = look[DrawableBase.ControlStates.kCheckedNormal];
            if (on == null)
            {
                on = look[DrawableBase.ControlStates.kCheckedHighlighted];
            }
            return on;
        }

        // The look of the game's small text panels, as the interface mod draws it: the panel of
        // its text tooltip (SimpleTextTooltip: a plain panel, rounded all round, with no pointer
        // and no shadow room, unlike the "…" button's menu) with its text colour, and the rows
        // of the "…" button's menu (PopupMenuItem: a picture per state, none read: null). Both
        // layouts are loaded once and kept, never shown (hung hidden in the interface when a
        // window alone does not have its pictures). Null: not found, the caller keeps its own
        // look.
        internal sealed class TextMenuLook
        {
            internal UIImage Panel;
            internal Color PanelShade;
            internal StdDrawable PanelCut;     // how the game cuts the panel's picture (kept with its layout)
            internal UIImage[] Row;
            internal StdDrawable RowCut;
            internal Color Ink;
        }

        private const string PanelLayout = "SimpleTextTooltip";
        private const int PanelExport = 1;                 // the game's kTooltipWinExportID: its Text
        private const string PopupItemLayout = "PopupMenuItem";
        private static Layout sPanelLayout;
        private static Layout sPopupItemLayout;
        private static WindowBase sPanelRoot;
        private static TextMenuLook sTextMenu;
        private static bool sTextMenuFailed;

        internal static TextMenuLook TextMenu()
        {
            if (sTextMenu != null && sPanelRoot != null && !sPanelRoot.Disposed)
            {
                return sTextMenu;
            }
            sTextMenu = null;
            if (sTextMenuFailed)
            {
                return null;     // tried once: not loaded again at each opening
            }
            try
            {
                Window top = UIManager.GetUITopWindow();
                if (top == null)
                {
                    return null;
                }
                sTextMenuFailed = true;
                Text root = Kept(ref sPanelLayout, PanelLayout, PanelExport) as Text;
                WindowBase item = Kept(ref sPopupItemLayout, PopupItemLayout, 1);
                UIImage panel = null;
                for (int pass = 0; pass < 2 && panel == null; pass++)
                {
                    if (pass == 1)
                    {
                        if (root == null)
                        {
                            break;
                        }
                        Hang(root, top);
                        Hang(item, top);
                    }
                    StdDrawable panelCut;
                    panel = PanelPicture(root, out panelCut);
                    if (panel != null)
                    {
                        TextMenuLook look = new TextMenuLook();
                        look.Panel = panel;
                        look.PanelShade = root.ShadeColor;
                        look.PanelCut = panelCut;
                        look.Ink = root.TextColor;
                        look.Row = RowPictures(item, out look.RowCut);
                        sPanelRoot = root;
                        sTextMenu = look;
                        sTextMenuFailed = false;
                        return look;
                    }
                }
                BetterBuildUiDelta.Problem("Text panel: the game's " + PanelLayout + " "
                    + (sPanelLayout == null ? "not loaded" : root == null ? "has no text window" : "has no panel picture"));
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildPictures.TextMenu", bbError);
            }
            return null;
        }

        // A layout's window, the game's export first (then 1, as some interface mods export it).
        private static WindowBase Kept(ref Layout layout, string name, int export)
        {
            if (layout == null)
            {
                layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(name, 0U));
            }
            if (layout == null)
            {
                return null;
            }
            WindowBase window = layout.GetWindowByExportID(export);
            return window != null || export == 1 ? window : layout.GetWindowByExportID(1);
        }

        private static void Hang(WindowBase window, Window top)
        {
            if (window != null && window.Parent == null)
            {
                window.Visible = false;
                top.AddChild(window);
            }
        }

        // The tooltip's panel: the picture its text window draws behind the text.
        private static UIImage PanelPicture(Text window, out StdDrawable look)
        {
            look = null;
            if (window == null)
            {
                return null;
            }
            DrawableBase whole = window.Drawable;
            MultiDrawable layers = whole as MultiDrawable;
            look = layers != null ? layers[0U] as StdDrawable : whole as StdDrawable;
            return look != null ? look[DrawableBase.ControlStates.kNormal] : null;
        }

        // A row's pictures: the first drawing of the row (itself, or the first of its windows)
        // that has a picture under the mouse.
        private static UIImage[] RowPictures(WindowBase item, out StdDrawable cut)
        {
            cut = null;
            for (uint index = 0; item != null && index <= 16U; index++)
            {
                WindowBase window = index == 0 ? item : item.GetChildByIndex(index - 1U);
                if (window == null)
                {
                    if (index > 0)
                    {
                        break;
                    }
                    continue;
                }
                DrawableBase whole = window is Button ? ((Button)window).Drawable
                    : window is Window ? ((Window)window).Drawable : null;
                MultiDrawable layers = whole as MultiDrawable;
                StdDrawable look = layers != null ? layers[0U] as StdDrawable : whole as StdDrawable;
                if (look == null || look[DrawableBase.ControlStates.kHighlighted] == null)
                {
                    continue;
                }
                UIImage[] states = new UIImage[8];
                for (int state = 0; state < 8; state++)
                {
                    states[state] = look[(DrawableBase.ControlStates)state];
                }
                cut = look;
                return states;
            }
            return null;
        }

        // Lets go of the text dialog kept for its field's picture. It is loaded again when a
        // picture is next asked for.
        internal static void ReleaseFieldDialog()
        {
            try
            {
                if (sFieldLayout != null)
                {
                    sFieldLayout.Shutdown();
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterBuildPictures.ReleaseFieldDialog", exception);
            }

            sFieldLayout = null;
            sFieldDialog = null;
            sFieldPicture = null;
        }
    }
}
