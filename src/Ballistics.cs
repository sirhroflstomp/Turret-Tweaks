using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>The result of aiming: which way to fire, and the point it should come down on.</summary>
    internal struct Aim
    {
        public Vector3 Direction;

        /// <summary>Where the aim line hits the world, if it hits anything.</summary>
        public Vector3 Target;

        public bool Found;

        /// <summary>True if Direction was raised above the barrel line to reach Target.</summary>
        public bool Solved;
    }

    /// <summary>
    /// Flight model for slow rounds (AGS grenades) plus a few helpers for reading round data from the game.
    /// The shot and the arc both use the same model, so what you see is what you get.
    /// </summary>
    internal static class Ballistics
    {
        /// <summary>Anything faster than this (machine gun bullets) barely drops, so it's left alone.</summary>
        public const float MaxCompensatedSpeed = 300f;

        public const float TimeStep = 0.02f;
        public const float DefaultSplashRadius = 7f;

        // Measured from tracked AGS grenades. Gravity is the usual value and drag is tiny.
        private const float Gravity = 9.81f;
        private const float AirDrag = 0.0004f;

        private const float MaxRange = 1500f;

        // Start the aim ray a little ahead of the muzzle so it doesn't hit the turret itself.
        private const float RayStart = 1.5f;

        private static readonly string[] RadiusNames =
            { "MaxExplosionDistance", "ExplosionDistance", "ExplosionRadius", "MaxFragmentDistance", "FragmentRadius" };

        private static readonly Dictionary<Type, Dictionary<string, MemberInfo>> MemberCache =
            new Dictionary<Type, Dictionary<string, MemberInfo>>();

        private static int _worldMask = -1;
        private static object _splashTemplate;

        /// <summary>Muzzle speed of the last round fired from the turret, 0 until the first shot.</summary>
        public static float LastSpeed;

        /// <summary>How far the blast reaches in meters, taken from the round if it says.</summary>
        public static float SplashRadius = DefaultSplashRadius;

        public static int WorldMask
        {
            get
            {
                if (_worldMask < 0)
                    _worldMask = LayerMask.GetMask("HighPolyCollider", "LowPolyCollider", "Terrain");
                return _worldMask;
            }
        }

        /// <summary>
        /// Follows the barrel's line to whatever it hits and, for a slow round, raises the shot so it comes down there.
        /// With nothing to hit, the shot just leaves along the barrel.
        /// </summary>
        public static Aim Solve(Vector3 muzzle, Vector3 barrel, float speed)
        {
            return Solve(muzzle, barrel, speed, muzzle, barrel);
        }

        /// <summary>
        /// Same thing, but the point to hit is found along a separate ray. Looking down the sight, that's the line of
        /// sight, which isn't quite the barrel's. The shot still leaves from the muzzle.
        /// </summary>
        public static Aim Solve(Vector3 muzzle, Vector3 barrel, float speed, Vector3 rayOrigin, Vector3 rayDirection)
        {
            barrel.Normalize();
            rayDirection.Normalize();
            var aim = new Aim { Direction = barrel, Target = rayOrigin + rayDirection * MaxRange };

            RaycastHit hit;
            if (WorldMask == 0 || !Physics.Raycast(rayOrigin + rayDirection * RayStart, rayDirection, out hit, MaxRange, WorldMask))
                return aim;

            aim.Target = hit.point;
            aim.Found = true;

            bool slow = speed > 0f && speed < MaxCompensatedSpeed;
            if (!slow)
                return aim;

            Vector3 delta = hit.point - muzzle;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float distance = flat.magnitude;
            if (distance < 2f)
                return aim;

            Vector3 flatDirection = flat / distance;
            float pitch = SolvePitch(flatDirection, speed, distance, delta.y);
            aim.Direction = flatDirection * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            aim.Solved = true;
            return aim;
        }

        public static void Step(ref Vector3 position, ref Vector3 velocity, float dt)
        {
            Vector3 acceleration = Vector3.down * Gravity - velocity * (AirDrag * velocity.magnitude);
            velocity += acceleration * dt;
            position += velocity * dt;
        }

        /// <summary>Picks up the blast radius from a round. Only looks again when the type of round changes.</summary>
        public static void NoteRound(object round)
        {
            object template = Read(round, "Template") ?? round;
            if (template == null || ReferenceEquals(template, _splashTemplate))
                return;

            _splashTemplate = template;
            SplashRadius = DefaultSplashRadius;

            foreach (string name in RadiusNames)
            {
                float radius;
                if ((TryReadFloat(round, name, out radius) || TryReadFloat(template, name, out radius)) && radius > 0.5f)
                {
                    SplashRadius = radius;
                    return;
                }
            }
        }

        public static float ReadSpeed(object ammo)
        {
            float speed;
            if (TryReadFloat(ammo, "InitialSpeed", out speed))
                return speed;

            if (TryReadFloat(Read(ammo, "Template"), "InitialSpeed", out speed))
                return speed;

            return 0f;
        }

        /// <summary>Reads a property or field of any visibility. Null if it isn't there.</summary>
        public static object ReadMember(object obj, string name)
        {
            return Read(obj, name);
        }

        // Height of a shot at the given ground distance. If it falls short, returns a very low number that gets
        // higher the closer it got, so out-of-range targets still have a best angle.
        private static float HeightAt(float pitch, Vector3 flatDirection, float speed, float distance, float floor)
        {
            Vector3 position = Vector3.zero;
            Vector3 velocity = (flatDirection * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * speed;
            float furthest = 0f;

            for (int i = 0; i < 4000; i++)
            {
                Vector3 before = position;
                Step(ref position, ref velocity, TimeStep);

                float travelled = position.x * flatDirection.x + position.z * flatDirection.z;
                if (travelled >= distance)
                {
                    float previous = before.x * flatDirection.x + before.z * flatDirection.z;
                    float blend = Mathf.InverseLerp(previous, travelled, distance);
                    return Mathf.Lerp(before.y, position.y, blend);
                }

                if (travelled > furthest)
                    furthest = travelled;

                if (position.y < floor)
                    break;
            }
            return -100000f - (distance - furthest);
        }

        // Finds the lowest angle that reaches the target's height at its distance: scan upward until a shot gets
        // there, then bisect. If it's out of range, fall back to whichever angle gets closest.
        private static float SolvePitch(Vector3 flatDirection, float speed, float distance, float height)
        {
            float floor = Mathf.Min(0f, height) - 300f;
            const float scanStep = 2f * Mathf.Deg2Rad;

            float best = 0f;
            float bestHeight = float.MinValue;

            // Gravity and drag only ever pull a shot down, so no angle below the straight line to the target can reach
            // it. Starting the scan there saves around thirty useless flights per solve.
            float lineAngle = Mathf.Atan2(height, distance);
            float start = Mathf.Max(-60f * Mathf.Deg2Rad, lineAngle - scanStep);

            for (float pitch = start; pitch <= 75f * Mathf.Deg2Rad; pitch += scanStep)
            {
                float reached = HeightAt(pitch, flatDirection, speed, distance, floor);
                if (reached >= height)
                {
                    float lo = pitch - scanStep;
                    float hi = pitch;
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = 0.5f * (lo + hi);
                        if (HeightAt(mid, flatDirection, speed, distance, floor) >= height)
                            hi = mid;
                        else
                            lo = mid;
                    }
                    return hi;
                }

                if (reached > bestHeight)
                {
                    bestHeight = reached;
                    best = pitch;
                }
            }
            return best;
        }

        private static bool TryReadFloat(object obj, string name, out float value)
        {
            value = 0f;
            object raw = Read(obj, name);
            if (raw == null)
                return false;

            try
            {
                value = Convert.ToSingle(raw);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static object Read(object obj, string name)
        {
            if (obj == null)
                return null;

            try
            {
                MemberInfo member = Lookup(obj.GetType(), name);
                var property = member as PropertyInfo;
                if (property != null)
                    return property.GetValue(obj, null);

                var field = member as FieldInfo;
                return field != null ? field.GetValue(obj) : null;
            }
            catch
            {
                return null;
            }
        }

        // Reflection lookups are slow and this runs on every shot, so each (type, name) is only searched once.
        private static MemberInfo Lookup(Type type, string name)
        {
            Dictionary<string, MemberInfo> byName;
            if (!MemberCache.TryGetValue(type, out byName))
            {
                byName = new Dictionary<string, MemberInfo>();
                MemberCache[type] = byName;
            }

            MemberInfo member;
            if (byName.TryGetValue(name, out member))
                return member;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type t = type; t != null && t != typeof(object) && member == null; t = t.BaseType)
            {
                PropertyInfo property = t.GetProperty(name, flags);
                if (property != null && property.GetIndexParameters().Length == 0 && property.CanRead)
                    member = property;
                else
                    member = t.GetField(name, flags);
            }

            byName[name] = member;
            return member;
        }
    }
}
