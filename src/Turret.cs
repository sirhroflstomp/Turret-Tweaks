using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Tracks which turret the local player is on, if any, and widens its aim limits. Bots use turrets too, so
    /// only the player's own state counts.
    /// </summary>
    internal static class Turret
    {
        private static int _lastAimFrame = -1000;
        private static int _lastCameraFrame = -1000;

        // The turret's own limits, and whether ours are currently in place of them.
        private static Vector2 _baseYaw, _basePitch;
        private static bool _widened;

        // Whole turns added to the left and right limits so they are numbered the same way as your heading.
        private static float _yawShift;

        /// <summary>The local player's StationaryPlayerState, or null when not on a turret.</summary>
        public static object State { get; private set; }

        public static bool Mounted => State != null;

        public static bool HasLimits { get; private set; }
        public static Vector2 YawLimit { get; private set; }
        public static Vector2 PitchLimit { get; private set; }

        /// <summary>The weapon animation's camera transform, kept up to date while on a turret.</summary>
        public static Transform HandsCamera;

        /// <summary>True while the player is looking down the sight.</summary>
        public static bool Aiming => Time.frameCount - _lastAimFrame <= 2;

        /// <summary>True if the turret camera has updated in the last few frames.</summary>
        public static bool CameraRunning => Time.frameCount - _lastCameraFrame <= 5;

        public static void NoteCameraUpdate(bool aiming)
        {
            _lastCameraFrame = Time.frameCount;
            if (aiming)
                _lastAimFrame = Time.frameCount;
        }

        /// <summary>The player behind a movement state, or null.</summary>
        public static object Owner(object state)
        {
            if (Game.StateContext == null || Game.ContextPlayer == null)
                return null;

            object context = Game.StateContext.Get(state);
            return context == null ? null : Game.ContextPlayer.Get(context);
        }

        public static void Install()
        {
            if (Game.StationaryEnter == null || Game.StationaryExit == null)
                return;

            Plugin.Enable(new EnterPatch());
            Plugin.Enable(new ExitPatch());
        }

        public static void Tick()
        {
            if (State == null)
                return;

            // The game may write its own limits back, so keep ours in place. Switching the feature off puts the
            // turret's own back once.
            if (HasLimits && (Settings.WiderLimits.Value || _widened || _yawShift != 0f))
                UpdateLimits(State);

            // The camera patch normally reports aiming; this is only for when it isn't running.
            if (CameraRunning)
                return;

            object player = Owner(State);
            if (player == null || Game.PlayerAnimation == null || Game.IsAiming == null)
                return;

            object animation = Game.PlayerAnimation.Get(player);
            if (animation != null)
                NoteCameraUpdate((bool)Game.IsAiming.Get(animation));
        }

        // The movement context keeps its own copy of the limits, and that copy is what stops the turn.
        private static void ApplyToContext(object state)
        {
            object context = Game.StateContext?.Get(state);
            if (context == null)
                return;

            Game.ContextYawLimit?.Set(context, YawLimit);
            Game.ContextPitchLimit?.Set(context, PitchLimit);
            Game.ContextPitchTargetLimit?.Set(context, PitchLimit);
        }

        private static void UpdateLimits(object state)
        {
            _widened = Settings.WiderLimits.Value;
            Vector2 yaw = Widen(_baseYaw, _widened ? Settings.ExtraLeftRightAngle.Value : 0f);
            YawLimit = new Vector2 { x = yaw.x + _yawShift, y = yaw.y + _yawShift };
            PitchLimit = Widen(_basePitch, _widened ? Settings.ExtraUpDownAngle.Value : 0f);
            ApplyToContext(state);
        }

        /// <summary>
        /// A heading of 10 degrees is the same direction as 370, but the game compares the plain numbers, so with
        /// limits of 340 to 400 it throws you to the far left. Run before the game clamps a turn.
        /// </summary>
        public static void AlignYaw(object state)
        {
            if (!HasLimits || Game.StateContext == null || Game.ContextRotation == null)
                return;

            object context = Game.StateContext.Get(state);
            if (context == null)
                return;

            float heading = ((Vector2)Game.ContextRotation.Get(context)).x;
            float middle = (_baseYaw.x + _baseYaw.y) * 0.5f;
            float shift = 360f * MathF.Round((heading - middle) / 360f);
            if (shift == _yawShift)
                return;

            _yawShift = shift;
            UpdateLimits(state);
        }

        // Each limit is a (min, max) pair of angles.
        private static Vector2 Widen(Vector2 limit, float extra)
        {
            return new Vector2 { x = limit.x - extra, y = limit.y + extra };
        }

        private static void Entered(object state)
        {
            object player = Owner(state);
            if (player != null && Game.IsYourPlayer != null && !(bool)Game.IsYourPlayer.Get(player))
                return;

            State = state;
            HasLimits = false;

            object weapon = Game.StateWeapon?.Get(state);
            if (weapon == null || Game.WeaponYawLimit == null || Game.WeaponPitchLimit == null)
                return;

            _baseYaw = (Vector2)Game.WeaponYawLimit.Get(weapon);
            _basePitch = (Vector2)Game.WeaponPitchLimit.Get(weapon);
            HasLimits = true;
            _yawShift = 0f;
            UpdateLimits(state);
            AlignYaw(state);
        }

        private sealed class EnterPatch : ModulePatch
        {
            public EnterPatch() : base(Plugin.Guid) { }

            protected override MethodBase GetTargetMethod() => Game.StationaryEnter;

            [PatchPostfix]
            private static void Postfix(object __instance)
            {
                try
                {
                    Entered(__instance);
                }
                catch (Exception e)
                {
                    Plugin.Fail("Turret.Entered", e);
                }
            }
        }

        private sealed class ExitPatch : ModulePatch
        {
            public ExitPatch() : base(Plugin.Guid) { }

            protected override MethodBase GetTargetMethod() => Game.StationaryExit;

            [PatchPrefix]
            private static void Prefix(object __instance)
            {
                if (!Game.Same(State, __instance))
                    return;

                State = null;
                HasLimits = false;
            }
        }
    }
}
