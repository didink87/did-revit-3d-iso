using Autodesk.Revit.DB;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>Room footprint and height in host coordinates (feet). Loops[0] is the outer loop; Outer is it tessellated.
/// BoundaryIds are host elements bounding the room (empty for linked rooms).</summary>
public sealed record RoomShape(IList<CurveLoop> Loops, IReadOnlyList<Vec2> Outer, double MinZ, double MaxZ,
    IReadOnlyCollection<ElementId> BoundaryIds);

public static class RoomGeometry
{
    private const double Tol = 1e-9;

    public const string NotClosedLoop = "Room boundary is not a closed loop";

    /// <summary>Reads the Finish boundary and Z range of the room; null when it has no boundary segments
    /// or a boundary loop cannot be built.</summary>
    public static RoomShape? Read(RoomTarget t) => Read(t, out _);

    /// <summary>As <see cref="Read(RoomTarget)"/>; <paramref name="failure"/> is <see cref="NotClosedLoop"/> when the
    /// boundary segments do not chain into a loop (null otherwise).</summary>
    public static RoomShape? Read(RoomTarget t, out string? failure)
    {
        failure = null;
        var opts = new SpatialElementBoundaryOptions { SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish };
        var segLoops = t.Room.GetBoundarySegments(opts);
        if (segLoops is null || segLoops.Count == 0) return null;

        var loops = new List<(CurveLoop Loop, List<Vec2> Pts, double Area)>();
        var ids = new HashSet<ElementId>();
        foreach (var segs in segLoops)
        {
            if (segs is null || segs.Count == 0) continue;
            var loop = new CurveLoop();
            var pts = new List<Vec2>();
            foreach (var s in segs)
            {
                var c = s.GetCurve().CreateTransformed(t.ToHost);
                try
                {
                    loop.Append(c);
                }
                catch (Autodesk.Revit.Exceptions.ArgumentException)
                {
                    failure = NotClosedLoop; // segments are not contiguous
                    return null;
                }
                foreach (var p in c.Tessellate()) AddPoint(pts, new Vec2(p.X, p.Y));
                if (t.Link is null && s.ElementId != ElementId.InvalidElementId) ids.Add(s.ElementId);
            }
            if (pts.Count > 1 && Same(pts[0], pts[^1])) pts.RemoveAt(pts.Count - 1);
            loops.Add((loop, pts, Math.Abs(Geometry2D.SignedArea(pts))));
        }
        if (loops.Count == 0) return null;

        int outer = 0;
        for (int i = 1; i < loops.Count; i++)
            if (loops[i].Area > loops[outer].Area) outer = i;
        var ordered = new List<CurveLoop> { loops[outer].Loop };
        ordered.AddRange(loops.Where((_, i) => i != outer).Select(l => l.Loop));

        var (minZ, maxZ) = ZRange(t);
        return new RoomShape(ordered, loops[outer].Pts, minZ, maxZ, ids);
    }

    private static (double Min, double Max) ZRange(RoomTarget t)
    {
        var bb = t.Room.ClosedShell?.GetBoundingBox();
        if (bb is not null && bb.Max.Z > bb.Min.Z)
        {
            var toHost = t.ToHost.Multiply(bb.Transform ?? Transform.Identity);
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var x in new[] { bb.Min.X, bb.Max.X })
            foreach (var y in new[] { bb.Min.Y, bb.Max.Y })
            foreach (var z in new[] { bb.Min.Z, bb.Max.Z })
            {
                double hz = toHost.OfPoint(new XYZ(x, y, z)).Z;
                lo = Math.Min(lo, hz);
                hi = Math.Max(hi, hz);
            }
            return (lo, hi);
        }

        // Fallback: level + base offset up to the unbounded height.
        double baseZ = (t.Room.Level?.ProjectElevation ?? 0) + t.Room.BaseOffset;
        double topZ = baseZ + t.Room.UnboundedHeight;
        return (t.ToHost.OfPoint(new XYZ(0, 0, baseZ)).Z, t.ToHost.OfPoint(new XYZ(0, 0, topZ)).Z);
    }

    private static void AddPoint(List<Vec2> pts, Vec2 p)
    {
        if (pts.Count == 0 || !Same(pts[^1], p)) pts.Add(p);
    }

    private static bool Same(Vec2 a, Vec2 b) => (a - b).Length < Tol;
}
