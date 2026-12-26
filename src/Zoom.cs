using System;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// The closer view and mouse wheel zoom: both narrow your view while aiming a turret. The zoom
    /// can instead narrow only the picture inside the AGS scope.
    /// </summary>
    internal static class Zoom
    {
        private const float ZoomStep = 0.5f;

        // How quickly the view eases to a new field of view. About a quarter of a second to get there.
        private const float Ease = 12f;

        /// <summary>Moves a value part of the way to its target, the same at any frame rate.</summary>
        internal static float Approach(float value, float target, float closeEnough)
        {
            float next = value + (target - value) * (1f - MathF.Exp(-Ease * Time.unscaledDeltaTime));
            return MathF.Abs(target - next) < closeEnough ? target : next;
        }

        // A camera whose field of view we change, remembering what the game wanted it to be.
        private sealed class Narrowed
        {
            private Camera _camera;
            private float _base;
            private float _set;
            private float _reduction;
            private float _level = 1f;
            private bool _occlusion;

            // Targets of no reduction and a level of 1 ease back out, then let go of the camera.
            public void Apply(bool picture, float reduction, float level)
            {
                bool wanted = reduction > 0f || level > 1f;
                if (!wanted && _camera == null)
                    return;

                if (_camera == null || !_camera.isActiveAndEnabled)
                {
                    Release();
                    // Looking for the camera allocates, so not every frame while there is none.
                    if (Time.frameCount % 10 != 0)
                        return;
                    _camera = FindCamera(picture);
                    if (_camera == null)
                        return;
                    _base = _set = _camera.fieldOfView;
                    _occlusion = _camera.useOcclusionCulling;
                    if (picture)
                        _camera.useOcclusionCulling = false;
                }

                // A value other than ours means the game set a new one.
                float current = _camera.fieldOfView;
                if (MathF.Abs(current - _set) > 0.01f)
                    _base = current;

                _reduction = Approach(_reduction, reduction, 0.05f);
                _level = Approach(_level, level, 0.005f);
                if (!wanted && _reduction == 0f && _level == 1f)
                {
                    Release();
                    return;
                }

                // The scope's own field of view is already very narrow, so only the main view is cut down first.
                float aimed = _reduction > 0f ? Math.Max(5f, _base - _reduction) : _base;
                _set = Narrow(aimed, _level);
                _camera.fieldOfView = _set;
            }

            public void Release()
            {
                if (_camera == null)
                    return;

                _camera.fieldOfView = _base;
                _camera.useOcclusionCulling = _occlusion;
                _camera = null;
                _reduction = 0f;
                _level = 1f;
            }
        }

        private static readonly Narrowed View = new Narrowed();
        private static readonly Narrowed SightPicture = new Narrowed();

        private static float _guiScroll;
        private static bool _legacyWorks;

        public static float Level { get; private set; } = 1f;

        /// <summary>Turning speed is divided by this so a zoomed view is not twitchy.</summary>
        public static float SensitivityDivisor
        {
            get
            {
                bool scaling = Settings.WheelZoom.Value && Turret.Aiming;
                return scaling ? Math.Max(1f, Level) : 1f;
            }
        }

        /// <summary>Wheel movement seen by the GUI, for when the game's input reports none.</summary>
        public static void NoteGuiScroll(float amount)
        {
            _guiScroll = amount;
        }

        public static void Tick()
        {
            if (!Turret.Mounted)
            {
                Level = 1f;
                _guiScroll = 0f;
                return;
            }

            float scroll = ReadScroll();
            float max = Settings.MaxZoom.Value;
            if (scroll != 0f && Settings.WheelZoom.Value && Turret.Aiming)
                Level += MathF.Sign(scroll) * ZoomStep;
            Level = Math.Clamp(Level, 1f, max);
        }

        /// <summary>Runs after the game has updated its cameras.</summary>
        public static void LateTick()
        {
            bool aiming = Turret.Mounted && Turret.Aiming;
            float reduction = aiming && Settings.CloserView.Value ? Settings.ViewNarrowing.Value : 0f;
            float level = aiming && Settings.WheelZoom.Value ? Level : 1f;

            bool pictureZoom = false;
            if (aiming && Settings.ZoomStyle.Value == ZoomMode.PictureInPicture)
            {
                // Looking for the barrel also works out which weapon this is.
                Vector3 muzzle, direction;
                Barrel.TryGet(out muzzle, out direction);
                pictureZoom = Barrel.FiresGrenades;
            }

            View.Apply(false, reduction, pictureZoom ? 1f : level);
            SightPicture.Apply(true, 0f, pictureZoom ? level : 1f);
        }

        // The sight picture is drawn by a camera that renders to a texture. Your view is the game's FPS camera.
        internal static Camera FindCamera(bool picture)
        {
            var cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null)
                    continue;

                if ((camera.targetTexture != null) == picture &&
                    camera.name.IndexOf(picture ? "Optic" : "FPS Camera", StringComparison.OrdinalIgnoreCase) >= 0)
                    return camera;
            }
            return null;
        }

        private static float ReadScroll()
        {
            float gui = _guiScroll;
            _guiScroll = 0f;

            float legacy = Input.mouseScrollDelta.y;
            if (legacy != 0f)
                _legacyWorks = true;

            return _legacyWorks ? legacy : gui;
        }

        private static float Narrow(float fov, float zoom)
        {
            float halfAngle = MathF.Atan(MathF.Tan(fov * VMath.Deg2Rad * 0.5f) / zoom);
            return Math.Max(0.5f, halfAngle * 2f * VMath.Rad2Deg);
        }
    }
}
