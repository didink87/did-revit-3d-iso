using Autodesk.Revit.DB;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>Computes which host elements to hide in a 3D view so only the room (and its boundary) stays visible.</summary>
public static class Isolation
{
    private static readonly HashSet<BuiltInCategory> Excluded = new()
    {
        BuiltInCategory.OST_Rooms, BuiltInCategory.OST_Areas, BuiltInCategory.OST_MEPSpaces,
        BuiltInCategory.OST_Levels, BuiltInCategory.OST_Grids, BuiltInCategory.OST_VolumeOfInterest,
        BuiltInCategory.OST_SectionBox, BuiltInCategory.OST_Cameras, BuiltInCategory.OST_RvtLinks,
    };

    /// <summary>
    /// Host model elements whose bbox meets the box (axis-aligned outline of the footprint x box Z range) minus the keep set:
    /// elements intersecting the room prism (loops offset by <paramref name="sideMarginFt"/>, extruded over the box Z range),
    /// the room's boundary elements and the in-box elements hosted in them (inserts, curtain panels and mullions),
    /// and elements whose bbox centre lies inside the offset outer polygon and the box Z range.
    /// Shared nested components follow their root family instance (kept when the root is kept, or when the root is not a candidate).
    /// Groups are kept when any member (recursively) is kept; whole-group hiding never fires in Revit 2026 because a model group
    /// reports CanBeHidden(view) == false, so members are hidden individually. Elements already hidden in the view, or that cannot
    /// be hidden, are skipped.
    /// Read-only: no transaction needed.
    /// </summary>
    public static ICollection<ElementId> ComputeHideSet(Document doc, View3D view, RoomShape shape, BoxSpec box, double sideMarginFt)
    {
        double zMin = box.LocalMin.Z, zMax = box.LocalMax.Z;
        var (prism, outerPoly) = BuildPrism(shape, zMin, zMax, sideMarginFt);

        var fp = box.WorldFootprint();
        var outline = new Outline(new XYZ(fp.Min(p => p.X), fp.Min(p => p.Y), zMin), new XYZ(fp.Max(p => p.X), fp.Max(p => p.Y), zMax));
        var inBox = new FilteredElementCollector(doc).WhereElementIsNotElementType()
            .WherePasses(new BoundingBoxIntersectsFilter(outline))
            .Where(IsCandidateCategory)
            .ToList();
        AddSubComponents(doc, inBox);
        if (inBox.Count == 0) return new List<ElementId>();

        // Keep is evaluated over every in-box element (hidden or not) so a hand-hidden member still keeps its group.
        var groups = inBox.OfType<Group>().ToList();
        var others = inBox.Where(e => e is not Group).ToList();
        var keep = new HashSet<ElementId>(shape.BoundaryIds);
        var candidateIds = new HashSet<ElementId>(inBox.Select(e => e.Id));
        KeepHostedInBoundary(doc, shape.BoundaryIds, candidateIds, keep);

        if (prism is not null && others.Count > 0)
        {
            var hits = new FilteredElementCollector(doc, others.Select(e => e.Id).ToList())
                .WherePasses(new ElementIntersectsSolidFilter(prism)).ToElementIds();
            keep.UnionWith(hits);
        }

        foreach (var e in others)
        {
            if (keep.Contains(e.Id)) continue;
            var bb = e.get_BoundingBox(null);
            if (bb is null) continue;
            var c = (bb.Min + bb.Max) / 2;
            if (c.Z >= zMin && c.Z <= zMax && Geometry2D.Contains(outerPoly, new Vec2(c.X, c.Y))) keep.Add(e.Id);
        }

        // Nested shared components take their root's decision (spec 8b.1); a root outside the candidates is never hidden.
        foreach (var fi in others.OfType<FamilyInstance>())
        {
            if (fi.SuperComponent is null) continue;
            var root = Root(fi);
            bool rootKept = keep.Contains(root.Id) || !candidateIds.Contains(root.Id);
            if (rootKept) keep.Add(fi.Id); else keep.Remove(fi.Id);
        }

        var memo = new Dictionary<ElementId, bool>();
        foreach (var g in groups)
            if (GroupKept(doc, g, keep, memo, new HashSet<ElementId>())) keep.Add(g.Id);

        return inBox.Where(e => !keep.Contains(e.Id) && e.CanBeHidden(view) && !e.IsHidden(view))
            .Select(e => e.Id).ToList();
    }

