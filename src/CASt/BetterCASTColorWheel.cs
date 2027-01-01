// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using MonoPatcherLib;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better CASt - colour wheel on a reduced panel.
     *
     * EA's ColorPicker places the round selector with sizes written in the code
     * (wheel radius 76.5 px, offset 12 px). When the panel is reduced for a
     * screen smaller than 1920x1080 (BetterCASTAutoScale), the wheel is smaller
     * but those numbers are not, so the selector landed in the wrong place.
     *
     * EA's own maths is kept as it is, in the picture's Full HD size:
     *   - a mouse position is first brought back to Full HD (divided by the scale);
     *   - the selector is then put at the scaled place of the result.
     * At Full HD, or for any picker outside the CASt panel, the scale is 1 and
     * nothing changes.
     *
     * With Tiny UI Fix (UIScale, 1 without it) the interface is bigger by its
     * scale, and Tiny UI Fix multiplies the numbers of EA's own ColorPicker code
     * by that scale too. So:
     *   - a point given by EA's code (UpdateSelector, UpdateColorChange) is in
     *     Full HD pixels times the interface's scale;
     *   - a mouse position is in the wheel's own pixels (BetterCASTAutoScale.
     *     ScaleFor: the panel's scale, or the interface's outside the panel);
     *   - EA's HueSaturationFromPoint expects a point at the interface's scale.
     * Each is brought back to Full HD before Better Build's maths, and taken to
     * the right scale after it.
     *
     * The scale of EA's numbers is read from EA's own maths (EaScale), not taken
     * from Tiny UI Fix's setting: right with or without it, and whichever of those
     * numbers a version of it multiplies or not.
     */
    [TypePatch(typeof(ColorPicker))]
    public class BetterCASTColorWheel
    {
        private const float WheelRadius = 76.5f;
        private const float WheelOffset = 12f;
        private const float SelectorShift = 2f;

        private const BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private const BindingFlags StaticFlags =
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo SelectorField =
            typeof(ColorPicker).GetField("mSelectorWindow", InstanceFlags);

        private static readonly FieldInfo HueField =
            typeof(ColorPicker).GetField("mHue", InstanceFlags);

        private static readonly FieldInfo SaturationField =
            typeof(ColorPicker).GetField("mSaturation", InstanceFlags);

        private static readonly FieldInfo SeparateField =
            typeof(ColorPicker).GetField("mSeparatePresetsAndWheel", InstanceFlags);

        private static readonly MethodInfo HueSaturationMethod =
            typeof(ColorPicker).GetMethod("HueSaturationFromPoint", StaticFlags);

        private static readonly MethodInfo PointMethod =
            typeof(ColorPicker).GetMethod("PointFromHueSaturation", StaticFlags);

        // The scale EA's ColorPicker numbers are at: 1 in the game, the interface's when Tiny UI
        // Fix multiplies them. Read from EA's own maths: the wheel's centre (no saturation) is at
        // the wheel's radius on both axes. Read at each use: cheap, and never stale.
        private static float EaScale()
        {
            try
            {
                if (PointMethod != null)
                {
                    Vector2 centre = (Vector2)PointMethod.Invoke(null, new object[] { 0f, 0f });
                    float measured = centre.x / WheelRadius;
                    if (measured > 0.1f && measured < 10f)
                    {
                        return measured;
                    }
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Quiet("BetterCASTColorWheel.EaScale", exception);
            }
            return UIScale.Factor;
        }

        private static readonly MethodInfo UpdateColorMethod =
            typeof(ColorPicker).GetMethod(
                "UpdateColor", InstanceFlags, null, new Type[] { typeof(bool) }, null);

        // EA's maths, in Full HD pixels: the point inside the wheel (kept in the
        // circle) and where the selector's top-left corner goes.
        // Kept free of game types so that it can be checked on its own.
        public static void ClampToWheel(float mouseX, float mouseY,
            out float pointX, out float pointY, out float topLeftX, out float topLeftY)
        {
            float x = mouseX - WheelOffset;
            float y = mouseY - WheelOffset;

            float dx = x - WheelRadius;
            float dy = y - WheelRadius;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);

            if (length > WheelRadius)
            {
                dx /= length;
                dy /= length;
                length = WheelRadius;
                x = dx * length + length;
                y = dy * length + length;
            }

            pointX = x;
            pointY = y;
            topLeftX = x + SelectorShift;
            topLeftY = y + SelectorShift;
        }

        // The placement itself, shared by the two replaced methods. A method that MonoPatcher
        // replaces takes the identity of its replacement: it can still be CALLED directly, but
        // not through reflection (the call is refused, "object does not match target type").
        // That is why both replaced methods call this helper and nothing else of this kind.
        private static void PlaceSelector(ColorPicker picker, float mouseX, float mouseY)
        {
            Window selector = SelectorField.GetValue(picker) as Window;
            if (selector == null)
            {
                return;
            }

            float scale = BetterCASTAutoScale.ScaleFor(picker);

            float pointX, pointY, topLeftX, topLeftY;
            ClampToWheel(mouseX, mouseY, out pointX, out pointY, out topLeftX, out topLeftY);

            Rect area = selector.Area;
            float width = area.Width;
            float height = area.Height;
            float left = topLeftX * scale;
            float top = topLeftY * scale;
            selector.Area = new Rect(left, top, left + width, top + height);

            // EA's HueSaturationFromPoint works at the scale of its own numbers (see the header).
            float ui = EaScale();
            object[] args = new object[] { new Vector2(pointX * ui, pointY * ui), 0f, 0f };
            HueSaturationMethod.Invoke(null, args);
            HueField.SetValue(picker, (float)args[1]);
            SaturationField.SetValue(picker, (float)args[2]);
        }

        // EA's UpdateSelectorPositionPoint: the point comes from EA's code, in Full HD
        // pixels at the interface's scale: brought back to Full HD.
        private void UpdateSelectorPositionPoint(Vector2 mousePos)
        {
            try
            {
                float ui = EaScale();
                PlaceSelector((ColorPicker)(object)this, mousePos.x / ui, mousePos.y / ui);
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "BetterCASTColorWheel.UpdateSelectorPositionPoint", exception);
            }
        }

        // EA's UpdateSelectorPosition. A mouse position (updateColor) is in the
        // reduced panel's pixels: it is brought back to Full HD first. The other
        // callers already give Full HD positions.
        private void UpdateSelectorPosition(Vector2 mousePos, bool updateColor)
        {
            try
            {
                ColorPicker picker = (ColorPicker)(object)this;

                // A mouse position (updateColor): in the wheel's own pixels. Another
                // caller's point (EA's UpdateSelector): at the interface's scale.
                float scale = updateColor
                    ? BetterCASTAutoScale.ScaleFor(picker)
                    : EaScale();
                if (scale != 1f && scale > 0f)
                {
                    mousePos.x /= scale;
                    mousePos.y /= scale;
                }

                PlaceSelector(picker, mousePos.x, mousePos.y);

                if (updateColor)
                {
                    object separate = SeparateField.GetValue(picker);
                    UpdateColorMethod.Invoke(picker, new object[] { separate });
                }
            }
            catch (Exception exception)
            {
                BetterBuildLog.Error(
                    "BetterCASTColorWheel.UpdateSelectorPosition", exception);
            }
        }
    }
}
