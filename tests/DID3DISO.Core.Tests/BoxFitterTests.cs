using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class BoxFitterTests
{
    private static Vec2 Rotate(Vec2 p, double deg)
    {
        double a = deg * Math.PI / 180.0;
        double c = Math.Cos(a), s = Math.Sin(a);
        return new Vec2(p.X * c - p.Y * s, p.X * s + p.Y * c);
    }

    private static readonly Vec2[] Rect20x10 =
    {
        new(0, 0), new(20, 0), new(20, 10), new(0, 10),
    };

    [Fact]
    public void Fit_AddsMarginAndOffsets()
    {
        var box = BoxFitter.Fit(Rect20x10, 0, 10, 1, 0.5, -0.2);

        Assert.Equal(0.0, box.AngleRad, 12);
        Assert.Equal(10.0, box.Center.X, 9);
        Assert.Equal(5.0, box.Center.Y, 9);
        Assert.Equal(-11.0, box.LocalMin.X, 9);
        Assert.Equal(-6.0, box.LocalMin.Y, 9);
        Assert.Equal(-0.5, box.LocalMin.Z, 9);
        Assert.Equal(11.0, box.LocalMax.X, 9);
        Assert.Equal(6.0, box.LocalMax.Y, 9);
        Assert.Equal(9.8, box.LocalMax.Z, 9);

        var wc = box.WorldCenter;
        Assert.Equal(10.0, wc.X, 9);
        Assert.Equal(5.0, wc.Y, 9);
        Assert.Equal(4.65, wc.Z, 9);
    }

    [Fact]
    public void Fit_NoHeightLeft_Throws()
    {
        // Room 0..1 ft, bottom offset -0.5 and top offset -0.5 -> height 0 < 100 mm.
        var ex = Assert.Throws<ArgumentException>(() => BoxFitter.Fit(Rect20x10, 0, 1, 0, -0.5, -0.5));
        Assert.Equal("Top and bottom offsets leave no height.", ex.Message);
    }

    [Fact]
    public void Fit_HeightJustAbove100mm_DoesNotThrow()
    {
        double h = Units.MmToFeet(100) + 1e-6;
        var box = BoxFitter.Fit(Rect20x10, 0, h, 0, 0, 0);
        Assert.Equal(h, box.LocalMax.Z - box.LocalMin.Z, 12);
    }

    [Fact]
    public void WorldFootprint_Rotated_ContainsAllInputPoints()
    {
        var l = new[]
        {
            new Vec2(0, 0), new Vec2(12, 0), new Vec2(12, 4),
            new Vec2(5, 4), new Vec2(5, 9), new Vec2(0, 9),
        }.Select(p => Rotate(p, 27) + new Vec2(100, -40)).ToArray();

        var box = BoxFitter.Fit(l, 3, 13, 0.1, 0, 0);
        var fp = box.WorldFootprint();

        Assert.Equal(4, fp.Count);
        Assert.True(Geometry2D.SignedArea(fp) > 0, "footprint must be CCW");
        foreach (var p in l)
            Assert.True(Geometry2D.Contains(fp, p), $"{p} outside footprint");

        // Footprint area equals (2*HalfX) * (2*HalfY) of the local box.
        double expected = (box.LocalMax.X - box.LocalMin.X) * (box.LocalMax.Y - box.LocalMin.Y);
        Assert.Equal(expected, Geometry2D.SignedArea(fp), 9);
    }

    [Fact]
    public void MmToFeet_304_8_Is1()
    {
        Assert.Equal(1.0, Units.MmToFeet(304.8), 12);
    }
}
