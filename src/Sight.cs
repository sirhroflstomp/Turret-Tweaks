using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Finds the line of sight when looking down a turret's sight. Camera.main stays level while the barrel
    /// elevates, so it is no use here. The sight is whichever camera is turning with the barrel.
    /// </summary>
    internal static class Sight
    {
        // The sight is only a few degrees off the barrel. A camera further off than this is not following it.
        private const float MaxOffsetDegrees = 12f;

        // The sight is near the muzzle. Cameras further away than this belong to something else.
        private const float MaxDistance = 5f;

        private static Camera _camera;

        /// <summary>Returns the sight line if some camera is following the barrel.</summary>
        public static bool TryGet(Vector3 muzzle, Vector3 barrel, out Vector3 origin, out Vector3 direction)
        {
            if (_camera == null || !Fits(_camera.transform, muzzle, barrel) || !_camera.isActiveAndEnabled)
                _camera = Scan(muzzle, barrel);

            Transform source = _camera != null ? _camera.transform : null;
            if (source == null)
            {
                Transform hands = Turret.HandsCamera;
                if (hands != null && Fits(hands, muzzle, barrel))
                    source = hands;
            }

            if (source == null)
            {
                origin = muzzle;
                direction = barrel;
                return false;
            }

            origin = source.position;
            direction = source.forward;
            return true;
        }

        private static bool Fits(Transform t, Vector3 muzzle, Vector3 barrel)
        {
            return Vector3.Angle(t.forward, barrel) <= MaxOffsetDegrees && Vector3.Distance(t.position, muzzle) <= MaxDistance;
        }

        // A camera rendering to a texture is the sight picture itself. Otherwise take the deepest one that fits.
        private static Camera Scan(Vector3 muzzle, Vector3 barrel)
        {
            Camera best = null;
            float bestScore = float.MinValue;

            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null || !Fits(camera.transform, muzzle, barrel))
                    continue;

                float score = (camera.targetTexture != null ? 1000f : 0f) + camera.depth;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = camera;
                }
            }
            return best;
        }
    }
}
