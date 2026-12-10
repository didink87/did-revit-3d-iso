using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.ExtensibleStorage;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

/// <summary>Learning tests: they pin down Revit API behaviour later tasks rely on. See docs/spike-notes.md.</summary>
public class SpikeTests
{
    private const double Eps = 1e-6;
    private static readonly string Log = Path.Combine(Path.GetTempPath(), "did3diso-spike.log");
    static SpikeTests() { try { File.WriteAllText(Log, ""); } catch { } }
    private static void L(string s) { File.AppendAllText(Log, s + "\n"); TestContext.WriteLine(s); }

    private static View3D Iso(Document doc)
    {
        var vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
            .First(v => v.ViewFamily == ViewFamily.ThreeDimensional);
        return View3D.CreateIsometric(doc, vft.Id);
    }

    private static void AssertXyz(XYZ expected, XYZ actual, string what) =>
        Assert.That(actual.IsAlmostEqualTo(expected, Eps), Is.True, $"{what}: expected {expected}, got {actual}");

    [Test]
    public void DefaultIsometric_ForwardIsSE(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            View3D v = null!;
            Fixtures.Tx(doc, () => v = Iso(doc));
            var o = v.GetOrientation();
            L($"Iso: Eye={o.EyePosition} Forward={o.ForwardDirection} Up={o.UpDirection}");
            AssertXyz(new XYZ(-1, 1, -1).Normalize(), o.ForwardDirection, "forward");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void RotatedSectionBox_RoundTrips(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var t = Transform.CreateRotation(XYZ.BasisZ, Math.PI / 6);
            t.Origin = new XYZ(10, 5, 0);
            var box = new BoundingBoxXYZ { Transform = t, Min = new XYZ(-3, -2, -1), Max = new XYZ(3, 2, 4) };
            View3D v = null!;
            Fixtures.Tx(doc, () => { v = Iso(doc); v.SetSectionBox(box); });
            var got = v.GetSectionBox();
            L($"SectionBox: active={v.IsSectionBoxActive} Origin={got.Transform.Origin} X={got.Transform.BasisX} Y={got.Transform.BasisY} Z={got.Transform.BasisZ} Min={got.Min} Max={got.Max}");
            Assert.That(v.IsSectionBoxActive, Is.True);
            AssertXyz(t.Origin, got.Transform.Origin, "origin");
            AssertXyz(t.BasisX, got.Transform.BasisX, "basisX");
            AssertXyz(t.BasisY, got.Transform.BasisY, "basisY");
            AssertXyz(t.BasisZ, got.Transform.BasisZ, "basisZ");
            AssertXyz(box.Min, got.Min, "min");
            AssertXyz(box.Max, got.Max, "max");
        }
        finally { doc.Close(false); }
    }

    private static double LoopArea(CurveLoop loop) =>
        GeometryCreationUtilities.CreateExtrusionGeometry(new[] { loop }, XYZ.BasisZ, 1.0).Volume;

    [Test]
    public void CreateViaOffset_ArcLoop_Works(Application app)
    {
        // Counter-clockwise (seen from +Z): 3 lines + 1 semicircle on top. No document needed.
        var loop = new CurveLoop();
        loop.Append(Line.CreateBound(new XYZ(0, 0, 0), new XYZ(10, 0, 0)));
        loop.Append(Line.CreateBound(new XYZ(10, 0, 0), new XYZ(10, 5, 0)));
        loop.Append(Arc.Create(new XYZ(10, 5, 0), new XYZ(0, 5, 0), new XYZ(5, 10, 0)));
        loop.Append(Line.CreateBound(new XYZ(0, 5, 0), new XYZ(0, 0, 0)));
        Assert.That(loop.IsCounterclockwise(XYZ.BasisZ), Is.True);
        double a0 = LoopArea(loop);
        var plus = CurveLoop.CreateViaOffset(loop, 1.0, XYZ.BasisZ);
        var minus = CurveLoop.CreateViaOffset(loop, -1.0, XYZ.BasisZ);
        double ap = LoopArea(plus), am = LoopArea(minus);
        L($"Offset CCW loop: area0={a0:F4} +1 -> {ap:F4} ({plus.Count()} curves, arcs={plus.Count(c => c is Arc)}) -1 -> {am:F4}");
        // Spec assumption: positive distance with normal +Z offsets a CCW loop outward.
        Assert.That(ap, Is.GreaterThan(a0), "+1 should grow a CCW loop");
        Assert.That(am, Is.LessThan(a0));
        Assert.That(plus.Any(c => c is Arc), Is.True, "arc kept as arc");
    }

