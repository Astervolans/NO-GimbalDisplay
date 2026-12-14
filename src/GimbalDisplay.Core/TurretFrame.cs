using System;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// Orientation of a turret's yaw-0 frame expressed in hull (vehicle body) space.
    ///
    /// The game rotates a turret by writing its local Y euler angle (yaw) and rotates a
    /// child pivot by its local X euler angle (elevation), so the "zero" direction of a
    /// turret is the parent transform's forward axis. We capture that parent frame in
    /// the hull frame as three orthonormal basis vectors, which keeps the math valid for
    /// turrets that are mounted at an angle (side sponsons, tail guns, ...).
    /// </summary>
    public readonly struct TurretFrame
    {
        public readonly Vec3 Right;
        public readonly Vec3 Up;
        public readonly Vec3 Forward;

        public TurretFrame(Vec3 right, Vec3 up, Vec3 forward)
        {
            Right = right.Normalized;
            Up = up.Normalized;
            Forward = forward.Normalized;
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

            return Forward * (cosYaw * cosEl) + Right * (sinYaw * cosEl) + Up * sinEl;
        }

        /// <summary>Projects a hull-space direction into this frame's yaw / elevation.</summary>
        public void ToAngles(Vec3 hullDirection, out float yawDegrees, out float elevationDegrees)
        {
            Vec3 d = hullDirection.Normalized;
            float x = Vec3.Dot(d, Right);
            float y = Vec3.Dot(d, Up);
            float z = Vec3.Dot(d, Forward);

            if (y > 1f) y = 1f;
            else if (y < -1f) y = -1f;

            elevationDegrees = (float)(Math.Asin(y) * 180.0 / Math.PI);
            yawDegrees = (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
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
