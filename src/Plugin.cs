using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace TurretTweaks
{
    [BepInPlugin("com.sirhroflstomp.turrettweaks", "sirhroflstomp-TurretTweaks", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private static readonly HashSet<string> Reported = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;

            Settings.Bind(Config);
            Game.Resolve();

            var harmony = new Harmony("com.sirhroflstomp.turrettweaks");
            Turret.Install(harmony);
            Turning.Install(harmony);
            AimLimits.Install(harmony);
            View.Install(harmony);
            ShotAlignment.Install(harmony);

            Log.LogInfo("TurretTweaks loaded");
        }

        private void Update()
        {
            try
            {
                Zoom.Tick();
            }
            catch (Exception e)
            {
                Fail("Zoom.Tick", e);
            }

            try
            {
                Trajectory.Tick();
            }
            catch (Exception e)
            {
                Fail("Trajectory.Tick", e);
            }
        }

        /// <summary>
        /// Logs a patch's exception once per call site so a broken patch cannot flood the log.
        /// </summary>
        internal static void Fail(string where, Exception e)
        {
            if (Reported.Add(where))
                Log.LogError(where + ": " + e);
        }
    }
}
