using System;
using System.Collections.Generic;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Draws where a grenade fired right now would go: a line from the muzzle to the landing point, plus a circle
    /// for the blast.
    /// Hidden while looking down the sight so it doesn't get in the way.
    /// </summary>
    internal static class Trajectory
    {
        private const int MaxSteps = 600;

        // How much path each collision check covers. Bigger is cheaper, and the landing point is still exact.
        private const float CheckLength = 40f;

        // The turret has its own colliders, so don't check for hits this close to the muzzle.
        private const float IgnoreCollisionsWithin = 6f;

        // How often the arc is rebuilt, and only when the barrel moved. Recoil keeps the barrel moving while firing,
        // so it backs off then to leave the frame time for the shooting.
        private const float RefreshInterval = 1f / 30f;
        private const float FiringInterval = 0.1f;
        private const float FiringWindow = 0.5f;
        private const float IdleRefreshInterval = 0.5f;

        // The line starts about as thin as the barrel and widens to full width over this distance.
        private const float TaperMeters = 4f;
        private const float MuzzleWidthFraction = 0.35f;
        private const float ArcWidth = 0.08f;

        // It also fades in from nothing over this distance, fast at first and then easing off.
        private const float FadeMeters = 14f;
        private const float FadeCurve = 9f;

        private const int RingPoints = 48;
        private const float RingOpacity = 0.4f;
        private const int DensePoints = 8;

        // The circle shows only where the round lands on ground: not too steep, and with ground around it.
        private const float MinGroundNormal = 0.7f;
        private const float GroundProbe = 1.5f;
        private const float RingFadeInSeconds = 0.2f;
        private const float RingFadeOutSeconds = 0.08f;

        private static bool _ringWanted;
        private static float _ringFade;

        // Muzzle speed to assume for the DShK until it has fired.
        private const float BulletSpeed = 850f;

        // Stay hidden for a second after mounting while the barrel and camera settle, then fade in. Fade out on
        // dismount, and faster when looking down the sight.
        private const float MountDelay = 1f;
        private const float FadeInSeconds = 0.5f;
        private const float FadeOutSeconds = 0.4f;
        private const float SightFadeOutSeconds = 0.12f;

        private static readonly float[] FadeSteps = { 0f, 0.04f, 0.1f, 0.2f, 0.38f, 0.62f, 1f };
        private static readonly GradientColorKey[] ColorKeys = new GradientColorKey[2];
        private static readonly GradientAlphaKey[] AlphaKeys = new GradientAlphaKey[8];
        private static readonly Gradient Fade = new Gradient();

        private static readonly List<Vector3> Points = new List<Vector3>();

        private static LineRenderer _arc;
        private static LineRenderer _ring;
        private static Material _material;

        private static float _presence;
        private static float _mountedAt;
        private static bool _wasMounted;
        private static float _shownAlpha = -1f;

        private static Vector3 _landingNormal = VMath.V(0f, 1f, 0f);
        private static bool _landed;

        private static float _lastBuild = -1000f;
        private static Vector3 _builtMuzzle;
        private static Vector3 _builtDirection;
        private static float _builtStamp;

        private static Color _styledColor;
        private static float _styledOpacity = -1f;
        private static float _styledLength = -1f;
        private static float _styledRing = -1f;

        public static void Tick()
        {
            bool mounted = Turret.Mounted;
            if (!mounted && _presence <= 0f)
            {
                _wasMounted = false;
                return;
            }

            if (mounted && !_wasMounted)
            {
                _mountedAt = Time.unscaledTime;
                Barrel.Reset();
            }
            _wasMounted = mounted;

            Vector3 muzzle = VMath.V(0f, 0f, 0f);
            Vector3 barrel = VMath.V(0f, 0f, 1f);
            bool show = Settings.ShowArc.Value && mounted && !Turret.Aiming && Time.unscaledTime - _mountedAt >= MountDelay &&
                Barrel.TryGet(out muzzle, out barrel);

            FadePresence(show);
            if (_presence <= 0.001f)
            {
                _presence = 0f;
                Hide();
                return;
            }

            FadeRing();

            // Fading out, so leave the arc where it is.
            if (!show)
                return;

            float interval = Time.unscaledTime - Barrel.LastShotTime < FiringWindow ? FiringInterval : RefreshInterval;
            if (Time.unscaledTime - _lastBuild < interval)
                return;

            EnsureLine(ref _arc, "TurretTweaks arc", ArcWidth, false);
            EnsureLine(ref _ring, "TurretTweaks splash", 0.2f, true);
            if (_arc == null || _ring == null)
                return;

            float radius = Ballistics.SplashRadius;
            float speed = Ballistics.LastSpeed > 0f ? Ballistics.LastSpeed : (Barrel.FiresGrenades ? Ballistics.GrenadeSpeed : BulletSpeed);

            // Only grenades explode, so bullet guns get just the line.
            bool blast = Settings.BlastCircle.Value && Barrel.FiresGrenades && speed < Ballistics.MaxCompensatedSpeed;

            Color color = Settings.ArcColor.Value;
            float opacity = Settings.ArcOpacity.Value;
            float ringOpacity = RingOpacity;
            bool restyle = color != _styledColor || !(MathF.Abs(opacity - _styledOpacity) < 0.0001f);
            if (restyle || !(MathF.Abs(ringOpacity - _styledRing) < 0.0001f))
            {
                _styledRing = ringOpacity;
                SetOpacity(_ring, color, ringOpacity * _ringFade);
            }

            float stamp = speed + radius * 11f + (blast ? 0.25f : 0f);

            // Skip the rebuild unless something moved or a setting changed.
            bool changed = restyle || !_arc.enabled || !(MathF.Abs(stamp - _builtStamp) < 0.0001f) ||
                VMath.SqrLength(VMath.Sub(muzzle, _builtMuzzle)) > 0.0004f || VMath.Angle(barrel, _builtDirection) > 0.1f;
            if (!changed && Time.unscaledTime - _lastBuild < IdleRefreshInterval)
                return;

            _lastBuild = Time.unscaledTime;
            _builtMuzzle = muzzle;
            _builtDirection = barrel;
            _builtStamp = stamp;

            Simulate(muzzle, VMath.Mul(barrel, speed));
            Draw();
            Style(color, opacity, restyle);
            _arc.enabled = true;

            // The circle always follows the end of the path, also while it is fading out.
            if (blast)
                DrawRing(Points[Points.Count - 1], radius);
            _ringWanted = blast && _landed && OnGround(Points[Points.Count - 1]);
        }

        private static bool OnGround(Vector3 point)
        {
            if (_landingNormal.y < MinGroundNormal)
                return false;

            // A lamppost or railing has a level top but nothing beside it.
            int supported = 0;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * MathF.PI * 0.5f;
                Vector3 above = VMath.V(point.x + MathF.Cos(angle) * GroundProbe, point.y + 1.5f,
                    point.z + MathF.Sin(angle) * GroundProbe);

                RaycastHit hit;
                if (Physics.Raycast(above, VMath.V(0f, -1f, 0f), out hit, 3f, Ballistics.WorldMask))
                    supported++;
            }
            return supported >= 3;
        }

        private static void FadeRing()
        {
            if (_ring == null)
                return;

            float step = Time.unscaledDeltaTime / (_ringWanted ? RingFadeInSeconds : RingFadeOutSeconds);
            float fade = Math.Clamp(_ringFade + (_ringWanted ? step : -step), 0f, 1f);
            if (MathF.Abs(fade - _ringFade) > 0.0001f)
            {
                _ringFade = fade;
                SetOpacity(_ring, Settings.ArcColor.Value, RingOpacity * fade);
            }
            _ring.enabled = fade > 0f && _ring.positionCount > 0;
        }

        // Eases the overall visibility toward shown or hidden. It's a tint on the shared material, so the arc and the
        // circle fade together and keep their own opacity settings.
        private static void FadePresence(bool show)
        {
            float step = Time.unscaledDeltaTime;
            if (show)
                _presence = MathF.Min(1f, _presence + step / FadeInSeconds);
            else
                _presence = MathF.Max(0f, _presence - step / (Turret.Aiming ? SightFadeOutSeconds : FadeOutSeconds));

            if (_material != null && !(MathF.Abs(_presence - _shownAlpha) < 0.0001f))
            {
                _shownAlpha = _presence;
                _material.color = new Color { r = 1f, g = 1f, b = 1f, a = _presence };
            }
        }

        // Sets the taper (thin at the muzzle, full width a few meters along) and the fade-in from zero opacity.
        private static void Style(Color color, float opacity, bool force)
        {
            float length = 0f;
            for (int i = 1; i < Points.Count; i++)
                length += VMath.Distance(Points[i - 1], Points[i]);

            if (!force && MathF.Abs(length - _styledLength) < (Time.unscaledTime - Barrel.LastShotTime < FiringWindow ? 0.15f : 0.02f) * length)
                return;

            _styledLength = length;
            _styledColor = color;
            _styledOpacity = opacity;

            float taper = length > 0.01f ? Math.Clamp(TaperMeters / length, 0.001f, 0.5f) : 0.5f;
            _arc.widthMultiplier = ArcWidth;
            _arc.widthCurve = new AnimationCurve(new Keyframe(0f, MuzzleWidthFraction), new Keyframe(taper, 1f), new Keyframe(1f, 1f));

            float fade = length > 0.01f ? Math.Clamp(FadeMeters / length, 0.001f, 0.9f) : 0.5f;
            float scale = 1f / MathF.Log(1f + FadeCurve);
            for (int i = 0; i < FadeSteps.Length; i++)
            {
                float alpha = opacity * MathF.Log(1f + FadeCurve * FadeSteps[i]) * scale;
                AlphaKeys[i] = new GradientAlphaKey(alpha, fade * FadeSteps[i]);
            }
            AlphaKeys[FadeSteps.Length] = new GradientAlphaKey(opacity, 1f);

            ColorKeys[0] = new GradientColorKey(color, 0f);
            ColorKeys[1] = new GradientColorKey(color, 1f);
            Fade.SetKeys(ColorKeys, AlphaKeys);
            _arc.colorGradient = Fade;
        }

        // Flat circle around the landing point, as wide as the blast.
        private static void DrawRing(Vector3 center, float radius)
        {
            if (_ring.positionCount != RingPoints)
                _ring.positionCount = RingPoints;

            Vector3 lifted = VMath.V(center.x, center.y + 0.1f, center.z);
            for (int i = 0; i < RingPoints; i++)
            {
                float angle = i * (2f * MathF.PI / RingPoints);
                _ring.SetPosition(i, VMath.V(lifted.x + MathF.Cos(angle) * radius, lifted.y, lifted.z + MathF.Sin(angle) * radius));
            }
        }

        /// <summary>Where a grenade leaving along the barrel now would hit.</summary>
        public static Vector3 PredictImpact(Vector3 muzzle, Vector3 barrel, float speed)
        {
            Simulate(muzzle, VMath.Mul(barrel, speed));
            return Points[Points.Count - 1];
        }

        // Walks the round forward until it hits something or drops a long way below the muzzle.
        private static void Simulate(Vector3 origin, Vector3 velocity)
        {
            Points.Clear();
            Points.Add(origin);
            _landingNormal = VMath.V(0f, 1f, 0f);
            _landed = false;

            Vector3 position = origin;
            Vector3 lastChecked = origin;
            bool clear = false;
            int mask = Ballistics.WorldMask;

            for (int step = 1; step <= MaxSteps; step++)
            {
                Ballistics.Step(ref position, ref velocity, Ballistics.TimeStep);
                Points.Add(position);

                if (position.y < origin.y - 500f)
                    return;

                if (mask == 0)
                    continue;

                // Skip the turret itself, then check once per CheckLength of path.
                if (!clear)
                {
                    if (VMath.SqrLength(VMath.Sub(position, origin)) > IgnoreCollisionsWithin * IgnoreCollisionsWithin)
                    {
                        clear = true;
                        lastChecked = position;
                    }
                    continue;
                }

                if (VMath.SqrLength(VMath.Sub(position, lastChecked)) < CheckLength * CheckLength)
                    continue;

                RaycastHit hit;
                if (Physics.Linecast(lastChecked, position, out hit, mask))
                {
                    Points[Points.Count - 1] = hit.point;
                    _landingNormal = hit.normal;
                    _landed = true;
                    return;
                }
                lastChecked = position;
            }
        }

        // Every point near the muzzle, where the line tapers and fades in, then one in three. Each point handed to
        // the line renderer is a call into the game.
        private static void Draw()
        {
            int last = Points.Count - 1;
            int count = 0;
            for (int i = 0; i < last; i += i < DensePoints ? 1 : 3)
                count++;

            _arc.positionCount = count + 1;
            int index = 0;
            for (int i = 0; i < last; i += i < DensePoints ? 1 : 3)
                _arc.SetPosition(index++, Points[i]);
            _arc.SetPosition(index, Points[last]);
        }

        private static void Hide()
        {
            _ringWanted = false;
            _ringFade = 0f;
            if (_arc != null && _arc.enabled)
                _arc.enabled = false;
            if (_ring != null && _ring.enabled)
                _ring.enabled = false;
        }

        private static void EnsureLine(ref LineRenderer line, string name, float width, bool loop)
        {
            if (line != null)
                return;

            if (_material == null)
            {
                Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Hidden/Internal-Colored");
                if (shader == null)
                    return;
                _material = new Material(shader);
                // Otherwise the game unloads it on the next scene change.
                _material.hideFlags = HideFlags.DontUnloadUnusedAsset;
                _material.color = new Color { r = 1f, g = 1f, b = 1f, a = _presence };
            }

            var go = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(go);

            line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _material;
            line.startWidth = width;
            line.endWidth = width;
            line.useWorldSpace = true;
            line.loop = loop;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
        }

        private static void SetOpacity(LineRenderer line, Color color, float opacity)
        {
            color.a = opacity;
            line.startColor = color;
            line.endColor = color;
        }
    }
}
