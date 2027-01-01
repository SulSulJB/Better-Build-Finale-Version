// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System.Collections.Generic;
using System.Reflection;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - cached reflection
     *
     * Several features read the same private BuyController fields every time
     * the catalog is resized. A reflection lookup by name is slow; each field
     * is now looked up once and remembered.
     */
    internal static class BetterBuildReflection
    {
        private const BindingFlags InstanceFlags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static readonly Dictionary<string, FieldInfo> sBuyFields =
            new Dictionary<string, FieldInfo>();

        // A private field of BuyController, or null if it does not exist.
        public static FieldInfo BuyField(string name)
        {
            FieldInfo field;

            if (!sBuyFields.TryGetValue(name, out field))
            {
                field =
                    typeof(BuyController).GetField(
                        name,
                        InstanceFlags
                    );

                sBuyFields[name] = field;
            }

            return field;
        }
    }
}
