using System;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Plain C# vector maths. On IL2CPP every Vector3 operator and Mathf call goes into the game and allocates,
    /// which is far too slow for the flight simulation.
    /// </summary>
    internal static class VMath
    {
        public const float Deg2Rad = MathF.PI / 180f;
        public const float Rad2Deg = 180f / MathF.PI;

        public static Vector3 V(float x, float y, float z) => new Vector3 { x = x, y = y, z = z };
        public static Vector3 Add(Vector3 a, Vector3 b) => V(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 Sub(Vector3 a, Vector3 b) => V(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 Mul(Vector3 a, float s) => V(a.x * s, a.y * s, a.z * s);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static float SqrLength(Vector3 a) => Dot(a, a);
        public static float Length(Vector3 a) => MathF.Sqrt(Dot(a, a));
        public static float Distance(Vector3 a, Vector3 b) => Length(Sub(a, b));

        public static Vector3 Normalize(Vector3 a)
        {
            float length = Length(a);
            return length > 1e-5f ? Mul(a, 1f / length) : V(0f, 0f, 0f);
        }

        /// <summary>Angle between two directions in degrees.</summary>
        public static float Angle(Vector3 a, Vector3 b)
        {
            float lengths = Length(a) * Length(b);
            return lengths < 1e-6f ? 0f : MathF.Acos(Math.Clamp(Dot(a, b) / lengths, -1f, 1f)) * Rad2Deg;
        }
    }
}
