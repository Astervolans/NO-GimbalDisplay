using System;
using System.Collections.Generic;
using GimbalDisplay.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace GimbalDisplay
{
    /// <summary>
    /// Draws the coverage envelope as a HUD overlay "at infinity".
    ///
    /// Everything is rendered through <see cref="Graphics.DrawMesh(Mesh, Matrix4x4, Material, int, Camera, int, MaterialPropertyBlock, bool, bool, bool)"/>
    /// for the player's camera only:
    /// - the game's URP MSAA / post-processing applies (an overlay Canvas would bypass both),
    /// - the lines never appear in MFD or weapon-camera renders,
    /// - the material can use Screen / Additive blend modes and an opacity setting.
    ///
    /// Geometry is projected with the camera's rotation only (no position), so the envelope does
    /// not move with the airframe.
    /// </summary>
    internal sealed class HudProjectionRenderer : IDisposable
    {
        private sealed class Layer
        {
            public Mesh Mesh;
            public Material Material;
            public readonly List<Vector3> Vertices = new List<Vector3>(8192);
            public readonly List<int> Triangles = new List<int>(16384);
        }

        private readonly HudProjector _projector = new HudProjector();
        private CoverageGeometry _geometry;

        private Layer _outer;
        private Layer _inner;
        private Layer _turret;

        private Color _unionColor = new Color(0.36f, 1f, 0.48f, 0.95f);
        private Color _turretColor = new Color(0.28f, 0.72f, 0.38f, 0.55f);
        private float _linePixels = 2.4f;
        private bool _showTurretOutlines = true;
        private int _blend = OverlayMaterial.BlendAlpha;
        private float _opacity = 1f;

        private bool _dirty = true;
        private bool _resourcesReady;
        private bool _warned;
        private Quaternion _lastHullRotation;
        private Quaternion _lastCameraRotation;
        private float _lastTanHalf = -1f;
        private float _lastAspect = -1f;
        private float _lastDistance = -1f;
        private int _lastWidth = -1;
        private int _lastHeight = -1;

        public bool Visible { get; private set; }

        public bool Available
        {
            get { return _resourcesReady || OverlayMaterial.ShaderName != "<none>"; }
        }

        public void SetGeometry(CoverageGeometry geometry)
        {
            _geometry = geometry;
            _dirty = true;
        }

        public void SetStyle(Color union, Color turret, float linePixels, bool showTurretOutlines,
            int blend, float opacity)
        {
            _unionColor = union;
            _turretColor = turret;
            _linePixels = Mathf.Clamp(linePixels, 0.5f, 8f);
            _showTurretOutlines = showTurretOutlines;
            _blend = blend;
            _opacity = Mathf.Clamp01(opacity);
            _dirty = true;
            ApplyColors();
        }

        /// <summary>Creates the meshes/materials and self-tests the mesh path during startup.</summary>
        public void Prewarm()
        {
            EnsureResources();
            if (!_resourcesReady) return;

            int vertices = SelfTest();
            Plugin.Log.LogInfo("HUD overlay ready (shader: " + OverlayMaterial.ShaderName
                               + ", blend factors: " + (OverlayMaterial.SupportsBlend ? "configurable" : "alpha only")
                               + ", self-test vertices: " + vertices + ")");
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            if (!visible) return;

            EnsureResources();
            _dirty = true;
        }

        /// <summary>Projects and submits the overlay. Must run every frame while visible.</summary>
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

            // Just inside the near plane: in front of every world object, so the overlay is not
            // occluded, while still clipped correctly by the camera.
            float distance = Mathf.Max(0.02f, camera.nearClipPlane) + 0.1f;

            Quaternion hullRotation = hull.rotation;
            Quaternion cameraRotation = camera.transform.rotation;

            bool rebuild = _dirty
                           || width != _lastWidth || height != _lastHeight
                           || !Mathf.Approximately(tanHalf, _lastTanHalf)
                           || !Mathf.Approximately(aspect, _lastAspect)
                           || !Mathf.Approximately(distance, _lastDistance)
                           || hullRotation != _lastHullRotation
                           || cameraRotation != _lastCameraRotation;

            if (rebuild)
            {
                _lastWidth = width;
                _lastHeight = height;
                _lastTanHalf = tanHalf;
                _lastAspect = aspect;
                _lastDistance = distance;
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

                Build(_geometry.Union, _outer, _linePixels, distance, tanHalf, aspect, width, height);
                Build(_geometry.UnionInner, _inner, Mathf.Max(0.8f, _linePixels * 0.4f),
                    distance, tanHalf, aspect, width, height);
                Build(_geometry.TurretOutlines, _turret, Mathf.Max(0.6f, _linePixels * 0.45f),
                    distance, tanHalf, aspect, width, height);
            }

            Matrix4x4 matrix = Matrix4x4.TRS(camera.transform.position, cameraRotation, Vector3.one);
            Submit(_outer, matrix, camera);
            Submit(_inner, matrix, camera);
            if (_showTurretOutlines) Submit(_turret, matrix, camera);
        }

        private void Submit(Layer layer, Matrix4x4 matrix, Camera camera)
        {
            if (layer == null || layer.Mesh == null || layer.Material == null) return;
            if (layer.Mesh.vertexCount == 0) return;

            Graphics.DrawMesh(layer.Mesh, matrix, layer.Material, 0, camera, 0, null, false, false, false);
        }

        private void Build(List<Polyline> polylines, Layer layer, float widthPixels,
            float distance, float tanHalf, float aspect, int screenWidth, int screenHeight)
        {
            layer.Vertices.Clear();
            layer.Triangles.Clear();

            float unitsPerPixel = (2f * distance * tanHalf) / screenHeight;
            float halfWidth = Mathf.Max(0.35f, widthPixels) * 0.5f * unitsPerPixel;

            for (int i = 0; i < polylines.Count; i++)
            {
                Polyline polyline = polylines[i];
                int count = polyline.Points.Count;
                if (count < 2) continue;

                Vec3 previous = polyline.Points[0];
                for (int p = 1; p < count; p++)
                {
                    Vec3 current = polyline.Points[p];
                    Vec3 a = ToCore(_lastHullRotation * ToVector(previous));
                    Vec3 b = ToCore(_lastHullRotation * ToVector(current));
                    previous = current;

                    if (!_projector.ProjectSegment(a, b, out Vec2 start, out Vec2 end)) continue;

                    Vector3 p0 = ToPlane(start, distance, tanHalf, aspect, screenWidth, screenHeight);
                    Vector3 p1 = ToPlane(end, distance, tanHalf, aspect, screenWidth, screenHeight);

                    float dx = p1.x - p0.x;
                    float dy = p1.y - p0.y;
                    float length = Mathf.Sqrt(dx * dx + dy * dy);
                    if (length < 1e-6f) continue;

                    var normal = new Vector3(-dy / length * halfWidth, dx / length * halfWidth, 0f);

                    int index = layer.Vertices.Count;
                    layer.Vertices.Add(p0 - normal);
                    layer.Vertices.Add(p1 - normal);
                    layer.Vertices.Add(p1 + normal);
                    layer.Vertices.Add(p0 + normal);
                    layer.Triangles.Add(index);
                    layer.Triangles.Add(index + 1);
                    layer.Triangles.Add(index + 2);
                    layer.Triangles.Add(index);
                    layer.Triangles.Add(index + 2);
                    layer.Triangles.Add(index + 3);
                }
            }

            Mesh mesh = layer.Mesh;
            if (mesh == null) return;

            mesh.Clear();
            if (layer.Vertices.Count > 0)
            {
                mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(layer.Vertices);
                mesh.SetTriangles(layer.Triangles, 0);
            }

            mesh.bounds = new Bounds(new Vector3(0f, 0f, distance), new Vector3(1e5f, 1e5f, 1f));
        }

        private static Vector3 ToPlane(Vec2 screen, float distance, float tanHalf, float aspect,
            int screenWidth, int screenHeight)
        {
            float nx = screen.X / screenWidth * 2f - 1f;
            float ny = screen.Y / screenHeight * 2f - 1f;
            return new Vector3(
                nx * distance * tanHalf * aspect,
                ny * distance * tanHalf,
                distance);
        }

        private void EnsureResources()
        {
            if (_resourcesReady) return;

            if (OverlayMaterial.SharedShader == null)
            {
                PrewarmFailed();
                return;
            }

            _outer = CreateLayer("Outer", BlendColor(_unionColor, _blend));
            _inner = CreateLayer("Inner", BlendColor(_unionColor, _blend) * 0.85f);
            _turret = CreateLayer("Turret", BlendColor(_turretColor, _blend));
            if (_outer == null || _inner == null || _turret == null)
            {
                PrewarmFailed();
                return;
            }

            _resourcesReady = true;
            ApplyColors();
        }

        private void PrewarmFailed()
        {
            if (_warned) return;
            _warned = true;
            Plugin.Log.LogInfo("HUD overlay shader not available yet; it will be created when a mission starts.");
        }

        private Layer CreateLayer(string name, Color color)
        {
            Material material = OverlayMaterial.Create(color, _blend);
            if (material == null) return null;

            var mesh = new Mesh
            {
                name = "GimbalDisplay.Overlay." + name,
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.MarkDynamic();

            return new Layer { Mesh = mesh, Material = material };
        }

        private void ApplyColors()
        {
            if (!_resourcesReady) return;
            OverlayMaterial.Recolor(_outer.Material, BlendColor(_unionColor, _blend));
            OverlayMaterial.Recolor(_inner.Material, BlendColor(_unionColor, _blend) * 0.85f);
            OverlayMaterial.Recolor(_turret.Material, BlendColor(_turretColor, _blend));
        }

        /// <summary>
        /// Opacity for alpha blending lives in the alpha channel; Screen/Additive ignore alpha,
        /// so those modes dim the colour itself.
        /// </summary>
        private Color BlendColor(Color color, int blend)
        {
            float opacity = Mathf.Clamp01(_opacity);
            var result = new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * opacity));
            if (blend != OverlayMaterial.BlendAlpha)
            {
                result.r *= opacity;
                result.g *= opacity;
                result.b *= opacity;
            }

            return result;
        }

        private int SelfTest()
        {
            var polylines = new List<Polyline> { new Polyline(2) };
            polylines[0].Add(new Vec3(-0.6f, 0.2f, 1f));
            polylines[0].Add(new Vec3(0.4f, -0.1f, 1f));

            _projector.Width = 1920f;
            _projector.Height = 1080f;
            _projector.TanHalfFov = 0.6f;
            _projector.Aspect = 16f / 9f;
            _projector.SetCameraBasis(Vec3.Right, Vec3.Up, Vec3.Forward);

            var scratch = new Layer { Mesh = new Mesh() };
            Quaternion savedHull = _lastHullRotation;
            _lastHullRotation = Quaternion.identity;
            try
            {
                Build(polylines, scratch, 2f, 0.5f, 0.6f, 16f / 9f, 1920, 1080);
                return scratch.Mesh.vertexCount;
            }
            finally
            {
                _lastHullRotation = savedHull;
                UnityEngine.Object.Destroy(scratch.Mesh);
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
            DestroyLayer(ref _outer);
            DestroyLayer(ref _inner);
            DestroyLayer(ref _turret);
            _resourcesReady = false;
            _geometry = null;
        }

        private static void DestroyLayer(ref Layer layer)
        {
            if (layer == null) return;
            if (layer.Mesh != null) UnityEngine.Object.Destroy(layer.Mesh);
            if (layer.Material != null) UnityEngine.Object.Destroy(layer.Material);
            layer = null;
        }
    }
}
