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
    /// Geometry is submitted with <see cref="Graphics.DrawMesh(Mesh, Matrix4x4, Material, int, Camera, int, MaterialPropertyBlock, bool, bool, bool)"/>
    /// for the player's camera only, which gives the required ordering:
    /// - it renders in the camera's transparent pass (queue 3990) with depth testing off, so cockpit
    ///   structure / the airframe never occlude it,
    /// - the game's own HUD is a ScreenSpaceOverlay canvas that is composited after the pipeline, so
    ///   the native HUD stays on top of this overlay,
    /// - MFD / weapon cameras never receive the mesh.
    ///
    /// Lines are built as multi-column vertex gradients (soft edges) with a small disc at every joint
    /// so corners stay closed; the blend mode is baked into a material per mode, which is what makes
    /// Screen / Additive work here (GUI canvases ignore runtime blend states).
    /// </summary>
    internal sealed class HudProjectionRenderer : IDisposable
    {
        private static readonly float[] SoftProfile = { 0f, 0.45f, 1f, 0.45f, 0f };
        private static readonly float[] HardProfile = { 1f, 1f };
        private const int JointSegments = 12;

        private readonly HudProjector _projector = new HudProjector();
        private CoverageGeometry _geometry;

        private Mesh _mesh;
        private Material _material;
        
        private Color _lineColor = new Color(0.36f, 1f, 0.48f, 0.95f);
        private float _linePixels = 2.4f;
        private bool _showTurretOutlines = true;
        private int _blend = OverlayMaterial.BlendAlpha;
        private int _materialBlend = int.MinValue;
        private float _opacity = 1f;
        private bool _softEdges = true;

        private readonly List<Vector3> _vertices = new List<Vector3>(16384);
        private readonly List<Color32> _colors = new List<Color32>(16384);
        private readonly List<int> _triangles = new List<int>(24576);
        private readonly List<Vector3> _projected = new List<Vector3>(4096);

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
            get { return OverlayMaterial.ShaderName != "<none>"; }
        }

        public void SetGeometry(CoverageGeometry geometry)
        {
            _geometry = geometry;
            _dirty = true;
        }

        public void SetStyle(Color line, float linePixels, bool showTurretOutlines, int blend,
            float opacity, bool softEdges)
        {
            if (_blend != blend)
            {
                _blend = blend;
                _dirty = true;
                RecreateMaterial();
            }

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
            if (visible) EnsureResources();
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

            // Just past the near plane so nothing in the world can be in front of it even when the
            // shader has no _ZTest property.
            float distance = Mathf.Max(camera.nearClipPlane, 0.02f) + 0.1f;

            Quaternion hullRotation = hull.rotation;
            Quaternion cameraRotation = camera.transform.rotation;

            if (!_dirty
                && width == _lastWidth && height == _lastHeight
                && Mathf.Approximately(distance, _lastDistance)
                && Mathf.Approximately(tanHalf, _lastTanHalf) && Mathf.Approximately(aspect, _lastAspect)
                && hullRotation == _lastHullRotation && cameraRotation == _lastCameraRotation)
            {
                Submit(camera, cameraRotation);
                return;
            }

            _lastWidth = width;
            _lastHeight = height;
            _lastDistance = distance;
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

            BuildMesh(distance, tanHalf, aspect, width, height);
            Submit(camera, cameraRotation);
        }

        private void Submit(Camera camera, Quaternion cameraRotation)
        {
            if (_mesh == null || _material == null) return;
            if (_mesh.vertexCount == 0) return;

            Matrix4x4 matrix = Matrix4x4.TRS(camera.transform.position, cameraRotation, Vector3.one);
            Graphics.DrawMesh(_mesh, matrix, _material, 0, camera, 0, null, false, false, false);
        }

        private void BuildMesh(float distance, float tanHalf, float aspect, int screenWidth, int screenHeight)
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();

            float unitsPerPixel = (2f * distance * tanHalf) / screenHeight;
            float[] profile = _softEdges ? SoftProfile : HardProfile;

            Append(_geometry.Union, BuildColor(_lineColor), _linePixels * unitsPerPixel,
                profile, distance, tanHalf, aspect, screenWidth, screenHeight);
            Append(_geometry.UnionInner, BuildColor(_lineColor) * 0.85f,
                Mathf.Max(0.8f, _linePixels * 0.4f) * unitsPerPixel,
                profile, distance, tanHalf, aspect, screenWidth, screenHeight);

            if (_showTurretOutlines)
            {
                Color turret = _lineColor;
                turret.a *= 0.55f;
                Append(_geometry.TurretOutlines, BuildColor(turret),
                    Mathf.Max(0.6f, _linePixels * 0.45f) * unitsPerPixel,
                    profile, distance, tanHalf, aspect, screenWidth, screenHeight);
            }

            _mesh.Clear();
            if (_vertices.Count > 0)
            {
                _mesh.indexFormat = IndexFormat.UInt32;
                _mesh.SetVertices(_vertices);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_triangles, 0);
            }

            _mesh.bounds = new Bounds(new Vector3(0f, 0f, distance), new Vector3(1e5f, 1e5f, 1f));
        }

        private void Append(List<Polyline> polylines, Color32 color, float width,
            float[] profile, float distance, float tanHalf, float aspect, int screenWidth, int screenHeight)
        {
            for (int i = 0; i < polylines.Count; i++)
            {
                Polyline polyline = polylines[i];
                int count = polyline.Points.Count;
                if (count < 2) continue;

                _projected.Clear();
                for (int p = 0; p < count; p++)
                {
                    Vec3 direction = ToCore(_lastHullRotation * ToVector(polyline.Points[p]));
                    bool ok = _projector.ProjectSegment(direction, direction, out Vec2 point, out _);
                    _projected.Add(ok
                        ? ToPlane(point, distance, tanHalf, aspect, screenWidth, screenHeight)
                        : new Vector3(float.NaN, float.NaN, 0f));
                }

                for (int p = 1; p < count; p++)
                {
                    Vector3 a = _projected[p - 1];
                    Vector3 b = _projected[p];
                    if (float.IsNaN(a.x) || float.IsNaN(b.x)) continue;
                    AddStrip(a, b, color, width, profile);
                }

                // Joint discs close the wedge left at corners; smooth curves only need the ends.
                for (int p = 0; p < count; p++)
                {
                    Vector3 point = _projected[p];
                    if (float.IsNaN(point.x)) continue;
                    if (p != 0 && p != count - 1 && !IsSharpCorner(_projected, p)) continue;
                    AddJoint(point, color, width);
                }
            }
        }

        private static bool IsSharpCorner(List<Vector3> points, int index)
        {
            Vector3 previous = points[index - 1];
            Vector3 current = points[index];
            Vector3 next = points[index + 1];
            if (float.IsNaN(previous.x) || float.IsNaN(next.x)) return true;

            Vector3 a = current - previous;
            Vector3 b = next - current;
            float lengthA = new Vector2(a.x, a.y).magnitude;
            float lengthB = new Vector2(b.x, b.y).magnitude;
            if (lengthA < 1e-4f || lengthB < 1e-4f) return true;

            float dot = (a.x * b.x + a.y * b.y) / (lengthA * lengthB);
            dot = Mathf.Clamp(dot, -1f, 1f);
            return Mathf.Acos(dot) > 6f * Mathf.Deg2Rad;
        }

        private void AddStrip(Vector3 a, Vector3 b, Color32 color, float width, float[] profile)
        {
            Vector3 delta = b - a;
            float length = new Vector2(delta.x, delta.y).magnitude;
            if (length < 1e-4f || width < 1e-6f) return;

            var normal = new Vector3(-delta.y / length, delta.x / length, 0f) * (width * 0.5f);
            int columns = profile.Length;
            int startIndex = _vertices.Count;

            for (int end = 0; end < 2; end++)
            {
                Vector3 point = end == 0 ? a : b;
                for (int c = 0; c < columns; c++)
                {
                    float across = (float)c / (columns - 1) - 0.5f;
                    _vertices.Add(point + normal * (across * 2f));
                    _colors.Add(Scale(color, profile[c]));
                }
            }

            for (int c = 0; c + 1 < columns; c++)
            {
                int near0 = startIndex + c;
                int near1 = startIndex + c + 1;
                int far0 = startIndex + columns + c;
                int far1 = startIndex + columns + c + 1;
                _triangles.Add(near0);
                _triangles.Add(far0);
                _triangles.Add(near1);
                _triangles.Add(near1);
                _triangles.Add(far0);
                _triangles.Add(far1);
            }
        }

        private void AddJoint(Vector3 centre, Color32 color, float width)
        {
            float radius = width * 0.5f;
            if (radius < 1e-6f) return;

            int centreIndex = _vertices.Count;
            _vertices.Add(centre);
            _colors.Add(color);

            int innerStart = _vertices.Count;
            for (int i = 0; i < JointSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / JointSegments;
                _vertices.Add(centre + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
                _colors.Add(Scale(color, 0.85f));
            }

            int outerStart = _vertices.Count;
            for (int i = 0; i < JointSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / JointSegments;
                _vertices.Add(centre + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (radius * 1.45f));
                _colors.Add(Scale(color, 0f));
            }

            for (int i = 0; i < JointSegments; i++)
            {
                int next = (i + 1) % JointSegments;
                _triangles.Add(centreIndex);
                _triangles.Add(innerStart + i);
                _triangles.Add(innerStart + next);

                _triangles.Add(innerStart + i);
                _triangles.Add(outerStart + i);
                _triangles.Add(innerStart + next);
                _triangles.Add(innerStart + next);
                _triangles.Add(outerStart + i);
                _triangles.Add(outerStart + next);
            }
        }

        /// <summary>Applies the opacity multiplier to the alpha channel.</summary>
        private Color BuildColor(Color color)
        {
            float opacity = Mathf.Clamp01(_opacity);
            var result = new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * opacity));
            if (_blend != OverlayMaterial.BlendAlpha)
            {
                result.r *= opacity;
                result.g *= opacity;
                result.b *= opacity;
            }

            return result;
        }

        private static Color32 Scale(Color32 color, float scale)
        {
            return new Color32(
                (byte)(color.r * scale),
                (byte)(color.g * scale),
                (byte)(color.b * scale),
                (byte)(color.a * scale));
        }

        private void EnsureResources()
        {
            if (_resourcesReady) return;
            if (OverlayMaterial.ShaderName == "<none>")
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Log.LogWarning("HUD overlay disabled: no usable shader.");
                }

                return;
            }

            _mesh = new Mesh { name = "GimbalDisplay.Overlay", hideFlags = HideFlags.HideAndDontSave };
            _mesh.indexFormat = IndexFormat.UInt32;
            _mesh.MarkDynamic();

            RecreateMaterial();
            _resourcesReady = _mesh != null && _material != null;

            if (_resourcesReady)
            {
                int vertices = SelfTest();
                Plugin.Log.LogInfo("HUD overlay ready (shader: " + OverlayMaterial.ShaderName
                                   + ", blend: " + BlendName(_blend)
                                   + ", soft edges: " + (_softEdges ? "on" : "off")
                                   + ", self-test vertices: " + vertices + ")");
            }
        }

        private static string BlendName(int blend)
        {
            if (blend == OverlayMaterial.BlendScreen) return "Screen";
            if (blend == OverlayMaterial.BlendAdditive) return "Additive";
            return "Alpha";
        }

        private void RecreateMaterial()
        {
            if (_mesh == null && !_resourcesReady) return;

            Material previous = _material;
            Material material = OverlayMaterial.Create(_blend);
            if (material == null) return;

            _material = material;
            _materialBlend = _blend;
            if (previous != null && previous != material) UnityEngine.Object.Destroy(previous);
        }

        private int SelfTest()
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();

            var polylines = new List<Polyline> { new Polyline(2) };
            polylines[0].Add(new Vec3(-0.3f, 0.1f, 1f));
            polylines[0].Add(new Vec3(0.2f, -0.1f, 1f));

            _projector.Width = 1920f;
            _projector.Height = 1080f;
            _projector.TanHalfFov = 0.6f;
            _projector.Aspect = 16f / 9f;
            _projector.SetCameraBasis(Vec3.Right, Vec3.Up, Vec3.Forward);

            Quaternion saved = _lastHullRotation;
            _lastHullRotation = Quaternion.identity;
            try
            {
                Append(polylines, new Color32(255, 255, 255, 255), 2f,
                    _softEdges ? SoftProfile : HardProfile, 0.5f, 0.6f, 16f / 9f, 1920, 1080);

                _mesh.Clear();
                _mesh.SetVertices(_vertices);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_triangles, 0);
                return _mesh.vertexCount;
            }
            finally
            {
                _lastHullRotation = saved;
                _mesh.Clear();
            }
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
            if (_mesh != null) UnityEngine.Object.Destroy(_mesh);
            if (_material != null) UnityEngine.Object.Destroy(_material);

            _mesh = null;
            _material = null;
            _geometry = null;
            _resourcesReady = false;
            Visible = false;
        }
    }
}
