using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Widens the left/right and up/down limits a turret reports.
    /// </summary>
    internal static class AimLimits
    {
        public static void Install(Harmony harmony)
        {
            Patch(harmony, Game.YawLimitGetter, nameof(YawPostfix));
            Patch(harmony, Game.PitchLimitGetter, nameof(PitchPostfix));
        }

        private static void Patch(Harmony harmony, MethodInfo getter, string postfix)
        {
            if (getter != null)
                harmony.Patch(getter, postfix: new HarmonyMethod(typeof(AimLimits), postfix));
        }

        // Each limit is a (min, max) pair of angles. The game reads them a lot, so keep these tiny.
        public static void YawPostfix(ref Vector2 __result)
        {
            float extra = Settings.ExtraLeftRightAngle.Value;
            if (extra > 0f)
                __result = new Vector2(__result.x - extra, __result.y + extra);
        }

        public static void PitchPostfix(ref Vector2 __result)
        {
            float extra = Settings.ExtraUpDownAngle.Value;
            if (extra > 0f)
                __result = new Vector2(__result.x - extra, __result.y + extra);
        }
    }
}
