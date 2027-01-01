// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - what is read from the game's own dialogs.
 *
 * An interface theme changes the colours written in its copies of the game's layouts. The
 * code cannot read a theme as such, but it can load one of the game's dialogs (never
 * shown), which comes as the theme restyled it, and read a text's colour there. Two
 * colours are read this way: the colour of a dialog's text and the colour of a dialog's
 * title. BetterBuildThemeText gives them to the texts and icons of the screens Better Build
 * replaces. (The pictures taken from dialogs are BetterBuildPictures' work.)
 */
using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildBorrow
    {
        // The game's tutorial dialog: its page counter is a text every theme gives a colour of its own.
        private const string TextDialog = "TutorialetteDialog";
        private const int TextDialogExport = 2;
        private const uint CounterTextId = 4U;
        // A small input dialog: its title, white tinted by its shade (what the game and the themes do with titles).
        private const string TitleDialog = "MultiLineStringInputDialog";
        private const int TitleDialogExport = 0x1000;
        private const uint TitleTextId = 5U;

        // The colour of a dialog's text under the theme in use. Alpha 0: could not be read.
        internal static Color TextColor()
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(TextDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(TextDialogExport) : null;
                Text text = dialog != null ? dialog.GetChildByID(CounterTextId, true) as Text : null;
                Color color = text != null ? text.TextColor : new Color(0U);
                Drop(layout);
                return color;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildBorrow.TextColor", bbError);
                return new Color(0U);
            }
        }

        // The colour of a dialog's title under the theme in use: the text colour times the
        // shade, which is the colour seen. Alpha 0: could not be read.
        internal static Color TitleColor()
        {
            try
            {
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(TitleDialog, 0U));
                WindowBase dialog = layout != null ? layout.GetWindowByExportID(TitleDialogExport) : null;
                Text text = dialog != null ? dialog.GetChildByID(TitleTextId, true) as Text : null;
                Color color = text != null ? Times(text.TextColor, text.ShadeColor) : new Color(0U);
                Drop(layout);
                return color;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildBorrow.TitleColor", bbError);
                return new Color(0U);
            }
        }

        private static Color Times(Color a, Color b)
        {
            uint x = a.ARGB, y = b.ARGB, argb = 0U;
            for (int shift = 0; shift < 32; shift += 8)
            {
                uint c = (((x >> shift) & 0xffU) * ((y >> shift) & 0xffU) + 127U) / 255U;
                argb |= c << shift;
            }
            return new Color(argb);
        }

        // IgnoreMouse is not exposed by every UI.dll version: set by reflection (a picture
        // over a button must let the mouse through to it).
        internal static void IgnoreMouse(WindowBase window)
        {
            try
            {
                System.Reflection.PropertyInfo property = window.GetType().GetProperty("IgnoreMouse",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                {
                    property.SetValue(window, true, null);
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildBorrow.IgnoreMouse", bbError);
            }
        }

        // The game's handle of a window: the same for as long as the window lives, whatever
        // object the game hands out for it. The game keeps the objects of its last hundred
        // windows looked up only (UIManager's cache of 100): a window looked up after that
        // comes as a new object, so a window is known by its handle, never by its object (it
        // was seen twice, or more, by the passes that look over a whole screen). The getter is
        // internal to the game's UI: called through a delegate made once, or else the field.
        private delegate uint HandleGetter(WindowBase window);
        private static HandleGetter sHandleGetter;
        private static System.Reflection.FieldInfo sHandleField;
        private static bool sHandleTried;

        internal static uint Handle(WindowBase window)
        {
            if (window == null)
            {
                return 0U;
            }
            if (!sHandleTried)
            {
                sHandleTried = true;
                System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                try
                {
                    System.Reflection.MethodInfo getter = typeof(WindowBase).GetMethod("get_WinHandle", flags);
                    if (getter != null)
                    {
                        sHandleGetter = (HandleGetter)Delegate.CreateDelegate(typeof(HandleGetter), getter);
                    }
                }
                catch (Exception bbError)
                {
                    BetterBuildLog.Quiet("BetterBuildBorrow.Handle#1", bbError);
                }
                try
                {
                    sHandleField = typeof(WindowBase).GetField("mWinHandle", flags);
                }
                catch (Exception bbError)
                {
                    BetterBuildLog.Quiet("BetterBuildBorrow.Handle#2", bbError);
                }
            }
            if (sHandleGetter != null)
            {
                try
                {
                    return sHandleGetter(window);
                }
                catch (Exception bbError)
                {
                    sHandleGetter = null;
                    BetterBuildLog.Quiet("BetterBuildBorrow.Handle#3", bbError);
                }
            }
            if (sHandleField != null)
            {
                try
                {
                    return (uint)sHandleField.GetValue(window);
                }
                catch (Exception bbError)
                {
                    sHandleField = null;
                    BetterBuildLog.Quiet("BetterBuildBorrow.Handle#4", bbError);
                }
            }
            // Neither (another game version): the object itself, as before.
            return (uint)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(window) | 0x80000000U;
        }

        private static void Drop(Layout layout)
        {
            try
            {
                if (layout != null)
                {
                    layout.Shutdown();
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildBorrow.Drop", bbError);
            }
        }
    }
}
