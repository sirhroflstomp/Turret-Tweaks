using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace TurretTweaks
{
    [BepInPlugin(Guid, "sirhroflstomp-TurretTweaks", "2.0.0")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "sirhroflstomp-turrettweaks";

        internal static ManualLogSource Logger;

        private static readonly HashSet<string> Reported = new HashSet<string>();

        public override void Load()
        {
            Logger = Log;

            Settings.Bind(Config);
            Game.Resolve();

            // The arc and zoom come first, and each feature is installed on its own, so one failing leaves the rest.
            AddComponent<Runner>();
            ClassInjector.RegisterTypeInIl2Cpp<ScopeAim>();
            Install("turret tracking", Turret.Install);
            Install("turning", Turning.Install);
            Install("view", View.Install);
            Install("shot watching", ShotAlignment.Install);

        }

        private static void Install(string feature, Action install)
        {
            try
            {
                install();
            }
            catch (Exception e)
            {
                Fail(feature, e);
            }
        }

        /// <summary>Turns a patch on. One that fails is logged and doesn't stop the others.</summary>
        internal static void Enable(ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (Exception e)
            {
                Fail(patch.GetType().Name, e);
            }
        }

        /// <summary>
        /// Logs an exception once per call site so a broken patch cannot flood the log.
        /// </summary>
        internal static void Fail(string where, Exception e)
        {
            if (Reported.Add(where))
                Logger.LogError(where + ": " + e);
        }
    }

    /// <summary>Gives the plugin its per-frame updates.</summary>
    public class Runner : MonoBehaviour
    {
        public Runner(IntPtr pointer) : base(pointer)
        {
        }

        // Nothing may throw out of a method the game calls.
        public void Update()
        {
            try
            {
                Turret.Tick();
                Zoom.Tick();
            }
            catch (Exception e)
            {
                Plugin.Fail("Runner.Update", e);
            }
        }

        // A second source for the mouse wheel.
        public void OnGUI()
        {
            try
            {
                if (!Turret.Mounted)
                    return;

                Event current = Event.current;
                if (current != null && current.type == EventType.ScrollWheel)
                    Zoom.NoteGuiScroll(-current.delta.y);
            }
            catch (Exception e)
            {
                Plugin.Fail("Runner.OnGUI", e);
            }
        }

        public void LateUpdate()
        {
            try
            {
                Trajectory.Tick();
                Zoom.LateTick();
                Scope.Tick();
            }
            catch (Exception e)
            {
                Plugin.Fail("Runner.LateUpdate", e);
            }
        }
    }
}
