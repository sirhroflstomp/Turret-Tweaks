using System;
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
        private const float Tolerance = 1.5f;

        // How far the AGS muzzle rises per unit of sine of elevation, measured from real shots.
        private const float MuzzleArm = 0.72f;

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
        private static Vector3 _axis = VMath.V(0f, 0f, 1f);
        private static bool _axisLocked;

        private static readonly Vector3[] Axes = {
            VMath.V(1f, 0f, 0f), VMath.V(-1f, 0f, 0f), VMath.V(0f, 1f, 0f),
            VMath.V(0f, -1f, 0f), VMath.V(0f, 0f, 1f), VMath.V(0f, 0f, -1f)
        };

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
            muzzle = VMath.V(0f, 0f, 0f);
            direction = VMath.V(0f, 0f, 1f);

            Transform fireport = Find();
            if (fireport == null)
                return false;

            if (!_axisLocked)
                _axis = PickAxis(fireport);

            muzzle = fireport.position;
            direction = VMath.Normalize(fireport.TransformDirection(_axis));
            Elevate(ref muzzle, ref direction);
            return true;
        }

        /// <summary>The turret view's up and down angle in degrees, positive looking down.</summary>
        public static float ViewPitch
        {
            get
            {
                object context = Turret.State == null ? null : Game.StateContext?.Get(Turret.State);
                return context == null || Game.ContextRotation == null ? 0f : ((Vector2)Game.ContextRotation.Get(context)).y;
            }
        }

        // Some of the game's fireports turn with the turret but never tilt. If this one is level while the view is
        // not, take the elevation from the view.
        private static void Elevate(ref Vector3 muzzle, ref Vector3 direction)
        {
            float pitch = ViewPitch;
            if (MathF.Abs(pitch) < 2f || MathF.Abs(direction.y) > 0.02f)
                return;

            float elevation = -pitch * VMath.Deg2Rad;
            Vector3 flat = VMath.Normalize(VMath.V(direction.x, 0f, direction.z));
            float cos = MathF.Cos(elevation);
            direction = VMath.V(flat.x * cos, MathF.Sin(elevation), flat.z * cos);
            muzzle.y += MuzzleArm * MathF.Sin(elevation);
        }

        /// <summary>Called on every real turret shot with where it started and the direction the game fired it.</summary>
        public static void NoteShot(Vector3 origin, Vector3 direction)
        {
            LastShotTime = Time.unscaledTime;

            if (_fireport == null || _distrusted || VMath.SqrLength(direction) < 0.5f)
                return;

            // The AGS axis is known. Learning it from a shot would bake that shot's elevation into a level fireport.
            if (!_weapon.Contains("ags"))
            {
                _axis = VMath.Normalize(_fireport.InverseTransformDirection(direction));
                _axisLocked = true;
            }

            if (VMath.Distance(_fireport.position, origin) <= Tolerance)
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
                if (Turret.State == null || Game.PlayerHands == null)
                    return null;

                object player = Turret.Owner(Turret.State);
                object hands = player == null ? null : Game.PlayerHands.Get(player);
                if (hands == null)
                    return null;

                if (!Game.Same(hands, _hands))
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
                        // The turret's name can be anywhere above the fireport, not only at the top.
                        _weapon = "";
                        for (Transform part = _fireport; part != null; part = part.parent)
                            _weapon += part.name.ToLowerInvariant() + "/";
                        if (_weapon.Contains("dshk") || _weapon.Contains("utes"))
                            _grenades = false;

                        // On the AGS the barrel runs along the fireport's negative Y. Other weapons get worked out
                        // from the way the turret faces until the first shot.
                        if (_weapon.Contains("ags"))
                        {
                            _axis = VMath.V(0f, -1f, 0f);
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
            if (VMath.SqrLength(heading) < 0.01f)
                return _axis;
            heading = VMath.Normalize(heading);

            Vector3 best = _axis;
            float bestScore = float.MinValue;
            foreach (Vector3 axis in Axes)
            {
                Vector3 world = fireport.TransformDirection(axis);
                world.y = 0f;
                float score = VMath.Dot(world, heading);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = axis;
                }
            }
            return best;
        }

        // Looks for a transform named fireport, first under what the player is holding and then under the turret.
        // Only these named members are read: calling every getter on a game object can crash IL2CPP.
        private static Transform Search(object hands)
        {
            object turret = Game.StateWeapon?.Get(Turret.State);

            foreach (object source in new[] { hands, turret })
            {
                if (source == null)
                    continue;

                var roots = new[]
                {
                    Ballistics.ReadMember(Ballistics.ReadMember(source, "CurrentFireport"), "Original") as Transform,
                    (Ballistics.ReadMember(source, "ControllerGameObject") as GameObject)?.transform,
                    (source as Component)?.transform
                };

                foreach (Transform root in roots)
                {
                    if (root == null)
                        continue;

                    var children = root.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < children.Length; i++)
                    {
                        if (children[i].name.IndexOf("fireport", StringComparison.OrdinalIgnoreCase) >= 0)
                            return children[i];
                    }
                }
            }
            return null;
        }
    }
}
