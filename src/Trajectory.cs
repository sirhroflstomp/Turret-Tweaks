using System.Collections.Generic;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Draws where a grenade fired right now would go: a line from the muzzle to the landing point, plus a circle
    /// for the blast. It uses the same aim and physics as the real shot (Ballistics.Solve), so the two match.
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
        private const float FiringInterval = 0.25f;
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

        // The circle is only drawn on ground that is roughly level (this is the cosine of the steepest slope).
        private const float MinLevelNormal = 0.9f;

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
        private static Vector3[] _positions = new Vector3[MaxSteps + 2];

        private static LineRenderer _arc;
        private static LineRenderer _ring;
        private static Material _material;

        private static float _presence;
        private static float _mountedAt;
        private static bool _wasMounted;
        private static float _shownAlpha = -1f;

        private static Vector3 _landingNormal = Vector3.up;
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
            if (mounted && !_wasMounted)
            {
                _mountedAt = Time.unscaledTime;
                Barrel.Reset();
            }
            _wasMounted = mounted;

            Vector3 muzzle = Vector3.zero;
            Vector3 barrel = Vector3.forward;
            bool show = Settings.ShowArc.Value && mounted && !Turret.Aiming && Time.unscaledTime - _mountedAt >= MountDelay &&
                Barrel.TryGet(out muzzle, out barrel);

            FadePresence(show);
            if (_presence <= 0.001f)
            {
                Hide();
                return;
            }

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

            float radius = Settings.SplashRadius.Value > 0f ? Settings.SplashRadius.Value : Ballistics.SplashRadius;
            float speed = Ballistics.LastSpeed > 0f ? Ballistics.LastSpeed : (Barrel.FiresGrenades ? Settings.GrenadeSpeed.Value : BulletSpeed);

            // Only grenades explode, so bullet guns get just the line.
            bool blast = Barrel.FiresGrenades && speed < Ballistics.MaxCompensatedSpeed;

            Color color = Settings.ArcColor.Value;
            float opacity = Settings.ArcOpacity.Value;
            float ringOpacity = Settings.SplashOpacity.Value;
            bool restyle = color != _styledColor || !Mathf.Approximately(opacity, _styledOpacity);
            if (restyle || !Mathf.Approximately(ringOpacity, _styledRing))
            {
                _styledRing = ringOpacity;
                SetOpacity(_ring, color, ringOpacity);
            }

            float stamp = speed + Settings.ArcExaggeration.Value * 3f + radius * 11f + (blast ? 0.25f : 0f);

            // Skip the rebuild unless something moved or a setting changed.
            bool changed = restyle || !_arc.enabled || !Mathf.Approximately(stamp, _builtStamp) ||
                (muzzle - _builtMuzzle).sqrMagnitude > 0.0004f || Vector3.Angle(barrel, _builtDirection) > 0.1f;
            if (!changed && Time.unscaledTime - _lastBuild < IdleRefreshInterval)
                return;

            _lastBuild = Time.unscaledTime;
            _builtMuzzle = muzzle;
            _builtDirection = barrel;
            _builtStamp = stamp;

            long started = Perf.Start();

            // Same aim as the real shot.
            Aim aim = Ballistics.Solve(muzzle, barrel, speed);
            Simulate(muzzle, aim.Direction * speed);
            Stretch(Settings.ArcExaggeration.Value);

            if (_positions.Length < Points.Count)
                _positions = new Vector3[Points.Count];
            Points.CopyTo(_positions);
            _arc.positionCount = Points.Count;
            _arc.SetPositions(_positions);
            Style(color, opacity, restyle);
            _arc.enabled = true;

            // The circle lies flat, so skip it on slopes and for guns without explosive rounds.
            if (blast && _landed && _landingNormal.y >= MinLevelNormal)
                DrawRing(Points[Points.Count - 1], radius);
            else
                _ring.enabled = false;

            Perf.Stop("arc rebuild", started);
        }

        // Eases the overall visibility toward shown or hidden. It's a tint on the shared material, so the arc and the
        // circle fade together and keep their own opacity settings.
        private static void FadePresence(bool show)
        {
            float step = Time.unscaledDeltaTime;
            if (show)
                _presence = Mathf.Min(1f, _presence + step / FadeInSeconds);
            else
                _presence = Mathf.Max(0f, _presence - step / (Turret.Aiming ? SightFadeOutSeconds : FadeOutSeconds));

            if (_material != null && !Mathf.Approximately(_presence, _shownAlpha))
            {
                _shownAlpha = _presence;
                _material.color = new Color(1f, 1f, 1f, _presence);
            }
        }

        // Sets the taper (thin at the muzzle, full width a few meters along) and the fade-in from zero opacity.
        private static void Style(Color color, float opacity, bool force)
        {
            float length = 0f;
            for (int i = 1; i < Points.Count; i++)
                length += Vector3.Distance(Points[i - 1], Points[i]);

            if (!force && Mathf.Abs(length - _styledLength) < 0.02f * length)
                return;

            _styledLength = length;
            _styledColor = color;
            _styledOpacity = opacity;

            float taper = length > 0.01f ? Mathf.Clamp(TaperMeters / length, 0.001f, 0.5f) : 0.5f;
            _arc.widthMultiplier = ArcWidth;
            _arc.widthCurve = new AnimationCurve(new Keyframe(0f, MuzzleWidthFraction), new Keyframe(taper, 1f), new Keyframe(1f, 1f));

            float fade = length > 0.01f ? Mathf.Clamp(FadeMeters / length, 0.001f, 0.9f) : 0.5f;
            float scale = 1f / Mathf.Log(1f + FadeCurve);
            for (int i = 0; i < FadeSteps.Length; i++)
            {
                float alpha = opacity * Mathf.Log(1f + FadeCurve * FadeSteps[i]) * scale;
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

            Vector3 lifted = center + Vector3.up * 0.1f;
            for (int i = 0; i < RingPoints; i++)
            {
                float angle = i * (2f * Mathf.PI / RingPoints);
                _ring.SetPosition(i, lifted + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
            }
            _ring.enabled = true;
        }

        // Walks the grenade forward until it hits something or drops a long way below the muzzle.
        private static void Simulate(Vector3 origin, Vector3 velocity)
        {
            Points.Clear();
            Points.Add(origin);
            _landingNormal = Vector3.up;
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
                    if ((position - origin).sqrMagnitude > IgnoreCollisionsWithin * IgnoreCollisionsWithin)
                    {
                        clear = true;
                        lastChecked = position;
                    }
                    continue;
                }

                if ((position - lastChecked).sqrMagnitude < CheckLength * CheckLength)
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

        // Bows the path away from the straight start-to-landing line. The two ends do not move.
        private static void Stretch(float factor)
        {
            if (factor <= 1.001f || Points.Count < 3)
                return;

            Vector3 start = Points[0];
            Vector3 chord = Points[Points.Count - 1] - start;
            float length = chord.sqrMagnitude;
            if (length < 1f)
                return;

            for (int i = 1; i < Points.Count - 1; i++)
            {
                float along = Mathf.Clamp01(Vector3.Dot(Points[i] - start, chord) / length);
                Vector3 onChord = start + chord * along;
                Points[i] = onChord + (Points[i] - onChord) * factor;
            }
        }

        private static void Hide()
        {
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
                _material.color = new Color(1f, 1f, 1f, _presence);
            }

            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);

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
