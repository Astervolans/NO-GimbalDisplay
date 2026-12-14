using System;
using System.Collections.Generic;
using GimbalDisplay.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// Draws the coverage envelope as a HUD overlay "at infinity".
    ///
    /// The lines are a ScreenSpaceOverlay canvas (a custom <see cref="OverlayGraphic"/>), opened
    /// lazily when the HUD is first shown. Being a canvas, the lines are composited after every
    /// camera - including the game's separate cockpit camera - so neither the cockpit nor the
    /// airframe can occlude them. The canvas is sorted just below the lowest active overlay canvas
    /// (the game's own HUD), so the native HUD stays on top and the 2D panel (IMGUI) is unaffected.
    ///
    /// Geometry is projected with the camera's rotation only (no position), so the envelope does not
    /// move with the airframe; lines are continuous mitred ribbons (see <see cref="HudRibbon"/>).
    /// </summary>
    internal sealed class HudProjectionRenderer : IDisposable
    {
        private readonly HudProjector _projector = new HudProjector();
        private CoverageGeometry _geometry;

        private GameObject _root;
        private Canvas _canvas;
        private OverlayGraphic _graphic;
        private Material _material;

        private Color _lineColor = new Color(0f, 1f, 0f, 1f);
        private float _linePixels = 2.4f;
        private bool _showTurretOutlines = true;
        private float _opacity = 1f;
        private bool _softEdges = true;

        private bool _dirty = true;
        private bool _resourcesReady;
        private bool _warned;
        private float _nextOrderRefresh;

        private Quaternion _lastHullRotation;
        private Quaternion _lastCameraRotation;
        private float _lastTanHalf = -1f;
        private float _lastAspect = -1f;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

        private readonly List<RibbonRun> _runs = new List<RibbonRun>(64);
        private readonly List<Vector2> _link = new List<Vector2>(2);
        private bool[] _valid = new bool[0];

        public bool Visible { get; private set; }

        public bool Available
        {
            get { return OverlayMaterial.ShaderName != "<none>"; }
        }

        public void SetGeometry(CoverageGeometry geometry)
        {
            _geometry = geometry;
            _dirty = true;
        }

        public void SetStyle(Color line, float linePixels, bool showTurretOutlines, float opacity, bool softEdges)
        {
            _lineColor = line;
            _linePixels = Mathf.Clamp(linePixels, 0.5f, 8f);
            _showTurretOutlines = showTurretOutlines;
            _opacity = Mathf.Clamp01(opacity);
            _softEdges = softEdges;
            _dirty = true;
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;

            if (!visible)
            {
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }

            EnsureResources();
            if (!_resourcesReady) return;

            AdoptGameOrder();
            if (_root != null && !_root.activeSelf) _root.SetActive(true);
            _dirty = true;
        }

        /// <summary>Projects and rebuilds the overlay. Runs every frame while visible.</summary>
        public void Refresh(Transform hull, Camera camera)
        {
            if (!Visible || _geometry == null || hull == null || camera == null) return;

            EnsureResources();
            if (!_resourcesReady) return;

            int width = Screen.width;
            int height = Screen.height;
            if (width < 8 || height < 8) return;

            float tanHalf = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = camera.aspect;
            if (tanHalf < 1e-4f || aspect < 1e-4f) return;

            if (Time.unscaledTime >= _nextOrderRefresh)
            {
                _nextOrderRefresh = Time.unscaledTime + 1f;
                AdoptGameOrder();
            }

            Quaternion hullRotation = hull.rotation;
            Quaternion cameraRotation = camera.transform.rotation;

            if (!_dirty
                && width == _lastWidth && height == _lastHeight
                && Mathf.Approximately(tanHalf, _lastTanHalf) && Mathf.Approximately(aspect, _lastAspect)
                && hullRotation == _lastHullRotation && cameraRotation == _lastCameraRotation)
            {
                return;
            }

            _lastWidth = width;
            _lastHeight = height;
            _lastTanHalf = tanHalf;
            _lastAspect = aspect;
            _lastHullRotation = hullRotation;
            _lastCameraRotation = cameraRotation;
            _dirty = false;

            _projector.Width = width;
            _projector.Height = height;
            _projector.TanHalfFov = tanHalf;
            _projector.Aspect = aspect;
            _projector.SetCameraBasis(
                ToCore(cameraRotation * Vector3.right),
                ToCore(cameraRotation * Vector3.up),
                ToCore(cameraRotation * Vector3.forward));

            _graphic.Clear();

            Append(_geometry.Union, BuildColor(_lineColor), _linePixels * 0.5f, hullRotation);
            Append(_geometry.UnionInner, BuildColor(_lineColor * 0.85f),
                Mathf.Max(0.8f, _linePixels * 0.4f) * 0.5f, hullRotation);

            if (_showTurretOutlines)
            {
                Color turret = _lineColor;
                turret.r *= 0.6f;
                turret.g *= 0.6f;
                turret.b *= 0.6f;
                turret.a *= 0.55f;
                Append(_geometry.TurretOutlines, BuildColor(turret),
                    Mathf.Max(0.6f, _linePixels * 0.45f) * 0.5f, hullRotation);
            }

            _graphic.Commit();
        }

        private void Append(List<Polyline> polylines, Color32 color, float halfWidth, Quaternion hullRotation)
        {
            if (halfWidth <= 0f) return;
            _runs.Clear();

            for (int i = 0; i < polylines.Count; i++)
            {
                Polyline polyline = polylines[i];
                int count = polyline.Points.Count;
                if (count < 2) continue;

                if (_valid.Length < count) _valid = new bool[count];
                else Array.Clear(_valid, 0, count);

                bool closed = count >= 3
                              && (polyline.Points[0] - polyline.Points[count - 1]).SqrLength < 1e-6f;

                bool allValid = true;
                int firstRunIndex = _runs.Count;
                RibbonRun current = null;
                RibbonRun firstRun = null;
                for (int p = 0; p < count; p++)
                {
                    Vec3 direction = ToCore(hullRotation * ToVector(polyline.Points[p]));
                    bool ok = _projector.ProjectSegment(direction, direction, out Vec2 screen, out _);
                    _valid[p] = ok;

                    if (!ok)
                    {
                        allValid = false;
                        current = null;
                        continue;
                    }

                    if (current == null)
                    {
                        current = new RibbonRun();
                        if (firstRun == null) firstRun = current;
                        _runs.Add(current);
                        current.StartDirection = ToVector(direction);
                    }

                    current.Points.Add(new Vector2(screen.X, screen.Y));
                    current.EndDirection = ToVector(direction);
                }

                if (closed && allValid && firstRun != null)
                {
                    firstRun.Closed = true;
                }
                else if (closed && !allValid)
                {
                    // A closed loop that leaves the camera's front half: do not let its clipped runs
                    // be bridged across the invisible part.
                    for (int r = firstRunIndex; r < _runs.Count; r++) _runs[r].NoStitch = true;
                }

                // Segments that cross the near plane: draw their clipped part as a short run so the
                // lines still reach the screen edge.
                for (int p = 1; p < count; p++)
                {
                    if (_valid[p] == _valid[p - 1]) continue;

                    Vec3 a = ToCore(hullRotation * ToVector(polyline.Points[p - 1]));
                    Vec3 b = ToCore(hullRotation * ToVector(polyline.Points[p]));
                    if (!_projector.ProjectSegment(a, b, out Vec2 start, out Vec2 end)) continue;

                    _link.Clear();
                    _link.Add(new Vector2(start.X, start.Y));
                    _link.Add(new Vector2(end.X, end.Y));
                    HudRibbon.Add(_link, false, color, halfWidth, _softEdges,
                        _graphic.Vertices, _graphic.Colors, _graphic.Triangles);
                }
            }

            HudRibbon.AddChained(_runs, color, halfWidth, _softEdges,
                _graphic.Vertices, _graphic.Colors, _graphic.Triangles);
        }

        /// <summary>Additive blending: opacity dims the light, alpha does not matter.</summary>
        private Color32 BuildColor(Color color)
        {
            float opacity = Mathf.Clamp01(_opacity);
            return new Color32(
                (byte)(Mathf.Clamp01(color.r * opacity) * 255f),
                (byte)(Mathf.Clamp01(color.g * opacity) * 255f),
                (byte)(Mathf.Clamp01(color.b * opacity) * 255f),
                (byte)(Mathf.Clamp01(color.a) * 255f));
        }

        private void EnsureResources()
        {
            if (_resourcesReady) return;
            if (OverlayMaterial.ShaderName == "<none>")
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Log.LogWarning("HUD overlay disabled: no usable overlay shader.");
                }

                return;
            }

            _root = new GameObject("GimbalDisplay.HudProjection");
            _root.hideFlags = HideFlags.HideAndDontSave;

            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;

            var rootRect = _root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            var linesObject = new GameObject("Lines");
            linesObject.hideFlags = HideFlags.HideAndDontSave;
            linesObject.transform.SetParent(_root.transform, false);

            var linesRect = linesObject.AddComponent<RectTransform>();
            linesRect.anchorMin = Vector2.zero;
            linesRect.anchorMax = Vector2.one;
            linesRect.offsetMin = Vector2.zero;
            linesRect.offsetMax = Vector2.zero;
            linesRect.pivot = Vector2.zero;

            _graphic = linesObject.AddComponent<OverlayGraphic>();
            _graphic.raycastTarget = false;
            _graphic.color = Color.white;

            _material = OverlayMaterial.Create();
            if (_material != null) _graphic.material = _material;

            _root.SetActive(false);
            Visible = false;
            _resourcesReady = _graphic != null && _material != null;

            if (!_resourcesReady)
            {
                Plugin.Log.LogWarning("HUD overlay could not be created.");
                return;
            }

            int vertices = SelfTest();
            Plugin.Log.LogInfo("HUD overlay ready (shader: " + OverlayMaterial.ShaderName
                               + ", blend: Additive, soft edges: " + (_softEdges ? "on" : "off")
                               + ", self-test vertices: " + vertices + ")");
        }

        /// <summary>
        /// The canvas sort order: just below the lowest active ScreenSpaceOverlay canvas on the HUD's
        /// sorting layer, so every game HUD canvas (and the 2D panel, which is IMGUI) stays on top.
        /// </summary>
        private void AdoptGameOrder()
        {
            if (_canvas == null) return;

            Canvas hud = GameLink.HudCanvas;
            if (hud == null) hud = GameLink.FlightHudCanvas;

            int layer = _canvas.sortingLayerID;
            if (hud != null) layer = hud.sortingLayerID;
            if (_canvas.sortingLayerID != layer) _canvas.sortingLayerID = layer;

            int minimum = int.MaxValue;
            Canvas[] canvases = Resources.FindObjectsOfTypeAll<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas candidate = canvases[i];
                if (candidate == null || candidate == _canvas) continue;
                if (!candidate.gameObject.activeInHierarchy) continue;
                if (candidate.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (candidate.sortingLayerID != layer) continue;
                if (candidate.sortingOrder < minimum) minimum = candidate.sortingOrder;
            }

            int target;
            if (minimum != int.MaxValue) target = minimum - 1;
            else if (hud != null) target = hud.sortingOrder - 1;
            else target = 32000;
            if (target == int.MinValue) target = int.MinValue + 1;

            if (_canvas.sortingOrder != target)
            {
                _canvas.sortingOrder = target;
                Plugin.Log.LogInfo("HUD overlay sorting: layer=" + layer + ", order=" + target
                                   + (minimum != int.MaxValue ? " (below " + minimum + ")" : " (no other overlay canvas)"));
            }
        }

        private int SelfTest()
        {
            var vertices = new List<Vector3>(32);
            var colors = new List<Color32>(32);
            var triangles = new List<int>(48);
            var points = new List<Vector2>
            {
                new Vector2(10f, 10f),
                new Vector2(120f, 40f),
                new Vector2(60f, 130f),
            };
            HudRibbon.Add(points, false, new Color32(255, 255, 255, 255), 2f, _softEdges, vertices, colors, triangles);
            return vertices.Count;
        }

        private static Vec3 ToCore(Vector3 value)
        {
            return new Vec3(value.x, value.y, value.z);
        }

        private static Vector3 ToVector(Vec3 value)
        {
            return new Vector3(value.X, value.Y, value.Z);
        }

        public void Dispose()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            if (_material != null) UnityEngine.Object.Destroy(_material);

            _root = null;
            _canvas = null;
            _graphic = null;
            _material = null;
            _geometry = null;
            _resourcesReady = false;
            Visible = false;
        }
    }
}
