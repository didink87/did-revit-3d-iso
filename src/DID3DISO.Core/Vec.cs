namespace DID3DISO.Core;

/// <summary>2D vector / point (feet in plan).</summary>
public readonly record struct Vec2(double X, double Y)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(double s, Vec2 a) => new(a.X * s, a.Y * s);

    public double Dot(Vec2 o) => X * o.X + Y * o.Y;
    public double Length => Math.Sqrt(X * X + Y * Y);
}

/// <summary>3D vector / point (feet).</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator *(double s, Vec3 a) => new(a.X * s, a.Y * s, a.Z * s);

    public double Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;

    public Vec3 Cross(Vec3 o) => new(
        Y * o.Z - Z * o.Y,
        Z * o.X - X * o.Z,
        X * o.Y - Y * o.X);

    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

    /// <summary>Unit vector in the same direction. Throws for a zero-length vector.</summary>
    public Vec3 Normalize()
    {
        double len = Length;
        if (len < 1e-12)
            throw new InvalidOperationException("Cannot normalize a zero-length vector.");
        return new Vec3(X / len, Y / len, Z / len);
    }
}
