using System;
using HarmonyLib;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Makes AGS grenades land where the turret is aimed. When a shot is fired, the aim line is followed to
    /// whatever it hits and the grenade is raised just enough to come down there.
    /// </summary>
    internal static class ShotAlignment
    {

        public static void Install(Harmony harmony)
        {
            if (Game.InitiateShot == null || Game.ShotDirectionIndex < 0)
                return;

            // Writing to __args does not get through to the game, so when the direction is the fourth parameter (it
            // is in the versions I have seen) take it by reference instead.
            string prefix = Game.ShotDirectionIndex == 3 ? nameof(InitiateShotPrefixByRef) : nameof(InitiateShotPrefix);
            harmony.Patch(Game.InitiateShot, prefix: new HarmonyMethod(typeof(ShotAlignment), prefix));
        }

        public static void InitiateShotPrefix(object __instance, object[] __args)
        {
            Vector3 aligned;
            if (Prepare(__instance, __args, out aligned))
                __args[Game.ShotDirectionIndex] = aligned;
        }

        public static void InitiateShotPrefixByRef(object __instance, object[] __args, ref Vector3 __3)
        {
            Vector3 aligned;
            if (Prepare(__instance, __args, out aligned))
                __3 = aligned;
        }

        private static bool Prepare(object __instance, object[] __args, out Vector3 aligned)
        {
            aligned = Vector3.zero;
            if (!Turret.Mounted || !FiredByLocalPlayer(__instance))
                return false;

            long started = Perf.Start();
            try
            {
                if (!(__args[Game.ShotDirectionIndex] is Vector3) || Game.ShotPositionIndex < 0 || !(__args[Game.ShotPositionIndex] is Vector3))
                    return false;

                // The direction the game passes in is the barrel's, which follows elevation as well as turning.
                Vector3 original = (Vector3)__args[Game.ShotDirectionIndex];
                Vector3 origin = (Vector3)__args[Game.ShotPositionIndex];

                object round = Game.AmmoIndex >= 0 ? __args[Game.AmmoIndex] : null;
                float speed = round != null ? Ballistics.ReadSpeed(round) : 0f;
                if (speed > 0f)
                    Ballistics.LastSpeed = speed;

                Barrel.NoteShot(origin, original);

                // Bullets are left exactly as the game fires them.
                if (speed <= 0f || speed >= Ballistics.MaxCompensatedSpeed)
                    return false;

                Ballistics.NoteRound(round);

                // Looking down the sight, the grenade should go where the sight points, and that is not quite the
                // barrel's line. If no camera is following the barrel, use the barrel.
                Vector3 sightOrigin = origin;
                Vector3 sightDirection = original;
                if (Turret.Aiming)
                    Sight.TryGet(origin, original, out sightOrigin, out sightDirection);

                Aim aim = Ballistics.Solve(origin, original, speed, sightOrigin, sightDirection);
                aligned = aim.Direction;
                return aim.Solved;
            }
            catch (Exception e)
            {
                Plugin.Fail("ShotAlignment.Prepare", e);
                return false;
            }
            finally
            {
                Perf.Stop("shot alignment", started);
            }
        }

        private static bool FiredByLocalPlayer(object controller)
        {
            if (Game.ControllerPlayer == null || Game.IsYourPlayer == null)
                return Turret.Mounted;

            try
            {
                object owner = Game.ControllerPlayer.GetValue(controller);
                return owner != null && (bool)Game.IsYourPlayer.GetValue(owner, null);
            }
            catch
            {
                return Turret.Mounted;
            }
        }
    }
}
