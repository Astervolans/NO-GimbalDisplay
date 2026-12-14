using System;
using System.Collections.Generic;
using GimbalDisplay.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// Draws the coverage envelope as a HUD overlay "at infinity": every hull-space direction is
    /// projected with the camera's orientation only (no position), so the envelope behaves like a
    /// pitch ladder instead of a bubble around the vehicle.
    ///
    /// Rendering goes through a screen-space overlay canvas and a tiny custom Graphic, which keeps
    /// it out of MFD / weapon-camera renders and does not depend on the render pipeline.
    /// </summary>
    internal sealed class HudProjectionRenderer : IDisposable
    {
        private GameObject _root;
        private Canvas _canvas;
        private ScreenLinesGraphic _graphic;
        private CoverageGeometry _geometry;
        private readonly HudProjector _projector = new HudProjector();

        private Color _unionColor = new Color(0.36f, 1f, 0.48f, 0.95f);
        private Color _turretColor = new Color(0.28f, 0.72f, 0.38f, 0.55f);
        private float _linePixels = 2.4f;
        private bool _showTurretOutlines = true;

        private bool _dirty = true;
        private Quaternion _lastHullRotation;
        private Quaternion _lastCameraRotation;
        private float _lastTanHalf = -1f;
        private float _lastAspect = -1f;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

        public bool Visible { get; private set; }

        public bool Available
        {
            get { return _graphic != null; }
        }

        public void SetGeometry(CoverageGeometry geometry)
        {
            _geometry = geometry;
            _dirty = true;
        }

        /// <summary>Creates the canvas once during startup so runtime problems show up in the log early.</summary>
        public void Prewarm()
        {
            Ensure();
            if (_root == null) return;

            int vertices = _graphic != null ? _graphic.SelfTest() : 0;
            Plugin.Log.LogInfo("HUD projection ready (self-test vertices: " + vertices + ")");

            _root.SetActive(false);
            Visible = false;
            _dirty = true;
        }

        /// <summary>
        /// Draw above the game's own HUD: copy its canvas sorting layer if one can be found.
        /// </summary>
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

        public void SetStyle(Color union, Color turret, float linePixels, bool showTurretOutlines)
        {
            _unionColor = union;
            _turretColor = turret;
            _linePixels = Mathf.Clamp(linePixels, 0.5f, 8f);
            _showTurretOutlines = showTurretOutlines;
            _dirty = true;
        }

        public void SetVisible(bool visible)
        {
            Ensure();
            if (_root == null) return;

            if (visible) AdoptGameSortingLayer();

            if (_root.activeSelf != visible) _root.SetActive(visible);
            Visible = visible;
            _dirty = true;

            if (!visible && _graphic != null)
            {
                _graphic.Clear();
                _graphic.SetVerticesDirty();
            }
        }

        /// <summary>Projects the envelope with the current camera. Cheap enough to run every frame.</summary>
        public void Refresh(Transform hull, Camera camera)
        {
            if (!Visible || _graphic == null || _root == null || _geometry == null) return;
            if (hull == null || camera == null) return;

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

            // Thick silhouette plus a thin, slightly inset sibling: the HUD "double edge" style.
            AppendLines(_geometry.Union, _unionColor, hullRotation, _linePixels);
            Color innerColor = _unionColor;
            innerColor.a *= 0.85f;
            AppendLines(_geometry.UnionInner, innerColor, hullRotation, Mathf.Max(0.8f, _linePixels * 0.4f));

            if (_showTurretOutlines)
            {
                AppendLines(_geometry.TurretOutlines, _turretColor, hullRotation, Mathf.Max(0.6f, _linePixels * 0.45f));
            }

            _graphic.SetVerticesDirty();
        }

        private void AppendLines(List<Polyline> polylines, Color color, Quaternion hullRotation, float width)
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

                    _graphic.AddLine(new Vector2(start.X, start.Y), new Vector2(end.X, end.Y), vertexColor, width);
                }
            }
        }

        private static Vector3 ToVector(Vec3 point)
        {
            return new Vector3(point.X, point.Y, point.Z);
        }

        private static Vec3 ToCore(Vector3 point)
        {
            return new Vec3(point.x, point.y, point.z);
        }

        private void Ensure()
        {
            if (_root != null) return;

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
            // Pivot at the bottom-left so vertex coordinates are plain screen pixels with the
            // origin at the bottom-left (matches HudProjector).
            linesRect.pivot = Vector2.zero;

            _graphic = linesObject.AddComponent<ScreenLinesGraphic>();
            _graphic.raycastTarget = false;
            _graphic.color = Color.white;
        }

        public void Dispose()
        {
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }

            _root = null;
            _canvas = null;
            _graphic = null;
            _geometry = null;
            Visible = false;
        }
    }

    /// <summary>Draws a batch of screen-space line segments as quads (one canvas mesh).</summary>
    internal sealed class ScreenLinesGraphic : MaskableGraphic
    {
        internal struct Segment
        {
            public Vector2 A;
            public Vector2 B;
            public Color32 Color;
            public float Width;
        }

        private readonly List<Segment> _segments = new List<Segment>(4096);

        internal void Clear()
        {
            _segments.Clear();
        }

        internal void AddLine(Vector2 a, Vector2 b, Color32 color, float width)
        {
            _segments.Add(new Segment { A = a, B = b, Color = color, Width = width });
        }

        /// <summary>
        /// Runs the mesh population with sample segments so a broken VertexHelper path shows up
        /// in the log at startup instead of silently drawing nothing in flight.
        /// </summary>
        internal int SelfTest()
        {
            var backup = new List<Segment>(_segments);
            _segments.Clear();
            _segments.Add(new Segment
            {
                A = new Vector2(10f, 10f), B = new Vector2(120f, 60f), Color = Color.white, Width = 2f,
            });
            _segments.Add(new Segment
            {
                A = new Vector2(40f, 40f), B = new Vector2(40f, 40f), Color = Color.white, Width = 2f,
            });

            var helper = new VertexHelper();
            try
            {
                OnPopulateMesh(helper);
                return helper.currentVertCount;
            }
            finally
            {
                helper.Dispose();
                _segments.Clear();
                _segments.AddRange(backup);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();

            for (int i = 0; i < _segments.Count; i++)
            {
                Segment segment = _segments[i];
                Vector2 delta = segment.B - segment.A;
                float length = delta.magnitude;
                if (length < 1e-3f) continue;

                float halfWidth = Mathf.Max(0.4f, segment.Width) * 0.5f;
                var normal = new Vector2(-delta.y, delta.x) * (halfWidth / length);

                int index = vertexHelper.currentVertCount;
                vertexHelper.AddVert(segment.A - normal, segment.Color, Vector2.zero);
                vertexHelper.AddVert(segment.B - normal, segment.Color, Vector2.zero);
                vertexHelper.AddVert(segment.B + normal, segment.Color, Vector2.zero);
                vertexHelper.AddVert(segment.A + normal, segment.Color, Vector2.zero);
                vertexHelper.AddTriangle(index, index + 1, index + 2);
                vertexHelper.AddTriangle(index, index + 2, index + 3);
            }
        }
    }
}
