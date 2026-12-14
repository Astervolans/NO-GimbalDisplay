using System;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// Mechanical gimbal limits of a single turret, expressed in the turret's own
    /// yaw-0 frame.
    ///
    /// Nuclear Option stores the traverse limit as a symmetric half range
    /// (<c>Turret.traverseRange</c>, degrees: 360 means "no traverse limit") and the
    /// elevation limits as up-positive angles (<c>Turret.minElevation</c> may be
    /// negative for gun depression, <c>Turret.maxElevation</c> positive for elevation).
    /// </summary>
    public readonly struct TurretLimits
    {
        public const float FullYawDegrees = 180f;
        public const float MaxElevationDegrees = 90f;

        /// <summary>Half range of traverse in degrees, 0..180. 180 == unlimited.</summary>
        public readonly float YawHalfRange;

        /// <summary>Lowest elevation in degrees, up-positive (negative == depression).</summary>
        public readonly float ElevationMin;

        /// <summary>Highest elevation in degrees, up-positive.</summary>
        public readonly float ElevationMax;

        public TurretLimits(float yawHalfRangeDegrees, float elevationMinDegrees, float elevationMaxDegrees)
        {
            float yaw = Clamp(yawHalfRangeDegrees, 0f, FullYawDegrees);
            float low = Clamp(elevationMinDegrees, -MaxElevationDegrees, MaxElevationDegrees);
            float high = Clamp(elevationMaxDegrees, -MaxElevationDegrees, MaxElevationDegrees);

            if (float.IsNaN(yaw)) yaw = FullYawDegrees;
            if (float.IsNaN(low)) low = 0f;
            if (float.IsNaN(high)) high = 0f;
            if (low > high)
            {
                float swap = low;
                low = high;
                high = swap;
            }

            YawHalfRange = yaw;
            ElevationMin = low;
            ElevationMax = high;
        }

        /// <summary>True when the mount can rotate all the way around (no traverse stop).</summary>
        public bool FullYaw
        {
            get { return YawHalfRange >= FullYawDegrees - 1e-3f; }
        }

        public float ElevationSpan
        {
            get { return ElevationMax - ElevationMin; }
        }

        public static TurretLimits FixedForward(float halfRangeDegrees = 0.5f)
        {
            return new TurretLimits(halfRangeDegrees, 0f, 0f);
        }

        /// <summary>
        /// Tests a direction given as yaw/pitch in the turret frame.
        /// <paramref name="marginDegrees"/> inflates the limits (negative shrinks them).
        /// </summary>
        public bool Contains(float yawDegrees, float elevationDegrees, float marginDegrees = 0f)
        {
            if (!FullYaw)
            {
                float yawLimit = YawHalfRange + marginDegrees;
                if (yawLimit < FullYawDegrees)
                {
                    float yaw = NormalizeDegrees(yawDegrees);
                    if (Math.Abs(yaw) > yawLimit) return false;
                }
            }

            if (elevationDegrees < ElevationMin - marginDegrees) return false;
            if (elevationDegrees > ElevationMax + marginDegrees) return false;
            return true;
        }

        /// <summary>Wraps an angle into (-180, 180].</summary>
        public static float NormalizeDegrees(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees)) return 0f;
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            else if (degrees <= -180f) degrees += 360f;
            return degrees;
        }

        public static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static TurretLimits Lerp(TurretLimits from, TurretLimits to, float t)
        {
            t = Clamp(t, 0f, 1f);
            return new TurretLimits(
                from.YawHalfRange + (to.YawHalfRange - from.YawHalfRange) * t,
                from.ElevationMin + (to.ElevationMin - from.ElevationMin) * t,
                from.ElevationMax + (to.ElevationMax - from.ElevationMax) * t);
        }

        public override string ToString()
        {
            string yaw = FullYaw ? "+/-180" : "+/-" + YawHalfRange.ToString("0.#");
            return yaw + " az, " + ElevationMin.ToString("0.#") + ".." + ElevationMax.ToString("0.#") + " el";
        }
    }
}
