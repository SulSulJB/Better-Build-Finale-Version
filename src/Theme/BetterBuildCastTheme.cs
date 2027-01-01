// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - Create-a-Style under an interface theme: the panel, the captions, the eye.
 *
 * The panel is the layout's work (tools/theme_cast.py): the game's dialog panel (a rounded
 * box the interface mod restyles) for the panel and for the box of the pattern column, and
 * on it Better Build's cards and buttons: white veils with a fine edge, no colour of their
 * own, so they are the panel's colour made lighter whatever the interface mod. Done here:
 * the panel, the cards and the light frames keep their way of drawing when Create-a-Style is
 * reduced for a small screen (KeepsCenter); the light frames take the tone of an empty slot
 * under a theme; and under a dark interface (light texts) the veils are made faint and the
 * buttons get their dark-interface pictures, so that no light box sits under a light text
 * (Outline).
 *
 * The captions. A button draws its caption in the colours of its layout, which the code
 * cannot change: the caption buttons of Better Build have their caption as a text over
 * them, which takes the theme's colour like every text (BetterBuildThemeText).
 *
 * The eye. One icon button: its icon is the open eye when the previews are on, the crossed
 * eye when off.
 */
using System;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildCastTheme
    {
        private const uint PanelId = 0x00012011U;

        private const uint ImageType = 0x2F7D0004U;
        private const string EyeOn = "betterbuild_eye_white";          // the names the pictures are stored under, in lower case
        private const string EyeOff = "betterbuild_eyeoff_white";

        // Better Build's windows of Create-a-Style (tools/theme_cast.py): 0x0BC5A200 and on.
        private const uint CardFirstId = 0x0BC5A200U;
        private const uint CardLastId = 0x0BC5A21FU;
        // The cards (colour, texture, browser, wheel): a white veil, faint under a dark interface.
        private static readonly uint[] CardIds = new uint[] { 0x0BC5A200U, 0x0BC5A201U, 0x0BC5A20BU, 0x0BC5A20DU };
        private const uint CardNightShade = 0x30ffffffU;
        // The light frames (under the pipette and the back button, the page number's pill, the
        // bar of favourites, delete, share and save, the bar of the three tabs): the slots'
        // picture, drawn as an empty slot.
        private static readonly uint[] FrameIds = new uint[] { 0x0BC5A203U, 0x0BC5A204U, 0x0BC5A205U, 0x0BC5A206U, 0x0BC5A20CU };

        // The buttons drawn with Better Build's veils, and their pictures for a dark interface,
        // state by state (normal, disabled, highlighted, pressed, and the same when selected).
        private static readonly uint[] FlatIds = new uint[] { 0x0BC5A180U, 0x0BC5A181U, 0x0BC5A183U, 0x0BC5A184U };
        private static readonly uint[] RoundIds = new uint[]
        {
            0x0001200CU, 0x0001200DU, 0x00012015U, 0x0012F003U, 0x0012F004U, 0x0012F006U, 0x0012F007U
        };
        private static readonly string[] FlatNight = new string[]
        {
            "betterbuild_buttonn", "betterbuild_buttonoffn", "betterbuild_buttonhovern", "betterbuild_buttonpressn",
            "betterbuild_buttonn", "betterbuild_buttonoffn", "betterbuild_buttonhovern", "betterbuild_buttonpressn"
        };
        private static readonly string[] RoundNight = new string[]
        {
            "betterbuild_roundn", "betterbuild_roundoffn", "betterbuild_roundhovern", "betterbuild_roundpressn",
            "betterbuild_roundn", "betterbuild_roundoffn", "betterbuild_roundhovern", "betterbuild_roundpressn"
        };

        // The buttons given their dark-interface pictures, by handle (BetterBuildBorrow.Handle:
        // the game hands out a new object for a window it has not looked up lately).
        private static readonly System.Collections.Generic.Dictionary<uint, bool> sNight =
            new System.Collections.Generic.Dictionary<uint, bool>();
        private static readonly System.Collections.Generic.Dictionary<string, UIImage> sNightPictures =
            new System.Collections.Generic.Dictionary<string, UIImage>();

        // A light colour (the texts of a dark interface).
        internal static bool Light(Color color)
        {
            uint argb = color.ARGB;
            uint r = (argb >> 16) & 0xffU, g = (argb >> 8) & 0xffU, b = argb & 0xffU;
            return (r * 299U + g * 587U + b * 114U) / 1000U > 150U;
        }

        private static UIImage NightPicture(string name)
        {
            UIImage picture;
            if (!sNightPictures.TryGetValue(name, out picture))
            {
                picture = UIManager.LoadUIImage(new ResourceKey(ResourceUtils.HashString64(name), ImageType, 0U));
                sNightPictures[name] = picture;
            }
            return picture;
        }

        // A button of Better Build under a dark interface: its dark-interface pictures, once.
        private static void Night(Button button, string[] names)
        {
            uint handle = BetterBuildBorrow.Handle(button);
            if (sNight.ContainsKey(handle))
            {
                return;
            }
            sNight[handle] = true;
            MultiDrawable parts = button.Drawable as MultiDrawable;
            StdDrawable own = parts != null ? parts[0U] as StdDrawable : null;
            if (own == null)
            {
                return;
            }
            for (int state = 0; state < names.Length; state++)
            {
                UIImage picture = names[state] != null ? NightPicture(names[state]) : null;
                if (picture != null)
                {
                    own[(DrawableBase.ControlStates)state] = picture;
                }
            }
            button.Invalidate();
        }

        // "My colours": the slots (Better CASt - Saved color 0 and on). An empty one has the
        // layout's colour, a translucent white that reads on any panel; under a theme whose
        // colours are known, a faint tone of the theme's text colour instead.
        private const uint SlotFirstId = 0x0BC5A120U;
        private const uint SlotLastId = 0x0BC5A12FU;
        private const uint EmptySlotAlpha = 0x40000000U;
        private static uint sLayoutEmptySlot = 0x66ffffffU;   // the layout's, until the cards tell

        // The colour of an empty slot, for the cards' own drawing (BetterCASTColorCards).
        internal static Color EmptySlot(Color layoutColor)
        {
            sLayoutEmptySlot = layoutColor.ARGB;
            if (!BetterBuildThemeText.KnownThemed())
            {
                return layoutColor;
            }
            return new Color((BetterBuildThemeText.Ink().ARGB & 0x00ffffffU) | EmptySlotAlpha);
        }

        // Called once for each of Better Build's own windows under a theme, on its screen's first
        // tick (BetterBuildThemeText.Own), with its ID read once by the caller.
        internal static void Outline(WindowBase window, uint id, Color ink)
        {
            if (id == 0U)
            {
                return;
            }
            // A slot drawn empty before the theme was known, or a light frame: the theme's tone now.
            if (((id >= SlotFirstId && id <= SlotLastId) || Array.IndexOf(FrameIds, id) >= 0)
                && window.ShadeColor.ARGB == sLayoutEmptySlot)
            {
                window.ShadeColor = new Color((ink.ARGB & 0x00ffffffU) | EmptySlotAlpha);
                return;
            }
            // A dark interface: the cards' veil faint, the buttons' dark-interface pictures.
            if (Light(ink))
            {
                if (Array.IndexOf(CardIds, id) >= 0)
                {
                    if (window.ShadeColor.ARGB != CardNightShade)
                    {
                        window.ShadeColor = new Color(CardNightShade);
                    }
                    return;
                }
                Button button = window as Button;
                if (button != null)
                {
                    if (Array.IndexOf(FlatIds, id) >= 0)
                    {
                        Night(button, FlatNight);
                    }
                    else if (Array.IndexOf(RoundIds, id) >= 0)
                    {
                        Night(button, RoundNight);
                    }
                }
            }
        }

        // Create-a-Style is gone: the buttons given their pictures are let go (a new panel has
        // new windows).
        internal static void Forget()
        {
            sNight.Clear();
        }

        // The panel's boxes, the cards and the light frames keep their stretched-centre drawing
        // on a reduced panel (their fixed parts shrink with it): the whole picture stretched
        // into the smaller window would round the corners into ovals.
        internal static bool KeepsCenter(WindowBase window)
        {
            if (window == null)
            {
                return false;
            }
            uint id = window.ID;
            return id == PanelId || (id >= CardFirstId && id <= CardLastId);
        }

        // The caption of a button: the text over it when its layout has one, else its own.
        internal static void Caption(Button button, string text)
        {
            if (button == null || text == null)
            {
                return;
            }
            Text label = null;
            try
            {
                uint id = button.ID;
                label = button.GetChildByID((id & 0xFFFFFF00U) | 0xC0U | (id & 0x0FU), false) as Text;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildCastTheme.Caption", bbError);
            }
            if (label != null)
            {
                label.Caption = text;
                button.Caption = string.Empty;
                CenterPair(button, label);
            }
            else
            {
                button.Caption = text;
            }
        }

        // The icon and the caption of a button, together in the middle of it. The layout
        // puts them for a caption of the usual length: a short one ("Cor" in Portuguese) sat
        // left of the middle (seen in game). The caption's width is the game's own measure
        // (Text.AutoSize, as the game sizes its texts); its height and the icon's stay.
        private const float IconWidth = 14f;   // as the layout has it (the gap goes with it)
        private const float IconGap = 3f;
        private const float PairMargin = 4f;

        private static void CenterPair(Button button, Text label)
        {
            try
            {
                uint id = button.ID;
                WindowBase icon = button.GetChildByID((id & 0xFFFFFF00U) | 0xB0U | (id & 0x0FU), false);
                if (icon == null)
                {
                    return;
                }
                float width = button.Area.Width;
                Rect iconArea = icon.Area;
                // (on a small screen the panel is made smaller: the icon is too, and its gap)
                float iconWidth = iconArea.Width > 0f ? iconArea.Width : UIScale.Px(IconWidth);
                float margin = UIScale.Px(PairMargin);   // (Tiny UI Fix: bigger interface)
                float gap = IconGap * iconWidth / IconWidth;
                Rect before = label.Area;
                label.AutoSize(false);
                float textWidth = label.Area.Width;
                float room = width - 2f * margin - iconWidth - gap;
                if (textWidth <= 0f || textWidth > room)
                {
                    textWidth = room;   // too long: as wide as it can be (its end is cut as before)
                }
                float left = (float)Math.Floor((width - (iconWidth + gap + textWidth)) / 2f);
                if (left < margin)
                {
                    left = margin;
                }
                iconArea.Set(left, iconArea.TopLeft.y, left + iconWidth, iconArea.BottomRight.y);
                icon.Area = iconArea;
                Rect labelArea = before;
                labelArea.Set(left + iconWidth + gap, before.TopLeft.y,
                    left + iconWidth + gap + textWidth + UIScale.Px(2f), before.BottomRight.y);
                label.Area = labelArea;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildCastTheme.CenterPair", bbError);
            }
        }

        private static WindowBase sEyeButton;
        private static bool sEyeOn;
        private static UIImage sEyeOnPicture;
        private static UIImage sEyeOffPicture;

        // The eye's icon: open when the previews are on, crossed when off.
        internal static void Eye(Button button, bool on)
        {
            try
            {
                if (button == null || (ReferenceEquals(button, sEyeButton) && on == sEyeOn))
                {
                    return;
                }
                MultiDrawable parts = button.Drawable as MultiDrawable;
                IconDrawable icon = parts != null ? parts[1U] as IconDrawable : null;
                if (icon == null)
                {
                    return;   // an older layout: the button has its own pictures
                }
                if (sEyeOnPicture == null)
                {
                    sEyeOnPicture = UIManager.LoadUIImage(new ResourceKey(ResourceUtils.HashString64(EyeOn), ImageType, 0U));
                    sEyeOffPicture = UIManager.LoadUIImage(new ResourceKey(ResourceUtils.HashString64(EyeOff), ImageType, 0U));
                }
                UIImage picture = on ? sEyeOnPicture : sEyeOffPicture;
                if (picture == null)
                {
                    return;
                }
                icon.Image = picture;
                button.Invalidate();
                sEyeButton = button;
                sEyeOn = on;
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildCastTheme.Eye", bbError);
            }
        }
    }
}
