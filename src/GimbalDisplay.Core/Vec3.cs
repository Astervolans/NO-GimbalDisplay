using System;
using System.Globalization;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// Unity-free 3D vector used by the coverage math so that the geometry can be
    /// unit tested outside of the game. The plugin converts to UnityEngine.Vector3
    /// at the rendering boundary.
    /// </summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);
        public static readonly Vec3 Right = new Vec3(1f, 0f, 0f);
        public static readonly Vec3 Up = new Vec3(0f, 1f, 0f);
        public static readonly Vec3 Forward = new Vec3(0f, 0f, 1f);

        public float Length
        {
            get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); }
        }

        public float SqrLength
        {
            get { return X * X + Y * Y + Z * Z; }
        }

        public bool IsFinite
        {
            get
            {
                return !(float.IsNaN(X) || float.IsNaN(Y) || float.IsNaN(Z)
                         || float.IsInfinity(X) || float.IsInfinity(Y) || float.IsInfinity(Z));
            }
        }

        public Vec3 Normalized
        {
            get
            {
                float length = Length;
                return length > 1e-6f ? new Vec3(X / length, Y / length, Z / length) : Zero;
            }
        }

        public static float Dot(Vec3 a, Vec3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static Vec3 operator +(Vec3 a, Vec3 b)
        {
            return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static Vec3 operator -(Vec3 a, Vec3 b)
        {
            return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static Vec3 operator -(Vec3 a)
        {
            return new Vec3(-a.X, -a.Y, -a.Z);
        }

        public static Vec3 operator *(Vec3 a, float scale)
        {
            return new Vec3(a.X * scale, a.Y * scale, a.Z * scale);
        }

        public static Vec3 operator *(float scale, Vec3 a)
        {
            return new Vec3(a.X * scale, a.Y * scale, a.Z * scale);
        }

        public static Vec3 operator /(Vec3 a, float scale)
        {
            return Math.Abs(scale) < 1e-9f ? Zero : new Vec3(a.X / scale, a.Y / scale, a.Z / scale);
        }

        public bool Equals(Vec3 other)
        {
            return X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        }

        public override bool Equals(object obj)
        {
            return obj is Vec3 other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Z.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", X, Y, Z);
        }
    }
}
