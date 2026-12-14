using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// One mesh for all HUD lines. Each segment is drawn as a narrow strip whose colour fades out
    /// towards both edges (multi-column vertex gradient); that soft edge is what replaces MSAA,
    /// which an overlay canvas never receives.
    /// </summary>
    internal sealed class ScreenLinesGraphic : MaskableGraphic
    {
        internal struct Segment
        {
            public Vector2 A;
            public Vector2 B;
            public Color32 Color;
            public float Width;
        }

        private static readonly float[] SoftProfile = { 0f, 0.45f, 1f, 0.45f, 0f };
        private static readonly float[] HardProfile = { 1f, 1f };

        private readonly List<Segment> _segments = new List<Segment>(4096);

        /// <summary>Fade the long edges of every line (anti-aliasing substitute).</summary>
        internal bool SoftEdges = true;

        internal int SegmentCount
        {
            get { return _segments.Count; }
        }

        internal void Clear()
        {
            _segments.Clear();
        }

        internal void AddSegment(Vector2 a, Vector2 b, Color32 color, float width)
        {
            _segments.Add(new Segment { A = a, B = b, Color = color, Width = width });
        }

        /// <summary>Runs the mesh path with a sample segment so a broken VertexHelper shows up in the log.</summary>
        internal int SelfTest()
        {
            var backup = new List<Segment>(_segments);
            _segments.Clear();
            _segments.Add(new Segment
            {
                A = new Vector2(10f, 10f),
                B = new Vector2(220f, 120f),
                Color = Color.white,
                Width = 3f,
            });
            _segments.Add(new Segment
            {
                A = new Vector2(40f, 40f),
                B = new Vector2(40f, 40f),
                Color = Color.white,
                Width = 3f,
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

            float[] profile = SoftEdges ? SoftProfile : HardProfile;
            int columns = profile.Length;
            if (columns < 2) return;

            for (int i = 0; i < _segments.Count; i++)
            {
                Segment segment = _segments[i];
                Vector2 delta = segment.B - segment.A;
                float length = delta.magnitude;
                if (length < 1e-3f || segment.Width < 0.1f) continue;

                var normal = new Vector2(-delta.y, delta.x) / length;
                int start = vertexHelper.currentVertCount;

                for (int end = 0; end < 2; end++)
                {
                    Vector2 point = end == 0 ? segment.A : segment.B;
                    for (int c = 0; c < columns; c++)
                    {
                        float across = columns == 1 ? 0f : (float)c / (columns - 1) - 0.5f;
                        Vector2 position = point + normal * (across * segment.Width);
                        vertexHelper.AddVert(position, ScaleColor(segment.Color, profile[c]), Vector2.zero);
                    }
                }

                for (int c = 0; c + 1 < columns; c++)
                {
                    int near0 = start + c;
                    int near1 = start + c + 1;
                    int far0 = start + columns + c;
                    int far1 = start + columns + c + 1;
                    vertexHelper.AddTriangle(near0, far0, near1);
                    vertexHelper.AddTriangle(near1, far0, far1);
                }
            }
        }

        private static Color32 ScaleColor(Color32 color, float scale)
        {
            return new Color32(
                (byte)(color.r * scale),
                (byte)(color.g * scale),
                (byte)(color.b * scale),
                (byte)(color.a * scale));
        }
    }
}
