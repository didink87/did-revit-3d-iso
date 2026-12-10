using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class MinAreaRectTests
{
    private const double Eps = 1e-6;

    private static Vec2 Rotate(Vec2 p, double deg)
    {
        double a = deg * Math.PI / 180.0;
        double c = Math.Cos(a), s = Math.Sin(a);
        return new Vec2(p.X * c - p.Y * s, p.X * s + p.Y * c);
    }

    private static Vec2[] Rect(double deg) => new[]
    {
        new Vec2(0, 0), new Vec2(20, 0), new Vec2(20, 10), new Vec2(0, 10),
    }.Select(p => Rotate(p, deg)).ToArray();

    private static void AssertAllInside(OrientedRect r, IEnumerable<Vec2> pts, double tol = 1e-9)
    {
        var u = new Vec2(Math.Cos(r.AngleRad), Math.Sin(r.AngleRad));
        var v = new Vec2(-Math.Sin(r.AngleRad), Math.Cos(r.AngleRad));
        foreach (var p in pts)
        {
            var d = p - r.Center;
            Assert.True(Math.Abs(d.Dot(u)) <= r.HalfX + tol, $"{p} outside along X");
            Assert.True(Math.Abs(d.Dot(v)) <= r.HalfY + tol, $"{p} outside along Y");
        }
    }

    [Fact]
    public void MinAreaRect_AxisAligned_AngleZero()
    {
        var r = BoxFitter.MinAreaRect(Rect(0));
        Assert.Equal(0.0, r.AngleRad, 12);
        Assert.Equal(10.0, r.Center.X, 9);
        Assert.Equal(5.0, r.Center.Y, 9);
        Assert.Equal(10.0, r.HalfX, 9);
        Assert.Equal(5.0, r.HalfY, 9);
    }

    [Fact]
    public void MinAreaRect_Rotated30_RecoversAngle()
    {
        var pts = Rect(30);
        var r = BoxFitter.MinAreaRect(pts);
        Assert.True(Math.Abs(r.AngleRad - Math.PI / 6) < Eps, $"angle {r.AngleRad}");
        // At angle 30 deg local X is the 20-long side.
        Assert.Equal(10.0, r.HalfX, 6);
        Assert.Equal(5.0, r.HalfY, 6);
        var c = Rotate(new Vec2(10, 5), 30);
        Assert.Equal(c.X, r.Center.X, 6);
        Assert.Equal(c.Y, r.Center.Y, 6);
        AssertAllInside(r, pts);
    }

    [Fact]
    public void MinAreaRect_NearlyAligned_SnapsToZero()
    {
        var pts = Rect(0.3);
        var r = BoxFitter.MinAreaRect(pts);
        Assert.Equal(0.0, r.AngleRad);
        AssertAllInside(r, pts);
        Assert.True(r.HalfX >= 10.0 && r.HalfY >= 5.0);
    }

    [Fact]
    public void MinAreaRect_LShape_EnclosesAllPoints()
    {
        var l = new[]
        {
            new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 4),
            new Vec2(4, 4), new Vec2(4, 10), new Vec2(0, 10),
        };
        var r = BoxFitter.MinAreaRect(l);
        Assert.Equal(0.0, r.AngleRad, 12);
        Assert.Equal(5.0, r.HalfX, 9);
        Assert.Equal(5.0, r.HalfY, 9);
        Assert.Equal(5.0, r.Center.X, 9);
        Assert.Equal(5.0, r.Center.Y, 9);
        AssertAllInside(r, l);
    }

    [Fact]
    public void MinAreaRect_TessellatedCircle_IsSquareEnclosingCircle()
    {
        var pts = Enumerable.Range(0, 64)
            .Select(i => 2 * Math.PI * i / 64)
            .Select(a => new Vec2(5 * Math.Cos(a), 5 * Math.Sin(a)))
            .ToArray();
        var r = BoxFitter.MinAreaRect(pts);
        Assert.True(Math.Abs(r.HalfX - 5) < 0.05, $"HalfX {r.HalfX}");
        Assert.True(Math.Abs(r.HalfY - 5) < 0.05, $"HalfY {r.HalfY}");
        Assert.InRange(r.AngleRad, 0.0, Math.PI / 2);
        Assert.True(r.AngleRad < Math.PI / 2);
        AssertAllInside(r, pts);
    }

    [Fact]
    public void MinAreaRect_LessThan3Points_Throws()
    {
        Assert.Throws<ArgumentException>(() => BoxFitter.MinAreaRect(new[] { new Vec2(0, 0), new Vec2(1, 1) }));
    }
}