    /// <summary>
    /// Spec 6.5: keeps the in-box elements hosted in the room's boundary elements (doors, windows, openings, embedded walls)
    /// and, for curtain walls (boundary or embedded), their in-box panels and mullions.
    /// </summary>
    private static void KeepHostedInBoundary(Document doc, IEnumerable<ElementId> boundaryIds, HashSet<ElementId> candidateIds,
        HashSet<ElementId> keep)
    {
        var queue = new Queue<ElementId>(boundaryIds);
        var seen = new HashSet<ElementId>();
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!seen.Add(id) || doc.GetElement(id) is not HostObject host) continue;
            var hosted = new List<ElementId>(host.FindInserts(true, false, true, true));
            if (host is Wall { CurtainGrid: { } grid })
            {
                hosted.AddRange(grid.GetPanelIds());
                hosted.AddRange(grid.GetMullionIds());
            }
            foreach (var h in hosted)
            {
                if (candidateIds.Contains(h)) keep.Add(h);
                if (doc.GetElement(h) is Wall) queue.Enqueue(h); // embedded (curtain) wall: its own inserts and panels
            }
        }
    }

    /// <summary>Adds the (recursive) shared sub-components of in-box family instances, even when their own bbox misses the box.</summary>
    private static void AddSubComponents(Document doc, List<Element> inBox)
    {
        var seen = new HashSet<ElementId>(inBox.Select(e => e.Id));
        for (int i = 0; i < inBox.Count; i++)
        {
            if (inBox[i] is not FamilyInstance fi) continue;
            foreach (var id in fi.GetSubComponentIds())
                if (seen.Add(id) && doc.GetElement(id) is { } sub && IsCandidateCategory(sub)) inBox.Add(sub);
        }
    }

    /// <summary>Top-most family instance of a shared nested component chain.</summary>
    private static Element Root(FamilyInstance fi)
    {
        Element cur = fi;
        var visited = new HashSet<ElementId>();
        while (cur is FamilyInstance f && f.SuperComponent is { } parent && visited.Add(cur.Id)) cur = parent;
        return cur;
    }

    private static bool IsCandidateCategory(Element e)
    {
        var cat = e.Category;
        if (cat is null || Excluded.Contains(cat.BuiltInCategory)) return false;
        // Model groups report CategoryType.Internal; they are evaluated through their members.
        return cat.CategoryType == CategoryType.Model || e is Group;
    }

    /// <summary>A group is kept when any member is kept or is a (nested) group with a kept member.</summary>
    private static bool GroupKept(Document doc, Group g, HashSet<ElementId> keep, Dictionary<ElementId, bool> memo, HashSet<ElementId> visiting)
    {
        if (memo.TryGetValue(g.Id, out var known)) return known;
        if (!visiting.Add(g.Id)) return false;
        bool kept = false;
        foreach (var id in g.GetMemberIds())
        {
            if (keep.Contains(id) || (doc.GetElement(id) is Group sub && GroupKept(doc, sub, keep, memo, visiting)))
            {
                kept = true;
                break;
            }
        }
        memo[g.Id] = kept;
        return kept;
    }

    /// <summary>
    /// Prism = room loops at Z = <paramref name="zMin"/>, outer grown and holes shrunk by <paramref name="margin"/>, extruded to <paramref name="zMax"/>.
    /// Fallbacks (first that extrudes wins): offset outer + surviving offset holes, offset outer alone, un-offset outer + holes,
    /// un-offset outer alone; otherwise no prism. The returned polygon is the tessellated outer loop actually used (or the room outer).
    /// </summary>
    private static (Solid? Prism, IReadOnlyList<Vec2> Outer) BuildPrism(RoomShape shape, double zMin, double zMax, double margin)
    {
        double height = zMax - zMin;
        var flat = shape.Loops.Select(l => AtZ(l, zMin)).ToList();
        if (flat.Count == 0 || height <= 0) return (null, shape.Outer);

        var outer = Orient(flat[0], ccw: true);
        var holes = flat.Skip(1).Select(h => Orient(h, ccw: false)).ToList();
        var outerOff = Offset(outer, margin, grow: true);
        var holesOff = holes.Select(h => Offset(h, margin, grow: false)).Where(h => h is not null).Select(h => h!).ToList();

        var attempts = new List<List<CurveLoop>>();
        if (outerOff is not null)
        {
            attempts.Add(new List<CurveLoop> { outerOff }.Concat(holesOff).ToList());
            if (holesOff.Count > 0) attempts.Add(new List<CurveLoop> { outerOff });
        }
        attempts.Add(new List<CurveLoop> { outer }.Concat(holes).ToList());
        if (holes.Count > 0) attempts.Add(new List<CurveLoop> { outer });

        foreach (var loops in attempts)
        {
            try
            {
                var solid = GeometryCreationUtilities.CreateExtrusionGeometry(loops, XYZ.BasisZ, height);
                if (solid is not null && solid.Volume > 0) return (solid, Tessellate(loops[0]));
            }
            catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException or ArgumentException or InvalidOperationException)
            {
                // try the next, more conservative profile
            }
        }
        return (null, outerOff is not null ? Tessellate(outerOff) : shape.Outer);
    }

    /// <summary>Copy of the loop moved so its first point sits at Z = <paramref name="z"/> (shape.Loops is never mutated).</summary>
    private static CurveLoop AtZ(CurveLoop loop, double z)
    {
        double z0 = loop.First().GetEndPoint(0).Z;
        return CurveLoop.CreateViaTransform(loop, Transform.CreateTranslation(new XYZ(0, 0, z - z0)));
    }

    /// <summary>The loop itself when already in the wanted direction, else a flipped copy.</summary>
    private static CurveLoop Orient(CurveLoop loop, bool ccw)
    {
        if (loop.IsCounterclockwise(XYZ.BasisZ) == ccw) return loop;
        var copy = CurveLoop.CreateViaCopy(loop);
        copy.Flip();
        return copy;
    }

    /// <summary>
    /// Offsets the loop by <paramref name="d"/> so it grows (outer) or shrinks (hole). Sign from the loop's own orientation
    /// (spike: +d is outward for CCW). Null when the offset throws or the result is inverted / changed the wrong way.
    /// </summary>
    private static CurveLoop? Offset(CurveLoop loop, double d, bool grow)
    {
        if (d <= 0) return loop;
        bool ccw = loop.IsCounterclockwise(XYZ.BasisZ);
        double signed = (ccw == grow) ? d : -d;
        try
        {
            var off = CurveLoop.CreateViaOffset(loop, signed, XYZ.BasisZ);
            double a0 = Geometry2D.SignedArea(Tessellate(loop)), a1 = Geometry2D.SignedArea(Tessellate(off));
            bool sameSign = Math.Sign(a0) == Math.Sign(a1) && a1 != 0;
            bool rightWay = grow ? Math.Abs(a1) > Math.Abs(a0) : Math.Abs(a1) < Math.Abs(a0);
            return sameSign && rightWay ? off : null;
        }
        catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static List<Vec2> Tessellate(CurveLoop loop)
    {
        var pts = new List<Vec2>();
        foreach (var c in loop)
            foreach (var p in c.Tessellate())
            {
                var v = new Vec2(p.X, p.Y);
                if (pts.Count == 0 || (pts[^1] - v).Length > 1e-9) pts.Add(v);
            }
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length <= 1e-9) pts.RemoveAt(pts.Count - 1);
        return pts;
    }
}
