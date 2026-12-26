using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>Watches your turret shots for the round's speed and blast radius.</summary>
    internal static class ShotAlignment
    {
        // The round and the barrel don't change from one shot to the next, only across a reload or a new turret.
        private const float ReadInterval = 1f;
        private static float _lastRead = -1000f;

        public static void Install()
        {
            // Shots are only watched, to learn the round's speed. Where they fly is left to the game.
            if (Game.InitiateShot != null && Game.ShotPositionIndex >= 0 && Game.ShotDirectionIndex >= 0)
                Plugin.Enable(new ReportPatch());
        }

        private sealed class ReportPatch : ModulePatch
        {
            public ReportPatch() : base(Plugin.Guid) { }

            protected override MethodBase GetTargetMethod() => Game.InitiateShot;

            [PatchPrefix]
            private static void Prefix(object __instance, object[] __args) => Report(__instance, __args);
        }

        private static void Report(object controller, object[] args)
        {
            try
            {
                if (!Turret.Mounted || !FiredByLocalPlayer(controller))
                    return;

                Barrel.LastShotTime = Time.unscaledTime;
                if (Time.unscaledTime - _lastRead < ReadInterval && Ballistics.LastSpeed > 0f)
                    return;
                _lastRead = Time.unscaledTime;

                if (!(args[Game.ShotPositionIndex] is Vector3 origin) || !(args[Game.ShotDirectionIndex] is Vector3 direction))
                    return;

                object round = Game.AmmoIndex >= 0 ? args[Game.AmmoIndex] : null;
                float speed = round != null ? Ballistics.ReadSpeed(round) : 0f;
                if (speed > 0f)
                    Ballistics.LastSpeed = speed;
                if (round != null)
                    Ballistics.NoteRound(round);

                Barrel.NoteShot(origin, direction);
            }
            catch (Exception e)
            {
                Plugin.Fail("ShotAlignment.Report", e);
            }
        }

        private static bool FiredByLocalPlayer(object controller)
        {
            if (Game.ControllerPlayer == null || Game.IsYourPlayer == null)
                return Turret.Mounted;

            try
            {
                object owner = Game.ControllerPlayer.Get(controller);
                return owner != null && (bool)Game.IsYourPlayer.Get(owner);
            }
            catch
            {
                return Turret.Mounted;
            }
        }
    }
}
