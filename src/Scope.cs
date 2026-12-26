using System;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Points the AGS scope's camera at where a grenade fired now would land, so the crosshair in the middle of the
    /// picture is on it. The grenade itself is left exactly as the game fires it.
    /// </summary>
    internal static class Scope
    {
        // Looking for the camera allocates, so don't do it every frame.
        private const int SearchFrames = 30;

        private static ScopeAim _aim;
        private static int _searched = -1000;

        /// <summary>Puts the helper on the scope camera once there is one.</summary>
        public static void Tick()
        {
            if (!Turret.Mounted || !Turret.Aiming || !Settings.ScopeZeroCorrection.Value ||
                Time.frameCount - _searched < SearchFrames || _aim != null)
                return;

            _searched = Time.frameCount;

            Camera camera = Zoom.FindCamera(true);
            if (camera == null)
                return;

            _aim = camera.gameObject.GetComponent<ScopeAim>();
            if (_aim == null)
                _aim = camera.gameObject.AddComponent<ScopeAim>();
        }
    }

    /// <summary>
    /// Keeps its camera turned to the landing point for as long as you aim. The game decides which enemies and props
    /// to show from where the camera points between frames, so turning it only while drawing hides them once
    /// zoomed in.
    /// </summary>
    public class ScopeAim : MonoBehaviour
    {
        private Quaternion _before;
        private bool _turned;

        // The flight is followed at most this often. Between times only the barrel's own movement is applied, which
        // costs next to nothing, so recoil doesn't set off a full trace every frame.
        private const float TraceInterval = 0.1f;
        private const float IdleInterval = 0.25f;

        // A range that suddenly differs by this fraction is probably a lamppost or a gap going past. It has to stay
        // that way for a while before the scope follows it: longer for something nearer.
        private const float SuddenChange = 0.2f;
        private const float NearerHold = 0.5f;
        private const float FartherHold = 0.2f;

        // How quickly the picture glides to a new correction.
        private const float Ease = 6f;

        // The correction is how far the view is turned from the barrel, up and sideways, in radians.
        private Vector3 _muzzle, _barrel;
        private float _speed, _range;
        private float _up, _side, _shownUp, _shownSide;
        private float _computed = -1000f;
        private float _changedAt = -1f;
        private int _usedFrame = -1000;

        public ScopeAim(IntPtr pointer) : base(pointer)
        {
        }

        public void LateUpdate() => Aim();

        // Again just before drawing, in case the game moved the camera after our update.
        public void OnPreCull() => Aim();

        public void OnDisable() => Restore();

        private void Aim()
        {
            try
            {
                if (!Turret.Mounted || !Turret.Aiming || !Settings.ScopeZeroCorrection.Value)
                {
                    Restore();
                    return;
                }

                Vector3 muzzle, barrel;
                if (!Barrel.TryGet(out muzzle, out barrel) || !Barrel.FiresGrenades)
                    return;

                float speed = Ballistics.LastSpeed > 0f ? Ballistics.LastSpeed : Ballistics.GrenadeSpeed;

                Transform view = transform;

                // Just started aiming: go straight to the right place.
                bool fresh = Time.frameCount - _usedFrame > 2;
                if (fresh)
                    _changedAt = -1f;

                float age = Time.unscaledTime - _computed;
                bool moved = VMath.SqrLength(VMath.Sub(muzzle, _muzzle)) > 0.0001f ||
                    VMath.SqrLength(VMath.Sub(barrel, _barrel)) > 1e-8f;
                if (fresh || speed != _speed || age > IdleInterval || (moved && age > TraceInterval))
                {
                    _muzzle = muzzle;
                    _barrel = barrel;
                    _speed = speed;
                    _computed = Time.unscaledTime;
                    Trace(muzzle, barrel, speed, view.position, fresh);
                }

                if (fresh)
                {
                    _shownUp = _up;
                    _shownSide = _side;
                }
                else if (_usedFrame != Time.frameCount)
                {
                    // Once a frame, although this runs twice.
                    float part = 1f - MathF.Exp(-Ease * Time.unscaledDeltaTime);
                    _shownUp += (_up - _shownUp) * part;
                    _shownSide += (_side - _shownSide) * part;
                }
                _usedFrame = Time.frameCount;

                float pitch = Pitch(barrel) + _shownUp;
                float heading = Heading(barrel) + _shownSide;
                Vector3 look = VMath.V(MathF.Sin(heading) * MathF.Cos(pitch), MathF.Sin(pitch),
                    MathF.Cos(heading) * MathF.Cos(pitch));

                if (!_turned)
                    _before = view.localRotation;
                view.rotation = Quaternion.LookRotation(look, view.up);
                _turned = true;
            }
            catch (Exception e)
            {
                Plugin.Fail("ScopeAim.Aim", e);
            }
        }

        // Follows the flight and works out the correction for where it ends.
        private void Trace(Vector3 muzzle, Vector3 barrel, float speed, Vector3 eye, bool accept)
        {
            Vector3 hit = Trajectory.PredictImpact(muzzle, barrel, speed);
            float range = VMath.Distance(muzzle, hit);

            if (!accept && MathF.Abs(range - _range) > SuddenChange * _range)
            {
                if (_changedAt < 0f)
                    _changedAt = Time.unscaledTime;
                if (Time.unscaledTime - _changedAt < (range < _range ? NearerHold : FartherHold))
                    return;
            }

            _changedAt = -1f;
            _range = range;

            Vector3 look = VMath.Normalize(VMath.Sub(hit, eye));
            _up = Pitch(look) - Pitch(barrel);
            float side = Heading(look) - Heading(barrel);
            _side = side - 2f * MathF.PI * MathF.Round(side / (2f * MathF.PI));
        }

        private static float Pitch(Vector3 direction) => MathF.Asin(Math.Clamp(direction.y, -1f, 1f));

        private static float Heading(Vector3 direction) => MathF.Atan2(direction.x, direction.z);

        private void Restore()
        {
            if (!_turned)
                return;

            _turned = false;
            transform.localRotation = _before;
            _usedFrame = -1000;
        }
    }
}
