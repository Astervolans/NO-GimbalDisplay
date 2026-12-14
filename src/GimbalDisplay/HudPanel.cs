using System;
using System.Collections.Generic;
using System.Globalization;
using GimbalDisplay.Core;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>
    /// The 2D HUD panel: an azimuth / elevation plot of the union envelope plus a compact
    /// read-out. The panel is laid out around a configurable centre point (screen ratios) and
    /// sizes itself from the measured text so Chinese / long weapon names are never clipped.
    /// </summary>
    internal sealed class HudPanel : IDisposable
    {
        private const float PlotWidthUnits = 288f;
        private const float PlotHeightUnits = 144f;

        private Texture2D _plot;
        private Texture2D _noseIcon;
        private CoverageMask _builtMask;
        private int _builtRevision = int.MinValue;
        private float _styleScale = -1f;

        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _smallStyle;

        private UnionCoverage _coverage;
        private CoverageMask _mask;
        private List<TurretSnapshot> _snapshots = new List<TurretSnapshot>();
        private string _weaponName = string.Empty;
        private bool _hasEnvelope;

        public bool Visible { get; set; }

        public bool HasModel
        {
            get { return _coverage != null && !_coverage.IsEmpty; }
        }

        public void SetModel(
            UnionCoverage coverage,
            CoverageMask mask,
            List<TurretSnapshot> snapshots,
            string weaponName,
            int revision,
            PluginConfig config)
        {
            _coverage = coverage;
            _mask = mask;
            _snapshots = snapshots ?? new List<TurretSnapshot>();
            _weaponName = weaponName ?? string.Empty;
            _hasEnvelope = coverage != null && !coverage.IsEmpty;

            if (mask != null && (mask != _builtMask || revision != _builtRevision))
            {
                BuildTexture(mask, config);
                _builtMask = mask;
                _builtRevision = revision;
            }
        }

        public void Clear()
        {
            _coverage = null;
            _mask = null;
            _snapshots = new List<TurretSnapshot>();
            _hasEnvelope = false;
            Visible = false;
        }

        // ---------------------------------------------------------------- rendering

        private void BuildTexture(CoverageMask mask, PluginConfig config)
        {
            int width = Mathf.RoundToInt(PlotWidthUnits);
            int height = Mathf.RoundToInt(PlotHeightUnits);

            if (_plot == null || _plot.width != width || _plot.height != height)
            {
                if (_plot != null) UnityEngine.Object.Destroy(_plot);
                _plot = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "GimbalDisplay.Plot",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            }

            Color fill = config.ColorFill;
            fill.a = 0.50f;
            Color edge = config.ColorLine;
            edge.a = 1f;

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float elevation = 90f - (y + 0.5f) * 180f / height;
                for (int x = 0; x < width; x++)
                {
                    float azimuth = -180f + (x + 0.5f) * 360f / width;
                    // SetPixels32 expects the buffer to start at the bottom-left row, while
                    // "y" here counts from the top of the plot (elevation +90 down to -90).
                    int index = (height - 1 - y) * width + x;

                    if (!mask.Contains(azimuth, elevation))
                    {
                        pixels[index] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    mask.CellOf(azimuth, elevation, out int azIndex, out int elIndex);
                    if (mask.IsEdge(azIndex, elIndex))
                    {
                        pixels[index] = edge;
                        continue;
                    }

                    pixels[index] = fill;
                }
            }

            _plot.SetPixels32(pixels);
            _plot.Apply(false, false);
        }

        public void Draw(PluginConfig config)
        {
            if (!Visible || _plot == null || !HasModel) return;

            float ui = Screen.height / 1080f;
            float scale = Mathf.Clamp(config.PanelScale.Value * ui, 0.4f, 3f);
            EnsureStyles(scale);

            string title = Localization.T("TURRET COVERAGE", "炮塔指向范围");
            string count = BuildCountText();
            string weapon = string.IsNullOrEmpty(_weaponName)
                ? Localization.T("vehicle turrets", "载具炮塔")
                : _weaponName;
            BuildTargetText(config, out string target, out Color targetColor);

            int pad = Mathf.RoundToInt(9f * scale);
            int gap = Mathf.RoundToInt(4f * scale);
            int plotW = Mathf.RoundToInt(PlotWidthUnits * scale);
            int plotH = Mathf.RoundToInt(PlotHeightUnits * scale);
            int titleH = Mathf.CeilToInt(_titleStyle.lineHeight) + 2;
            int textH = Mathf.CeilToInt(_textStyle.lineHeight) + 2;
            int smallH = Mathf.CeilToInt(_smallStyle.lineHeight) + 2;

            float titleWidth = Measure(title, _titleStyle) + Measure(count, _smallStyle) + 16f * scale;
            float contentWidth = Mathf.Max(plotW, titleWidth);
            contentWidth = Mathf.Max(contentWidth, Measure(weapon, _textStyle));
            if (!string.IsNullOrEmpty(target)) contentWidth = Mathf.Max(contentWidth, Measure(target, _smallStyle));

            float width = Mathf.Clamp(contentWidth + pad * 2f, plotW + pad * 2f, Screen.width * 0.6f);
            float height = pad + titleH + gap + plotH + gap + textH
                           + (string.IsNullOrEmpty(target) ? 0 : smallH) + Mathf.Round(8f * scale);

            float centerX = Mathf.Clamp01(config.PanelCenterX.Value) * Screen.width;
            float centerY = (1f - Mathf.Clamp01(config.PanelCenterY.Value)) * Screen.height;
            float x = Mathf.Clamp(centerX - width * 0.5f, 0f, Mathf.Max(0f, Screen.width - width));
            float y = Mathf.Clamp(centerY - height * 0.5f, 0f, Mathf.Max(0f, Screen.height - height));

            var panelRect = new Rect(x, y, width, height);
            Fill(panelRect, config.ColorPanel);

            Color accent = config.ColorAccent;
            Color border = accent;
            border.a *= 0.35f;
            Stroke(panelRect, Mathf.Max(1f, scale), border);

            var titleRect = new Rect(x + pad, y + pad * 0.55f, width - pad * 2f, titleH);
            var accentRect = new Rect(x + pad, titleRect.yMax + 1f * scale, width - pad * 2f, Mathf.Max(1f, scale));
            Fill(accentRect, border);

            var plotRect = new Rect(x + pad, titleRect.yMax + gap, plotW, plotH);
            GUI.color = Color.white;
            GUI.DrawTexture(plotRect, _plot, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            Stroke(plotRect, Mathf.Max(1f, scale * 0.8f), border);

            DrawReferenceGrid(plotRect, scale, config);
            DrawNose(plotRect, scale, config);

            bool limitsMissing = !GameLink.LimitsAvailable;
            Label(titleRect, title, _titleStyle, limitsMissing ? config.ColorWarning : accent);
            Label(titleRect, count, _smallStyle, Color.Lerp(accent, Color.white, 0.35f), TextAnchor.MiddleRight);

            DrawMarkers(plotRect, scale, config);

            float lineY = plotRect.yMax + gap;
            var lineRect = new Rect(x + pad, lineY, width - pad * 2f, textH);
            DrawFitted(lineRect, weapon, _textStyle, Color.Lerp(accent, Color.white, 0.55f));
            lineY += textH;

            if (!string.IsNullOrEmpty(target))
            {
                lineRect = new Rect(x + pad, lineY, width - pad * 2f, smallH);
                DrawFitted(lineRect, target, _smallStyle, targetColor);
            }
        }

        private string BuildCountText()
        {
            string count = _snapshots.Count == 1
                ? Localization.T("1 turret", "1 个炮塔")
                : string.Format(CultureInfo.InvariantCulture, Localization.T("{0} turrets", "{0} 个炮塔"), _snapshots.Count);
            if (_snapshots.Count > 1) count += " " + Localization.T("(union)", "(并集)");
            return count;
        }

        private void BuildTargetText(PluginConfig config, out string target, out Color targetColor)
        {
            target = string.Empty;
            targetColor = config.ColorAccent;

            if (!config.ShowTargets.Value) return;

            for (int i = 0; i < _snapshots.Count; i++)
            {
                TurretSnapshot snapshot = _snapshots[i];
                if (snapshot == null || !snapshot.AimPointValid) continue;

                bool covered = _coverage != null && _coverage.ContainsHullDirection(ToCore(snapshot.AimPointDirection));
                targetColor = covered ? config.ColorAccent : config.ColorWarning;
                target = Localization.T("AIMPOINT ", "瞄准点 ")
                         + FormatDistance(snapshot.AimPointDistance) + "  "
                         + (covered ? Localization.T("IN ARC", "包线内") : Localization.T("OUT OF ARC", "超出包线"));
                return;
            }
        }

        /// <summary>
        /// Reference grid across the whole plot (45° by default), independent of the coverage fill,
        /// so directions like 45 / 90 / 135 can be read off even outside the turret's envelope.
        /// The zero axes are drawn a little stronger and carry the nose marker (see DrawNose).
        /// </summary>
        private static void DrawReferenceGrid(Rect plotRect, float scale, PluginConfig config)
        {
            if (!config.ShowGrid.Value) return;

            Color line = config.ColorGrid;
            line.a = Mathf.Clamp01(Mathf.Max(line.a, 0.28f));
            float thickness = Mathf.Max(1f, scale * 0.6f);

            float azStep = config.GridAzStep.Value;
            if (azStep > 0.1f)
            {
                for (float az = -180f + azStep; az < 180f - 0.01f; az += azStep)
                {
                    float x = plotRect.x + (az + 180f) / 360f * plotRect.width;
                    Fill(new Rect(x - thickness * 0.5f, plotRect.y, thickness, plotRect.height), line);
                }
            }

            float elStep = config.GridElStep.Value;
            if (elStep > 0.1f)
            {
                for (float el = -90f + elStep; el < 90f - 0.01f; el += elStep)
                {
                    float y = plotRect.y + (90f - el) / 180f * plotRect.height;
                    Fill(new Rect(plotRect.x, y - thickness * 0.5f, plotRect.width, thickness), line);
                }
            }

            // Nose axes: azimuth 0 and elevation 0.
            Color axis = line;
            axis.a = Mathf.Clamp01(line.a + 0.22f);
            float centreX = plotRect.x + plotRect.width * 0.5f;
            float centreY = plotRect.y + plotRect.height * 0.5f;
            Fill(new Rect(centreX - thickness * 0.5f, plotRect.y, thickness, plotRect.height), axis);
            Fill(new Rect(plotRect.x, centreY - thickness * 0.5f, plotRect.width, thickness), axis);
        }

        private void DrawNose(Rect plotRect, float scale, PluginConfig config)
        {
            Vector2 nose = PlotPoint(plotRect, 0f, 0f);
            Color color = config.ColorAccent;
            color.a = 0.95f;
            float width = 27f * scale;
            float height = width * 0.5f;
            var iconRect = new Rect(nose.x - width * 0.5f, nose.y - height * 0.5f, width, height);

            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(iconRect, NoseIcon, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        /// <summary>
        /// A white "W" shaped aircraft reference symbol (like the game's nose marker), generated once
        /// and tinted with the accent colour at draw time.
        /// </summary>
        private Texture2D NoseIcon
        {
            get
            {
                if (_noseIcon != null) return _noseIcon;

                const int width = 64;
                const int height = 32;
                var icon = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "GimbalDisplay.NoseIcon",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };

                var points = new[]
                {
                    new Vector2(4f, 6f),
                    new Vector2(18f, 25f),
                    new Vector2(32f, 13f),
                    new Vector2(46f, 25f),
                    new Vector2(60f, 6f),
                };

                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        float distance = float.MaxValue;
                        for (int i = 0; i + 1 < points.Length; i++)
                        {
                            distance = Mathf.Min(distance, DistanceToSegment(new Vector2(x + 0.5f, y + 0.5f), points[i], points[i + 1]));
                        }

                        float alpha = Mathf.Clamp01(2.6f - distance);
                        pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                }

                icon.SetPixels32(pixels);
                icon.Apply(false, false);
                _noseIcon = icon;
                return icon;
            }
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSquared = ab.sqrMagnitude;
            if (lengthSquared < 1e-6f) return Vector2.Distance(point, a);

            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSquared);
            return Vector2.Distance(point, a + ab * t);
        }

        private void DrawMarkers(Rect plotRect, float scale, PluginConfig config)
        {
            if (_snapshots == null) return;

            Color aimColor = new Color(1f, 1f, 1f, 0.92f);
            for (int i = 0; i < _snapshots.Count; i++)
            {
                TurretSnapshot snapshot = _snapshots[i];
                if (snapshot == null) continue;

                UnionCoverage.AnglesFromDirection(ToCore(snapshot.AimDirection), out float azimuth, out float elevation);
                Vector2 point = PlotPoint(plotRect, azimuth, elevation);
                DrawCross(point, 7f * scale, Mathf.Max(1f, scale), aimColor);

                if (!config.ShowTargets.Value || !snapshot.AimPointValid) continue;

                UnionCoverage.AnglesFromDirection(ToCore(snapshot.AimPointDirection), out float aimAzimuth, out float aimElevation);
                bool covered = _coverage != null && _coverage.ContainsHullDirection(ToCore(snapshot.AimPointDirection));
                Vector2 aimPoint = PlotPoint(plotRect, aimAzimuth, aimElevation);
                DrawDiamond(aimPoint, 5f * scale, Mathf.Max(1f, scale), covered ? config.ColorAccent : config.ColorWarning);
            }
        }

        private static Vector2 PlotPoint(Rect plotRect, float azimuth, float elevation)
        {
            float x = plotRect.x + Mathf.Clamp01((azimuth + 180f) / 360f) * plotRect.width;
            float y = plotRect.y + Mathf.Clamp01((90f - elevation) / 180f) * plotRect.height;
            return new Vector2(Mathf.Clamp(x, plotRect.x + 3f, plotRect.xMax - 3f),
                Mathf.Clamp(y, plotRect.y + 3f, plotRect.yMax - 3f));
        }

        private static string FormatDistance(float metres)
        {
            if (metres >= 1000f)
            {
                return (metres / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km";
            }

            return Mathf.RoundToInt(metres).ToString(CultureInfo.InvariantCulture) + " m";
        }

        // ---------------------------------------------------------------- primitives

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Stroke(Rect rect, float thickness, Color color)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private static void DrawCross(Vector2 centre, float size, float thickness, Color color)
        {
            Fill(new Rect(centre.x - size * 0.5f, centre.y - thickness * 0.5f, size, thickness), color);
            Fill(new Rect(centre.x - thickness * 0.5f, centre.y - size * 0.5f, thickness, size), color);
        }

        private static void DrawDiamond(Vector2 centre, float size, float thickness, Color color)
        {
            float half = size * 0.5f;
            Fill(new Rect(centre.x - half, centre.y - half, size, thickness), color);
            Fill(new Rect(centre.x - half, centre.y + half - thickness, size, thickness), color);
            Fill(new Rect(centre.x - half, centre.y - half, thickness, size), color);
            Fill(new Rect(centre.x + half - thickness, centre.y - half, thickness, size), color);
        }

        private static float Measure(string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text) || style == null) return 0f;
            return style.CalcSize(new GUIContent(text)).x;
        }

        /// <summary>Draws text, shrinking the font a little when it would be clipped by the panel.</summary>
        private static void DrawFitted(Rect rect, string text, GUIStyle style, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            if (string.IsNullOrEmpty(text) || style == null) return;

            int baseSize = style.fontSize;
            float available = rect.width - 2f;
            float measured = Measure(text, style);
            if (measured > available && measured > 1f)
            {
                int fitted = Mathf.Max(7, Mathf.FloorToInt(baseSize * available / measured));
                if (fitted < baseSize) style.fontSize = fitted;
            }

            Label(rect, text, style, color, alignment);
            style.fontSize = baseSize;
        }

        private static void Label(Rect rect, string text, GUIStyle style, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            if (style == null || string.IsNullOrEmpty(text)) return;

            TextAnchor previous = style.alignment;
            style.alignment = alignment;
            Color old = GUI.color;
            GUI.color = color;
            GUI.Label(rect, text, style);
            GUI.color = old;
            style.alignment = previous;
        }

        private void EnsureStyles(float scale)
        {
            if (_titleStyle != null && Mathf.Abs(_styleScale - scale) < 0.001f) return;

            _styleScale = scale;
            Font font = Localization.UiFont;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = Mathf.Max(10, Mathf.RoundToInt(12.5f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
                richText = false,
            };
            _titleStyle.normal.textColor = Color.white;

            _textStyle = new GUIStyle(_titleStyle)
            {
                fontSize = Mathf.Max(9, Mathf.RoundToInt(11.5f * scale)),
                fontStyle = FontStyle.Normal,
            };
            _textStyle.normal.textColor = Color.white;

            _smallStyle = new GUIStyle(_textStyle)
            {
                fontSize = Mathf.Max(8, Mathf.RoundToInt(10f * scale)),
            };
            _smallStyle.normal.textColor = Color.white;
        }

        private static Vec3 ToCore(Vector3 value)
        {
            return new Vec3(value.x, value.y, value.z);
        }

        public void Dispose()
        {
            if (_plot != null)
            {
                UnityEngine.Object.Destroy(_plot);
                _plot = null;
            }

            if (_noseIcon != null)
            {
                UnityEngine.Object.Destroy(_noseIcon);
                _noseIcon = null;
            }

            _builtMask = null;
        }
    }
}
