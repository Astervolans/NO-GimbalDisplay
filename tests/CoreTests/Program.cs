using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GimbalDisplay.Core.Tests
{
    /// <summary>
    /// Dependency-free test runner for the coverage math. Run with
    /// <c>dotnet run --project tests/CoreTests</c>; exits non-zero on failure.
    /// </summary>
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> Failures = new List<string>();

        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            TestAzimuthElevationRoundTrip();
            TestSingleTurretEnvelope();
            TestFullTraverseMount();
            TestSideMountedTurret();
            TestTurretUnion();
            TestOutlineGeometry();
            TestUnionOutlineDropsInteriorEdges();
            TestMaskSymmetryAndEdges();
            TestEnvelopeExtremes();
            TestAzimuthSpan();
            TestDegenerateLimits();
            TestHudProjection();
            TestFiringCones();
            TestRotatedElevationBaseline();
            TestInnerOutline();

            RenderAscii("Helicopter chin turret (yaw +/-120, elevation -60..+20)",
                BuildChinTurret(), 100, 26);
            RenderAscii("Tank turret (full traverse, elevation -10..+20)",
                BuildTankTurret(), 100, 26);
            RenderAscii("Union: chin turret + side sponson",
                BuildUnionScenario(), 100, 26);

            string outputDir = Path.Combine(AppContext.BaseDirectory, "preview");
            Directory.CreateDirectory(outputDir);
            WriteMaskPgm(Path.Combine(outputDir, "coverage.pgm"), BuildUnionScenario(), 480, 240);
            WriteDomeCsv(Path.Combine(outputDir, "dome.csv"), BuildDomeShowcase());

            Console.WriteLine();
            Console.WriteLine("passed: " + _passed + "  failed: " + _failed);
            foreach (string failure in Failures) Console.WriteLine("  FAILED: " + failure);
            return _failed == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------ scenarios

        private static UnionCoverage BuildChinTurret()
        {
            return new UnionCoverage(new TurretSpec(
                "30mm chin gun",
                new TurretLimits(120f, -60f, 20f),
                TurretFrame.Identity));
        }

        private static UnionCoverage BuildTankTurret()
        {
            return new UnionCoverage(new TurretSpec(
                "tank gun",
                new TurretLimits(180f, -10f, 20f),
                TurretFrame.Identity));
        }

        private static UnionCoverage BuildSideSponson()
        {
            // Mounted facing starboard: yaw 0 points at hull +X.
            var frame = new TurretFrame(new Vec3(0f, 0f, -1f), Vec3.Up, Vec3.Right);
            return new UnionCoverage(new TurretSpec(
                "sponson",
                new TurretLimits(45f, -5f, 30f),
                frame));
        }

        private static UnionCoverage BuildUnionScenario()
        {
            var frame = new TurretFrame(new Vec3(0f, 0f, -1f), Vec3.Up, Vec3.Right);
            return new UnionCoverage(
                new TurretSpec("30mm chin gun", new TurretLimits(120f, -60f, 20f), TurretFrame.Identity),
                new TurretSpec("starboard sponson", new TurretLimits(45f, -5f, 30f), frame));
        }

        private static UnionCoverage BuildDomeShowcase()
        {
            var frame = new TurretFrame(new Vec3(0f, 0f, -1f), Vec3.Up, Vec3.Right);
            return new UnionCoverage(
                new TurretSpec("nose turret", new TurretLimits(45f, -15f, 35f), TurretFrame.Identity),
                new TurretSpec("starboard sponson", new TurretLimits(30f, -5f, 25f), frame));
        }

        // ------------------------------------------------------------------ tests

        private static void TestAzimuthElevationRoundTrip()
        {
            foreach (float az in new[] { 0f, 37f, 90f, 179f, -179f, -90f, -12.5f })
            {
                foreach (float el in new[] { -80f, -5f, 0f, 15f, 45f, 89f })
                {
                    Vec3 direction = UnionCoverage.DirectionFromAzEl(az, el);
                    Check("direction is unit length", Near(direction.Length, 1f, 1e-3f));
                    UnionCoverage.AnglesFromDirection(direction, out float az2, out float el2);
                    Check("azimuth round trip (" + az + ")", Near(TurretLimits.NormalizeDegrees(az2), az, 0.01f));
                    Check("elevation round trip (" + el + ")", Near(el2, el, 0.01f));
                }
            }
        }

        private static void TestSingleTurretEnvelope()
        {
            UnionCoverage coverage = BuildChinTurret();
            Check("chin: forward is covered", coverage.ContainsAzEl(0f, 0f));
            Check("chin: +100 deg is covered", coverage.ContainsAzEl(100f, 0f));
            Check("chin: +130 deg is outside", !coverage.ContainsAzEl(130f, 0f));
            Check("chin: -130 deg is outside", !coverage.ContainsAzEl(-130f, 0f));
            Check("chin: depression -50 is covered", coverage.ContainsAzEl(0f, -50f));
            Check("chin: -70 depression is outside", !coverage.ContainsAzEl(0f, -70f));
            Check("chin: +30 elevation is outside", !coverage.ContainsAzEl(0f, 30f));
            Check("chin: no inverse coverage", !coverage.ContainsAzEl(180f, 0f));
        }

        private static void TestFullTraverseMount()
        {
            UnionCoverage coverage = BuildTankTurret();
            Check("tank: all azimuths covered", coverage.ContainsAzEl(0f, 0f) && coverage.ContainsAzEl(90f, 5f)
                                                && coverage.ContainsAzEl(-135f, 5f) && coverage.ContainsAzEl(179f, 5f));
            Check("tank: below depression is outside", !coverage.ContainsAzEl(45f, -20f));
            Check("tank: above elevation is outside", !coverage.ContainsAzEl(45f, 40f));
            Check("tank: reports full yaw",
                coverage.TryGetEnvelopeExtremes(out float min, out float max, out bool fullAzimuth) && fullAzimuth);
        }

        private static void TestSideMountedTurret()
        {
            UnionCoverage coverage = BuildSideSponson();
            Check("sponson: points to starboard", coverage.ContainsAzEl(90f, 0f));
            Check("sponson: +40 deg off starboard covered", coverage.ContainsAzEl(130f, 0f));
            Check("sponson: +50 deg off starboard outside", !coverage.ContainsAzEl(140f, 0f));
            Check("sponson: forward is outside", !coverage.ContainsAzEl(0f, 0f));
            Check("sponson: elevated and rotated still covered", coverage.ContainsAzEl(95f, 20f));
            Check("sponson: too high outside", !coverage.ContainsAzEl(95f, 45f));
        }

        private static void TestTurretUnion()
        {
            UnionCoverage union = BuildUnionScenario();
            Check("union: forward from chin gun", union.ContainsAzEl(0f, 0f));
            Check("union: starboard from sponson", union.ContainsAzEl(90f, 0f));
            Check("union: aft is still outside", !union.ContainsAzEl(180f, 0f));
            Check("union: 2 turrets", union.Count == 2);
            Check("union: single turret coverage is a subset",
                union.ContainsAzEl(120f, -55f) && !BuildSideSponson().ContainsAzEl(120f, -55f));
        }

        private static void TestOutlineGeometry()
        {
            const float radius = 8f;
            UnionCoverage coverage = BuildChinTurret();
            List<Polyline> outline = coverage.BuildUnionOutline(radius, 1f);
            Check("outline has at least one run", outline.Count >= 1);

            bool allOnSphere = true;
            int total = 0;
            foreach (Polyline line in outline)
            {
                Check("outline run is drawable", line.IsDrawable);
                foreach (Vec3 point in line.Points)
                {
                    total++;
                    if (!Near(point.Length, radius, 1e-2f)) allOnSphere = false;
                }
            }

            Check("outline points sit on the dome radius", allOnSphere);
            Check("outline is dense enough (" + total + " points)", total > 200);
            Check("outline is a closed loop for a single turret",
                outline.Count == 1 && outline[0].Points.Count > 2
                && Near((outline[0].Points[0] - outline[0].Points[outline[0].Points.Count - 1]).Length, 0f, 1e-3f));

            List<Polyline> perTurret = coverage.BuildTurretOutline(0, radius, 1f);
            Check("per turret outline exists", perTurret.Count == 1 && perTurret[0].IsDrawable);
        }

        private static void TestUnionOutlineDropsInteriorEdges()
        {
            // Two identical turrets: the union must not double up the silhouette.
            UnionCoverage duplicated = new UnionCoverage(
                new TurretSpec("A", new TurretLimits(60f, -10f, 20f), TurretFrame.Identity),
                new TurretSpec("B", new TurretLimits(60f, -10f, 20f), TurretFrame.Identity));

            UnionCoverage single = new UnionCoverage(
                new TurretSpec("A", new TurretLimits(60f, -10f, 20f), TurretFrame.Identity));

            int duplicatedPoints = CountPoints(duplicated.BuildUnionOutline(8f, 1f));
            int singlePoints = CountPoints(single.BuildUnionOutline(8f, 1f));
            Check("duplicate turrets do not double the outline (" + duplicatedPoints + " vs " + singlePoints + ")",
                duplicatedPoints <= (int)(singlePoints * 1.05f) + 4);

            // A small turret fully inside a big one contributes no silhouette.
            UnionCoverage nested = new UnionCoverage(
                new TurretSpec("big", new TurretLimits(90f, -30f, 40f), TurretFrame.Identity),
                new TurretSpec("small", new TurretLimits(10f, -5f, 5f), TurretFrame.Identity));
            int nestedPoints = CountPoints(nested.BuildUnionOutline(8f, 1f));
            int bigPoints = CountPoints(new UnionCoverage(
                new TurretSpec("big", new TurretLimits(90f, -30f, 40f), TurretFrame.Identity)).BuildUnionOutline(8f, 1f));
            Check("nested turret adds no silhouette (" + nestedPoints + " vs " + bigPoints + ")",
                nestedPoints <= bigPoints + 4);

            // Two adjacent envelopes keep a single outer silhouette: the shared edge is interior.
            UnionCoverage split = new UnionCoverage(
                new TurretSpec("left", new TurretLimits(90f, -10f, 20f), MirrorFrame(+90f)),
                new TurretSpec("right", new TurretLimits(90f, -10f, 20f), MirrorFrame(-90f)));
            Check("split envelopes cover both halves", split.ContainsAzEl(45f, 0f) && split.ContainsAzEl(-45f, 0f));
            Check("split envelopes span every azimuth",
                split.TryGetEnvelopeExtremes(out _, out _, out bool splitFull) && splitFull);
        }

        private static TurretFrame MirrorFrame(float yawDegrees)
        {
            double yaw = yawDegrees * Math.PI / 180.0;
            var right = new Vec3((float)Math.Cos(yaw), 0f, (float)-Math.Sin(yaw));
            var forward = new Vec3((float)Math.Sin(yaw), 0f, (float)Math.Cos(yaw));
            return new TurretFrame(right, Vec3.Up, forward);
        }

        private static void TestMaskSymmetryAndEdges()
        {
            UnionCoverage coverage = BuildChinTurret();
            CoverageMask mask = coverage.BuildMask(240, 120);
            Check("mask has coverage", mask.HasAny);
            Check("mask coverage fraction is plausible (" + mask.CoverageFraction.ToString("0.###") + ")",
                mask.CoverageFraction > 0.2f && mask.CoverageFraction < 0.4f);

            int mismatches = 0;
            for (int a = 0; a < mask.AzCells; a++)
            {
                for (int e = 0; e < mask.ElCells; e++)
                {
                    if (mask[a, e] != mask[mask.AzCells - 1 - a, e]) mismatches++;
                }
            }

            Check("mask is left/right symmetric (mismatches " + mismatches + ")", mismatches <= mask.AzCells);

            mask.CellOf(0f, 0f, out int azIndex, out int elIndex);
            Check("centre cell is covered", mask[azIndex, elIndex]);
            Check("centre cell is interior, not silhouette", !mask.IsEdge(azIndex, elIndex));

            mask.CellOf(0f, 18f, out int topAz, out int topEl);
            Check("cell at the elevation stop sits on the silhouette", mask[topAz, topEl] && mask.IsEdge(topAz, topEl));

            mask.CellOf(180f, 0f, out int backAz, out int backEl);
            Check("aft cell is empty", !mask[backAz, backEl]);
        }

        private static void TestEnvelopeExtremes()
        {
            UnionCoverage coverage = BuildChinTurret();
            bool ok = coverage.TryGetEnvelopeExtremes(out float min, out float max, out bool full);
            Check("extremes available", ok);
            Check("extremes track the limits (" + min.ToString("0.0") + ".." + max.ToString("0.0") + ")",
                Math.Abs(min - (-60f)) < 1.5f && Math.Abs(max - 20f) < 1.5f);
            Check("chin turret is not full azimuth", !full);
        }

        private static void TestAzimuthSpan()
        {
            CoverageMask full = BuildTankTurret().BuildMask(360, 180);
            Check("full traverse spans 360 deg", Math.Abs(full.AzimuthSpanDegrees() - 360f) < 0.5f);

            CoverageMask chin = BuildChinTurret().BuildMask(360, 180);
            Check("chin turret spans 240 deg (" + chin.AzimuthSpanDegrees().ToString("0.#") + ")",
                Math.Abs(chin.AzimuthSpanDegrees() - 240f) < 1.5f);

            CoverageMask union = BuildUnionScenario().BuildMask(360, 180);
            Check("union spans 255 deg (" + union.AzimuthSpanDegrees().ToString("0.#") + ")",
                Math.Abs(union.AzimuthSpanDegrees() - 255f) < 1.5f);

            CoverageMask empty = new UnionCoverage().BuildMask(90, 45);
            Check("empty coverage has no span", Math.Abs(empty.AzimuthSpanDegrees()) < 0.01f);
        }

        private static void TestDegenerateLimits()
        {
            var limits = new TurretLimits(float.NaN, 40f, -20f);
            Check("NaN yaw falls back to full traverse", limits.FullYaw);
            Check("swapped elevations are normalised", Near(limits.ElevationMin, -20f) && Near(limits.ElevationMax, 40f));

            var fixedForward = new TurretLimits(0f, 0f, 0f);
            var coverage = new UnionCoverage(new TurretSpec("fixed", fixedForward, TurretFrame.Identity));
            Check("fixed mount only covers straight ahead", coverage.ContainsAzEl(0f, 0f) && !coverage.ContainsAzEl(10f, 0f));
            Check("fixed mount still renders", coverage.BuildUnionOutline(4f, 2f).Count > 0);
        }

        private static void TestHudProjection()
        {
            var projector = new HudProjector
            {
                Width = 1920f,
                Height = 1080f,
                TanHalfFov = (float)Math.Tan(30.0 * Math.PI / 180.0),
                Aspect = 16f / 9f,
            };
            projector.SetCameraBasis(Vec3.Right, Vec3.Up, Vec3.Forward);

            Check("projector: forward is the screen centre",
                projector.ProjectSegment(Vec3.Forward, Vec3.Forward, out Vec2 centre, out _)
                && Near(centre.X, 960f, 0.5f) && Near(centre.Y, 540f, 0.5f));

            var right45 = new Vec3(0.7071068f, 0f, 0.7071068f);
            Check("projector: right maps to the right half",
                projector.ProjectSegment(right45, right45, out Vec2 rightPoint, out _) && rightPoint.X > 960f);

            var up45 = new Vec3(0f, 0.7071068f, 0.7071068f);
            Check("projector: up maps above the centre (bottom-left origin)",
                projector.ProjectSegment(up45, up45, out Vec2 upPoint, out _) && upPoint.Y > 540f);

            Check("projector: direction behind the camera is rejected",
                !projector.ProjectSegment(new Vec3(0f, 0f, -1f), new Vec3(0f, 0f, -0.5f), out _, out _));

            Check("projector: crossing segment is clipped, not rejected",
                projector.ProjectSegment(Vec3.Forward, new Vec3(0f, 0f, -1f), out Vec2 clipStart, out Vec2 clipEnd)
                && Near(clipStart.X, 960f, 1f) && Near(clipStart.Y, 540f, 1f)
                && float.IsFinite(clipEnd.X) && float.IsFinite(clipEnd.Y));

            // Rotate the camera 90 degrees to starboard: world +X becomes "forward".
            projector.SetCameraBasis(new Vec3(0f, 0f, -1f), Vec3.Up, Vec3.Right);
            Check("projector: camera basis rotation is honoured",
                projector.ProjectSegment(Vec3.Right, Vec3.Right, out Vec2 rotated, out _)
                && Near(rotated.X, 960f, 1f) && Near(rotated.Y, 540f, 1f));

            // A direction just outside the frustum is clamped instead of exploding.
            projector.SetCameraBasis(Vec3.Right, Vec3.Up, Vec3.Forward);
            projector.ProjectSegment(new Vec3(0.9999f, 0f, 0.01f), new Vec3(0.9999f, 0f, 0.01f), out Vec2 edge, out _);
            Check("projector: far off-axis points stay finite and clamped",
                float.IsFinite(edge.X) && edge.X >= -12f * 1920f && edge.X <= 13f * 1920f);

            // Matches the plugin's startup self-test segment (starts at the zero vector).
            Check("projector: zero-start segment projects",
                projector.ProjectSegment(Vec3.Zero, new Vec3(0.1f, 0.1f, 1f), out Vec2 z0, out Vec2 z1)
                && float.IsFinite(z0.X) && float.IsFinite(z1.Y));
        }

        private static void TestFiringCones()
        {
            var wideLimits = new TurretLimits(180f, -10f, 80f);

            // Inclusive cone: only ±20 degrees around the nose may be used.
            var inclusive = new UnionCoverage(new TurretSpec("mg", wideLimits, TurretFrame.Identity,
                new[] { new FiringConeSpec(Vec3.Forward, 20f, false) }));
            Check("inclusive cone: on axis allowed", inclusive.ContainsAzEl(0f, 10f));
            Check("inclusive cone: 10 deg off allowed", inclusive.ContainsAzEl(10f, 0f));
            Check("inclusive cone: 30 deg off blocked", !inclusive.ContainsAzEl(30f, 0f));
            Check("inclusive cone: 90 deg off blocked", !inclusive.ContainsAzEl(90f, 0f));
            Check("inclusive cone: elevation still limited by the mount", !inclusive.ContainsAzEl(0f, 85f));

            // Exclusion cone: the nose cone is a keep-out zone.
            var exclusive = new UnionCoverage(new TurretSpec("mg", wideLimits, TurretFrame.Identity,
                new[] { new FiringConeSpec(Vec3.Forward, 20f, true) }));
            Check("exclusion cone: centre blocked", !exclusive.ContainsAzEl(0f, 0f));
            Check("exclusion cone: side allowed", exclusive.ContainsAzEl(90f, 0f));
            Check("exclusion cone: just outside allowed", exclusive.ContainsAzEl(25f, 0f));
            Check("exclusion cone: still inside the mount envelope", exclusive.ContainsAzEl(0f, 10f) == false);

            // A cone pointing sideways removes a different part of the envelope.
            var sideways = new UnionCoverage(new TurretSpec("mg", wideLimits, TurretFrame.Identity,
                new[] { new FiringConeSpec(Vec3.Right, 30f, true) }));
            Check("sideways cone: starboard blocked", !sideways.ContainsAzEl(90f, 0f));
            Check("sideways cone: nose allowed", sideways.ContainsAzEl(0f, 0f));

            // Cones shrink the rasterised area but keep it non-empty.
            CoverageMask open = new UnionCoverage(new TurretSpec("mg", wideLimits, TurretFrame.Identity)).BuildMask(180, 90);
            CoverageMask limited = inclusive.BuildMask(180, 90);
            Check("cone: mask shrinks (" + limited.CoverageFraction.ToString("0.###") + " < "
                  + open.CoverageFraction.ToString("0.###") + ")", limited.CoverageFraction < open.CoverageFraction * 0.5f);
            Check("cone: mask still has coverage", limited.HasAny);

            // Every outline point must satisfy the turret's own constraints, including the cone.
            foreach (Polyline polyline in inclusive.BuildUnionOutline(1f, 1f))
            {
                foreach (Vec3 point in polyline.Points)
                {
                    Check("cone: outline point obeys the cone (" + point + ")", FiringConeSpec.AngleDegrees(point, Vec3.Forward) <= 20.6f);
                }
            }

            // The cone boundary itself is part of the outline.
            bool hasBoundaryPoint = false;
            foreach (Polyline polyline in inclusive.BuildTurretOutline(0, 1f, 1f))
            {
                foreach (Vec3 point in polyline.Points)
                {
                    if (Math.Abs(FiringConeSpec.AngleDegrees(point, Vec3.Forward) - 20f) < 0.6f) hasBoundaryPoint = true;
                }
            }

            Check("cone: boundary arc is drawn", hasBoundaryPoint);

            // A trivial cone changes nothing.
            var trivial = new UnionCoverage(new TurretSpec("mg", wideLimits, TurretFrame.Identity,
                new[] { new FiringConeSpec(Vec3.Forward, 179.99f, false) }));
            Check("cone: full-sphere inclusion is ignored", trivial.ContainsAzEl(120f, 40f));
        }

        /// <summary>
        /// Mod turrets can mount the elevation pivot with a rest rotation, so the zero-elevation
        /// barrel direction is not the turret parent's forward. The Aryx swivel gun pod: parent
        /// forward = hull down, parent up = hull forward, zero-elevation barrel = hull forward.
        /// </summary>
        private static void TestRotatedElevationBaseline()
        {
            var frame = new TurretFrame(Vec3.Right, Vec3.Forward, new Vec3(0f, -1f, 0f), Vec3.Forward);
            var coverage = new UnionCoverage(new TurretSpec(
                "swivel gunpod",
                new TurretLimits(90f, -45f, 0f),
                frame));

            Check("baseline frame: hull forward is covered", coverage.ContainsHullDirection(new Vec3(0f, 0f, 1f)));
            Check("baseline frame: forward-down 40 is covered", coverage.ContainsHullDirection(new Vec3(0f, -0.6428f, 0.766f)));
            Check("baseline frame: forward-down 60 is outside", !coverage.ContainsHullDirection(new Vec3(0f, -0.866f, 0.5f)));
            Check("baseline frame: forward-up 20 is outside", !coverage.ContainsHullDirection(new Vec3(0f, 0.342f, 0.94f)));

            // Yaw 90 at depression 45 points right-forward level (0.707, 0, 0.707) in hull space.
            Vec3 rightForward = frame.Direction(90f, -45f);
            Check("baseline frame: yaw 90 el -45 direction", Near(rightForward.X, 0.7071f, 1e-3f)
                                                              && Near(rightForward.Y, 0f, 1e-3f)
                                                              && Near(rightForward.Z, 0.7071f, 1e-3f));
            Check("baseline frame: right-forward is covered", coverage.ContainsHullDirection(rightForward));
            Check("baseline frame: right 90 at 45 depression is outside",
                !coverage.ContainsHullDirection(new Vec3(0.7071f, -0.7071f, 0f)));

            foreach (float yaw in new[] { -90f, -45f, 0f, 30f, 90f })
            {
                foreach (float el in new[] { -45f, -20f })
                {
                    Vec3 direction = frame.Direction(yaw, el);
                    frame.ToAngles(direction, out float yaw2, out float el2);
                    Check("baseline round trip yaw " + yaw + " el " + el, Near(yaw2, yaw, 0.05f) && Near(el2, el, 0.05f));
                }
            }

            // Zero elevation is the yaw axis for this turret, so yaw is indeterminate there.
            frame.ToAngles(frame.Direction(0f, 0f), out float zeroYaw, out float zeroElevation);
            Check("baseline: zero elevation direction has elevation 0", Near(zeroElevation, 0f, 0.05f));
            Check("baseline: zero elevation direction is the hull forward",
                Near(frame.Direction(0f, 0f).Z, 1f, 1e-3f));

            // Default frames keep the old behaviour (baseline = forward).
            var plain = new TurretFrame(Vec3.Right, Vec3.Up, Vec3.Forward);
            var plainCoverage = new UnionCoverage(new TurretSpec("plain", new TurretLimits(45f, -10f, 30f), plain));
            Check("plain frame: forward covered", plainCoverage.ContainsHullDirection(new Vec3(0f, 0f, 1f)));
            Check("plain frame: down 40 outside", !plainCoverage.ContainsHullDirection(new Vec3(0f, -0.6428f, 0.766f)));
        }

        private static void TestInnerOutline()
        {
            UnionCoverage coverage = BuildUnionScenario();
            List<Polyline> inner = coverage.BuildUnionInnerOutline(1f, 1f, 0.45f);
            Check("inner outline exists", inner.Count > 0);

            bool allInside = true;
            int points = 0;
            foreach (Polyline line in inner)
            {
                Check("inner outline run is drawable", line.Points.Count >= 2);
                foreach (Vec3 point in line.Points)
                {
                    points++;
                    if (!coverage.ContainsHullDirection(point, -0.02f)) allInside = false;
                    if (Math.Abs(point.Length - 1f) > 1e-3f) allInside = false;
                }
            }

            Check("inner outline lies strictly inside the envelope (" + points + " points)", allInside);

            // The inset must be close to the outer edge: 0.45 degrees, well under 2 degrees.
            List<Polyline> outer = coverage.BuildUnionOutline(1f, 1f);
            float maxDistance = 0f;
            foreach (Polyline line in inner)
            {
                foreach (Vec3 point in line.Points)
                {
                    float nearest = float.MaxValue;
                    foreach (Polyline boundary in outer)
                    {
                        foreach (Vec3 candidate in boundary.Points)
                        {
                            float angle = FiringConeSpec.AngleDegrees(point, candidate);
                            if (angle < nearest) nearest = angle;
                        }
                    }

                    if (nearest > maxDistance) maxDistance = nearest;
                }
            }

            Check("inner outline hugs the outer edge (" + maxDistance.ToString("0.##") + " deg)",
                maxDistance > 0.1f && maxDistance < 1.6f);

            // A keep-out hole also gets a (thin) inner edge on the covered side.
            var holed = new UnionCoverage(new TurretSpec("mg", new TurretLimits(180f, -40f, 70f), TurretFrame.Identity,
                new[] { new FiringConeSpec(Vec3.Forward, 25f, true) }));
            List<Polyline> holedInner = holed.BuildUnionInnerOutline(1f, 1.5f, 0.45f);
            Check("hole boundary produces an inner edge", holedInner.Count > 0);
            bool holeInside = true;
            foreach (Polyline line in holedInner)
            {
                foreach (Vec3 point in line.Points)
                {
                    if (!holed.ContainsHullDirection(point, -0.02f)) holeInside = false;
                }
            }

            Check("hole inner edge stays in the covered area", holeInside);
        }

        // ------------------------------------------------------------------ output

        private static void RenderAscii(string title, UnionCoverage coverage, int width, int height)
        {
            Console.WriteLine();
            Console.WriteLine("== " + title);
            Console.WriteLine("   az -180 ...................................................... +180");

            var sb = new StringBuilder(width + 8);
            for (int y = 0; y < height; y++)
            {
                float el = 90f - (y + 0.5f) * 180f / height;
                sb.Clear();
                sb.Append(el >= 0 ? "+" : "-");
                sb.Append(Math.Abs(el).ToString("00", CultureInfo.InvariantCulture));
                sb.Append(' ');
                for (int x = 0; x < width; x++)
                {
                    float az = -180f + (x + 0.5f) * 360f / width;
                    sb.Append(coverage.ContainsAzEl(az, el) ? '#' : '.');
                }

                Console.WriteLine(sb.ToString());
            }
        }

        private static void WriteMaskPgm(string path, UnionCoverage coverage, int width, int height)
        {
            var pixels = new byte[width * height];
            for (int y = 0; y < height; y++)
            {
                float el = 90f - (y + 0.5f) * 180f / height;
                for (int x = 0; x < width; x++)
                {
                    float az = -180f + (x + 0.5f) * 360f / width;
                    pixels[y * width + x] = (byte)(coverage.ContainsAzEl(az, el) ? 255 : 0);
                }
            }

            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            byte[] header = Encoding.ASCII.GetBytes("P5\n" + width + " " + height + "\n255\n");
            stream.Write(header, 0, header.Length);
            stream.Write(pixels, 0, pixels.Length);
            Console.WriteLine("wrote " + path);
        }

        private static void WriteDomeCsv(string path, UnionCoverage coverage)
        {
            using var writer = new StreamWriter(path, false, Encoding.ASCII);
            writer.WriteLine("# role;x;y;z unit directions, blank line separates polylines");

            var groups = new (string Role, List<Polyline> Lines)[]
            {
                ("union", coverage.BuildUnionOutline(1f, 1f)),
                ("inner", coverage.BuildUnionInnerOutline(1f, 1f, 0.45f)),
            };

            int total = 0;
            foreach ((string role, List<Polyline> lines) in groups)
            {
                foreach (Polyline polyline in lines)
                {
                    foreach (Vec3 point in polyline.Points)
                    {
                        writer.WriteLine(role + ";"
                                         + point.X.ToString("0.####", CultureInfo.InvariantCulture) + ";"
                                         + point.Y.ToString("0.####", CultureInfo.InvariantCulture) + ";"
                                         + point.Z.ToString("0.####", CultureInfo.InvariantCulture));
                    }

                    writer.WriteLine();
                    total++;
                }
            }

            Console.WriteLine("wrote " + path + " (" + total + " polylines)");
        }

        // ------------------------------------------------------------------ harness

        private static int CountPoints(List<Polyline> lines)
        {
            int count = 0;
            foreach (Polyline line in lines) count += line.Points.Count;
            return count;
        }

        private static bool Near(float a, float b, float epsilon = 1e-3f)
        {
            return Math.Abs(a - b) <= epsilon;
        }

        private static void Check(string name, bool condition)
        {
            if (condition)
            {
                _passed++;
                return;
            }

            _failed++;
            Failures.Add(name);
            Console.WriteLine("FAIL: " + name);
        }
    }
}
