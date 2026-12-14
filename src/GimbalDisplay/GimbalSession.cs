using System;
using System.Collections.Generic;
using GimbalDisplay.Core;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// Glue between the game state and the presentation: finds the player's vehicle, picks the
    /// turrets that make up the current firing group, rebuilds the union geometry when it
    /// changes and keeps the live markers up to date.
    /// </summary>
    internal sealed class GimbalSession : IDisposable
    {
        private const int MaskAzCells = 240;   // 1.5 degrees per cell
        private const int MaskElCells = 120;

        private readonly HudProjectionRenderer _hud = new HudProjectionRenderer();
        private readonly HudPanel _panel = new HudPanel();
        private readonly List<TurretSnapshot> _snapshots = new List<TurretSnapshot>(8);

        private UnionCoverage _coverage;
        private CoverageMask _mask;
        private CoverageGeometry _geometry;
        private string _weaponName = string.Empty;

        private Unit _unit;
        private Transform _hull;
        private float _nextScan;
        private bool _dirty = true;
        private int _settingsRevision = int.MinValue;
        private bool _dumped;

        private float _envelopeMin;
        private float _envelopeMax;
        private bool _envelopeFullAzimuth;

        public HudPanel Panel
        {
            get { return _panel; }
        }

        public bool HasContent
        {
            get { return _coverage != null && !_coverage.IsEmpty && _mask != null; }
        }

        public int TurretCount
        {
            get { return _snapshots.Count; }
        }

        public void Tick(PluginConfig config)
        {
            Unit unit = GameLink.ResolveUnit(config.Source.Value);
            if (unit == null || unit.disabled)
            {
                Hide();
                return;
            }

            if (config.FollowGameHud.Value && !GameLink.IsGameHudVisible())
            {
                Hide();
                return;
            }

            Transform hull = unit.transform;
            if (hull == null)
            {
                Hide();
                return;
            }

            if (unit != _unit || hull != _hull)
            {
                _unit = unit;
                _hull = hull;
                _snapshots.Clear();
                _coverage = null;
                _mask = null;
                _weaponName = string.Empty;
                _dirty = true;
                _nextScan = 0f;
            }

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + Mathf.Clamp(config.ScanInterval.Value, 0.02f, 1f);
                Scan(unit, config);
            }

            for (int i = 0; i < _snapshots.Count; i++)
            {
                _snapshots[i].UpdateLive(_hull, config.ShowTargets.Value);
            }

            if (_dirty || _settingsRevision != config.Revision)
            {
                Rebuild(config);
                _dirty = false;
                _settingsRevision = config.Revision;
            }

            _hud.SetVisible(HasContent && config.DrawOverlay.Value);
            if (HasContent && config.DrawOverlay.Value)
            {
                _hud.Refresh(_hull, GameLink.MainCamera);
            }

            _panel.Visible = config.DrawPanel.Value && HasContent;
        }

        public void Hide()
        {
            _hud.SetVisible(false);
            _panel.Visible = false;
        }

        /// <summary>Initialises the HUD projection canvas at startup (diagnostics friendly).</summary>
        public void Prewarm()
        {
            try
            {
                _hud.Prewarm();
            }
            catch (Exception exception)
            {
                Plugin.Log.LogWarning("HUD projection prewarm failed: " + exception);
            }
        }

        public void Dump(PluginConfig config)
        {
            Diagnostics.Dump(_unit, _snapshots, _weaponName, config);
        }

        // ---------------------------------------------------------------- scanning

        private void Scan(Unit unit, PluginConfig config)
        {
            // The station selection only makes sense for the player's own aircraft.
            bool isPlayerUnit = unit == GameLink.PlayerAircraft;
            WeaponStation station = isPlayerUnit ? GameLink.CurrentStation() : null;
            List<Turret> turrets = SelectTurrets(unit, station, config, out string weaponName);

            var next = new List<TurretSnapshot>(turrets.Count);
            for (int i = 0; i < turrets.Count; i++)
            {
                Turret turret = turrets[i];
                string label = turret != null && !string.IsNullOrEmpty(turret.name) ? turret.name : "Turret " + (i + 1);
                next.Add(TurretSnapshot.Create(turret, _hull, config, label));
            }

            bool changed = IsDifferent(next, _snapshots);
            if (weaponName != _weaponName)
            {
                _weaponName = weaponName;
                changed = true;
            }

            _snapshots.Clear();
            _snapshots.AddRange(next);

            if (changed)
            {
                _dirty = true;
                if (config.VerboseLogging.Value)
                {
                    Plugin.Log.LogInfo("Turret set changed: " + _snapshots.Count + " turret(s), weapon="
                                       + (string.IsNullOrEmpty(_weaponName) ? "<all>" : _weaponName));
                }
            }

            if (config.DumpOnStart.Value && !_dumped && _snapshots.Count > 0)
            {
                _dumped = true;
                Diagnostics.Dump(_unit, _snapshots, _weaponName, config);
            }
        }

        private static bool IsDifferent(List<TurretSnapshot> next, List<TurretSnapshot> current)
        {
            if (next.Count != current.Count) return true;

            for (int i = 0; i < next.Count; i++)
            {
                TurretSnapshot a = next[i];
                TurretSnapshot b = current[i];
                if (a.Turret != b.Turret) return true;
                if (a.Limits.YawHalfRange != b.Limits.YawHalfRange) return true;
                if (a.Limits.ElevationMin != b.Limits.ElevationMin) return true;
                if (a.Limits.ElevationMax != b.Limits.ElevationMax) return true;
                if (Quaternion.Angle(a.ParentRelativeRotation, b.ParentRelativeRotation) > 0.25f) return true;
            }

            return false;
        }

        private List<Turret> SelectTurrets(Unit unit, WeaponStation station, PluginConfig config, out string weaponName)
        {
            var result = new List<Turret>(8);
            weaponName = null;

            string mode = config.Mode.Value ?? "Auto";
            bool stationFirst = !string.Equals(mode, "AllTurrets", StringComparison.OrdinalIgnoreCase);

            if (stationFirst && station != null)
            {
                try
                {
                    if (station.WeaponInfo != null) weaponName = station.WeaponInfo.weaponName;
                }
                catch (Exception)
                {
                    weaponName = null;
                }

                List<Turret> stationTurrets = null;
                try
                {
                    stationTurrets = station.Turrets;
                }
                catch (Exception)
                {
                    stationTurrets = null;
                }

                if (stationTurrets != null)
                {
                    for (int i = 0; i < stationTurrets.Count; i++)
                    {
                        AddIfUsable(stationTurrets[i], result, config);
                    }
                }
            }

            bool fallBackToAll = !stationFirst || (result.Count == 0 && stationFirst);
            if (fallBackToAll)
            {
                weaponName = null;
                Turret[] all = unit.GetComponentsInChildren<Turret>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    AddIfUsable(all[i], result, config);
                }
            }

            return result;
        }

        private static void AddIfUsable(Turret turret, List<Turret> target, PluginConfig config)
        {
            if (turret == null) return;

            GameObject go = turret.gameObject;
            if (go == null || !go.activeInHierarchy) return;
            if (!config.IncludeDisabledTurrets.Value && !turret.enabled) return;

            for (int i = 0; i < target.Count; i++)
            {
                if (target[i] == turret) return;
            }

            target.Add(turret);
        }

        // ---------------------------------------------------------------- rebuild

        private void Rebuild(PluginConfig config)
        {
            if (_snapshots.Count == 0)
            {
                _coverage = null;
                _mask = null;
                _geometry = null;
                _hud.SetVisible(false);
                _panel.Clear();
                return;
            }

            var specs = new List<TurretSpec>(_snapshots.Count);
            for (int i = 0; i < _snapshots.Count; i++)
            {
                TurretSnapshot snapshot = _snapshots[i];
                specs.Add(new TurretSpec(snapshot.Label, snapshot.Limits, snapshot.Frame, snapshot.Cones));
            }

            _coverage = new UnionCoverage(specs);
            _mask = _coverage.BuildMask(MaskAzCells, MaskElCells);
            _mask.TryGetEnvelopeExtremes(out _envelopeMin, out _envelopeMax, out _envelopeFullAzimuth);

            _geometry = new CoverageGeometry();
            _geometry.Union.AddRange(_coverage.BuildUnionOutline(1f, 1f));
            _geometry.UnionInner.AddRange(_coverage.BuildUnionInnerOutline(1f, 1f, 0.45f));
            for (int i = 0; i < _coverage.Count; i++)
            {
                _geometry.TurretOutlines.AddRange(_coverage.BuildTurretOutline(i, 1f, 2f));
            }

            _hud.SetGeometry(_geometry);
            _hud.SetStyle(config.ColorUnion, config.ColorTurret, config.HudLinePixels.Value,
                config.ShowTurretOutlines.Value, BlendModeOf(config), config.Opacity.Value);

            _panel.SetModel(_coverage, _mask, _snapshots, _weaponName,
                _envelopeMin, _envelopeMax, _envelopeFullAzimuth, config.Revision, config);

            if (config.VerboseLogging.Value)
            {
                Plugin.Log.LogInfo("Rebuilt coverage: " + _coverage.Count + " turret(s), coverage "
                                   + _mask.CoverageFraction.ToString("P1"));
            }
        }

        public void Dispose()
        {
            _hud.Dispose();
            _panel.Dispose();
        }

        private static int BlendModeOf(PluginConfig config)
        {
            string value = config.Blend.Value;
            if (string.Equals(value, "Screen", StringComparison.OrdinalIgnoreCase)) return OverlayMaterial.BlendScreen;
            if (string.Equals(value, "Additive", StringComparison.OrdinalIgnoreCase)) return OverlayMaterial.BlendAdditive;
            return OverlayMaterial.BlendAlpha;
        }
    }
}
