using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>Diagnostic dump for troubleshooting game-version changes (DumpKey / DumpOnStart).</summary>
    internal static class Diagnostics
    {
        public static void Dump(Unit unit, List<TurretSnapshot> snapshots, string weaponName, PluginConfig config)
        {
            var builder = new StringBuilder(2048);
            builder.AppendLine("=== GimbalDisplay diagnostic dump ===");

            try
            {
                builder.AppendLine("unit: " + (unit != null ? unit.name : "<none>")
                                   + "  unitName: " + SafeUnitName(unit)
                                   + "  disabled: " + (unit != null && unit.disabled));
                builder.AppendLine("weapon: " + (string.IsNullOrEmpty(weaponName) ? "<all turrets>" : weaponName)
                                   + "  mode: " + config.Mode.Value
                                   + "  source: " + config.Source.Value
                                   + "  overlay: " + config.DrawOverlay.Value
                                   + "  blend: Additive"
                                   + "  opacity: " + config.Opacity.Value.ToString("0.##")
                                   + "  shader: " + OverlayMaterial.ShaderName);
                builder.AppendLine("hud visibility: " + HudState());

                if (unit != null)
                {
                    List<WeaponStation> stations = GameLink.Stations(unit);
                    builder.AppendLine("weapon stations: " + (stations != null ? stations.Count : 0));
                    if (stations != null)
                    {
                        for (int i = 0; i < stations.Count; i++)
                        {
                            WeaponStation station = stations[i];
                            if (station == null)
                            {
                                builder.AppendLine("  [" + i + "] <null>");
                                continue;
                            }

                            string name = "<no WeaponInfo>";
                            int turretCount = 0;
                            try
                            {
                                if (station.WeaponInfo != null) name = station.WeaponInfo.weaponName;
                                if (station.Turrets != null) turretCount = station.Turrets.Count;
                            }
                            catch (Exception)
                            {
                                // ignored
                            }

                            builder.AppendLine("  [" + i + "] " + name + "  turrets=" + turretCount
                                               + (station == GameLink.CurrentStation() ? "  <selected>" : string.Empty));
                        }
                    }
                }

                builder.AppendLine("turret snapshots: " + snapshots.Count);
                for (int i = 0; i < snapshots.Count; i++)
                {
                    TurretSnapshot snapshot = snapshots[i];
                    if (snapshot == null || snapshot.Turret == null) continue;

                    builder.AppendLine("  [" + i + "] " + snapshot.Turret.name
                                       + " parent=" + (snapshot.Parent != null ? snapshot.Parent.name : "<null>")
                                       + " limits=" + snapshot.Limits
                                      + " fromGame=" + snapshot.LimitsFromGame
                                      + " frameError=" + snapshot.Frame.OrthonormalityErrorDegrees().ToString("0.##")
                                      + " baseline=(" + snapshot.Frame.Baseline.X.ToString("0.##") + ","
                                      + snapshot.Frame.Baseline.Y.ToString("0.##") + ","
                                      + snapshot.Frame.Baseline.Z.ToString("0.##") + ")"
                                      + " cones=" + snapshot.Cones.Length
                                       + " aim=" + snapshot.AimDirection
                                       + (snapshot.AimPointValid
                                           ? " fc-aimpoint=" + snapshot.AimPointDistance.ToString("0") + "m"
                                           : string.Empty));

                    for (int c = 0; c < snapshot.Cones.Length; c++)
                    {
                        builder.AppendLine("      cone[" + c + "] " + snapshot.Cones[c]);
                    }
                }

                var bound = new StringBuilder();
                foreach (KeyValuePair<string, string> pair in GameLink.BoundFields)
                {
                    if (bound.Length > 0) bound.Append(", ");
                    bound.Append(pair.Key).Append(" -> ").Append(pair.Value);
                }

                builder.AppendLine("bound fields: " + (bound.Length > 0 ? bound.ToString() : "<none>"));
                builder.AppendLine("missing fields: " + (GameLink.Missing.Count > 0 ? string.Join(", ", GameLink.Missing) : "<none>"));
            }
            catch (Exception exception)
            {
                builder.AppendLine("dump failed: " + exception);
            }

            Plugin.Log.LogInfo(builder.ToString());
        }

        private static string SafeUnitName(Unit unit)
        {
            if (unit == null) return "<none>";
            try
            {
                return unit.unitName ?? unit.name;
            }
            catch (Exception)
            {
                return "<error>";
            }
        }

        /// <summary>Inputs of the "follow the native HUD" gate, for troubleshooting.</summary>
        private static string HudState()
        {
            var builder = new StringBuilder(96);
            try
            {
                builder.Append("visible=").Append(GameLink.IsGameHudVisible()).Append(' ');
            }
            catch (Exception)
            {
                builder.Append("visible=? ");
            }

            try
            {
                builder.Append("paused=").Append(GameplayUI.GameIsPaused).Append(' ');
            }
            catch (Exception)
            {
                builder.Append("paused=? ");
            }

            try
            {
                builder.Append("cinematic=").Append(PlayerSettings.cinematicMode).Append(' ');
            }
            catch (Exception)
            {
                builder.Append("cinematic=? ");
            }

            try
            {
                builder.Append("map=").Append(DynamicMap.mapMaximized).Append(' ');
            }
            catch (Exception)
            {
                builder.Append("map=? ");
            }

            try
            {
                Canvas canvas = GameLink.HudCanvas;
                builder.Append("hudCanvas=").Append(canvas == null ? "null" : canvas.enabled.ToString()).Append(' ');
            }
            catch (Exception)
            {
                builder.Append("hudCanvas=? ");
            }

            try
            {
                Canvas flight = GameLink.FlightHudCanvas;
                builder.Append("flightCanvas=")
                    .Append(flight == null ? "null" : (flight.enabled && flight.gameObject.activeInHierarchy).ToString());
            }
            catch (Exception)
            {
                builder.Append("flightCanvas=?");
            }

            return builder.ToString();
        }
    }
}

