using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Mouse wheel zoom on turrets. It narrows the field of view rather than drawing a real scope picture.
    /// </summary>
    internal static class Zoom
    {
        private static float _aimFov;

        public static float Level { get; private set; } = 1f;

        /// <summary>True while we call CameraManager.SetFov ourselves, so our own patch ignores it.</summary>
        public static bool Applying { get; private set; }

        /// <summary>Turning speed is divided by this so a zoomed view is not twitchy.</summary>
        public static float SensitivityDivisor
        {
            get
            {
                bool scaling = Settings.ZoomEnabled.Value && Settings.ScaleSensitivityWithZoom.Value && Turret.Aiming;
                return scaling ? Mathf.Max(1f, Level) : 1f;
            }
        }

        /// <summary>Takes the field of view the game wants and returns the zoomed one.</summary>
        public static float AimFov(float fov)
        {
            _aimFov = fov;
            return Settings.ZoomEnabled.Value ? Narrow(fov, Level) : fov;
        }

        public static void Tick()
        {
            float min = Settings.MinZoom.Value;
            float max = Mathf.Max(min, Settings.MaxZoom.Value);

            if (!Turret.Mounted)
            {
                Level = min;
                return;
            }

            Level = Mathf.Clamp(Level, min, max);
            if (!Settings.ZoomEnabled.Value || !Turret.Aiming)
                return;

            float scroll = Input.mouseScrollDelta.y;
            if (scroll == 0f)
                return;

            float next = Mathf.Clamp(Level + Mathf.Sign(scroll) * Settings.ZoomStep.Value, min, max);
            if (Mathf.Approximately(next, Level))
                return;

            Level = next;
            Refresh();
        }

        // The game only sets the aiming field of view when you start aiming, so push changes in ourselves.
        private static void Refresh()
        {
            if (_aimFov <= 0f || Game.CameraInstance == null || Game.SetFov == null)
                return;

            object manager = Game.CameraInstance.GetValue(null, null);
            if (manager == null)
                return;

            Applying = true;
            try
            {
                Game.SetFov.Invoke(manager, new object[] { Narrow(_aimFov, Level), 1f, false });
            }
            finally
            {
                Applying = false;
            }
        }

        private static float Narrow(float fov, float zoom)
        {
            float halfAngle = Mathf.Atan(Mathf.Tan(fov * Mathf.Deg2Rad * 0.5f) / zoom);
            return Mathf.Max(3f, halfAngle * 2f * Mathf.Rad2Deg);
        }
    }
}
