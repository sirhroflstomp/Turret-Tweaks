using System;
using HarmonyLib;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Makes turrets turn like any other gun. Mouse input goes through Player.GetRotationMultiplier and then
    /// MovementState.ClampRotation, which scales it by the state's sensitivity and caps it per frame.
    /// </summary>
    internal static class Turning
    {
        // Vanilla caps turret turns at 0.5 degrees per frame, which is what makes them feel so sluggish. Removing the
        // cap entirely means a long frame (the game stalls, mouse movement piles up) turns the turret in one giant
        // jump, usually straight into an aim limit. So the cap is a turning speed instead, applied over the frame's
        // real length, with the length itself limited.
        private const float MaxFrameSeconds = 1f / 30f;

        // A frame this long was a stall. Whatever the mouse did during it is not a real flick, so barely turn.
        private const float StallSeconds = 0.1f;
        private const float StallCap = 2f;
        private const float MinCap = 0.5f;

        public static void Install(Harmony harmony)
        {
            if (Game.GetRotationMultiplier != null && Game.GetSensitivity != null &&
                Game.MouseSensitivityModifier != null && Game.CurrentManagedState != null)
            {
                harmony.Patch(Game.GetRotationMultiplier,
                    prefix: new HarmonyMethod(typeof(Turning), nameof(RotationMultiplierPrefix)));
            }

            if (Game.ClampRotation != null && Game.StateSensitivity != null && Game.RotationSpeedClamp != null)
            {
                harmony.Patch(Game.ClampRotation,
                    prefix: new HarmonyMethod(typeof(Turning), nameof(ClampRotationPrefix)),
                    postfix: new HarmonyMethod(typeof(Turning), nameof(ClampRotationPostfix)));
            }
        }

        // On a turret the game uses the weapon's own aim sensitivity, which is far lower than your setting.
        // Use the normal mouse sensitivity instead.
        public static bool RotationMultiplierPrefix(object __instance, ref float __result)
        {
            try
            {
                if (!Turret.IsTurretState(Game.CurrentManagedState.GetValue(__instance, null)))
                    return true;

                var sensitivity = (Func<float>)Game.GetSensitivity.GetValue(__instance);
                float modifier = (float)Game.MouseSensitivityModifier.GetValue(__instance);
                __result = sensitivity() * (1f + modifier);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Fail("Turning.RotationMultiplierPrefix", e);
                return true;
            }
        }

        public static void ClampRotationPrefix(object __instance)
        {
            if (!Turret.IsTurretState(__instance))
                return;

            try
            {
                Game.StateSensitivity.SetValue(__instance, Settings.SensitivityMultiplier.Value / Zoom.SensitivityDivisor);
                Game.RotationSpeedClamp.SetValue(__instance, TurnCap());
            }
            catch (Exception e)
            {
                Plugin.Fail("Turning.ClampRotationPrefix", e);
            }
        }

        // Degrees the turret may turn this frame.
        private static float TurnCap()
        {
            float frame = Time.unscaledDeltaTime;
            if (frame > StallSeconds)
                return StallCap;

            return Mathf.Max(MinCap, Settings.MaxTurnSpeed.Value * Mathf.Min(frame, MaxFrameSeconds));
        }

        // With the old cap gone it is easy to overshoot an aim limit in one frame, and the game then throws the
        // whole turn away, so you stop on the other axis too. Clamp each axis ourselves and you slide along the edge.
        public static void ClampRotationPostfix(object __instance, ref Vector3 __result)
        {
            if (!Turret.HasLimits || !ReferenceEquals(__instance, Turret.State))
                return;
            if (Game.StateContext == null || Game.ContextRotation == null)
                return;

            try
            {
                object context = Game.StateContext.GetValue(__instance);
                if (context == null)
                    return;

                var rotation = (Vector2)Game.ContextRotation.GetValue(context, null);
                Vector3 turn = __result;

                // Leave an axis alone if it is nowhere near its limits (the angle may have wrapped).
                if (InRange(rotation.x, Turret.YawLimit))
                    turn.x = Mathf.Clamp(rotation.x + turn.x, Turret.YawLimit.x, Turret.YawLimit.y) - rotation.x;
                if (InRange(rotation.y, Turret.PitchLimit))
                    turn.y = Mathf.Clamp(rotation.y + turn.y, Turret.PitchLimit.x, Turret.PitchLimit.y) - rotation.y;

                __result = turn;
            }
            catch (Exception e)
            {
                Plugin.Fail("Turning.ClampRotationPostfix", e);
            }
        }

        private static bool InRange(float angle, Vector2 limit)
        {
            const float margin = 5f;
            return angle >= limit.x - margin && angle <= limit.y + margin;
        }
    }
}
