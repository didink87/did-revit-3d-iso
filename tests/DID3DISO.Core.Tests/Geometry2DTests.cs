using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class Geometry2DTests
{
    [Fact]
    public void ConvexHull_Square_WithInteriorAndCollinearPoints_Returns4CCW()
    {
        var pts = new List<Vec2>
        {
            new(5, 5), new(10, 10), new(0, 0), new(5, 0), new(10, 0),
            new(10, 5), new(0, 10), new(5, 10), new(0, 5), new(3, 7), new(0, 0),
        };

        var hull = Geometry2D.ConvexHull(pts);

        Assert.Equal(4, hull.Count);
        Assert.True(Geometry2D.SignedArea(hull) > 0);
        Assert.Equal(100.0, Geometry2D.SignedArea(hull), 9);
        var expected = new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) };
        foreach (var e in expected)
            Assert.Contains(e, hull);
    }

    [Fact]
    public void SignedArea_CcwUnitSquare_Is1()
    {
        var sq = new[] { new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1) };
        Assert.Equal(1.0, Geometry2D.SignedArea(sq), 12);
        Assert.Equal(-1.0, Geometry2D.SignedArea(sq.Reverse().ToArray()), 12);
    }

    [Fact]
    public void Contains_LShape_PointInNotch_False()
    {
        var l = new[]
        {
            new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 4),
            new Vec2(4, 4), new Vec2(4, 10), new Vec2(0, 10),
        };

        Assert.False(Geometry2D.Contains(l, new Vec2(7, 7)));
        Assert.True(Geometry2D.Contains(l, new Vec2(2, 8)));
        Assert.True(Geometry2D.Contains(l, new Vec2(4, 7)));   // on boundary
        Assert.True(Geometry2D.Contains(l, new Vec2(0, 0)));   // vertex
        Assert.False(Geometry2D.Contains(l, new Vec2(11, 2)));
    }

    [Fact]
    public void Vec3_CrossAndNormalize()
    {
        var c = new Vec3(1, 0, 0).Cross(new Vec3(0, 1, 0));
        Assert.Equal(new Vec3(0, 0, 1), c);
        var n = new Vec3(3, 0, 4).Normalize();
        Assert.Equal(1.0, n.Length, 12);
        Assert.Equal(0.6, n.X, 12);
        Assert.Equal(5.0, new Vec2(3, 4).Length, 12);
        Assert.Equal(11.0, new Vec2(1, 2).Dot(new Vec2(3, 4)), 12);
        Assert.Equal(new Vec2(4, 6), new Vec2(1, 2) + new Vec2(3, 4));
        Assert.Equal(new Vec2(2, 4), new Vec2(1, 2) * 2);
    }
}
