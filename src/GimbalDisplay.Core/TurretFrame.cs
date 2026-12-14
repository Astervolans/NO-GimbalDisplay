using System;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// Orientation of a turret's yaw-0 frame expressed in hull (vehicle body) space.
    ///
    /// The game rotates a turret by writing its local Y euler angle (yaw) and rotates a
    /// child pivot by its local X euler angle (elevation). Normally the elevation pivot's
    /// forward at zero elevation is the parent transform's forward axis, and the yaw-0
    /// direction is that same axis. Some mod turrets (e.g. the Aryx swivel gun pod) mount
    /// the elevation pivot with a rest rotation, so its zero-elevation forward is a
    /// different axis (the parent's up). <see cref="Baseline"/> keeps the actual zero-elevation
    /// direction so the envelope math stays correct for those turrets.
    ///
    /// <see cref="Right"/>/<see cref="Up"/>/<see cref="Forward"/> are the yaw-0 basis vectors;
    /// <see cref="Baseline"/> is the zero-elevation direction in those basis coordinates
    /// (default (0,0,1) = Forward). Elevation rotates the baseline around <see cref="Right"/>
    /// and yaw rotates the result around <see cref="Up"/>.
    /// </summary>
    public readonly struct TurretFrame
    {
        public readonly Vec3 Right;
        public readonly Vec3 Up;
        public readonly Vec3 Forward;

        /// <summary>Zero-elevation direction in (Right, Up, Forward) coordinates.</summary>
        public readonly Vec3 Baseline;

        public TurretFrame(Vec3 right, Vec3 up, Vec3 forward)
        {
            Right = right.Normalized;
            Up = up.Normalized;
            Forward = forward.Normalized;
            Baseline = Vec3.Forward;
        }

        /// <summary>
        /// Builds a frame whose zero-elevation barrel direction is <paramref name="baselineHull"/>
        /// (in hull space) instead of <paramref name="forward"/>.
        /// </summary>
        public TurretFrame(Vec3 right, Vec3 up, Vec3 forward, Vec3 baselineHull)
            : this(right, up, forward)
        {
            Vec3 baseline = baselineHull.Normalized;
            if (baseline.SqrLength < 1e-6f)
            {
                Baseline = Vec3.Forward;
                return;
            }

            Baseline = new Vec3(Vec3.Dot(baseline, Right), Vec3.Dot(baseline, Up), Vec3.Dot(baseline, Forward));
        }

        public static readonly TurretFrame Identity = new TurretFrame(Vec3.Right, Vec3.Up, Vec3.Forward);

        /// <summary>
        /// Unit direction in hull space for a yaw (right positive) / elevation
        /// (up positive) pair expressed in the turret frame.
        /// </summary>
        public Vec3 Direction(float yawDegrees, float elevationDegrees)
        {
            double yaw = yawDegrees * Math.PI / 180.0;
            double elevation = elevationDegrees * Math.PI / 180.0;
            float cosEl = (float)Math.Cos(elevation);
            float sinEl = (float)Math.Sin(elevation);
            float cosYaw = (float)Math.Cos(yaw);
            float sinYaw = (float)Math.Sin(yaw);

            // Elevation rotates the zero-elevation baseline around Right; yaw then rotates
            // the result around Up.
            float bx = Baseline.X;
            float by = Baseline.Y;
            float bz = Baseline.Z;

            float vy = by * cosEl + bz * sinEl;
            float vz = -by * sinEl + bz * cosEl;
            float vx = bx;

            float x = vx * cosYaw + vz * sinYaw;
            float z = -vx * sinYaw + vz * cosYaw;

            return Right * x + Up * vy + Forward * z;
        }

        /// <summary>Projects a hull-space direction into this frame's yaw / elevation.</summary>
        public void ToAngles(Vec3 hullDirection, out float yawDegrees, out float elevationDegrees)
        {
            Vec3 d = hullDirection.Normalized;
            float x = Vec3.Dot(d, Right);
            float y = Vec3.Dot(d, Up);
            float z = Vec3.Dot(d, Forward);

            float bx = Baseline.X;
            float by = Baseline.Y;
            float bz = Baseline.Z;

            // d = R_y(yaw) * R_x(-elevation) * Baseline. The elevation rotation keeps the
            // Right component (bx) and rotates the (Up, Forward) pair; the yaw rotation
            // keeps Up and rotates the (Right, Forward) pair.
            float rhoSquared = x * x + z * z;
            float vzSquared = rhoSquared - bx * bx;
            float vz = vzSquared > 0f ? (float)Math.Sqrt(vzSquared) : 0f;

            float sinEl = y * bz - vz * by;
            float cosEl = y * by + vz * bz;
            elevationDegrees = (float)(Math.Atan2(sinEl, cosEl) * 180.0 / Math.PI);

            if (rhoSquared > 1e-9f)
            {
                float sinYaw = vz * x - bx * z;
                float cosYaw = x * bx + z * vz;
                yawDegrees = (float)(Math.Atan2(sinYaw, cosYaw) * 180.0 / Math.PI);
            }
            else
            {
                yawDegrees = 0f;
            }
        }

        /// <summary>
        /// Returns the largest deviation (in degrees) of the basis from an orthonormal
        /// right handed frame; used for diagnostics only.
        /// </summary>
        public float OrthonormalityErrorDegrees()
        {
            float error = 0f;
            error = Math.Max(error, Math.Abs(Vec3.Dot(Right, Up)) * 90f);
            error = Math.Max(error, Math.Abs(Vec3.Dot(Right, Forward)) * 90f);
            error = Math.Max(error, Math.Abs(Vec3.Dot(Up, Forward)) * 90f);
            error = Math.Max(error, Math.Abs(Right.Length - 1f) * 90f);
            error = Math.Max(error, Math.Abs(Up.Length - 1f) * 90f);
            error = Math.Max(error, Math.Abs(Forward.Length - 1f) * 90f);
            error = Math.Max(error, Math.Abs(Baseline.Length - 1f) * 90f);
            return error;
        }

        /// <summary>True when the basis is (close enough to) a proper rotation.</summary>
        public bool IsOrthonormal(float toleranceDegrees = 2f)
        {
            return OrthonormalityErrorDegrees() <= toleranceDegrees
                   && Vec3.Dot(Vec3.Cross(Right, Up), Forward) > 0f;
        }
    }
}