    [Test]
    public void HideGroupMember_Allowed(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            DirectShape a = null!, b = null!; View3D v = null!;
            Fixtures.Tx(doc, () =>
            {
                a = Fixtures.Box(doc, new XYZ(0, 0, 0), new XYZ(1, 1, 1));
                b = Fixtures.Box(doc, new XYZ(3, 0, 0), new XYZ(4, 1, 1));
                var g = doc.Create.NewGroup(new List<ElementId> { a.Id, b.Id });
                L($"Group {g.Id} members={g.GetMemberIds().Count} a.GroupId={a.GroupId}");
                v = Iso(doc);
            });
            Assert.That(a.CanBeHidden(v), Is.True, "member CanBeHidden");
            Fixtures.Tx(doc, () => v.HideElements(new List<ElementId> { a.Id }));
            L($"HideGroupMember: a.IsHidden={a.IsHidden(v)} b.IsHidden={b.IsHidden(v)}");
            Assert.That(a.IsHidden(v), Is.True);
            Assert.That(b.IsHidden(v), Is.False);
        }
        finally { doc.Close(false); }
    }

    private static readonly Guid SpikeSchemaGuid = new("5A1C3E77-0B2D-4E6F-9C11-2D3E4F5A6B7C");

    private static Schema SpikeSchema()
    {
        var s = Schema.Lookup(SpikeSchemaGuid);
        if (s != null) return s;
        var sb = new SchemaBuilder(SpikeSchemaGuid);
        sb.SetSchemaName("DID3DISO_Spike");
        sb.SetVendorId("DIDV");
        sb.SetReadAccessLevel(AccessLevel.Public);
        sb.SetWriteAccessLevel(AccessLevel.Public);
        sb.AddSimpleField("Key", typeof(string));
        return sb.Finish();
    }

    [Test]
    public void DuplicatedView_KeepsEntity(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var schema = SpikeSchema();
            View3D v = null!; View copy = null!;
            Fixtures.Tx(doc, () =>
            {
                v = Iso(doc);
                var e = new Entity(schema);
                e.Set("Key", "hello");
                v.SetEntity(e);
            });
            Fixtures.Tx(doc, () => copy = (View)doc.GetElement(v.Duplicate(ViewDuplicateOption.Duplicate)));
            var ce = copy.GetEntity(schema);
            bool has = ce.IsValid();
            L($"Duplicate copies entity: {has}{(has ? " value=" + ce.Get<string>("Key") : "")}");
            Assert.That(has, Is.True);
            Assert.That(ce.Get<string>("Key"), Is.EqualTo("hello"));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void ClosedShell_ZRange(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room r = null!;
            Fixtures.Tx(doc, () => r = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15));
            var shell = r.ClosedShell;
            var bb = shell.GetBoundingBox();
            L($"ClosedShell: level={lvl.Name} elev={lvl.Elevation} area={r.Area} limitOffset={r.LimitOffset} upper={r.UpperLimit?.Name} bbMin={bb.Min} bbMax={bb.Max}");
            Assert.That(r.Area, Is.GreaterThan(0));
            Assert.That(bb.Min.Z, Is.EqualTo(lvl.Elevation).Within(Eps));
            Assert.That(bb.Max.Z, Is.GreaterThan(bb.Min.Z));
        }
        finally { doc.Close(false); }
    }
}
