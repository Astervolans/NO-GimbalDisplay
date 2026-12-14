using System;
using System.Collections.Generic;

namespace GimbalDisplay.Core
{
    /// <summary>One turret participating in the coverage union.</summary>
    public sealed class TurretSpec
    {
        /// <summary>Human readable label (weapon / turret name).</summary>
        public readonly string Label;

        public readonly TurretLimits Limits;
        public readonly TurretFrame Frame;

        /// <summary>Firing cones that further restrict where the gun may point (hull space).</summary>
        public readonly IReadOnlyList<FiringConeSpec> Cones;

        public TurretSpec(string label, TurretLimits limits, TurretFrame frame)
            : this(label, limits, frame, null)
        {
        }

        public TurretSpec(string label, TurretLimits limits, TurretFrame frame, IReadOnlyList<FiringConeSpec> cones)
        {
            Label = label ?? string.Empty;
            Limits = limits;
            Frame = frame;
            Cones = cones ?? EmptyCones;
        }

        private static readonly FiringConeSpec[] EmptyCones = new FiringConeSpec[0];

        public bool HasCones
        {
            get
            {
                for (int i = 0; i < Cones.Count; i++)
                {
                    if (!Cones[i].IsTrivial) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// True when the turret can point at this hull-space direction: inside the mechanical
        /// envelope and permitted by every firing cone.
        /// </summary>
        public bool Contains(Vec3 hullDirection, float marginDegrees = 0f)
        {
            Frame.ToAngles(hullDirection, out float yaw, out float elevation);
            if (!Limits.Contains(yaw, elevation, marginDegrees)) return false;

            for (int i = 0; i < Cones.Count; i++)
            {
                if (!Cones[i].Allows(hullDirection, marginDegrees)) return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Union of the pointing envelopes of one or more turrets, expressed in hull space.
    /// All geometry builders live here so the Unity layer only converts and draws.
    /// </summary>
    public sealed class UnionCoverage
    {
        private readonly TurretSpec[] _turrets;

        public UnionCoverage(params TurretSpec[] turrets)
        {
            if (turrets == null || turrets.Length == 0)
            {
                _turrets = new TurretSpec[0];
            }
            else
            {
                var list = new List<TurretSpec>(turrets.Length);
                for (int i = 0; i < turrets.Length; i++)
                {
                    if (turrets[i] != null) list.Add(turrets[i]);
                }

                _turrets = list.ToArray();
            }
        }

        public UnionCoverage(IEnumerable<TurretSpec> turrets)
        {
            var list = new List<TurretSpec>();
            if (turrets != null)
            {
                foreach (TurretSpec spec in turrets)
                {
                    if (spec != null) list.Add(spec);
                }
            }

            _turrets = list.ToArray();
        }

        public int Count
        {
            get { return _turrets.Length; }
        }

        public bool IsEmpty
        {
            get { return _turrets.Length == 0; }
        }

        public TurretSpec this[int index]
        {
            get { return _turrets[index]; }
        }

        public IReadOnlyList<TurretSpec> Turrets
        {
            get { return _turrets; }
        }

        // ---------------------------------------------------------------- queries

        /// <summary>Direction in hull space for an azimuth / elevation pair (degrees).</summary>
        public static Vec3 DirectionFromAzEl(float azDegrees, float elDegrees)
        {
            double az = azDegrees * Math.PI / 180.0;
            double el = elDegrees * Math.PI / 180.0;
            float cosEl = (float)Math.Cos(el);
            return new Vec3(
                (float)Math.Sin(az) * cosEl,
                (float)Math.Sin(el),
                (float)Math.Cos(az) * cosEl);
        }

        public static void AnglesFromDirection(Vec3 direction, out float azDegrees, out float elDegrees)
        {
            Vec3 d = direction.Normalized;
            float y = d.Y;
            if (y > 1f) y = 1f;
            else if (y < -1f) y = -1f;

            elDegrees = (float)(Math.Asin(y) * 180.0 / Math.PI);
            azDegrees = (float)(Math.Atan2(d.X, d.Z) * 180.0 / Math.PI);
        }

        /// <summary>
        /// True when the hull-space direction is covered by any turret in the union.
        /// <paramref name="marginDegrees"/> inflates every turret envelope.
        /// </summary>
        public bool ContainsHullDirection(Vec3 hullDirection, float marginDegrees = 0f, int excludeIndex = -1)
        {
            Vec3 d = hullDirection.Normalized;
            for (int i = 0; i < _turrets.Length; i++)
            {
                if (i == excludeIndex) continue;
                TurretSpec turret = _turrets[i];
                if (turret.Contains(d, marginDegrees)) return true;
            }

            return false;
        }

        public bool ContainsAzEl(float azDegrees, float elDegrees, float marginDegrees = 0f, int excludeIndex = -1)
        {
            return ContainsHullDirection(DirectionFromAzEl(azDegrees, elDegrees), marginDegrees, excludeIndex);
        }

        /// <summary>Rasterises the union over the full azimuth / elevation domain.</summary>
        public CoverageMask BuildMask(int azCells, int elCells)
        {
            var mask = new CoverageMask(azCells, elCells);
            for (int a = 0; a < mask.AzCells; a++)
            {
                float az = mask.AzOfCell(a);
                double sinAz = Math.Sin(az * Math.PI / 180.0);
                double cosAz = Math.Cos(az * Math.PI / 180.0);

                for (int e = 0; e < mask.ElCells; e++)
                {
                    float el = mask.ElOfCell(e);
                    double elRad = el * Math.PI / 180.0;
                    float cosEl = (float)Math.Cos(elRad);
                    var direction = new Vec3(
                        (float)sinAz * cosEl,
                        (float)Math.Sin(elRad),
                        (float)cosAz * cosEl);

                    if (ContainsHullDirection(direction)) mask[a, e] = true;
                }
            }

            return mask;
        }

        /// <summary>Elevation extremes of the union and whether it spans every azimuth.</summary>
        public bool TryGetEnvelopeExtremes(out float minimumElevation, out float maximumElevation, out bool fullAzimuth)
        {
            minimumElevation = 0f;
            maximumElevation = 0f;
            fullAzimuth = false;
            if (_turrets.Length == 0) return false;

            return BuildMask(360, 180).TryGetEnvelopeExtremes(out minimumElevation, out maximumElevation, out fullAzimuth);
        }

        // ---------------------------------------------------------------- outlines

        /// <summary>
        /// Outline of a single turret's envelope: the two latitude rings for an
        /// unlimited mount, otherwise the four edges of its yaw/elevation rectangle.
        /// </summary>
        public List<Polyline> BuildTurretOutline(int index, float radius, float stepDegrees = 1f)
        {
            var result = new List<Polyline>(2);
            if (index < 0 || index >= _turrets.Length) return result;

            TurretSpec turret = _turrets[index];
            stepDegrees = Math.Max(0.25f, stepDegrees);

            // A fixed mount (or a mount with zero elevation travel) has a degenerate
            // envelope that would collapse to a single point. Give it a tiny visual
            // span so it can still be seen; the mask keeps the true limits.
            const float minimumVisualSpan = 1.2f;
            float elevationMin = turret.Limits.ElevationMin;
            float elevationMax = turret.Limits.ElevationMax;
            if (elevationMax - elevationMin < minimumVisualSpan)
            {
                float middle = (elevationMax + elevationMin) * 0.5f;
                elevationMin = middle - minimumVisualSpan * 0.5f;
                elevationMax = middle + minimumVisualSpan * 0.5f;
            }

            float yawHalfRange = turret.Limits.YawHalfRange;
            if (!turret.Limits.FullYaw && yawHalfRange < minimumVisualSpan * 0.5f)
            {
                yawHalfRange = minimumVisualSpan * 0.5f;
            }

            bool constrained = turret.HasCones;

            if (turret.Limits.FullYaw)
            {
                // Two small circles at the elevation stops.
                if (elevationMax > -89.99f && elevationMax < 89.99f)
                {
                    AddEdge(result, turret, -180f, elevationMax, 180f, elevationMax, stepDegrees, radius, constrained);
                }

                if (elevationMin > -89.99f && elevationMin < 89.99f)
                {
                    AddEdge(result, turret, -180f, elevationMin, 180f, elevationMin, stepDegrees, radius, constrained);
                }
            }
            else if (!constrained)
            {
                var loop = new Polyline();
                SampleLine(loop, turret, yawHalfRange, elevationMin, yawHalfRange, elevationMax, stepDegrees, radius);
                SampleLine(loop, turret, yawHalfRange, elevationMax, -yawHalfRange, elevationMax, stepDegrees, radius);
                SampleLine(loop, turret, -yawHalfRange, elevationMax, -yawHalfRange, elevationMin, stepDegrees, radius);
                SampleLine(loop, turret, -yawHalfRange, elevationMin, yawHalfRange, elevationMin, stepDegrees, radius);
                loop.Close();
                if (loop.IsDrawable) result.Add(loop);
            }
            else
            {
                AddEdge(result, turret, yawHalfRange, elevationMin, yawHalfRange, elevationMax, stepDegrees, radius, true);
                AddEdge(result, turret, yawHalfRange, elevationMax, -yawHalfRange, elevationMax, stepDegrees, radius, true);
                AddEdge(result, turret, -yawHalfRange, elevationMax, -yawHalfRange, elevationMin, stepDegrees, radius, true);
                AddEdge(result, turret, -yawHalfRange, elevationMin, yawHalfRange, elevationMin, stepDegrees, radius, true);
            }

            // Firing-cone boundaries are part of the envelope: they either cut off the reachable
            // region (inclusive cone) or carve a keep-out hole into it (exclusion cone).
            for (int c = 0; c < turret.Cones.Count; c++)
            {
                FiringConeSpec cone = turret.Cones[c];
                if (cone.IsTrivial) continue;
                AddConeBoundary(result, turret, cone, radius, stepDegrees * 1.5f);
            }

            return result;
        }

        /// <summary>
        /// Union silhouette: every turret edge sample that is not inside another turret's
        /// envelope. Interior edges are dropped, so overlapping turrets produce a single
        /// outer outline instead of a mess of crossing lines.
        ///
        /// The interior test shrinks the other envelopes slightly so that samples sitting
        /// exactly on a shared edge are kept (two identical turrets still draw a silhouette).
        /// </summary>
        public List<Polyline> BuildUnionOutline(float radius, float stepDegrees = 1f, float strictMarginDegrees = -0.15f)
        {
            var result = new List<Polyline>(8);
            int keptPoints = 0;

            for (int i = 0; i < _turrets.Length; i++)
            {
                // Two barrels of the same mount often share identical limits; drawing both
                // outlines would just overdraw the same curve.
                if (HasEquivalentEarlierTurret(i)) continue;

                List<Polyline> edges = BuildTurretOutline(i, radius, stepDegrees);
                for (int e = 0; e < edges.Count; e++)
                {
                    Polyline source = edges[e];
                    Polyline run = null;
                    for (int p = 0; p < source.Points.Count; p++)
                    {
                        Vec3 point = source.Points[p];
                        bool insideAnother = ContainsHullDirection(point, strictMarginDegrees, i);
                        if (insideAnother)
                        {
                            if (run != null && run.IsDrawable) result.Add(run);
                            run = null;
                        }
                        else
                        {
                            if (run == null) run = new Polyline();
                            run.Add(point);
                            keptPoints++;
                        }
                    }

                    if (run != null && run.IsDrawable) result.Add(run);
                }
            }

            if (keptPoints == 0)
            {
                // Degenerate case (for example two perfectly identical envelopes): fall back
                // to the raw per-turret outlines so the dome never disappears.
                for (int i = 0; i < _turrets.Length; i++)
                {
                    result.AddRange(BuildTurretOutline(i, radius, stepDegrees));
                }
            }

            return result;
        }

        /// <summary>
        /// A slightly smaller copy of the union silhouette, offset towards the covered side.
        /// Used to draw the HUD's "thick outer edge, thin inner edge" style.
        /// </summary>
        public List<Polyline> BuildUnionInnerOutline(float radius, float stepDegrees = 1f, float insetDegrees = 0.45f)
        {
            var result = new List<Polyline>(16);
            if (insetDegrees <= 0.01f) return result;

            double inset = insetDegrees * Math.PI / 180.0;
            const float probe = 0.02f; // ~1.1 degrees, enough to tell inside from outside

            List<Polyline> outer = BuildUnionOutline(1f, stepDegrees);
            for (int l = 0; l < outer.Count; l++)
            {
                Polyline line = outer[l];
                int count = line.Points.Count;
                if (count < 2) continue;

                // One inward direction per vertex, accumulated from its adjacent segments and
                // then averaged, so corners bend instead of breaking the inset line.
                var directions = new Vec3[count];
                var hasDirection = new bool[count];
                for (int i = 0; i + 1 < count; i++)
                {
                    Vec3 a = line.Points[i].Normalized;
                    Vec3 b = line.Points[i + 1].Normalized;

                    Vec3 normal = Vec3.Cross(a, b);
                    if (normal.SqrLength < 1e-10f) continue;
                    normal = normal.Normalized;

                    Vec3 middle = (a + b).Normalized;
                    float cosProbe = (float)Math.Cos(probe);
                    float sinProbe = (float)Math.Sin(probe);
                    Vec3 positive = (middle * cosProbe + normal * sinProbe).Normalized;
                    Vec3 negative = (middle * cosProbe - normal * sinProbe).Normalized;

                    bool plusInside = ContainsHullDirection(positive, -0.2f);
                    bool minusInside = ContainsHullDirection(negative, -0.2f);
                    if (!plusInside && !minusInside) continue;

                    Vec3 inward = plusInside ? normal : -normal;
                    directions[i] += inward;
                    directions[i + 1] += inward;
                    hasDirection[i] = true;
                    hasDirection[i + 1] = true;
                }

                var run = new Polyline(count);
                for (int i = 0; i < count; i++)
                {
                    Vec3 a = line.Points[i].Normalized;
                    Vec3 direction = hasDirection[i] ? directions[i].Normalized : Vec3.Zero;
                    Vec3 perpendicular = direction - a * Vec3.Dot(direction, a);
                    if (perpendicular.SqrLength < 1e-8f)
                    {
                        if (run.IsDrawable) result.Add(run);
                        run = new Polyline(count);
                        continue;
                    }

                    perpendicular = perpendicular.Normalized;
                    Vec3 point = a;
                    bool inside = false;
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        double scaled = inset / (1 << attempt);
                        point = (a * (float)Math.Cos(scaled) + perpendicular * (float)Math.Sin(scaled)).Normalized;
                        if (ContainsHullDirection(point, -0.02f))
                        {
                            inside = true;
                            break;
                        }
                    }

                    if (!inside)
                    {
                        if (run.IsDrawable) result.Add(run);
                        run = new Polyline(count);
                        continue;
                    }

                    run.Add(point * radius);
                }

                if (run.IsDrawable) result.Add(run);
            }

            return result;
        }

        /// <summary>
        /// Azimuth meridians and elevation parallels clipped to the union, i.e. the
        /// classic "coverage dome" wireframe. Runs are split where they leave the union.
        /// </summary>
        public List<Polyline> BuildGridArcs(float radius, float azStepDegrees, float elStepDegrees, float sampleDegrees = 1.5f)
        {
            var result = new List<Polyline>(32);
            sampleDegrees = Math.Max(0.5f, sampleDegrees);

            if (azStepDegrees > 0.1f)
            {
                for (float az = 0f; az < 180f - 1e-3f; az += azStepDegrees)
                {
                    AddMeridian(result, radius, sampleDegrees, az);
                    if (az > 1e-3f) AddMeridian(result, radius, sampleDegrees, -az);
                }
            }

            if (elStepDegrees > 0.1f)
            {
                for (float el = 0f; el < 89.5f; el += elStepDegrees)
                {
                    AddParallel(result, radius, sampleDegrees, el);
                    if (el > 1e-3f) AddParallel(result, radius, sampleDegrees, -el);
                }
            }

            return result;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>
        /// Samples one rectangle edge. Unconstrained edges become a single closed polyline;
        /// constrained ones are split into runs where firing cones cut the edge.
        /// </summary>
        private static void AddEdge(List<Polyline> target, TurretSpec turret,
            float yaw0, float elevation0, float yaw1, float elevation1,
            float stepDegrees, float radius, bool constrained)
        {
            if (!constrained)
            {
                var line = new Polyline();
                SampleLine(line, turret, yaw0, elevation0, yaw1, elevation1, stepDegrees, radius);
                if (Math.Abs(yaw1 - yaw0) > 0.01f || Math.Abs(elevation1 - elevation0) > 0.01f) line.Close();
                if (line.IsDrawable) target.Add(line);
                return;
            }

            float span = Math.Max(Math.Abs(yaw1 - yaw0), Math.Abs(elevation1 - elevation0));
            int steps = Math.Max(1, (int)Math.Ceiling(span / Math.Max(0.25f, stepDegrees)));

            var run = new Polyline();
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vec3 direction = turret.Frame.Direction(
                    yaw0 + (yaw1 - yaw0) * t,
                    elevation0 + (elevation1 - elevation0) * t);

                if (turret.Contains(direction, 0.05f))
                {
                    run.Add(direction * radius);
                }
                else
                {
                    if (run.IsDrawable) target.Add(run);
                    run = new Polyline();
                }
            }

            if (run.IsDrawable) target.Add(run);
        }

        /// <summary>Samples the small circle at the cone's half angle, clipped to the envelope.</summary>
        private static void AddConeBoundary(List<Polyline> target, TurretSpec turret, FiringConeSpec cone,
            float radius, float stepDegrees)
        {
            Vec3 axis = cone.Axis;
            if (axis.SqrLength < 1e-6f) return;

            Vec3 helper = Math.Abs(axis.Y) < 0.9f ? Vec3.Up : Vec3.Right;
            Vec3 u = Vec3.Cross(helper, axis).Normalized;
            if (u.SqrLength < 1e-6f) return;
            Vec3 v = Vec3.Cross(axis, u).Normalized;

            double half = cone.HalfAngleDegrees * Math.PI / 180.0;
            float cosHalf = (float)Math.Cos(half);
            float sinHalf = (float)Math.Sin(half);

            int steps = Math.Max(24, (int)Math.Ceiling(360f / Math.Max(0.5f, stepDegrees)));
            var run = new Polyline();
            for (int i = 0; i <= steps; i++)
            {
                double angle = i * 2.0 * Math.PI / steps;
                var direction = (axis * cosHalf
                                 + (u * (float)Math.Cos(angle) + v * (float)Math.Sin(angle)) * sinHalf).Normalized;

                if (turret.Contains(direction, 0.05f))
                {
                    run.Add(direction * radius);
                }
                else
                {
                    if (run.IsDrawable) target.Add(run);
                    run = new Polyline();
                }
            }

            if (run.IsDrawable) target.Add(run);
        }

        private bool HasEquivalentEarlierTurret(int index)
        {
            for (int j = 0; j < index; j++)
            {
                if (IsEquivalent(_turrets[j], _turrets[index])) return true;
            }

            return false;
        }

        private static bool IsEquivalent(TurretSpec a, TurretSpec b)
        {
            const float tolerance = 0.05f;
            if (Math.Abs(a.Limits.YawHalfRange - b.Limits.YawHalfRange) > tolerance) return false;
            if (Math.Abs(a.Limits.ElevationMin - b.Limits.ElevationMin) > tolerance) return false;
            if (Math.Abs(a.Limits.ElevationMax - b.Limits.ElevationMax) > tolerance) return false;
            if (Vec3.Dot(a.Frame.Right, b.Frame.Right) < 0.99999f) return false;
            if (Vec3.Dot(a.Frame.Up, b.Frame.Up) < 0.99999f) return false;
            if (Vec3.Dot(a.Frame.Forward, b.Frame.Forward) < 0.99999f) return false;
            if (a.Cones.Count != b.Cones.Count) return false;

            for (int i = 0; i < a.Cones.Count; i++)
            {
                FiringConeSpec ca = a.Cones[i];
                FiringConeSpec cb = b.Cones[i];
                if (ca.Exclusion != cb.Exclusion) return false;
                if (Math.Abs(ca.HalfAngleDegrees - cb.HalfAngleDegrees) > tolerance) return false;
                if (Vec3.Dot(ca.Axis, cb.Axis) < 0.99999f) return false;
            }

            return true;
        }

        private void AddMeridian(List<Polyline> target, float radius, float sampleDegrees, float azimuth)
        {
            AddClippedArc(target, radius, sampleDegrees, azimuth, true);
        }

        private void AddParallel(List<Polyline> target, float radius, float sampleDegrees, float elevation)
        {
            AddClippedArc(target, radius, sampleDegrees, elevation, false);
        }

        private void AddClippedArc(List<Polyline> target, float radius, float sampleDegrees, float fixedAngle, bool meridian)
        {
            // A meridian sweeps elevation (-90..90), a parallel sweeps azimuth (-180..180).
            float from = meridian ? -90f : -180f;
            float to = meridian ? 90f : 180f;

            Polyline run = null;
            int steps = Math.Max(1, (int)Math.Ceiling((to - from) / sampleDegrees));
            for (int i = 0; i <= steps; i++)
            {
                float variable = from + (to - from) * i / steps;

                float az = meridian ? fixedAngle : variable;
                float el = meridian ? variable : fixedAngle;

                Vec3 direction = DirectionFromAzEl(az, el);
                bool inside = ContainsHullDirection(direction);
                if (inside)
                {
                    if (run == null) run = new Polyline();
                    run.Add(direction * radius);
                }
                else if (run != null)
                {
                    if (run.IsDrawable) target.Add(run);
                    run = null;
                }
            }

            if (run != null && run.IsDrawable) target.Add(run);
        }

        private static void SampleLine(
            Polyline target,
            TurretSpec turret,
            float yaw0,
            float elevation0,
            float yaw1,
            float elevation1,
            float stepDegrees,
            float radius)
        {
            float yawSpan = Math.Abs(yaw1 - yaw0);
            float elevationSpan = Math.Abs(elevation1 - elevation0);
            float span = Math.Max(yawSpan, elevationSpan);
            int steps = Math.Max(1, (int)Math.Ceiling(span / stepDegrees));

            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float yaw = yaw0 + (yaw1 - yaw0) * t;
                float elevation = elevation0 + (elevation1 - elevation0) * t;
                target.Add(turret.Frame.Direction(yaw, elevation) * radius);
            }
        }
    }
}
