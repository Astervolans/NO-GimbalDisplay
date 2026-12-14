using System;
using System.Collections.Generic;
using GimbalDisplay.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// Draws the coverage envelope as a ScreenSpaceOverlay HUD.
    ///
    /// Overlay canvases are composited after the render pipeline, so the game's MSAA cannot reach
    /// them; instead each line is drawn as a soft-edged strip (vertex gradient, see
    /// <see cref="ScreenLinesGraphic"/>) and the material can switch between Alpha / Screen /
    /// Additive at runtime (Particles/Standard Unlit blend factors).
    ///
    /// Geometry is projected with the camera's rotation only (no position), so the envelope does
    /// not move with the airframe.
    /// </summary>
    internal sealed class HudProjectionRenderer : IDisposable
    {
        private GameObject _root;
        private Canvas _canvas;
        private ScreenLinesGraphic _graphic;
        private Material _material;

        private CoverageGeometry _geometry;
        private readonly HudProjector _projector = new HudProjector();

        private Color _lineColor = new Color(0.36f, 1f, 0.48f, 0.95f);
        private float _linePixels = 2.4f;
        private bool _showTurretOutlines = true;
        private float _opacity = 1f;
        private bool _softEdges = true;

        private bool _dirty = true;
        private bool _resourcesReady;
        private bool _warned;

        private Quaternion _lastHullRotation;
        private Quaternion _lastCameraRotation;
        private float _lastTanHalf = -1f;
        private float _lastAspect = -1f;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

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
            _showTurretOutlines = showTurretOutlines;            _opacity = Mathf.Clamp01(opacity);
            _softEdges = softEdges;
            _dirty = true;

            ApplyStyle();
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;

            if (!visible)
            {
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                if (_graphic != null)
                {
                    _graphic.Clear();
                    _graphic.SetVerticesDirty();
                }

                return;
            }

            // Created lazily inside a mission: building UI during plugin Awake (chainloader) has
            // been observed to crash the game natively.
            EnsureResources();
            if (!_resourcesReady) return;

            if (_root != null && !_root.activeSelf) _root.SetActive(true);
            AdoptGameSortingLayer();
            _dirty = true;
        }

        /// <summary>Projects and rebuilds the overlay. Cheap; runs every frame while visible.</summary>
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
            Append(_geometry.Union, BuildColor(_lineColor), _linePixels, hullRotation);
            Append(_geometry.UnionInner, BuildColor(_lineColor) * 0.85f,
                Mathf.Max(0.8f, _linePixels * 0.4f), hullRotation);
            if (_showTurretOutlines)
            {
                Color turret = _lineColor;
                turret.a *= 0.55f;
                Append(_geometry.TurretOutlines, BuildColor(turret),
                    Mathf.Max(0.6f, _linePixels * 0.45f), hullRotation);
            }

            _graphic.SetVerticesDirty();
        }

        private void Append(List<Polyline> polylines, Color color, float width, Quaternion hullRotation)
        {
            Color32 vertexColor = color;

            for (int i = 0; i < polylines.Count; i++)
            {
                Polyline polyline = polylines[i];
                int count = polyline.Points.Count;
                if (count < 2) continue;

                Vec3 previous = polyline.Points[0];
                for (int p = 1; p < count; p++)
                {
                    Vec3 current = polyline.Points[p];
                    Vec3 a = ToCore(hullRotation * ToVector(previous));
                    Vec3 b = ToCore(hullRotation * ToVector(current));
                    previous = current;

                    if (!_projector.ProjectSegment(a, b, out Vec2 start, out Vec2 end)) continue;

                    _graphic.AddSegment(new Vector2(start.X, start.Y), new Vector2(end.X, end.Y),
                        vertexColor, width);
                }
            }
        }

        /// <summary>Applies the opacity multiplier to the alpha channel (overlay alpha blending).</summary>
        private Color BuildColor(Color color)
        {
            float opacity = Mathf.Clamp01(_opacity);
            return new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * opacity));
        }

        private void EnsureResources()
        {
            if (_resourcesReady) return;
            if (OverlayMaterial.ShaderName == "<none>") return;

            _root = new GameObject("GimbalDisplay.HudProjection");
            _root.hideFlags = HideFlags.HideAndDontSave;

            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;

            var canvasRect = _root.GetComponent<RectTransform>();
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;

            var linesObject = new GameObject("Lines");
            linesObject.hideFlags = HideFlags.HideAndDontSave;
            linesObject.transform.SetParent(_root.transform, false);

            var linesRect = linesObject.AddComponent<RectTransform>();
            linesRect.anchorMin = Vector2.zero;
            linesRect.anchorMax = Vector2.one;
            linesRect.offsetMin = Vector2.zero;
            linesRect.offsetMax = Vector2.zero;
            linesRect.pivot = Vector2.zero;

            _graphic = linesObject.AddComponent<ScreenLinesGraphic>();
            _graphic.raycastTarget = false;
            _graphic.color = Color.white;
            _graphic.SoftEdges = _softEdges;

            RecreateMaterial();

            _root.SetActive(false);
            Visible = false;
            _resourcesReady = _graphic != null && _material != null;
            if (!_resourcesReady && !_warned)
            {
                _warned = true;
                Plugin.Log.LogWarning("HUD overlay could not be created.");
            }

            if (_resourcesReady)
            {
                int vertices = _graphic.SelfTest();
                Plugin.Log.LogInfo("HUD overlay ready (shader: " + OverlayMaterial.ShaderName
                                   + ", soft edges: " + (_softEdges ? "on" : "off")
                                   + ", self-test vertices: " + vertices + ")");
            }
        }

        private void RecreateMaterial()
        {
            if (_graphic == null) return;

            Material previous = _graphic.material;
            Material material = OverlayMaterial.Create();
            if (material == null) return;

            _material = material;            _graphic.material = material;
            if (previous != null && previous != material) UnityEngine.Object.Destroy(previous);
        }

        private void ApplyStyle()
        {
            if (!_resourcesReady) return;

            _graphic.SoftEdges = _softEdges;            if (_material == null) RecreateMaterial();

            _dirty = true;
        }
        private void AdoptGameSortingLayer()
        {
            if (_canvas == null) return;

            try
            {
                CombatHUD hud = SceneSingleton<CombatHUD>.i;
                Canvas source = hud != null ? hud.GetComponentInParent<Canvas>() : null;
                if (source == null || source == _canvas) return;

                if (_canvas.sortingLayerID != source.sortingLayerID)
                {
                    _canvas.sortingLayerID = source.sortingLayerID;
                }

                _canvas.sortingOrder = source.sortingOrder + 10;
            }
            catch (Exception)
            {
                // keep the default sorting layer
            }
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
