namespace DID3DISO.Core;

/// <summary>
/// Rectangle in plan. <see cref="AngleRad"/> is in [0, pi/2); local X = (cos, sin), local Y = (-sin, cos).
/// </summary>
public record OrientedRect(Vec2 Center, double AngleRad, double HalfX, double HalfY);

public static class BoxFitter
{
    private const double TieRelTol = 1e-9;

    /// <summary>
    /// Minimum-area enclosing rectangle (rotating calipers over hull edges).
    /// Angles within <paramref name="snapTolDeg"/> of 0 or 90 degrees snap to 0 and extents are recomputed.
    /// </summary>
    public static OrientedRect MinAreaRect(IReadOnlyList<Vec2> outer, double snapTolDeg = 0.5)
    {
        ArgumentNullException.ThrowIfNull(outer);
        if (outer.Count < 3)
            throw new ArgumentException("At least 3 points are required.", nameof(outer));

        var hull = Geometry2D.ConvexHull(outer);
        if (hull.Count < 3)
            throw new ArgumentException("Points are degenerate (collinear or coincident).", nameof(outer));

        const double quarter = Math.PI / 2;
        double bestAngle = 0, bestArea = double.PositiveInfinity, bestEdgeLen = -1;

        for (int i = 0; i < hull.Count; i++)
        {
            var edge = hull[(i + 1) % hull.Count] - hull[i];
            double edgeLen = edge.Length;
            if (edgeLen <= 0)
                continue;

            double theta = NormalizeQuarter(Math.Atan2(edge.Y, edge.X));
            double area = Extents(hull, theta).Area;

            bool tie = !double.IsPositiveInfinity(bestArea) && Math.Abs(area - bestArea) <= TieRelTol * Math.Max(Math.Abs(area), Math.Abs(bestArea));
            if (tie)
            {
                if (edgeLen > bestEdgeLen)
                {
                    bestAngle = theta;
                    bestArea = area;
                    bestEdgeLen = edgeLen;
                }
            }
            else if (area < bestArea)
            {
                bestAngle = theta;
                bestArea = area;
                bestEdgeLen = edgeLen;
            }
        }

        double tol = snapTolDeg * Math.PI / 180.0;
        if (bestAngle < tol || bestAngle > quarter - tol)
            bestAngle = 0;

        var ext = Extents(hull, bestAngle);
        var u = new Vec2(Math.Cos(bestAngle), Math.Sin(bestAngle));
        var v = new Vec2(-Math.Sin(bestAngle), Math.Cos(bestAngle));
        double midU = (ext.MinU + ext.MaxU) / 2;
        double midV = (ext.MinV + ext.MaxV) / 2;
        var center = u * midU + v * midV;

        return new OrientedRect(center, bestAngle, (ext.MaxU - ext.MinU) / 2, (ext.MaxV - ext.MinV) / 2);
    }

    private static double NormalizeQuarter(double angle)
    {
        const double quarter = Math.PI / 2;
        double t = angle % quarter;
        if (t < 0)
            t += quarter;
        if (t >= quarter)
            t = 0;
        return t;
    }

    private readonly record struct Ext(double MinU, double MaxU, double MinV, double MaxV)
    {
        public double Area => (MaxU - MinU) * (MaxV - MinV);
    }

    private static Ext Extents(IReadOnlyList<Vec2> pts, double theta)
    {
        var u = new Vec2(Math.Cos(theta), Math.Sin(theta));
        var v = new Vec2(-Math.Sin(theta), Math.Cos(theta));
        double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
        double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
        foreach (var p in pts)
        {
            double pu = p.Dot(u), pv = p.Dot(v);
            if (pu < minU) minU = pu;
            if (pu > maxU) maxU = pu;
            if (pv < minV) minV = pv;
            if (pv > maxV) maxV = pv;
        }
        return new Ext(minU, maxU, minV, maxV);
    }
}
