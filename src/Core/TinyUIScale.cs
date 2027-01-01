// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;

namespace BetterBuildByJojobou
{
    /*
     * Tiny UI Fix for The Sims 3 (just-harry, Mod The Sims 681624) makes the
     * whole interface bigger by one multiplier (for example 1.3). Its script
     * scales the pixels of every layout, Better Build's included, and the
     * pixel numbers written in the game's own code. It cannot see the pixel
     * numbers written in Better Build's code: those go through UIScale below.
     *
     * How Better Build gets the multiplier (Tiny UI Fix's README, "For mod
     * authors"): when the game loads a script, Tiny UI Fix looks for a class
     * named exactly TinyUIFixForTS3Integration, inside a namespace, with a
     * static field named exactly getUIScale whose type is a delegate taking no
     * parameter and returning a float. It puts its own scale in that field.
     * Without Tiny UI Fix nothing changes the field: the scale stays 1 and
     * Better Build behaves exactly as before.
     *
     * Do not rename the class or the field, and keep the class in a namespace.
     */
    public static class TinyUIFixForTS3Integration
    {
        public delegate float FloatGetter();

        public static FloatGetter getUIScale = NoScaling;

        private static float NoScaling()
        {
            return 1f;
        }
    }

    // The interface scale for the pixel numbers written in Better Build's code.
    internal static class UIScale
    {
        // 1 without Tiny UI Fix (or any value that makes no sense).
        public static float Factor
        {
            get
            {
                try
                {
                    TinyUIFixForTS3Integration.FloatGetter getter =
                        TinyUIFixForTS3Integration.getUIScale;

                    if (getter == null)
                    {
                        return 1f;
                    }

                    float scale = getter();

                    // Also false for NaN.
                    return scale > 0f && scale < 100f ? scale : 1f;
                }
                catch (Exception)
                {
                    return 1f;
                }
            }
        }

        // True when Tiny UI Fix has put its own scale in getUIScale (any scale, 1 included).
        public static bool FromTinyUI
        {
            get
            {
                try
                {
                    TinyUIFixForTS3Integration.FloatGetter getter =
                        TinyUIFixForTS3Integration.getUIScale;

                    return getter != null &&
                           getter.Method.DeclaringType != typeof(TinyUIFixForTS3Integration);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        // Pixels of the usual interface, at the interface's current scale.
        public static float Px(float pixels)
        {
            return pixels * Factor;
        }
    }
}
