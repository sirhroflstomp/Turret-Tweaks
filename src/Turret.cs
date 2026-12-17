using System;
using HarmonyLib;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Tracks which turret the local player is on, if any. Bots use turrets too, so the enter and exit hooks
    /// only count the player's own state.
    /// </summary>
    internal static class Turret
    {
        private static int _lastAimFrame = -1000;
        private static int _lastCameraFrame = -1000;

        /// <summary>The local player's StationaryPlayerState, or null when not on a turret.</summary>
        public static object State { get; private set; }

        public static bool Mounted
        {
            get { return State != null; }
        }

        public static bool HasLimits { get; private set; }
        public static Vector2 YawLimit { get; private set; }
        public static Vector2 PitchLimit { get; private set; }

        /// <summary>The weapon animation's camera transform, kept up to date while on a turret.</summary>
        public static Transform HandsCamera;

        /// <summary>True while the player is looking down the sight.</summary>
        public static bool Aiming
        {
            get { return Time.frameCount - _lastAimFrame <= 2; }
        }

        /// <summary>True if the turret camera has updated in the last few frames.</summary>
        public static bool CameraRunning
        {
            get { return Time.frameCount - _lastCameraFrame <= 5; }
        }

        public static bool IsTurretState(object state)
        {
            if (state == null)
                return false;
            return Game.StationaryStateType != null ? state.GetType() == Game.StationaryStateType
                                                    : state.GetType().Name == "StationaryPlayerState";
        }

        public static void NoteCameraUpdate(bool aiming)
        {
            _lastCameraFrame = Time.frameCount;
            if (aiming)
                _lastAimFrame = Time.frameCount;
        }

        public static void Install(Harmony harmony)
        {
            if (Game.StationaryEnter == null || Game.StationaryExit == null)
                return;

            harmony.Patch(Game.StationaryEnter, postfix: new HarmonyMethod(typeof(Turret), nameof(EnterPostfix)));
            harmony.Patch(Game.StationaryExit, prefix: new HarmonyMethod(typeof(Turret), nameof(ExitPrefix)));
        }

        public static void EnterPostfix(object __instance)
        {
            if (!BelongsToLocalPlayer(__instance))
                return;

            State = __instance;
            HasLimits = false;

            try
            {
                // These already include the extra angle from AimLimits.
                object weapon = Game.StateWeapon == null ? null : Game.StateWeapon.GetValue(__instance);
                if (weapon != null && Game.WeaponYawLimit != null && Game.WeaponPitchLimit != null)
                {
                    YawLimit = (Vector2)Game.WeaponYawLimit.GetValue(weapon, null);
                    PitchLimit = (Vector2)Game.WeaponPitchLimit.GetValue(weapon, null);
                    HasLimits = true;
                    ApplyToContext(__instance);
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Turret.EnterPostfix", e);
            }
        }

        // The movement context keeps its own copy of the limits, and that copy is what really stops the turn.
        // Widening the weapon's getters is not enough, so write the new limits into the context as well.
        private static void ApplyToContext(object state)
        {
            if (Game.StateContext == null)
                return;

            object context = Game.StateContext.GetValue(state);
            if (context == null)
                return;

            if (Game.ContextYawLimit != null)
                Game.ContextYawLimit.SetValue(context, YawLimit);
            if (Game.ContextPitchLimit != null)
                Game.ContextPitchLimit.SetValue(context, PitchLimit);
            if (Game.ContextPitchTargetLimit != null)
                Game.ContextPitchTargetLimit.SetValue(context, PitchLimit);
        }

        public static void ExitPrefix(object __instance)
        {
            if (!ReferenceEquals(State, __instance))
                return;

            State = null;
            HasLimits = false;
        }

        private static bool BelongsToLocalPlayer(object state)
        {
            // If we can't tell, assume it's the player's.
            if (Game.StateContext == null || Game.ContextPlayer == null || Game.IsYourPlayer == null)
                return true;

            try
            {
                object context = Game.StateContext.GetValue(state);
                object owner = context == null ? null : Game.ContextPlayer.GetValue(context);
                return owner != null && (bool)Game.IsYourPlayer.GetValue(owner, null);
            }
            catch
            {
                return true;
            }
        }
    }
}
