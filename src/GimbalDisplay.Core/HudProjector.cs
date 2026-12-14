using System;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// Projects world-space *directions* (not points) onto the screen, i.e. the "at infinity"
    /// HUD projection used by the coverage display. Unity-free so it can be unit tested.
    ///
    /// A direction only depends on the camera orientation, so the camera position is irrelevant:
    /// the envelope stays glued to the sky/HUD instead of moving with the vehicle.
    /// </summary>
    public sealed class HudProjector
    {
        public float TanHalfFov = 1f;
        public float Aspect = 1.7777778f;
        public float Width = 1920f;
        public float Height = 1080f;
        public float NearClip = 0.05f;
        public float NdcLimit = 12f;

        private Vec3 _right = Vec3.Right;
        private Vec3 _up = Vec3.Up;
        private Vec3 _forward = Vec3.Forward;

        /// <summary>Camera basis expressed in world space (from its rotation only).</summary>
        public void SetCameraBasis(Vec3 right, Vec3 up, Vec3 forward)
        {
            _right = right.Normalized;
            _up = up.Normalized;
            _forward = forward.Normalized;
        }

        public Vec3 ToCameraSpace(Vec3 worldDirection)
        {
            return new Vec3(
                Vec3.Dot(worldDirection, _right),
                Vec3.Dot(worldDirection, _up),
                Vec3.Dot(worldDirection, _forward));
        }

        /// <summary>
        /// Projects one segment. Returns false when the whole segment is behind the camera plane;
        /// otherwise the segment is clipped so both endpoints are in front.
        /// </summary>
        public bool ProjectSegment(Vec3 worldStart, Vec3 worldEnd, out Vec2 screenStart, out Vec2 screenEnd)
        {
            Vec3 start = ToCameraSpace(worldStart);
            Vec3 end = ToCameraSpace(worldEnd);
            screenStart = Vec2.Zero;
            screenEnd = Vec2.Zero;

            if (!ClipToFront(ref start, ref end)) return false;

            screenStart = ProjectCameraSpace(start);
            screenEnd = ProjectCameraSpace(end);
            return true;
        }

        /// <summary>Projects a single camera-space direction; the caller must ensure z &gt; 0.</summary>
        public Vec2 ProjectCameraSpace(Vec3 cameraDirection)
        {
            float z = Math.Max(cameraDirection.Z, 1e-4f);
            float inverseZ = 1f / z;

            float ndcX = cameraDirection.X * inverseZ / Math.Max(TanHalfFov * Aspect, 1e-4f);
            float ndcY = cameraDirection.Y * inverseZ / Math.Max(TanHalfFov, 1e-4f);

            ndcX = Clamp(ndcX, -NdcLimit, NdcLimit);
            ndcY = Clamp(ndcY, -NdcLimit, NdcLimit);

            // Screen space with the origin at the bottom-left, matching a stretched UGUI rect
            // with pivot (0,0).
            return new Vec2((ndcX * 0.5f + 0.5f) * Width, (ndcY * 0.5f + 0.5f) * Height);
        }

        private bool ClipToFront(ref Vec3 a, ref Vec3 b)
        {
            bool aInFront = a.Z > NearClip;
            bool bInFront = b.Z > NearClip;

            if (!aInFront && !bInFront) return false;
            if (aInFront && bInFront) return true;

            if (aInFront)
            {
                float t = (NearClip - a.Z) / (b.Z - a.Z);
                b = a + (b - a) * t;
            }
            else
            {
                float t = (NearClip - b.Z) / (a.Z - b.Z);
                a = b + (a - b) * t;
            }

            return true;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
