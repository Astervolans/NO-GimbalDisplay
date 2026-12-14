using System.Collections.Generic;
using UnityEngine;

namespace GimbalDisplay
{
    /// <summary>One projected run with the hull-space directions of its two ends (used for stitching).</summary>
    internal sealed class RibbonRun
    {
        internal readonly List<Vector2> Points = new List<Vector2>(64);
        internal Vector3 StartDirection;
        internal Vector3 EndDirection;
        internal bool Closed;
        internal bool NoStitch;
        internal bool Used;
    }

    /// <summary>
    /// Builds anti-aliased thick polylines as a single continuous ribbon.
    ///
    /// Every polyline vertex gets a miter offset (the angle bisector of its two edge normals), and the
    /// columns of a vertex are shared by both adjacent segments. The inner and outer edges therefore
    /// stay continuous around corners - no separate joint discs and no gaps.
    /// </summary>
    internal static class HudRibbon
    {
        public const int MaxVertices = 64000;
        /// <summary>Endpoints closer than this (unit-direction space) belong to the same contour.</summary>
        private const float StitchTolerance = 0.06f;

        private static readonly float[] SoftProfile = { 0f, 0.45f, 1f, 0.45f, 0f };
        private static readonly float[] HardProfile = { 1f, 1f };

        /// <summary>
        /// Draws a set of runs, first stitching together run endpoints that meet (a few sample steps
        /// apart at the most). Outlines split into several polylines - e.g. the four edges of a
        /// constrained turret or two turret edges meeting at a union corner - become one continuous
        /// ribbon, so the inner and outer edges stay continuous across those junctions.
        /// </summary>
        public static void AddChained(List<RibbonRun> runs, Color32 color, float halfWidth, bool softEdges,
            List<Vector3> vertices, List<Color32> colors, List<int> triangles)
        {
            if (runs == null || runs.Count == 0) return;

            for (int i = 0; i < runs.Count; i++)
            {
                runs[i].Used = false;
            }

            var chain = new List<Vector2>(512);

            for (int i = 0; i < runs.Count; i++)
            {
                RibbonRun first = runs[i];
                if (first.Used) continue;
                first.Used = true;

                chain.Clear();
                chain.AddRange(first.Points);
                Vector3 startDirection = first.StartDirection;
                Vector3 endDirection = first.EndDirection;
                bool closed = first.Closed;

                if (!closed)
                {
                    int guard = 0;
                    while (guard++ <= runs.Count)
                    {
                        RibbonRun next = FindRun(runs, endDirection, out bool matchedStart);
                        if (next == null) break;
                        next.Used = true;

                        if (matchedStart)
                        {
                            AppendPoints(chain, next.Points, false);
                            endDirection = next.EndDirection;
                        }
                        else
                        {
                            AppendPoints(chain, next.Points, true);
                            endDirection = next.StartDirection;
                        }
                    }

                    guard = 0;
                    while (guard++ <= runs.Count)
                    {
                        RibbonRun previous = FindRun(runs, startDirection, out bool matchedStart);
                        if (previous == null) break;
                        previous.Used = true;

                        if (matchedStart)
                        {
                            PrependPoints(chain, previous.Points, true);
                            startDirection = previous.EndDirection;
                        }
                        else
                        {
                            PrependPoints(chain, previous.Points, false);
                            startDirection = previous.StartDirection;
                        }
                    }

                    closed = chain.Count > 2
                             && (endDirection - startDirection).sqrMagnitude < StitchTolerance * StitchTolerance;
                }

                Add(chain, closed, color, halfWidth, softEdges, vertices, colors, triangles);
            }
        }

        private static RibbonRun FindRun(List<RibbonRun> runs, Vector3 target, out bool matchedStart)
        {
            RibbonRun best = null;
            matchedStart = false;
            float bestSquared = StitchTolerance * StitchTolerance;

            for (int i = 0; i < runs.Count; i++)
            {
                RibbonRun run = runs[i];
                if (run.Used || run.Closed || run.NoStitch || run.Points.Count < 2) continue;

                float startSquared = (run.StartDirection - target).sqrMagnitude;
                if (startSquared < bestSquared)
                {
                    bestSquared = startSquared;
                    best = run;
                    matchedStart = true;
                }

                float endSquared = (run.EndDirection - target).sqrMagnitude;
                if (endSquared < bestSquared)
                {
                    bestSquared = endSquared;
                    best = run;
                    matchedStart = false;
                }
            }

            return best;
        }

