using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Camera changes while aiming a turret: the closer sight position.
    /// </summary>
    internal static class View
    {
        // How far the camera moves toward the sight, in meters.
        private const float SightOffset = 0.05f;

        private static Transform _shiftedCamera;
        private static Vector3 _appliedShift;
        private static object _animation;
        private static float _offset;

        public static void Install()
        {
            if (Game.StationaryCamera != null && Game.HandsContainer != null &&
                Game.CameraTransform != null && Game.IsAiming != null)
            {
                Plugin.Enable(new CameraPatch());
            }

        }

        // The turret camera eases from wherever it is now, so a constant shift would pile up every frame. Take
        // last frame's shift off before the game updates the camera and put it back afterwards.
        private static void BeforeCamera()
        {
            if (_shiftedCamera == null)
                return;

            _shiftedCamera.localPosition = VMath.Sub(_shiftedCamera.localPosition, _appliedShift);
            _shiftedCamera = null;
        }

        private static void AfterCamera(object __instance)
        {
            try
            {
                bool aiming = (bool)Game.IsAiming.Get(__instance);
                Turret.NoteCameraUpdate(aiming);

                // Looked up once per weapon, not every frame.
                if (!Game.Same(__instance, _animation) || Turret.HandsCamera == null)
                {
                    _animation = __instance;
                    object hands = Game.HandsContainer.Get(__instance);
                    Turret.HandsCamera = hands == null ? null : Game.CameraTransform.Get(hands) as Transform;
                }
                Transform camera = Turret.HandsCamera;

                float target = aiming && Settings.CloserView.Value ? SightOffset : 0f;
                _offset = Zoom.Approach(_offset, target, 0.0005f);
                if (_offset == 0f || camera == null)
                    return;

                _appliedShift = VMath.V(0f, 0f, _offset);
                camera.localPosition = VMath.Add(camera.localPosition, _appliedShift);
                _shiftedCamera = camera;
            }
            catch (Exception e)
            {
                Plugin.Fail("View.StationaryCameraPostfix", e);
            }
        }

        private sealed class CameraPatch : ModulePatch
        {
            public CameraPatch() : base(Plugin.Guid) { }

            protected override MethodBase GetTargetMethod() => Game.StationaryCamera;

            [PatchPrefix]
            private static void Prefix() => BeforeCamera();

            [PatchPostfix]
            private static void Postfix(object __instance) => AfterCamera(__instance);
        }

    }
}
