using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Finds the barrel through the weapon's fireport transform. The camera can't tell us where the barrel points,
    /// because it follows the turret's turning but not its elevation.
    /// </summary>
    internal static class Barrel
    {
        // If the fireport is further than this from where a shot really started, it is probably the wrong object.
        private const float Tolerance = 0.25f;

        // Searching the weapon's hierarchy is slow. A fireport that was found is rechecked every RecheckFrames, and a
        // failed search is retried every RetryFrames, a few times at most.
        private const int RecheckFrames = 30;
        private const int RetryFrames = 300;
        private const int MaxRetries = 3;

        private static object _hands;
        private static Transform _fireport;
        private static string _weapon = "";
        private static int _checkedFrame = -100000;
        private static int _retries;
        private static bool _distrusted;
        private static int _misses;

        // Which of the fireport's axes the barrel points along. Until a real shot tells us exactly, it is worked out
        // from which way the turret is facing.
        private static Vector3 _axis = Vector3.forward;
        private static bool _axisLocked;

        private static readonly Vector3[] Axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        private static Camera _camera;
        private static int _cameraFrame = -1000;

        private static bool _grenades = true;

        /// <summary>When a real shot was last fired from the turret.</summary>
        public static float LastShotTime = -1000f;

        /// <summary>True for grenade launchers (the AGS), whose rounds explode.</summary>
        public static bool FiresGrenades
        {
            get { return _grenades; }
        }

        /// <summary>Forgets everything found so far. Called when getting on a turret.</summary>
        public static void Reset()
        {
            _checkedFrame = -100000;
            _retries = 0;
            _distrusted = false;
            _misses = 0;
            _axisLocked = false;
        }

        /// <summary>Muzzle position and barrel direction, or false if the fireport has not been found.</summary>
        public static bool TryGet(out Vector3 muzzle, out Vector3 direction)
        {
            muzzle = Vector3.zero;
            direction = Vector3.forward;

            Transform fireport = Find();
            if (fireport == null)
                return false;

            if (!_axisLocked)
                _axis = PickAxis(fireport);

            muzzle = fireport.position;
            direction = fireport.TransformDirection(_axis).normalized;
            return true;
        }

        /// <summary>Called on every real turret shot with where it started and the direction the game fired it.</summary>
        public static void NoteShot(Vector3 origin, Vector3 direction)
        {
            LastShotTime = Time.unscaledTime;

            if (_fireport == null || _distrusted || direction.sqrMagnitude < 0.5f)
                return;

            _axis = _fireport.InverseTransformDirection(direction).normalized;
            _axisLocked = true;

            if (Vector3.Distance(_fireport.position, origin) <= Tolerance)
                _misses = 0;
            else if (++_misses >= 3)
                _distrusted = true;
        }

        private static Transform Find()
        {
            if (_distrusted)
                return null;

            int frame = Time.frameCount;
            if (_fireport != null)
            {
                if (frame - _checkedFrame < RecheckFrames)
                    return _fireport;
            }
            else if (frame - _checkedFrame < RetryFrames)
            {
                return null;
            }

            _checkedFrame = frame;

            try
            {
                if (Turret.State == null || Game.StateContext == null || Game.ContextPlayer == null || Game.PlayerHands == null)
                    return null;

                object context = Game.StateContext.GetValue(Turret.State);
                object player = context == null ? null : Game.ContextPlayer.GetValue(context);
                object hands = player == null ? null : Game.PlayerHands.GetValue(player, null);
                if (hands == null)
                    return null;

                if (!ReferenceEquals(hands, _hands))
                {
                    // New weapon, start over.
                    _hands = hands;
                    _retries = 0;
                    _fireport = null;
                    _weapon = "";
                    _axisLocked = false;
                    _grenades = IsGrenadeLauncher(hands);
                    Ballistics.LastSpeed = 0f;
                    Ballistics.SplashRadius = Ballistics.DefaultSplashRadius;
                }

                if (_fireport == null && _retries < MaxRetries)
                {
                    _retries++;
                    _fireport = Search(hands);
                    if (_fireport != null)
                    {
                        _misses = 0;
                        _weapon = _fireport.root.name.ToLowerInvariant();
                        if (_weapon.Contains("dshk"))
                            _grenades = false;

                        // On the AGS the barrel runs along the fireport's negative Y. Other weapons get worked out
                        // from the way the turret faces until the first shot.
                        if (_weapon.Contains("ags"))
                        {
                            _axis = Vector3.down;
                            _axisLocked = true;
                        }
                    }
                }

                return _fireport;
            }
            catch (Exception e)
            {
                Plugin.Fail("Barrel.Find", e);
                _distrusted = true;
                return null;
            }
        }

        // Goes by the weapon's name first (AGS or DShK), then its class, and assumes a launcher if neither helps.
        private static bool IsGrenadeLauncher(object hands)
        {
            object weapon = Ballistics.ReadMember(hands, "Item") ?? Ballistics.ReadMember(hands, "Weapon");
            object template = Ballistics.ReadMember(weapon, "Template");

            foreach (object source in new[] { template, weapon })
            {
                foreach (string name in new[] { "_name", "Name", "ShortName" })
                {
                    string text = Ballistics.ReadMember(source, name) as string;
                    if (text == null)
                        continue;
                    if (text.IndexOf("ags", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                    if (text.IndexOf("dshk", StringComparison.OrdinalIgnoreCase) >= 0)
                        return false;
                }
            }

            string weaponClass = Ballistics.ReadMember(template, "weapClass") as string ?? Ballistics.ReadMember(template, "WeapClass") as string;
            if (!string.IsNullOrEmpty(weaponClass))
                return weaponClass.IndexOf("grenade", StringComparison.OrdinalIgnoreCase) >= 0;

            return true;
        }

        // The barrel runs along one of the fireport's six axes and it differs between weapons. Pick the axis that
        // points the way the turret is facing: the view and the barrel always agree left and right.
        private static Vector3 PickAxis(Transform fireport)
        {
            if (_camera == null || !_camera.isActiveAndEnabled || Time.frameCount - _cameraFrame > 60)
            {
                _camera = Camera.main;
                _cameraFrame = Time.frameCount;
            }

            if (_camera == null)
                return _axis;

            Vector3 heading = _camera.transform.forward;
            heading.y = 0f;
            if (heading.sqrMagnitude < 0.01f)
                return _axis;
            heading.Normalize();

            Vector3 best = _axis;
            float bestScore = float.MinValue;
            foreach (Vector3 axis in Axes)
            {
                Vector3 world = fireport.TransformDirection(axis);
                world.y = 0f;
                float score = Vector3.Dot(world, heading);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = axis;
                }
            }
            return best;
        }

        // Looks for a transform named fireport under whatever the player is holding.
        private static Transform Search(object hands)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var roots = new List<Transform>();

            for (Type type = hands.GetType(); type != null && type != typeof(object) && roots.Count < 24; type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(flags))
                {
                    FieldInfo captured = field;
                    AddRoot(roots, captured.FieldType, delegate { return captured.GetValue(hands); });
                }

                foreach (PropertyInfo property in type.GetProperties(flags))
                {
                    if (property.GetIndexParameters().Length != 0 || !property.CanRead)
                        continue;

                    PropertyInfo captured = property;
                    AddRoot(roots, captured.PropertyType, delegate { return captured.GetValue(hands, null); });
                }
            }

            foreach (Transform root in roots)
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name.IndexOf("fireport", StringComparison.OrdinalIgnoreCase) >= 0)
                        return child;
                }
            }
            return null;
        }

        private static void AddRoot(List<Transform> roots, Type type, Func<object> read)
        {
            bool transform = type == typeof(Transform);
            bool component = typeof(Component).IsAssignableFrom(type);
            if (!transform && !component && type != typeof(GameObject))
                return;

            try
            {
                var value = read() as UnityEngine.Object;
                if (value == null)
                    return;

                Transform root = value as Transform;
                if (root == null)
                {
                    var comp = value as Component;
                    root = comp != null ? comp.transform : ((GameObject)value).transform;
                }

                if (!roots.Contains(root))
                    roots.Add(root);
            }
            catch
            {
            }
        }
    }
}
