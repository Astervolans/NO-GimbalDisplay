using System.Collections.Generic;

namespace GimbalDisplay.Core
{
    /// <summary>A run of points forming one continuous line (already in output space).</summary>
    public sealed class Polyline
    {
        public readonly List<Vec3> Points;

        public Polyline()
        {
            Points = new List<Vec3>(64);
        }

        public Polyline(int capacity)
        {
            Points = new List<Vec3>(capacity);
        }

        public int Count
        {
            get { return Points.Count; }
        }

        public bool IsDrawable
        {
            get { return Points.Count >= 2; }
        }

        /// <summary>Adds a point, skipping duplicates (which would create degenerate segments).</summary>
        public void Add(Vec3 point, float minDistance = 1e-4f)
        {
            if (Points.Count > 0)
            {
                Vec3 last = Points[Points.Count - 1];
                if ((point - last).SqrLength <= minDistance * minDistance) return;
            }

            Points.Add(point);
        }

        public void Close()
        {
            if (Points.Count >= 2)
            {
                Vec3 first = Points[0];
                Vec3 last = Points[Points.Count - 1];
                if ((first - last).SqrLength > 1e-8f) Points.Add(first);
            }
        }
    }
}
