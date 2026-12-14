using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// BepInEx entry point. Draws the pointing envelope (gimbal limits) of the turrets the
    /// player is currently controlling - the selected weapon station's turrets, or every
    /// turret on the vehicle - and shows their union as a dome and a HUD plot.
    /// </summary>
    [BepInPlugin(Guid, PluginName, PluginVersionId)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.gimbaldisplay.nuclearoption";
        public const string PluginName = "Gimbal Display";
        public const string ReleaseVersion = "0.0.1";
        /// <summary>Internal build number, shown as the "(4)" suffix.</summary>
        public const string BuildNumber = "9";
        /// <summary>Human readable version: release number + internal build number.</summary>
        public const string PluginVersion = ReleaseVersion + "(" + BuildNumber + ")";
        /// <summary>BepInEx requires a parseable System.Version, so the build number is the 4th part.</summary>
        public const string PluginVersionId = ReleaseVersion + "." + BuildNumber;

        internal static Plugin Instance { get; private set; }
        internal static ManualLogSource Log { get; private set; }

        private PluginConfig _config;
        private GimbalSession _session;
        private bool _shown = true;
        private bool _overlayTestStarted;
        private bool _legacyInputAvailable = true;
        private readonly Dictionary<string, float> _lastErrorTimes = new Dictionary<string, float>(4);

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            _config = new PluginConfig(base.Config);
            GameLink.Initialize();
            Localization.Initialize(_config.Language.Value);
            _session = new GimbalSession();


            Log.LogInfo(PluginName + " " + PluginVersion + " loaded. Game fields: "
                        + (GameLink.LimitsAvailable ? "ok" : "not all bound (see warnings above)"));
        }

        private void Update()
        {
            try
            {
                if (_config == null || _session == null) return;
                HandleKeys();

                if (_config.OverlayTest.Value && !_overlayTestStarted)
                {
                    _overlayTestStarted = true;
                    OverlayTestHarness.Begin(System.IO.Path.Combine(Paths.PluginPath, "GimbalDisplay"));
                }

                if (!_config.Enabled.Value || !_shown)
                {
                    _session.Hide();
                    return;
                }

                _session.Tick(_config);
            }
            catch (Exception exception)
            {
                LogThrottled("update", exception);
            }
        }

        private void OnGUI()
        {
            try
            {
                if (_config == null || _session == null) return;
                if (!_config.Enabled.Value || !_shown) return;
                _session.Panel.Draw(_config);
            }
            catch (Exception exception)
            {
                LogThrottled("gui", exception);
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_session != null) _session.Dispose();
            }
            catch (Exception)
            {
                // shutting down anyway
            }
        }

        private void HandleKeys()
        {
            if (!_legacyInputAvailable) return;

            try
            {
                if (_config.ToggleKey.Value.IsDown())
                {
                    _shown = !_shown;
                    Log.LogInfo("Overlay " + (_shown ? "shown" : "hidden"));
                }

                if (_config.DumpKey.Value.IsDown())
                {
                    _session.Dump(_config);
                }

                if (_config.PanelKey.Value.IsDown())
                {
                    _config.DrawPanel.Value = !_config.DrawPanel.Value;
                    Log.LogInfo("2D panel " + (_config.DrawPanel.Value ? "shown" : "hidden"));
                }
            }
            catch (Exception exception)
            {
                _legacyInputAvailable = false;
                Log.LogWarning("Keyboard shortcuts disabled: " + exception.GetType().Name + ": " + exception.Message
                               + " (the overlay still works; edit the config file instead).");
            }
        }

        private void LogThrottled(string key, Exception exception)
        {
            float now = Time.realtimeSinceStartup;
            if (_lastErrorTimes.TryGetValue(key, out float last) && now - last < 10f) return;
            _lastErrorTimes[key] = now;
            Log.LogError(key + " failed: " + exception);
        }
    }
}




