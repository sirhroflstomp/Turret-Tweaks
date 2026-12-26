using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Flight model for turret rounds plus a few helpers for reading round data from the game.
    /// </summary>
    internal static class Ballistics
    {
        /// <summary>Slower rounds than this are grenades, which get a blast circle.</summary>
        public const float MaxCompensatedSpeed = 300f;

        public const float TimeStep = 0.02f;

        /// <summary>AGS muzzle speed in m/s, used until the first round is fired.</summary>
        public const float GrenadeSpeed = 185f;
        public const float DefaultSplashRadius = 7f;

        // Measured from tracked AGS grenades. Gravity is the usual value and drag is tiny.
        private const float Gravity = 9.81f;
        private const float AirDrag = 0.0004f;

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
                    _worldMask = LayerMask.GetMask(new[] { "HighPolyCollider", "LowPolyCollider", "Terrain" });
                return _worldMask;
            }
        }

        public static void Step(ref Vector3 position, ref Vector3 velocity, float dt)
        {
            float drag = AirDrag * VMath.Length(velocity);
            velocity.x -= velocity.x * drag * dt;
            velocity.y -= (Gravity + velocity.y * drag) * dt;
            velocity.z -= velocity.z * drag * dt;
            position.x += velocity.x * dt;
            position.y += velocity.y * dt;
            position.z += velocity.z * dt;
        }

        /// <summary>Picks up the blast radius from a round. Only looks again when the type of round changes.</summary>
        public static void NoteRound(object round)
        {
            object template = Read(round, "Template") ?? round;
            if (template == null || Game.Same(template, _splashTemplate))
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
