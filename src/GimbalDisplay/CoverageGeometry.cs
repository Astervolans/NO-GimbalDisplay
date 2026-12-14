using System.Collections.Generic;
using GimbalDisplay.Core;

namespace GimbalDisplay
{
    /// <summary>
    /// Unit-length polyline geometry shared by the world-space dome and the screen-space HUD
    /// projection. Points are directions in hull space, so the world dome multiplies them by a
    /// radius while the HUD renderer treats them as directions at infinity.
    /// </summary>
    internal sealed class CoverageGeometry
    {
        /// <summary>Union silhouette.</summary>
        public readonly List<Polyline> Union = new List<Polyline>(16);

        /// <summary>Slightly inset copy of the union silhouette (HUD double-edge style).</summary>
        public readonly List<Polyline> UnionInner = new List<Polyline>(32);

        /// <summary>Each turret's own envelope outline (flattened).</summary>
        public readonly List<Polyline> TurretOutlines = new List<Polyline>(16);

        public int SegmentCount
        {
            get
            {
                int count = 0;
                count += Segments(Union);
                count += Segments(UnionInner);
                count += Segments(TurretOutlines);
                return count;
            }
        }

        private static int Segments(List<Polyline> polylines)
        {
            int count = 0;
            for (int i = 0; i < polylines.Count; i++)
            {
                int points = polylines[i].Points.Count;
                if (points > 1) count += points - 1;
            }

            return count;
        }
    }
}
