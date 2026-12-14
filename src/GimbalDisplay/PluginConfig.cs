using System;
using BepInEx.Configuration;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>All BepInEx configuration entries, with change notification for live rebuilds.</summary>
    internal sealed class PluginConfig
    {
        public readonly ConfigEntry<bool> Enabled;
        public readonly ConfigEntry<KeyboardShortcut> ToggleKey;
        public readonly ConfigEntry<KeyboardShortcut> DumpKey;
        public readonly ConfigEntry<KeyboardShortcut> PanelKey;
        public readonly ConfigEntry<string> Language;
        public readonly ConfigEntry<bool> DumpOnStart;
        public readonly ConfigEntry<bool> VerboseLogging;
        public readonly ConfigEntry<bool> FollowGameHud;

        public readonly ConfigEntry<string> Mode;
        public readonly ConfigEntry<string> Source;
        public readonly ConfigEntry<bool> IncludeDisabledTurrets;
        public readonly ConfigEntry<float> FallbackYawHalfRange;
        public readonly ConfigEntry<float> FallbackElevationMin;
        public readonly ConfigEntry<float> FallbackElevationMax;

        public readonly ConfigEntry<bool> DrawOverlay;
        public readonly ConfigEntry<float> HudLinePixels;
        public readonly ConfigEntry<float> Opacity;
        public readonly ConfigEntry<bool> SoftEdges;
        public readonly ConfigEntry<bool> ShowTurretOutlines;
        public readonly ConfigEntry<bool> ShowGrid;
        public readonly ConfigEntry<float> GridAzStep;
        public readonly ConfigEntry<float> GridElStep;

        public readonly ConfigEntry<bool> DrawPanel;
        public readonly ConfigEntry<float> PanelScale;
        public readonly ConfigEntry<float> PanelCenterX;
        public readonly ConfigEntry<float> PanelCenterY;
        public readonly ConfigEntry<bool> ShowTargets;

        public readonly ConfigEntry<string> LineColor;
        public readonly ConfigEntry<string> GridColor;
        public readonly ConfigEntry<string> FillColor;
        public readonly ConfigEntry<string> PanelColor;
        public readonly ConfigEntry<string> AccentColor;
        public readonly ConfigEntry<string> WarningColor;

        public readonly ConfigEntry<float> ScanInterval;
        public readonly ConfigEntry<bool> OverlayTest;
        public readonly ConfigEntry<bool> PanelTest;

        /// <summary>Incremented whenever any setting changes; used to invalidate cached geometry.</summary>
        public int Revision { get; private set; }

        public PluginConfig(ConfigFile file)
        {
            Enabled = Bind(file, "General", "Enabled", true,
                "Master switch. Also toggled at runtime with ToggleKey.");
            ToggleKey = Bind(file, "General", "ToggleKey", new KeyboardShortcut(KeyCode.F7),
                "Show / hide the turret coverage display.");
            DumpKey = Bind(file, "General", "DumpKey", new KeyboardShortcut(KeyCode.F9),
                "Write the current turret / weapon station data to the BepInEx log (for troubleshooting).");
            PanelKey = Bind(file, "General", "PanelKey", new KeyboardShortcut(KeyCode.F6),
                "Show / hide only the 2D panel (writes Panel.DrawPanel).");
            FollowGameHud = Bind(file, "General", "FollowGameHud", true,
                "Hide the overlay whenever the game's own HUD is hidden (pause menu, settings, full-screen map). " +
                "Turn off to keep drawing in menus.");
            Language = Bind(file, "General", "Language", "Auto",
                new ConfigDescription("HUD text language.", new AcceptableValueList<string>("Auto", "English", "Chinese")));
            DumpOnStart = Bind(file, "General", "DumpOnStart", false,
                "Write a diagnostic dump the first time a turret is found.");
            VerboseLogging = Bind(file, "General", "VerboseLogging", false,
                "Log every rebuild (noisy).");

            Mode = Bind(file, "Scope", "Mode", "Auto",
                new ConfigDescription(
                    "Which turrets are drawn. Auto: the selected weapon station's turrets, or every turret on the vehicle when the station has none. " +
                    "CurrentStation: only the selected station. AllTurrets: the union of every turret on the vehicle.",
                    new AcceptableValueList<string>("Auto", "CurrentStation", "AllTurrets")));
            Source = Bind(file, "Scope", "Source", "Player",
                new ConfigDescription(
                    "Which vehicle is inspected. Player: your own aircraft. Camera: whatever the camera currently follows " +
                    "(useful when driving a ground vehicle or spectating; always shows all turrets).",
                    new AcceptableValueList<string>("Player", "Camera")));
            IncludeDisabledTurrets = Bind(file, "Scope", "IncludeDisabledTurrets", false,
                "Also include turrets whose component is disabled (destroyed weapon stations).");
            FallbackYawHalfRange = Bind(file, "Scope", "FallbackYawHalfRange", 180f,
                new ConfigDescription("Used only if the game's traverse limit field cannot be read.", new AcceptableValueRange<float>(0f, 180f)));
            FallbackElevationMin = Bind(file, "Scope", "FallbackElevationMin", -10f,
                new ConfigDescription("Used only if the game's elevation limits cannot be read.", new AcceptableValueRange<float>(-90f, 90f)));
            FallbackElevationMax = Bind(file, "Scope", "FallbackElevationMax", 60f,
                new ConfigDescription("Used only if the game's elevation limits cannot be read.", new AcceptableValueRange<float>(-90f, 90f)));

            DrawOverlay = Bind(file, "Overlay", "DrawOverlay", true,
                "Draw the coverage envelope as a HUD projection at infinity.");
            HudLinePixels = Bind(file, "Overlay", "HudLinePixels", 8f,
                new ConfigDescription("Line thickness in pixels for the HUD (infinity) projection.",
                    new AcceptableValueRange<float>(0.5f, 8f)));
            Opacity = Bind(file, "Overlay", "Opacity", 1f,
                new ConfigDescription("Additional opacity multiplier for the HUD lines (0 = invisible, 1 = colour alpha as configured).",
                    new AcceptableValueRange<float>(0f, 1f)));
            SoftEdges = Bind(file, "Overlay", "SoftEdges", true,
                "Fade the long edges of every HUD line (vertex gradient). This is what softens the " +
                "lines, because overlay canvases do not receive the game's MSAA.");
            ShowTurretOutlines = Bind(file, "Overlay", "ShowTurretOutlines", false,
                "Draw each turret's own envelope outline in a dimmer colour.");
            ShowGrid = Bind(file, "Overlay", "ShowGrid", true,
                "Draw the reference azimuth / elevation grid in the 2D panel plot (45 degrees by default).");
            GridAzStep = Bind(file, "Overlay", "GridAzStep", 45f,
                new ConfigDescription("Meridian spacing in degrees (0 disables).", new AcceptableValueRange<float>(0f, 90f)));
            GridElStep = Bind(file, "Overlay", "GridElStep", 45f,
                new ConfigDescription("Parallel spacing in degrees (0 disables).", new AcceptableValueRange<float>(0f, 90f)));

            DrawPanel = Bind(file, "Panel", "DrawPanel", true,
                "Draw the 2D azimuth / elevation plot.");
            PanelScale = Bind(file, "Panel", "PanelScale", 0.81f,
                new ConfigDescription("Scale of the HUD panel.", new AcceptableValueRange<float>(0.5f, 2f)));
            PanelCenterX = Bind(file, "Panel", "PanelCenterX", 0.4977f,
                new ConfigDescription("Horizontal position of the panel centre, 0 = left edge, 1 = right edge.",
                    new AcceptableValueRange<float>(0f, 1f)));
            PanelCenterY = Bind(file, "Panel", "PanelCenterY", 0.0704f,
                new ConfigDescription("Vertical position of the panel centre, 0 = bottom edge, 1 = top edge.",
                    new AcceptableValueRange<float>(0f, 1f)));
            ShowTargets = Bind(file, "Panel", "ShowTargets", true,
                "Mark the fire-control aim point (lead / ballistic solution) and whether it is inside the coverage.");

            LineColor = Bind(file, "Colors", "LineColor", "0,1,0,1",
                "Colour of the coverage lines: union silhouette, inset edge and per-turret outlines " +
                "(r,g,b,a in 0..1 or #RRGGBBAA). Per-turret outlines use the same colour, dimmer.");
            GridColor = Bind(file, "Colors", "GridColor", "0.24,0.68,0.32,0.20",
                "Grid arc colour.");
            FillColor = Bind(file, "Colors", "FillColor", "0.18,0.62,0.26,0.12",
                "Fill colour of the 2D plot area.");
            PanelColor = Bind(file, "Colors", "PanelColor", "0.015,0.043,0.058,0.80",
                "HUD panel background.");
            AccentColor = Bind(file, "Colors", "AccentColor", "0.55,1.00,0.62,1.00",
                "HUD panel title / highlight colour.");
            WarningColor = Bind(file, "Colors", "WarningColor", "1.00,0.42,0.36,1.00",
                "Colour used for out-of-envelope warnings.");

            ScanInterval = Bind(file, "Advanced", "ScanInterval", 0.1f,
                new ConfigDescription("Seconds between turret scans.", new AcceptableValueRange<float>(0.02f, 1f)));
            PanelTest = Bind(file, "Advanced", "PanelTest", false,
                "Diagnostic: draws a synthetic 2D panel (independent of the aircraft) for layout checks.");
            OverlayTest = Bind(file, "Advanced", "OverlayTest", false,
                "Diagnostic: renders the overlay material into a RenderTexture, logs the resulting " +
                "brightness and saves overlay-test.png to BepInEx/plugins/GimbalDisplay, then stops.");

            MigrateLegacyDefaults(file);
        }

        /// <summary>
        /// 1.3.0 switched the default palette to green. Existing configs keep their values; only
        /// entries still holding the old blue defaults are rewritten.
        /// </summary>
        private void MigrateLegacyDefaults(ConfigFile file)
        {
            bool changed = false;
            changed |= ReplaceIf(GridColor, "0.32,0.74,0.90,0.20", "0.24,0.68,0.32,0.20");
            changed |= ReplaceIf(FillColor, "0.22,0.62,0.90,0.12", "0.18,0.62,0.26,0.12");
            changed |= ReplaceIf(AccentColor, "0.55,0.95,1.00,1.00", "0.55,1.00,0.62,1.00");
            changed |= MigrateLegacyLineColor(file);

            if (Math.Abs(GridAzStep.Value - 30f) < 0.001f)
            {
                GridAzStep.Value = 45f;
                changed = true;
            }

            if (Math.Abs(GridElStep.Value - 30f) < 0.001f)
            {
                GridElStep.Value = 45f;
                changed = true;
            }

            if (Math.Abs(HudLinePixels.Value - 1.8f) < 0.001f || Math.Abs(HudLinePixels.Value - 2.4f) < 0.001f)
            {
                HudLinePixels.Value = 8f;
                changed = true;
            }

            if (Math.Abs(PanelScale.Value - 0.95f) < 0.001f)
            {
                PanelScale.Value = 0.81f;
                changed = true;
            }

            if (Math.Abs(PanelCenterX.Value - 0.12f) < 0.001f)
            {
                PanelCenterX.Value = 0.4977f;
                changed = true;
            }

            if (Math.Abs(PanelCenterY.Value - 0.16f) < 0.001f)
            {
                PanelCenterY.Value = 0.0704f;
                changed = true;
            }

            if (!changed) return;

            try
            {
                file.Save();
            }
            catch (Exception)
            {
                // BepInEx also saves on shutdown
            }
        }

        /// <summary>
        /// 0.0.1(5) merged UnionColor / TurretColor into LineColor; 0.0.1(8) changed the default to
        /// pure green. A customised UnionColor from an older config is adopted once; old default
        /// colours are replaced by the new default.
        /// </summary>
        private bool MigrateLegacyLineColor(ConfigFile file)
        {
            if (string.Equals(LineColor.Value, "0.36,1.00,0.48,0.95", StringComparison.OrdinalIgnoreCase))
            {
                LineColor.Value = "0,1,0,1";
                return true;
            }

            if (!string.Equals(LineColor.Value, "0,1,0,1", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string path = file.ConfigFilePath;
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return false;

            string text;
            try
            {
                text = System.IO.File.ReadAllText(path);
            }
            catch (Exception)
            {
                return false;
            }

            var match = System.Text.RegularExpressions.Regex.Match(
                text, @"^\s*UnionColor\s*=\s*(\S+)\s*$", System.Text.RegularExpressions.RegexOptions.Multiline);
            if (!match.Success) return false;

            string legacy = match.Groups[1].Value.Trim();
            if (string.Equals(legacy, "0.42,0.92,0.98,0.95", StringComparison.OrdinalIgnoreCase)
                || string.Equals(legacy, "0.36,1.00,0.48,0.95", StringComparison.OrdinalIgnoreCase))
            {
                // Old default colours: keep the new pure-green default.
                return false;
            }

            LineColor.Value = legacy;
            return true;
        }

        private static bool ReplaceIf(ConfigEntry<string> entry, string oldValue, string newValue)
        {
            if (!string.Equals(entry.Value, oldValue, StringComparison.OrdinalIgnoreCase)) return false;
            entry.Value = newValue;
            return true;
        }

        private void OnEntryChanged(object sender, EventArgs args)
        {
            Revision++;
        }

        private ConfigEntry<T> Bind<T>(ConfigFile file, string section, string key, T value, string description)
        {
            ConfigEntry<T> entry = file.Bind(section, key, value, new ConfigDescription(description));
            entry.SettingChanged += OnEntryChanged;
            return entry;
        }

        private ConfigEntry<T> Bind<T>(ConfigFile file, string section, string key, T value, ConfigDescription description)
        {
            ConfigEntry<T> entry = file.Bind(section, key, value, description);
            entry.SettingChanged += OnEntryChanged;
            return entry;
        }

        // ------------------------------------------------------------ parsed values

        public Color ColorLine
        {
            get { return Colors.Parse(LineColor.Value, new Color(0f, 1f, 0f, 1f)); }
        }

        /// <summary>Per-turret outlines use the line colour, dimmed.</summary>
        public Color ColorTurret
        {
            get
            {
                Color line = ColorLine;
                line.r *= 0.6f;
                line.g *= 0.6f;
                line.b *= 0.6f;
                line.a *= 0.55f;
                return line;
            }
        }

        public Color ColorGrid
        {
            get { return Colors.Parse(GridColor.Value, new Color(0.24f, 0.68f, 0.32f, 0.20f)); }
        }

        public Color ColorFill
        {
            get { return Colors.Parse(FillColor.Value, new Color(0.18f, 0.62f, 0.26f, 0.12f)); }
        }

        public Color ColorPanel
        {
            get { return Colors.Parse(PanelColor.Value, new Color(0.015f, 0.043f, 0.058f, 0.80f)); }
        }

        public Color ColorAccent
        {
            get { return Colors.Parse(AccentColor.Value, new Color(0.55f, 1f, 0.62f, 1f)); }
        }

        public Color ColorWarning
        {
            get { return Colors.Parse(WarningColor.Value, new Color(1f, 0.42f, 0.36f, 1f)); }
        }
    }

    internal static class Colors
    {
        public static Color Parse(string text, Color fallback)
        {
            if (string.IsNullOrEmpty(text)) return fallback;
            text = text.Trim();

            try
            {
                if (text.StartsWith("#", StringComparison.Ordinal))
                {
                    string hex = text.Substring(1);
                    if (hex.Length == 6) hex += "FF";
                    if (hex.Length != 8) return fallback;

                    byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                    byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                    byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                    byte a = Convert.ToByte(hex.Substring(6, 2), 16);
                    return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
                }

                string[] parts = text.Split(',');
                if (parts.Length < 3) return fallback;

                float r2 = ParseComponent(parts[0], fallback.r);
                float g2 = ParseComponent(parts[1], fallback.g);
                float b2 = ParseComponent(parts[2], fallback.b);
                float a2 = parts.Length > 3 ? ParseComponent(parts[3], fallback.a) : fallback.a;
                return new Color(r2, g2, b2, a2);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static float ParseComponent(string text, float fallback)
        {
            if (!float.TryParse(text.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float value))
            {
                return fallback;
            }

            return Mathf.Clamp01(value);
        }
    }
}




