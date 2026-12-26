using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Makes turrets turn like any other gun. Mouse input goes through Player.GetRotationMultiplier and then
    /// MovementState.ClampRotation, which scales it by the state's sensitivity and caps it per frame.
    /// </summary>
    internal static class Turning
    {
        // Vanilla caps turret turns at 0.5 degrees per frame, which is what makes them feel so sluggish.
        private const float NoTurnCap = 100000f;

        private static object _state, _sensitivity, _speedClamp;
        private static bool _overridden;
        private static MethodInfo _invoke;

        public static void Install()
        {
            if (Game.GetRotationMultiplier != null && Game.GetSensitivity != null &&
                Game.MouseSensitivityModifier != null && Game.CurrentManagedState != null)
            {
                Plugin.Enable(new MultiplierPatch());
            }

            if (Game.ClampRotation != null && Game.StateSensitivity != null && Game.RotationSpeedClamp != null)
                Plugin.Enable(new ClampPatch());
        }

        // On a turret the game uses the weapon's own aim sensitivity, which is far lower than your setting.
        // Use the normal mouse sensitivity instead.
        private static bool RotationMultiplier(object __instance, ref float __result)
        {
            try
            {
                if (!Turret.Mounted || !Settings.FasterTurning.Value || !Game.Same(Game.CurrentManagedState.Get(__instance), Turret.State))
                    return true;

                // An Il2Cpp delegate, so call it through its Invoke method.
                object sensitivity = Game.GetSensitivity.Get(__instance);
                if (_invoke == null)
                    _invoke = sensitivity.GetType().GetMethod("Invoke");
                float value = (float)_invoke.Invoke(sensitivity, null);
                __result = value * (1f + (float)Game.MouseSensitivityModifier.Get(__instance));
                return false;
            }
            catch (Exception e)
            {
                Plugin.Fail("Turning.RotationMultiplierPrefix", e);
                return true;
            }
        }

        private static void BeforeClamp(object __instance)
        {
            if (!Game.Same(__instance, Turret.State))
                return;

            try
            {
                Turret.AlignYaw(__instance);

                if (!Game.Same(__instance, _state))
                {
                    _state = __instance;
                    _sensitivity = Game.StateSensitivity.Get(__instance);
                    _speedClamp = Game.RotationSpeedClamp.Get(__instance);
                    _overridden = false;
                }

                if (Settings.FasterTurning.Value)
                {
                    Game.StateSensitivity.Set(__instance, Settings.TurnSensitivity.Value / Zoom.SensitivityDivisor);
                    Game.RotationSpeedClamp.Set(__instance, NoTurnCap);
                    _overridden = true;
                }
                else if (_overridden)
                {
                    Game.StateSensitivity.Set(__instance, _sensitivity);
                    Game.RotationSpeedClamp.Set(__instance, _speedClamp);
                    _overridden = false;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Turning.ClampRotationPrefix", e);
            }
        }

        // With the speed cap gone it is easy to overshoot an aim limit in one frame, and the game then throws the
        // whole turn away, so you stop on the other axis too. Clamp each axis ourselves and you slide along the edge.
        private static void AfterClamp(object __instance, ref Vector3 __result)
        {
            if (!Turret.HasLimits || !Game.Same(__instance, Turret.State))
                return;
            if (Game.StateContext == null || Game.ContextRotation == null)
                return;

            try
            {
                object context = Game.StateContext.Get(__instance);
                if (context == null)
                    return;

                var rotation = (Vector2)Game.ContextRotation.Get(context);
                Vector3 turn = __result;

                // Leave an axis alone if it is nowhere near its limits (the angle may have wrapped).
                if (InRange(rotation.x, Turret.YawLimit))
                    turn.x = Math.Clamp(rotation.x + turn.x, Turret.YawLimit.x, Turret.YawLimit.y) - rotation.x;
                if (InRange(rotation.y, Turret.PitchLimit))
                    turn.y = Math.Clamp(rotation.y + turn.y, Turret.PitchLimit.x, Turret.PitchLimit.y) - rotation.y;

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

        private sealed class MultiplierPatch : ModulePatch
        {
            public MultiplierPatch() : base(Plugin.Guid) { }

            protected override MethodBase GetTargetMethod() => Game.GetRotationMultiplier;

            [PatchPrefix]
            private static bool Prefix(object __instance, ref float __result) => RotationMultiplier(__instance, ref __result);
        }

        private sealed class ClampPatch : ModulePatch
        {
            public ClampPatch() : base(Plugin.Guid) { }

            protected override MethodBase GetTargetMethod() => Game.ClampRotation;

            [PatchPrefix]
            private static void Prefix(object __instance) => BeforeClamp(__instance);

            [PatchPostfix]
            private static void Postfix(object __instance, ref Vector3 __result) => AfterClamp(__instance, ref __result);
        }
    }
}
