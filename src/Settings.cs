using System;
using BepInEx.Configuration;
using UnityEngine;

namespace TurretTweaks
{
    public enum ZoomMode
    {
        FieldOfView,
        PictureInPicture
    }

    // The configuration manager reads this by its name. Higher Order is listed higher in a section.
    internal sealed class ConfigurationManagerAttributes
    {
        public int? Order;
    }

    internal static class Settings
    {
        public static ConfigEntry<bool> FasterTurning;
        public static ConfigEntry<float> TurnSensitivity;

        public static ConfigEntry<bool> WiderLimits;
        public static ConfigEntry<float> ExtraLeftRightAngle;
        public static ConfigEntry<float> ExtraUpDownAngle;

        public static ConfigEntry<bool> ShowArc;
        public static ConfigEntry<bool> BlastCircle;
        public static ConfigEntry<Color> ArcColor;
        public static ConfigEntry<float> ArcOpacity;

        public static ConfigEntry<bool> ScopeZeroCorrection;

        public static ConfigEntry<bool> CloserView;
        public static ConfigEntry<float> ViewNarrowing;

        public static ConfigEntry<bool> WheelZoom;
        public static ConfigEntry<ZoomMode> ZoomStyle;
        public static ConfigEntry<float> MaxZoom;

        public static void Bind(ConfigFile config)
        {
            AddColorConverter();

            const string turning = "1. Faster turning";
            FasterTurning = Toggle(config, turning, "Enabled", 9,
                "Turrets turn with your normal mouse sensitivity and no speed cap.");
            TurnSensitivity = Slider(config, turning, "Turn sensitivity", 8, 1f, 0.1f, 3f, "1 is the same as on foot.");

            const string limits = "2. Wider aim limits";
            WiderLimits = Toggle(config, limits, "Enabled", 9, "Turrets can aim further than usual.");
            ExtraLeftRightAngle = Slider(config, limits, "Extra left and right angle", 8, 30f, 0f, 90f,
                "Degrees added to the left and right limits.");
            ExtraUpDownAngle = Slider(config, limits, "Extra up and down angle", 7, 30f, 0f, 90f,
                "Degrees added to the up and down limits.");

            const string arc = "3. Landing arc";
            ShowArc = Toggle(config, arc, "Enabled", 9,
                "Draws where a shot fired right now would go. Hidden while aiming down the sight.");
            BlastCircle = Toggle(config, arc, "Blast circle", 8, "Shows the grenade's blast radius at the end of the arc.");
            ArcColor = config.Bind(arc, "Arc colour", new Color { r = 1f, g = 0.1f, b = 0.1f, a = 1f },
                Describe("Colour of the arc and blast circle.", 7));
            ArcOpacity = Slider(config, arc, "Arc opacity", 6, 0.2f, 0.02f, 1f, "How solid the arc is.");

            const string scope = "4. AGS scope zero correction";
            ScopeZeroCorrection = Toggle(config, scope, "Enabled", 9,
                "Zeroes the AGS scope, so the centre of the crosshair is where the grenade will land.");

            const string view = "5. Closer aim view";
            CloserView = Toggle(config, view, "Enabled", 9, "A tighter view, closer to the sight, while aiming.");
            ViewNarrowing = Slider(config, view, "Aim view zoom", 8, 25f, 0f, 60f,
                "Degrees taken off the field of view.");

            const string zoom = "6. Mouse wheel zoom";
            WheelZoom = Toggle(config, zoom, "Enabled", 9, "Zoom with the mouse wheel while aiming.");
            ZoomStyle = config.Bind(zoom, "Zoom style", ZoomMode.FieldOfView, Describe(
                "FieldOfView zooms your whole view. PictureInPicture zooms only the picture inside the AGS scope; " +
                "the DShK always uses FieldOfView.", 8));
            MaxZoom = Slider(config, zoom, "Max zoom", 7, 4f, 1.5f, 8f, "Highest magnification.");
        }

        private static ConfigDescription Describe(string description, int order, AcceptableValueBase range = null) =>
            new ConfigDescription(description, range, new ConfigurationManagerAttributes { Order = order });

        private static ConfigEntry<bool> Toggle(ConfigFile config, string section, string key, int order,
            string description) => config.Bind(section, key, true, Describe(description, order));

        // BepInEx 6 can't save Unity types by itself. Same RRGGBBAA text as before, so old configs still load.
        private static void AddColorConverter()
        {
            if (TomlTypeConverter.CanConvert(typeof(Color)))
                return;

            TomlTypeConverter.AddConverter(typeof(Color), new TypeConverter
            {
                ConvertToString = (value, type) =>
                {
                    var c = (Color)value;
                    return Hex(c.r) + Hex(c.g) + Hex(c.b) + Hex(c.a);
                },
                ConvertToObject = (text, type) =>
                {
                    string hex = text.Trim().TrimStart('#');
                    if (hex.Length == 6)
                        hex += "FF";
                    uint v = Convert.ToUInt32(hex, 16);
                    return new Color
                    {
                        r = (v >> 24 & 255) / 255f,
                        g = (v >> 16 & 255) / 255f,
                        b = (v >> 8 & 255) / 255f,
                        a = (v & 255) / 255f
                    };
                }
            });
        }

        private static string Hex(float channel) => ((int)MathF.Round(Math.Clamp(channel, 0f, 1f) * 255f)).ToString("X2");

        private static ConfigEntry<float> Slider(ConfigFile config, string section, string key, int order,
            float defaultValue, float min, float max, string description)
        {
            return config.Bind(section, key, defaultValue,
                Describe(description, order, new AcceptableValueRange<float>(min, max)));
        }
    }
}
