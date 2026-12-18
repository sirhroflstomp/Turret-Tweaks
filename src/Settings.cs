using BepInEx.Configuration;
using UnityEngine;

namespace TurretTweaks
{
    internal static class Settings
    {
        public static ConfigEntry<float> SensitivityMultiplier;
        public static ConfigEntry<float> MaxTurnSpeed;

        public static ConfigEntry<float> ExtraLeftRightAngle;
        public static ConfigEntry<float> ExtraUpDownAngle;

        public static ConfigEntry<bool> ShowArc;
        public static ConfigEntry<Color> ArcColor;
        public static ConfigEntry<float> ArcOpacity;
        public static ConfigEntry<float> ArcExaggeration;
        public static ConfigEntry<float> SplashOpacity;
        public static ConfigEntry<float> SplashRadius;
        public static ConfigEntry<float> GrenadeSpeed;

        public static ConfigEntry<float> AimFovReduction;
        public static ConfigEntry<float> SightForwardOffset;

        public static ConfigEntry<bool> ZoomEnabled;
        public static ConfigEntry<float> MinZoom;
        public static ConfigEntry<float> MaxZoom;
        public static ConfigEntry<float> ZoomStep;
        public static ConfigEntry<bool> ScaleSensitivityWithZoom;

        public static void Bind(ConfigFile config)
        {
            SensitivityMultiplier = Slider(config, "Turning", "SensitivityMultiplier", 1f, 0.1f, 3f,
                "Mouse sensitivity on a turret compared to walking around. 1 is identical.");

            MaxTurnSpeed = Slider(config, "Turning", "MaxTurnSpeed", 720f, 90f, 3600f,
                "Fastest the turret can turn, in degrees per second. The game's own cap is far lower; this one only exists to stop a lag spike from turning the turret in one huge jump.");

            ExtraLeftRightAngle = Slider(config, "Aim limits", "ExtraLeftRightAngle", 30f, 0f, 90f,
                "Degrees added to the turret's left and right limits. Takes effect the next time you mount a turret.");
            ExtraUpDownAngle = Slider(config, "Aim limits", "ExtraUpDownAngle", 30f, 0f, 90f,
                "Degrees added above and below the turret's vertical limits. Takes effect the next time you mount a turret.");

            ShowArc = config.Bind("Arc", "ShowArc", true,
                "Draw the arc a grenade fired right now would fly, from the barrel to where it lands. Hidden while looking down the sight.");
            ArcColor = config.Bind("Arc", "ArcColor", new Color(1f, 0.1f, 0.1f, 1f),
                "Colour of the arc and the blast circle. How solid they are is set by ArcOpacity and SplashOpacity.");
            ArcOpacity = Slider(config, "Arc", "ArcOpacity", 0.2f, 0.02f, 1f,
                "How solid the arc is once it has faded in from the barrel. 0.2 is 20% visible.");
            SplashOpacity = Slider(config, "Arc", "SplashOpacity", 0.4f, 0.02f, 1f,
                "How solid the circle showing the blast radius where the arc ends is. 0.4 is 40% visible.");
            SplashRadius = Slider(config, "Arc", "SplashRadius", 0f, 0f, 30f,
                "Radius of the blast circle in meters. 0 uses the grenade's own value when the game gives one.");
            ArcExaggeration = Slider(config, "Arc", "ArcExaggeration", 1f, 1f, 10f,
                "Stretches the arc's height so a flat flight shows as a visible curve. The start and the landing point stay exact; 1 is the true shape.");
            GrenadeSpeed = Slider(config, "Arc", "GrenadeSpeed", 185f, 50f, 300f,
                "Muzzle speed in m/s the arc assumes until the turret has fired its first round and the real speed is known.");

            AimFovReduction = Slider(config, "View", "AimFovReduction", 25f, 0f, 60f,
                "Degrees taken off the field of view while aiming a turret. Higher is more zoomed in, 0 is vanilla.");
            SightForwardOffset = Slider(config, "View", "SightForwardOffset", 0.05f, -0.5f, 0.5f,
                "How far the camera moves toward the sight while aiming a turret, in meters. Negative moves it back.");

            ZoomEnabled = config.Bind("Zoom", "Enabled", true,
                "Change the magnification with the mouse wheel while aiming a turret.");
            MinZoom = Slider(config, "Zoom", "MinZoom", 1f, 1f, 4f,
                "Lowest magnification. 1 is the normal turret view.");
            MaxZoom = Slider(config, "Zoom", "MaxZoom", 4f, 1f, 8f,
                "Highest magnification.");
            ZoomStep = Slider(config, "Zoom", "ZoomStep", 0.5f, 0.25f, 1f,
                "Magnification change per mouse wheel notch.");
            ScaleSensitivityWithZoom = config.Bind("Zoom", "ScaleSensitivityWithZoom", true,
                "Slow the turret's turning speed down as you zoom in.");
        }

        private static ConfigEntry<float> Slider(ConfigFile config, string section, string key,
            float defaultValue, float min, float max, string description)
        {
            return config.Bind(section, key, defaultValue,
                new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
        }
    }
}
