using DID3DISO.Core;

namespace DID3DISO.Core.Tests;

public class IsoOrientationTests
{
    [Fact]
    public void Compute_SE_AngleZero_MatchesSpike()
    {
        var (f, up) = IsoOrientation.Compute(Viewpoint.SE, 0);
        double k = 1 / Math.Sqrt(3);
        Assert.Equal(-k, f.X, 9);
        Assert.Equal(k, f.Y, 9);
        Assert.Equal(-k, f.Z, 9);
        // Spike: Up = (-0.40825, +0.40825, +0.81650).
        Assert.Equal(-0.40825, up.X, 5);
        Assert.Equal(0.40825, up.Y, 5);
        Assert.Equal(0.81650, up.Z, 5);
    }

    public static IEnumerable<object[]> AllCases()
    {
        foreach (var vp in Enum.GetValues<Viewpoint>())
            foreach (var a in new[] { 0.0, 0.5 })
                yield return new object[] { vp, a };
    }

    [Theory]
    [MemberData(nameof(AllCases))]
    public void Compute_UpIsUnitPerpendicularAndPointsUp(Viewpoint vp, double angle)
    {
        var (f, up) = IsoOrientation.Compute(vp, angle);
        Assert.Equal(1.0, f.Length, 9);
        Assert.Equal(1.0, up.Length, 9);
        Assert.Equal(0.0, up.Dot(f), 9);
        Assert.True(up.Z > 0);
        Assert.True(f.Z < 0);
    }

    [Fact]
    public void Compute_SERotated90_EqualsNEUnrotated()
    {
        var a = IsoOrientation.Compute(Viewpoint.SE, Math.PI / 2).Forward;
        var b = IsoOrientation.Compute(Viewpoint.NE, 0).Forward;
        Assert.True((a - b).Length < 1e-9, $"{a} != {b}");
    }

    [Theory]
    [InlineData(Viewpoint.SW, 1, 1)]
    [InlineData(Viewpoint.NW, 1, -1)]
    [InlineData(Viewpoint.NE, -1, -1)]
    public void Compute_AngleZero_LocalForwardSigns(Viewpoint vp, int sx, int sy)
    {
        var f = IsoOrientation.Compute(vp, 0).Forward;
        double k = 1 / Math.Sqrt(3);
        Assert.Equal(sx * k, f.X, 9);
        Assert.Equal(sy * k, f.Y, 9);
        Assert.Equal(-k, f.Z, 9);
    }
}
