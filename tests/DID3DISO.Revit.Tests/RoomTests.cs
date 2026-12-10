using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using DID3DISO.Core;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

public class RoomTests
{
    private const double Eps = 1e-6;
    private static readonly string Log = Path.Combine(Path.GetTempPath(), "did3diso-room.log");
    static RoomTests() { try { File.WriteAllText(Log, ""); } catch { } }
    private static void L(string s) { File.AppendAllText(Log, s + "\n"); TestContext.WriteLine(s); }

    /// <summary>Deletes warnings (e.g. "Room is not in a properly enclosed region") so no dialog blocks the test Revit.</summary>
    private sealed class DropWarnings : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            foreach (var f in fa.GetFailureMessages())
                if (f.GetSeverity() == FailureSeverity.Warning) fa.DeleteWarning(f);
            return FailureProcessingResult.Continue;
        }
    }

    private static ViewPlan PlanOf(Document doc, Level lvl) =>
        new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>()
            .First(v => !v.IsTemplate && v.GenLevel?.Id == lvl.Id);

    /// <summary>Half thickness of the fixture walls: Finish boundaries sit on the wall interior faces.</summary>
    private static double HalfWall(Document doc) =>
        new FilteredElementCollector(doc).OfClass(typeof(Wall)).Cast<Wall>().First().Width / 2;

    private static (double MinX, double MinY, double MaxX, double MaxY) Bbox(IReadOnlyList<Vec2> pts) =>
        (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));

    [Test]
    public void Resolve_TagAndRoomOfSameRoom_Dedups(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room r = null!; RoomTag tag = null!;
            Fixtures.Tx(doc, () =>
            {
                r = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15);
                tag = doc.Create.NewRoomTag(new LinkElementId(r.Id), new UV(10, 7.5), PlanOf(doc, lvl).Id);
            });
            var report = new RunReport();
            var targets = RoomResolver.Resolve(doc, new[] { tag.Id, r.Id }, report);
            Assert.That(targets, Has.Count.EqualTo(1));
            Assert.That(targets[0].Key, Is.EqualTo(r.UniqueId));
            Assert.That(targets[0].Link, Is.Null);
            Assert.That(targets[0].Room.Id, Is.EqualTo(r.Id));
            Assert.That(targets[0].Label, Is.EqualTo($"{r.Number} {r.get_Parameter(BuiltInParameter.ROOM_NAME).AsString()}"));
            Assert.That(report.Items, Is.Empty);
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Resolve_UnenclosedRoom_IsSkippedWithReason(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room open = null!, unplaced = null!; Wall other = null!;
            using (var t = new Transaction(doc, "unenclosed"))
            {
                var fho = t.GetFailureHandlingOptions();
                fho.SetFailuresPreprocessor(new DropWarnings());
                t.SetFailureHandlingOptions(fho);
                t.Start();
                open = doc.Create.NewRoom(lvl, new UV(50, 50));
                var phase = doc.Phases.Cast<Phase>().Last();
                unplaced = doc.Create.NewRoom(phase);
                other = Wall.Create(doc, Line.CreateBound(new XYZ(100, 0, 0), new XYZ(110, 0, 0)), lvl.Id, false);
                t.Commit();
            }
            var report = new RunReport();
            var targets = RoomResolver.Resolve(doc, new[] { open.Id, unplaced.Id, other.Id }, report);
            Assert.That(targets, Is.Empty);
            Assert.That(report.Items, Has.Count.EqualTo(2), "the wall is ignored silently");
            L("Unenclosed: " + string.Join("; ", report.Items.Select(i => $"{i.Label} {i.Kind} {i.Reason}")) + $" openArea={open.Area} unplacedLoc={unplaced.Location}");
            Assert.That(report.Items.All(i => i.Kind == ResultKind.Skipped), Is.True);
            Assert.That(report.Items.Select(i => i.Reason), Is.EquivalentTo(new[] { "Room is not enclosed", "Room is not placed" }));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Read_RectRoom_OuterAndZ(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room r = null!;
            Fixtures.Tx(doc, () => r = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15));
            var t = RoomResolver.Resolve(doc, new[] { r.Id }, new RunReport()).Single();
            var shape = RoomGeometry.Read(t);
            Assert.That(shape, Is.Not.Null);
            double h = HalfWall(doc);
            var (x0, y0, x1, y1) = Bbox(shape!.Outer);
            L($"Rect: half={h} outer={x0},{y0}..{x1},{y1} Z={shape.MinZ}..{shape.MaxZ} ids={shape.BoundaryIds.Count} pts={shape.Outer.Count}");
            // Finish boundary = wall interior faces (walls sit on the 0..20 x 0..15 centreline).
            Assert.That(x0, Is.EqualTo(0 + h).Within(Eps));
            Assert.That(y0, Is.EqualTo(0 + h).Within(Eps));
            Assert.That(x1, Is.EqualTo(20 - h).Within(Eps));
            Assert.That(y1, Is.EqualTo(15 - h).Within(Eps));
            Assert.That(shape.Loops, Has.Count.EqualTo(1));
            Assert.That(shape.MinZ, Is.EqualTo(lvl.Elevation).Within(Eps));
            Assert.That(shape.MaxZ, Is.EqualTo(lvl.Elevation + r.LimitOffset).Within(Eps));
            Assert.That(shape.BoundaryIds, Has.Count.EqualTo(4));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Read_RoomWithColumnHole_OuterIsLargestLoop(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room r = null!;
            Fixtures.Tx(doc, () =>
            {
                void Square(double a, double b)
                {
                    var p = new[] { new XYZ(a, a, 0), new XYZ(b, a, 0), new XYZ(b, b, 0), new XYZ(a, b, 0) };
                    for (int i = 0; i < 4; i++)
                        Wall.Create(doc, Line.CreateBound(p[i], p[(i + 1) % 4]), lvl.Id, false);
                }
                Square(0, 20);
                Square(9, 11);
                doc.Regenerate();
                r = doc.Create.NewRoom(lvl, new UV(4, 4));
            });
            var t = RoomResolver.Resolve(doc, new[] { r.Id }, new RunReport()).Single();
            var shape = RoomGeometry.Read(t);
            Assert.That(shape, Is.Not.Null);
            double h = HalfWall(doc);
            var (x0, y0, x1, y1) = Bbox(shape!.Outer);
            L($"Hole: half={h} loops={shape.Loops.Count} outer={x0},{y0}..{x1},{y1} ids={shape.BoundaryIds.Count}");
            Assert.That(shape.Loops, Has.Count.EqualTo(2));
            Assert.That(x0, Is.EqualTo(0 + h).Within(Eps));
            Assert.That(y0, Is.EqualTo(0 + h).Within(Eps));
            Assert.That(x1, Is.EqualTo(20 - h).Within(Eps));
            Assert.That(y1, Is.EqualTo(20 - h).Within(Eps));
            // First loop is the outer one.
            var first = shape.Loops[0].SelectMany(c => c.Tessellate()).ToList();
            Assert.That(first.Max(p => p.X), Is.EqualTo(20 - h).Within(Eps));
            Assert.That(shape.BoundaryIds, Has.Count.EqualTo(8));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void FromKey_RoundTrip(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room r = null!;
            Fixtures.Tx(doc, () => r = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15));
            var t = RoomResolver.Resolve(doc, new[] { r.Id }, new RunReport()).Single();
            var back = RoomResolver.FromKey(doc, t.Key);
            Assert.That(back, Is.Not.Null);
            Assert.That(back!.Key, Is.EqualTo(t.Key));
            Assert.That(back.Room.Id, Is.EqualTo(r.Id));
            Assert.That(back.Label, Is.EqualTo(t.Label));
            Assert.That(back.ToHost.IsIdentity, Is.True);
            Assert.That(RoomResolver.FromKey(doc, "no-such-key"), Is.Null);
            Assert.That(RoomResolver.FromKey(doc, "no-link|no-room"), Is.Null);
        }
        finally { doc.Close(false); }
    }
}
