namespace DID3DISO.Core;

public static class Geometry2D
{
    private const double BoundaryTol = 1e-9;

    /// <summary>
    /// Convex hull by Andrew's monotone chain. Returns vertices in CCW order with
    /// no collinear points and no duplicates. Fewer than 3 distinct points are returned as-is (deduplicated, sorted).
    /// </summary>
    public static IReadOnlyList<Vec2> ConvexHull(IReadOnlyList<Vec2> pts)
    {
        ArgumentNullException.ThrowIfNull(pts);

        var sorted = pts.Distinct()
            .OrderBy(p => p.X).ThenBy(p => p.Y)
            .ToList();
        if (sorted.Count < 3)
            return sorted;

        var hull = new Vec2[2 * sorted.Count];
        int k = 0;

        // Lower hull.
        foreach (var p in sorted)
        {
            while (k >= 2 && Cross(hull[k - 2], hull[k - 1], p) <= 0)
                k--;
            hull[k++] = p;
        }

        // Upper hull.
        int lower = k + 1;
        for (int i = sorted.Count - 2; i >= 0; i--)
        {
            var p = sorted[i];
            while (k >= lower && Cross(hull[k - 2], hull[k - 1], p) <= 0)
                k--;
            hull[k++] = p;
        }

        // Last point equals the first.
        return hull.Take(k - 1).ToList();
    }

    /// <summary>Shoelace signed area; positive for CCW polygons.</summary>
    public static double SignedArea(IReadOnlyList<Vec2> poly)
    {
        ArgumentNullException.ThrowIfNull(poly);
        double sum = 0;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return sum / 2.0;
    }

    /// <summary>Even-odd point-in-polygon test; points within 1e-9 of the boundary count as inside.</summary>
    public static bool Contains(IReadOnlyList<Vec2> poly, Vec2 p)
    {
        ArgumentNullException.ThrowIfNull(poly);
        int n = poly.Count;
        if (n == 0)
            return false;

        for (int i = 0; i < n; i++)
        {
            if (DistanceToSegment(p, poly[i], poly[(i + 1) % n]) <= BoundaryTol)
                return true;
        }

        bool inside = false;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            var a = poly[i];
            var b = poly[j];
            if ((a.Y > p.Y) != (b.Y > p.Y))
            {
                double xCross = a.X + (p.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                if (p.X < xCross)
                    inside = !inside;
            }
        }
        return inside;
    }

    private static double Cross(Vec2 o, Vec2 a, Vec2 b) =>
        (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    private static double DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
    {
        var ab = b - a;
        double len2 = ab.Dot(ab);
        if (len2 == 0)
            return (p - a).Length;
        double t = Math.Clamp((p - a).Dot(ab) / len2, 0.0, 1.0);
        return (p - (a + ab * t)).Length;
    }
}