        private static void AppendPoints(List<Vector2> chain, List<Vector2> points, bool reverse)
        {
            int count = points.Count;
            if (count == 0) return;

            Vector2 first = reverse ? points[count - 1] : points[0];
            int start = chain.Count > 0 && (chain[chain.Count - 1] - first).sqrMagnitude < 1e-4f ? 1 : 0;
            for (int i = start; i < count; i++)
            {
                chain.Add(reverse ? points[count - 1 - i] : points[i]);
            }
        }

        private static void PrependPoints(List<Vector2> chain, List<Vector2> points, bool reverse)
        {
            int count = points.Count;
            if (count == 0) return;

            Vector2 last = reverse ? points[0] : points[count - 1];
            int end = chain.Count > 0 && (chain[0] - last).sqrMagnitude < 1e-4f ? count - 1 : count;
            for (int i = end - 1; i >= 0; i--)
            {
                chain.Insert(0, reverse ? points[count - 1 - i] : points[i]);
            }
        }

        /// <summary>
        /// Appends one polyline to the mesh. Returns false when it was skipped (too few points or the
        /// vertex budget is exhausted).
        /// </summary>
        public static bool Add(List<Vector2> points, bool closed, Color32 color, float halfWidth, bool softEdges,
            List<Vector3> vertices, List<Color32> colors, List<int> triangles)
        {
            int count = points.Count;
            if (count < 2 || halfWidth <= 0f) return false;

            // Closed outlines repeat their first point; drop that duplicate and wrap around instead.
            if (closed && count >= 3 && (points[0] - points[count - 1]).sqrMagnitude < 1e-4f)
            {
                count--;
            }

            if (count < 2) return false;
            float[] profile = softEdges ? SoftProfile : HardProfile;
            int columns = profile.Length;
            if (vertices.Count + count * columns > MaxVertices) return false;

            int firstVertex = vertices.Count;

            for (int i = 0; i < count; i++)
            {
                Vector2 current = points[i];
                Vector2 previous = closed ? points[(i - 1 + count) % count] : (i > 0 ? points[i - 1] : current);
                Vector2 next = closed ? points[(i + 1) % count] : (i < count - 1 ? points[i + 1] : current);

                Vector2 directionIn = current - previous;
                Vector2 directionOut = next - current;
                if (directionIn.sqrMagnitude < 1e-8f) directionIn = directionOut;
                if (directionOut.sqrMagnitude < 1e-8f) directionOut = directionIn;
                if (directionIn.sqrMagnitude < 1e-8f && directionOut.sqrMagnitude < 1e-8f)
                {
                    // Fully degenerate: fall back to the un-offset point.
                    directionIn = Vector2.right;
                    directionOut = Vector2.right;
                }

                directionIn.Normalize();
                directionOut.Normalize();

                var normalIn = new Vector2(-directionIn.y, directionIn.x);
                var normalOut = new Vector2(-directionOut.y, directionOut.x);
                Vector2 bisector = normalIn + normalOut;
                if (bisector.sqrMagnitude < 1e-6f) bisector = normalOut;
                else bisector.Normalize();

                float cosHalf = Vector2.Dot(bisector, normalIn);
                // Miter limit 2.5: sharper corners are beveled instead of shooting out to infinity.
                float miter = 1f / Mathf.Clamp(cosHalf, 0.4f, 1f);
                Vector2 offset = bisector * (halfWidth * miter);

                for (int column = 0; column < columns; column++)
                {
                    float across = columns > 1 ? (float)column / (columns - 1) * 2f - 1f : 0f;
                    Vector2 position = current + offset * across;
                    vertices.Add(new Vector3(position.x, position.y, 0f));
                    colors.Add(Scale(color, profile[column]));
                }
            }

            int segments = closed ? count : count - 1;
            for (int segment = 0; segment < segments; segment++)
            {
                int a = firstVertex + segment * columns;
                int b = firstVertex + ((segment + 1) % count) * columns;
                for (int column = 0; column + 1 < columns; column++)
                {
                    int a0 = a + column;
                    int a1 = a + column + 1;
                    int b0 = b + column;
                    int b1 = b + column + 1;
                    triangles.Add(a0);
                    triangles.Add(b0);
                    triangles.Add(a1);
                    triangles.Add(a1);
                    triangles.Add(b0);
                    triangles.Add(b1);
                }
            }

            return true;
        }

        private static Color32 Scale(Color32 color, float scale)
        {
            return new Color32(
                (byte)(color.r * scale),
                (byte)(color.g * scale),
                (byte)(color.b * scale),
                (byte)(color.a * scale));
        }
    }
}
