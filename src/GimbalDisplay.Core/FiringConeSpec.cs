using System;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// One entry of <c>Turret.firingCones</c>, converted to hull space.
    ///
    /// The game clamps every aim vector with <c>FiringConeChecker.VectorWithinFiringCones</c>:
    /// an inclusive cone only allows aim within <see cref="HalfAngleDegrees"/> of its axis, an
    /// exclusive cone forbids that same region (used to keep guns from shooting into the hull).
    /// </summary>
    public readonly struct FiringConeSpec
    {
        public readonly Vec3 Axis;
        public readonly float HalfAngleDegrees;
        public readonly bool Exclusion;

        public FiringConeSpec(Vec3 axis, float halfAngleDegrees, bool exclusion)
        {
            Axis = axis.Normalized;
            HalfAngleDegrees = TurretLimits.Clamp(halfAngleDegrees, 0f, 180f);
            Exclusion = exclusion;
        }

        /// <summary>True when this cone does not remove anything (full-sphere inclusion or empty exclusion).</summary>
        public bool IsTrivial
        {
            get
            {
                if (Exclusion) return HalfAngleDegrees <= 0.05f;
                return HalfAngleDegrees >= 179.95f;
            }
        }

        /// <summary>
        /// Tests whether a hull-space direction is permitted by this cone.
        /// A positive margin widens the allowed region for both cone kinds.
        /// </summary>
        public bool Allows(Vec3 hullDirection, float marginDegrees = 0f)
        {
            if (IsTrivial) return true;

            float angle = AngleDegrees(hullDirection, Axis);
            if (!Exclusion)
            {
                return angle <= HalfAngleDegrees + marginDegrees;
            }

            return angle >= HalfAngleDegrees - marginDegrees;
        }

        public static float AngleDegrees(Vec3 a, Vec3 b)
        {
            float dot = Vec3.Dot(a.Normalized, b.Normalized);
            if (dot > 1f) dot = 1f;
            else if (dot < -1f) dot = -1f;

            return (float)(Math.Acos(dot) * 180.0 / Math.PI);
        }

        public override string ToString()
        {
            return (Exclusion ? "exclude " : "limit ") + HalfAngleDegrees.ToString("0.#") + " deg @" + Axis;
        }
    }
}
