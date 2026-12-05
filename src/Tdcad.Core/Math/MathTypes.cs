using System.Globalization;

namespace Tdcad.Core.Math;

public readonly struct Vec2 : IEquatable<Vec2>
{
    public double X { get; }
    public double Y { get; }

    public static readonly Vec2 Zero = new(0, 0);
    public static readonly Vec2 One = new(1, 1);

    public Vec2(double x, double y)
    {
        X = x;
        Y = y;
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);

    public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
    public override bool Equals(object? obj) => obj is Vec2 v && Equals(v);
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X:0.###}, {Y:0.###})";
}

public readonly struct Vec3 : IEquatable<Vec3>
{
    public double X { get; }
    public double Y { get; }
    public double Z { get; }

    public static readonly Vec3 Zero = new(0, 0, 0);
    public static readonly Vec3 One = new(1, 1, 1);
    public static readonly Vec3 UnitX = new(1, 0, 0);
    public static readonly Vec3 UnitY = new(0, 1, 0);
    public static readonly Vec3 UnitZ = new(0, 0, 1);

    public Vec3(double x, double y, double z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public double LengthSquared => X * X + Y * Y + Z * Z;
    public double Length => System.Math.Sqrt(LengthSquared);

    public Vec3 Normalized()
    {
        double len = Length;
        return len > 1e-12 ? new Vec3(X / len, Y / len, Z / len) : Zero;
    }

    public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    public static Vec3 Cross(Vec3 a, Vec3 b) => new(
        a.Y * b.Z - a.Z * b.Y,
        a.Z * b.X - a.X * b.Z,
        a.X * b.Y - a.Y * b.X);

    public static Vec3 Min(Vec3 a, Vec3 b) => new(
        System.Math.Min(a.X, b.X),
        System.Math.Min(a.Y, b.Y),
        System.Math.Min(a.Z, b.Z));

    public static Vec3 Max(Vec3 a, Vec3 b) => new(
        System.Math.Max(a.X, b.X),
        System.Math.Max(a.Y, b.Y),
        System.Math.Max(a.Z, b.Z));

    public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;

    public static double Distance(Vec3 a, Vec3 b) => (a - b).Length;

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator *(double s, Vec3 a) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator *(Vec3 a, Vec3 b) => new(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
    public static Vec3 operator /(Vec3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);

    public bool Equals(Vec3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
    public override bool Equals(object? obj) => obj is Vec3 v && Equals(v);
    public override int GetHashCode() => HashCode.Combine(X, Y, Z);
    public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
}

public readonly struct Color4 : IEquatable<Color4>
{
    public float R { get; }
    public float G { get; }
    public float B { get; }
    public float A { get; }

    public Color4(float r, float g, float b, float a = 1f)
    {
        R = System.Math.Clamp(r, 0f, 1f);
        G = System.Math.Clamp(g, 0f, 1f);
        B = System.Math.Clamp(b, 0f, 1f);
        A = System.Math.Clamp(a, 0f, 1f);
    }

    public static bool TryParseHex(string text, out Color4 color)
    {
        color = new Color4(0.7f, 0.75f, 0.8f, 1f);
        if (string.IsNullOrWhiteSpace(text)) return false;
        string s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 6 &&
            byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            color = new Color4(r / 255f, g / 255f, b / 255f, 1f);
            return true;
        }
        if (s.Length == 8 &&
            byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r) &&
            byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g) &&
            byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b) &&
            byte.TryParse(s[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte a))
        {
            color = new Color4(r / 255f, g / 255f, b / 255f, a / 255f);
            return true;
        }
        return false;
    }

    public string ToHexRgb()
    {
        byte r = (byte)System.Math.Round(R * 255f);
        byte g = (byte)System.Math.Round(G * 255f);
        byte b = (byte)System.Math.Round(B * 255f);
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    public Color4 WithAlpha(float alpha) => new(R, G, B, alpha);

    public bool Equals(Color4 other) => R.Equals(other.R) && G.Equals(other.G) && B.Equals(other.B) && A.Equals(other.A);
    public override bool Equals(object? obj) => obj is Color4 c && Equals(c);
    public override int GetHashCode() => HashCode.Combine(R, G, B, A);
}

/// <summary>
/// Right-handed 4x4 matrix stored in row-major order M[row, col] using column-vector multiplication (v' = M * v).
/// </summary>
public readonly struct Mat4
{
    public readonly double M00, M01, M02, M03;
    public readonly double M10, M11, M12, M13;
    public readonly double M20, M21, M22, M23;
    public readonly double M30, M31, M32, M33;

    public static readonly Mat4 Identity = new(
        1, 0, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        0, 0, 0, 1);

    public Mat4(
        double m00, double m01, double m02, double m03,
        double m10, double m11, double m12, double m13,
        double m20, double m21, double m22, double m23,
        double m30, double m31, double m32, double m33)
    {
        M00 = m00; M01 = m01; M02 = m02; M03 = m03;
        M10 = m10; M11 = m11; M12 = m12; M13 = m13;
        M20 = m20; M21 = m21; M22 = m22; M23 = m23;
        M30 = m30; M31 = m31; M32 = m32; M33 = m33;
    }

    public static Mat4 Translation(Vec3 t) => new(
        1, 0, 0, t.X,
        0, 1, 0, t.Y,
        0, 0, 1, t.Z,
        0, 0, 0, 1);

    public static Mat4 Scale(Vec3 s) => new(
        s.X, 0, 0, 0,
        0, s.Y, 0, 0,
        0, 0, s.Z, 0,
        0, 0, 0, 1);

    public static Mat4 RotationX(double deg)
    {
        double r = deg * System.Math.PI / 180.0;
        double c = System.Math.Cos(r), s = System.Math.Sin(r);
        return new(
            1, 0, 0, 0,
            0, c, -s, 0,
            0, s, c, 0,
            0, 0, 0, 1);
    }

    public static Mat4 RotationY(double deg)
    {
        double r = deg * System.Math.PI / 180.0;
        double c = System.Math.Cos(r), s = System.Math.Sin(r);
        return new(
            c, 0, s, 0,
            0, 1, 0, 0,
            -s, 0, c, 0,
            0, 0, 0, 1);
    }

    public static Mat4 RotationZ(double deg)
    {
        double r = deg * System.Math.PI / 180.0;
        double c = System.Math.Cos(r), s = System.Math.Sin(r);
        return new(
            c, -s, 0, 0,
            s, c, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1);
    }

    /// <summary>
    /// Euler rotation in degrees: R = Rz * Ry * Rx (intrinsic XYZ / extrinsic ZYX).
    /// </summary>
    public static Mat4 FromEulerDeg(Vec3 eulerDeg) =>
        RotationZ(eulerDeg.Z) * RotationY(eulerDeg.Y) * RotationX(eulerDeg.X);

    public static Mat4 FromTRS(Vec3 pos, Vec3 rotDeg, Vec3 scale) =>
        Translation(pos) * FromEulerDeg(rotDeg) * Scale(scale);

    public static Mat4 FromBasis(Vec3 origin, Vec3 right, Vec3 up, Vec3 forward) => new(
        right.X, up.X, forward.X, origin.X,
        right.Y, up.Y, forward.Y, origin.Y,
        right.Z, up.Z, forward.Z, origin.Z,
        0, 0, 0, 1);

    public static Mat4 operator *(Mat4 a, Mat4 b) => new(
        a.M00 * b.M00 + a.M01 * b.M10 + a.M02 * b.M20 + a.M03 * b.M30,
        a.M00 * b.M01 + a.M01 * b.M11 + a.M02 * b.M21 + a.M03 * b.M31,
        a.M00 * b.M02 + a.M01 * b.M12 + a.M02 * b.M22 + a.M03 * b.M32,
        a.M00 * b.M03 + a.M01 * b.M13 + a.M02 * b.M23 + a.M03 * b.M33,

        a.M10 * b.M00 + a.M11 * b.M10 + a.M12 * b.M20 + a.M13 * b.M30,
        a.M10 * b.M01 + a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31,
        a.M10 * b.M02 + a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32,
        a.M10 * b.M03 + a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33,

        a.M20 * b.M00 + a.M21 * b.M10 + a.M22 * b.M20 + a.M23 * b.M30,
        a.M20 * b.M01 + a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31,
        a.M20 * b.M02 + a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32,
        a.M20 * b.M03 + a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33,

        a.M30 * b.M00 + a.M31 * b.M10 + a.M32 * b.M20 + a.M33 * b.M30,
        a.M30 * b.M01 + a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31,
        a.M30 * b.M02 + a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32,
        a.M30 * b.M03 + a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33);

    public Vec3 TransformPoint(Vec3 p)
    {
        double w = M30 * p.X + M31 * p.Y + M32 * p.Z + M33;
        double invW = System.Math.Abs(w) > 1e-12 ? 1.0 / w : 1.0;
        return new Vec3(
            (M00 * p.X + M01 * p.Y + M02 * p.Z + M03) * invW,
            (M10 * p.X + M11 * p.Y + M12 * p.Z + M13) * invW,
            (M20 * p.X + M21 * p.Y + M22 * p.Z + M23) * invW);
    }

    public Vec3 TransformDirection(Vec3 v) => new(
        M00 * v.X + M01 * v.Y + M02 * v.Z,
        M10 * v.X + M11 * v.Y + M12 * v.Z,
        M20 * v.X + M21 * v.Y + M22 * v.Z);

    /// <summary>
    /// Extracts Euler angles (degrees) from an upper-left 3x3 rotation matrix assuming R = Rz * Ry * Rx.
    /// </summary>
    public Vec3 ExtractEulerDeg()
    {
        // Normalize basis columns to remove scale
        Vec3 c0 = new Vec3(M00, M10, M20).Normalized();
        Vec3 c1 = new Vec3(M01, M11, M21).Normalized();
        Vec3 c2 = new Vec3(M02, M12, M22).Normalized();

        double sy = -c0.Z;
        double ry, rx, rz;
        if (System.Math.Abs(sy) < 0.999999)
        {
            ry = System.Math.Asin(System.Math.Clamp(sy, -1.0, 1.0));
            rx = System.Math.Atan2(c1.Z, c2.Z);
            rz = System.Math.Atan2(c0.Y, c0.X);
        }
        else
        {
            ry = sy > 0 ? System.Math.PI / 2.0 : -System.Math.PI / 2.0;
            rx = System.Math.Atan2(-c2.Y, c1.Y);
            rz = 0;
        }
        const double r2d = 180.0 / System.Math.PI;
        return new Vec3(rx * r2d, ry * r2d, rz * r2d);
    }

    public static Mat4 LookAt(Vec3 eye, Vec3 target, Vec3 up)
    {
        Vec3 f = (target - eye).Normalized();
        Vec3 s = Vec3.Cross(f, up).Normalized();
        if (s.LengthSquared < 1e-10)
        {
            Vec3 fallbackUp = System.Math.Abs(f.Y) > 0.9 ? Vec3.UnitZ : Vec3.UnitY;
            s = Vec3.Cross(f, fallbackUp).Normalized();
        }
        Vec3 u = Vec3.Cross(s, f);
        return new(
            s.X, s.Y, s.Z, -Vec3.Dot(s, eye),
            u.X, u.Y, u.Z, -Vec3.Dot(u, eye),
            -f.X, -f.Y, -f.Z, Vec3.Dot(f, eye),
            0, 0, 0, 1);
    }

    public static Mat4 Perspective(double fovYDeg, double aspect, double zNear, double zFar)
    {
        double f = 1.0 / System.Math.Tan(fovYDeg * System.Math.PI / 360.0);
        return new(
            f / aspect, 0, 0, 0,
            0, f, 0, 0,
            0, 0, (zFar + zNear) / (zNear - zFar), (2 * zFar * zNear) / (zNear - zFar),
            0, 0, -1, 0);
    }

    public static Mat4 Orthographic(double left, double right, double bottom, double top, double zNear, double zFar)
    {
        return new(
            2.0 / (right - left), 0, 0, -(right + left) / (right - left),
            0, 2.0 / (top - bottom), 0, -(top + bottom) / (top - bottom),
            0, 0, -2.0 / (zFar - zNear), -(zFar + zNear) / (zFar - zNear),
            0, 0, 0, 1);
    }

    public float[] ToColumnMajorFloatArray() =>
    [
        (float)M00, (float)M10, (float)M20, (float)M30,
        (float)M01, (float)M11, (float)M21, (float)M31,
        (float)M02, (float)M12, (float)M22, (float)M32,
        (float)M03, (float)M13, (float)M23, (float)M33
    ];
}

public struct BBox
{
    public Vec3 Min { get; private set; }
    public Vec3 Max { get; private set; }
    public bool IsValid { get; private set; }

    public static BBox Empty => new() { IsValid = false };

    public void Expand(Vec3 p)
    {
        if (!IsValid)
        {
            Min = p;
            Max = p;
            IsValid = true;
        }
        else
        {
            Min = Vec3.Min(Min, p);
            Max = Vec3.Max(Max, p);
        }
    }

    public void Expand(BBox other)
    {
        if (!other.IsValid) return;
        Expand(other.Min);
        Expand(other.Max);
    }

    public Vec3 Center => IsValid ? (Min + Max) * 0.5 : Vec3.Zero;
    public Vec3 Size => IsValid ? (Max - Min) : Vec3.Zero;
    public double Radius => IsValid ? Size.Length * 0.5 : 1.0;
}

public readonly struct Ray
{
    public Vec3 Origin { get; }
    public Vec3 Direction { get; }

    public Ray(Vec3 origin, Vec3 direction)
    {
        Origin = origin;
        Direction = direction.Normalized();
    }

    public Vec3 At(double t) => Origin + Direction * t;

    public bool IntersectsTriangle(Vec3 v0, Vec3 v1, Vec3 v2, out double t)
    {
        t = 0;
        const double eps = 1e-8;
        Vec3 e1 = v1 - v0;
        Vec3 e2 = v2 - v0;
        Vec3 h = Vec3.Cross(Direction, e2);
        double a = Vec3.Dot(e1, h);
        if (System.Math.Abs(a) < eps) return false;
        double f = 1.0 / a;
        Vec3 s = Origin - v0;
        double u = f * Vec3.Dot(s, h);
        if (u < -1e-6 || u > 1.0 + 1e-6) return false;
        Vec3 q = Vec3.Cross(s, e1);
        double v = f * Vec3.Dot(Direction, q);
        if (v < -1e-6 || u + v > 1.0 + 1e-6) return false;
        t = f * Vec3.Dot(e2, q);
        return t > eps;
    }

    public bool IntersectsBox(BBox box, out double tNear)
    {
        tNear = double.MaxValue;
        if (!box.IsValid) return false;

        double tmin = -1e18, tmax = 1e18;
        if (!Slab(Origin.X, Direction.X, box.Min.X, box.Max.X, ref tmin, ref tmax)) return false;
        if (!Slab(Origin.Y, Direction.Y, box.Min.Y, box.Max.Y, ref tmin, ref tmax)) return false;
        if (!Slab(Origin.Z, Direction.Z, box.Min.Z, box.Max.Z, ref tmin, ref tmax)) return false;
        if (tmax < 0) return false;
        tNear = tmin >= 0 ? tmin : tmax;
        return true;

        static bool Slab(double o, double d, double min, double max, ref double tmin, ref double tmax)
        {
            if (System.Math.Abs(d) < 1e-12)
                return o >= min && o <= max;
            double t1 = (min - o) / d;
            double t2 = (max - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tmin = System.Math.Max(tmin, t1);
            tmax = System.Math.Min(tmax, t2);
            return tmin <= tmax;
        }
    }

    public double DistanceToPoint(Vec3 p, out double t)
    {
        t = Vec3.Dot(p - Origin, Direction);
        if (t < 0) return double.MaxValue;
        Vec3 closest = Origin + Direction * t;
        return Vec3.Distance(closest, p);
    }

    public double DistanceToSegment(Vec3 a, Vec3 b, out double rayT)
    {
        Vec3 u = Direction;
        Vec3 v = b - a;
        Vec3 w = Origin - a;
        double aDot = Vec3.Dot(u, u);
        double bDot = Vec3.Dot(u, v);
        double cDot = Vec3.Dot(v, v);
        double dDot = Vec3.Dot(u, w);
        double eDot = Vec3.Dot(v, w);
        double denom = aDot * cDot - bDot * bDot;

        double sc, tc;
        if (denom < 1e-10)
        {
            sc = 0.0;
            tc = cDot > 1e-10 ? System.Math.Clamp(eDot / cDot, 0.0, 1.0) : 0.0;
        }
        else
        {
            sc = (bDot * eDot - cDot * dDot) / denom;
            tc = (aDot * eDot - bDot * dDot) / denom;
            if (tc < 0.0)
            {
                tc = 0.0;
                sc = -dDot / aDot;
            }
            else if (tc > 1.0)
            {
                tc = 1.0;
                sc = (bDot - dDot) / aDot;
            }
        }

        if (sc < 0.0)
        {
            rayT = -1;
            return double.MaxValue;
        }

        rayT = sc;
        Vec3 pRay = Origin + u * sc;
        Vec3 pSeg = a + v * tc;
        return Vec3.Distance(pRay, pSeg);
    }
}
