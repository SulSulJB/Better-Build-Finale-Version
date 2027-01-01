// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - its own texts and pictures in the interface theme's colours.
 *
 * The game's screens are the game's (or the interface mod's) own layouts now: their texts
 * and icons have the theme's colours with nothing done here. Better Build's own windows
 * come from its own small layouts (the windows the delta engine adds: the toolbar,
 * Create-a-Style's cards...), written with the game's own colours: under a theme they take
 * the theme's.
 *
 * Two colours are read from dialogs the themes recolour (BetterBuildBorrow): the title
 * colour (a title tinted by its shade) and the text colour (a dialog's page counter). Each of
 * our windows gets them once, on its screen's first tick (BetterBuildToolbar calls Own): a
 * title (white tinted with the game's title blue) the title colour, the other blue texts (by
 * their colour or their shade) the text colour; a picture or a thin divider tinted blue the
 * text colour. Without a theme both colours are the game's own: nothing is touched. No window
 * of the game is looked at here, and nothing runs on every frame.
 */
using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildThemeText
    {
        // The blues of the texts of our layouts (and of the game's texts they copy).
        private static readonly uint[] OurBlues = new uint[]
        {
            0xff163996U, 0xff444eaaU, 0xff112e83U, 0xff002d74U, 0xff000591U, 0xff486cc7U,
            0xff58759eU, 0xff494044U, 0xff222b4dU, 0xff03102fU, 0xff0b246eU, 0xff0a2366U, 0xff4c69c4U
        };

        private const uint NeutralDivider = 0x33000000U;   // a divider line of our layouts (tools/theme_cast.py)
        private const uint TitleShade = 0xff163996U;    // the shade of the game's titles (white text tinted)
        private const uint GameText = 0xff101e4cU;      // the game's own text colour of the dialog read
        private const uint GameTitle = 0xff0b246eU;     // the game's own title colour of the dialog read
        private static readonly Color White = new Color(0xffffffffU);

        private static bool sInkKnown;
        private static Color sInk;
        private static Color sTitleInk;
        private static bool sThemed;

        // The theme's text colour, read once.
        internal static Color Ink()
        {
            Read();
            return sInk;
        }

        // The theme's title colour.
        internal static Color TitleInk()
        {
            Read();
            return sTitleInk;
        }

        // Whether an interface theme recolours the game's dialogs. Without one the
        // colours read are the game's own: nothing is recoloured, the game looks as it does.
        internal static bool Themed()
        {
            Read();
            return sThemed;
        }

        private static void Read()
        {
            if (sInkKnown)
            {
                return;
            }
            sInk = BetterBuildBorrow.TextColor();
            sTitleInk = BetterBuildBorrow.TitleColor();
            // A colour that could not be read (alpha 0) is no theme: nothing is recoloured.
            sThemed = sInk.Alpha != 0 && sTitleInk.Alpha != 0 && (sInk.ARGB != GameText || sTitleInk.ARGB != GameTitle);
            sInkKnown = true;
        }

        // Whether a theme is known to be there, without reading anything now (for the code
        // that runs while the game builds a screen).
        internal static bool KnownThemed()
        {
            return sInkKnown && sThemed;
        }

        // A blue (the game's text and icon blues), not a blue-grey: the game's greys of a
        // disabled button or text (0x808fa9, 0x6b798f...) stay what they are.
        internal static bool IsBlue(uint argb)
        {
            uint r = (argb >> 16) & 0xffU, g = (argb >> 8) & 0xffU, b = argb & 0xffU;
            return (argb >> 24) != 0U && b > r + 48U && b > g + 20U;
        }

        // A colour that takes the theme's: one of our blues, or any blue (a text with no
        // colour of its own takes the game's default, a blue).
        private static bool Takes(Color color)
        {
            uint argb = color.ARGB;
            if (IsBlue(argb))
            {
                return true;
            }
            for (int i = 0; i < OurBlues.Length; i++)
            {
                if (OurBlues[i] == argb)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// One of Better Build's own windows (not its children), once, on its screen's first
        /// tick: its texts' colours under a theme. Never throws.
        /// </summary>
        internal static void Own(WindowBase window)
        {
            try
            {
                if (window == null || !Themed())
                {
                    return;
                }
                Color ink = Ink();
                if (ink.Alpha == 0)
                {
                    return;
                }
                Visit(window, window.ID, ink, TitleInk());
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildThemeText.Own", bbError);
            }
        }

        private static void Visit(WindowBase window, uint id, Color ink, Color titleInk)
        {
            Button button = window as Button;
            if (button != null)
            {
                BetterBuildCastTheme.Outline(window, id, ink);   // "My colours": an empty slot in the theme's tone
                return;
            }
            Text text = window as Text;
            if (text == null)
            {
                Picture(window, ink);
                // A text field of ours: its text is white, tinted by the field's shade (the
                // game's text blue in the layout): the theme's text colour.
                BetterBuildCastTheme.Outline(window, id, ink);   // the outlines of Create-a-Style's caption buttons
                TextEdit edit = window as TextEdit;
                if (edit != null && Takes(edit.ShadeColor))
                {
                    edit.ShadeColor = new Color(ink.ARGB | 0xff000000U);
                }
                return;
            }
            Color shade = text.ShadeColor;
            if (shade.ARGB == TitleShade)
            {
                text.ShadeColor = White;      // a title: the colour seen was the shade
                text.TextColor = titleInk;
            }
            else if (Takes(shade))
            {
                text.ShadeColor = White;      // a sub-title tinted with another blue
                text.TextColor = ink;
            }
            else
            {
                Color color = text.TextColor;
                if (color != titleInk && color != ink && Takes(color))   // a title done before keeps its colour
                {
                    text.TextColor = ink;
                }
            }
        }

        // A picture of our layouts tinted blue (the search box's magnifier) or a thin
        // divider line under a section title (tinted blue, or filled blue),
        // blue too: the theme's text colour, the layout's transparency kept. A larger window
        // tinted blue (a panel) is left alone.
        private static void Picture(WindowBase window, Color ink)
        {
            Rect area = window.Area;
            bool divider = area.Height <= UIScale.Px(6f);
            // A divider drawn as a plain fill (the lines of Create-a-Style's colour cards: a
            // translucent black in the layout, which reads on any light panel): the theme's
            // text colour at half strength.
            if (divider)
            {
                uint fill = window.FillColor.ARGB;
                if (fill == NeutralDivider || IsBlue(fill))
                {
                    window.FillColor = new Color((ink.ARGB & 0x00ffffffU) | 0x80000000U);
                }
            }
            uint shade = window.ShadeColor.ARGB;
            if (!IsBlue(shade))
            {
                return;
            }
            Window plain = window as Window;
            if (!divider && !(plain != null && plain.Drawable is ImageDrawable))
            {
                return;
            }
            uint wanted = (ink.ARGB & 0x00ffffffU) | (shade & 0xff000000U);
            if (wanted != shade)
            {
                window.ShadeColor = new Color(wanted);
            }
        }
    }
}
