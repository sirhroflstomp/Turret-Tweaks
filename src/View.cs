using System;
using HarmonyLib;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Camera changes while aiming a turret: the closer sight position and the narrower field of view.
    /// </summary>
    internal static class View
    {
        private static Transform _shiftedCamera;
        private static Vector3 _appliedShift;
        private static object _animation;

        public static void Install(Harmony harmony)
        {
            if (Game.StationaryCamera != null && Game.HandsContainer != null &&
                Game.CameraTransform != null && Game.IsAiming != null)
            {
                harmony.Patch(Game.StationaryCamera,
                    prefix: new HarmonyMethod(typeof(View), nameof(StationaryCameraPrefix)),
                    postfix: new HarmonyMethod(typeof(View), nameof(StationaryCameraPostfix)));
            }

            if (Game.SetFov != null)
                harmony.Patch(Game.SetFov, prefix: new HarmonyMethod(typeof(View), nameof(SetFovPrefix)));
        }

        // The turret camera eases from wherever it is now, so a constant shift would pile up every frame. Take
        // last frame's shift off before the game updates the camera and put it back afterwards.
        public static void StationaryCameraPrefix()
        {
            if (_shiftedCamera == null)
                return;

            _shiftedCamera.localPosition -= _appliedShift;
            _shiftedCamera = null;
        }

        public static void StationaryCameraPostfix(object __instance)
        {
            try
            {
                bool aiming = (bool)Game.IsAiming.GetValue(__instance, null);
                Turret.NoteCameraUpdate(aiming);

                // Looked up once per weapon, not every frame.
                if (!ReferenceEquals(__instance, _animation) || Turret.HandsCamera == null)
                {
                    _animation = __instance;
                    object hands = Game.HandsContainer.GetValue(__instance);
                    Turret.HandsCamera = hands == null ? null : Game.CameraTransform.GetValue(hands) as Transform;
                }
                Transform camera = Turret.HandsCamera;

                float offset = Settings.SightForwardOffset.Value;
                if (!aiming || offset == 0f || camera == null)
                    return;

                _appliedShift = new Vector3(0f, 0f, offset);
                camera.localPosition += _appliedShift;
                _shiftedCamera = camera;
            }
            catch (Exception e)
            {
                Plugin.Fail("View.StationaryCameraPostfix", e);
            }
        }

        // CameraManager.SetFov(fov, speed, reset): the last argument is false for the zoom-in when aiming.
        public static void SetFovPrefix(ref float __0, bool __2)
        {
            if (__2 || Zoom.Applying)
                return;
            if (!Turret.Mounted && !Turret.CameraRunning)
                return;

            __0 = Zoom.AimFov(Mathf.Max(5f, __0 - Settings.AimFovReduction.Value));
        }
    }
}
