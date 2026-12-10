namespace DID3DISO.Core;

/// <summary>Compass corner the camera looks from (SE = eye at +X, -Y, +Z of the box).</summary>
public enum Viewpoint { SE, SW, NW, NE }

public static class IsoOrientation
{
    private static readonly Vec3 WorldZ = new(0, 0, 1);

    /// <summary>
    /// Isometric camera direction for a box rotated by <paramref name="angleRad"/> about +Z (counter-clockwise).
    /// SE local forward (-1, +1, -1)/sqrt(3) matches Revit's default isometric (docs/spike-notes.md).
    /// </summary>
    public static (Vec3 Forward, Vec3 Up) Compute(Viewpoint vp, double angleRad)
    {
        var local = vp switch
        {
            Viewpoint.SE => new Vec3(-1, +1, -1),
            Viewpoint.SW => new Vec3(+1, +1, -1),
            Viewpoint.NW => new Vec3(+1, -1, -1),
            Viewpoint.NE => new Vec3(-1, -1, -1),
            _ => throw new ArgumentOutOfRangeException(nameof(vp), vp, null),
        };

        double c = Math.Cos(angleRad), s = Math.Sin(angleRad);
        var forward = new Vec3(local.X * c - local.Y * s, local.X * s + local.Y * c, local.Z).Normalize();
        var right = forward.Cross(WorldZ).Normalize();
        var up = right.Cross(forward).Normalize();
        return (forward, up);
    }
}
