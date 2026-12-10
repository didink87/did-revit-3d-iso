using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using DID3DISO.Core;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

public class IsoServiceTests
{
    /// <summary>Progress sink that reports cancelled once <see cref="CancelAfter"/> items are done.</summary>
    private sealed class FakeSink : IProgressSink
    {
        public int CancelAfter { get; init; } = int.MaxValue;
        public List<(int Done, int Total, string Label)> Reports { get; } = new();
        public void Report(int done, int total, string label) => Reports.Add((done, total, label));
        public bool IsCancelled => Reports.Count >= CancelAfter;
    }

    private static RoomTarget Target(Document doc, Room room) => RoomResolver.FromKey(doc, room.UniqueId)
        ?? throw new InvalidOperationException("room does not resolve");

    private static RoomResult Run(Document doc, Room room, IsoSettings s)
    {
        RoomResult r = null!;
        Fixtures.Tx(doc, () => r = IsoService.CreateOrUpdate(doc, Target(doc, room), s));
        return r;
    }

    private static View3D ViewOf(Document doc, RoomResult r) =>
        (View3D)doc.GetElement(new ElementId(r.ViewId ?? throw new InvalidOperationException("no view id")));

    private static DirectShape Furniture(Document doc, double x0, double y0, double x1, double y1) =>
        Fixtures.Box(doc, new XYZ(x0, y0, 0), new XYZ(x1, y1, 3));

    private static IList<Wall> Walls(Document doc, Level lvl, bool closed, params (double X, double Y)[] pts)
    {
        var walls = new List<Wall>();
        int n = closed ? pts.Length : pts.Length - 1;
        for (int i = 0; i < n; i++)
        {
            var a = pts[i]; var b = pts[(i + 1) % pts.Length];
            walls.Add(Wall.Create(doc, Line.CreateBound(new XYZ(a.X, a.Y, lvl.Elevation), new XYZ(b.X, b.Y, lvl.Elevation)), lvl.Id, false));
        }
        return walls;
    }

    /// <summary>L-shaped room A (with furniture fa) and a room in its notch holding n1 and n2 (inside A's box, outside its prism).</summary>
    private static (Room A, DirectShape Fa, DirectShape N1, DirectShape N2) LRooms(Document doc)
    {
        var lvl = Fixtures.FirstLevel(doc);
        Room a = null!; DirectShape fa = null!, n1 = null!, n2 = null!;
        Fixtures.Tx(doc, () =>
        {
            Walls(doc, lvl, true, (0, 0), (20, 0), (20, 10), (10, 10), (10, 20), (0, 20));
            Walls(doc, lvl, false, (20, 10), (20, 20), (10, 20));
            doc.Regenerate();
            a = doc.Create.NewRoom(lvl, new UV(5, 5));
            doc.Create.NewRoom(lvl, new UV(15, 15));
            fa = Furniture(doc, 3, 3, 5, 5);
            n1 = Furniture(doc, 14, 14, 16, 16);
            n2 = Furniture(doc, 16.5, 16.5, 18, 18);
        });
        return (a, fa, n1, n2);
    }

    private static int IsoViewCount(Document doc) => IsoStorage.FindViews(doc).Count;

    [Test]
    public void Create_RectRoom_CreatesOneView_WithBoxAndRecord(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15));
            var s = new IsoSettings();
            var r = Run(doc, room, s);

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Created), r.Reason);
            Assert.That(r.Reason, Is.Null);
            var v = ViewOf(doc, r);
            Assert.That(v.Name, Is.EqualTo("3D ISO - 1 Room"));
            Assert.That(v.IsSectionBoxActive, Is.True);
            var sb = v.GetSectionBox();
            var c = sb.Transform.OfPoint((sb.Min + sb.Max) / 2);
            Assert.That(c.X, Is.EqualTo(10).Within(0.01));
            Assert.That(c.Y, Is.EqualTo(7.5).Within(0.01));

            var rec = IsoStorage.Read(v);
            Assert.That(rec, Is.Not.Null);
            Assert.That(rec!.RoomKey, Is.EqualTo(room.UniqueId));
            Assert.That(rec.Settings, Is.EqualTo(s));
            Assert.That(IsoViewCount(doc), Is.EqualTo(1));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Create_Twice_UpdatesSameView_NoDuplicate(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15));
            var first = Run(doc, room, new IsoSettings());
            var fwd1 = ViewOf(doc, first).GetOrientation().ForwardDirection;

            var nw = new IsoSettings { Viewpoint = Viewpoint.NW };
            var second = Run(doc, room, nw);

            Assert.That(second.Kind, Is.EqualTo(ResultKind.Updated), second.Reason);
            Assert.That(second.ViewId, Is.EqualTo(first.ViewId));
            Assert.That(IsoViewCount(doc), Is.EqualTo(1));
            var v = ViewOf(doc, second);
            Assert.That(v.Name, Is.EqualTo("3D ISO - 1 Room"));
            var fwd2 = v.GetOrientation().ForwardDirection;
            Assert.That(fwd2.IsAlmostEqualTo(fwd1), Is.False, "orientation changed");
            var (expected, _) = IsoOrientation.Compute(Viewpoint.NW, 0);
            Assert.That(fwd2.IsAlmostEqualTo(new XYZ(expected.X, expected.Y, expected.Z), 1e-6), Is.True, $"forward {fwd2}");
            Assert.That(IsoStorage.Read(v)!.Settings.Viewpoint, Is.EqualTo(Viewpoint.NW));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Create_NameTaken_AppendsSuffix(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () =>
            {
                room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15);
                room.Number = "101";
                IsoViewFactory.CreateView(doc, "3D ISO - 101 Room");
            });
            var r = Run(doc, room, new IsoSettings());

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Created), r.Reason);
            Assert.That(ViewOf(doc, r).Name, Is.EqualTo("3D ISO - 101 Room (2)"));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Create_TemplateMissing_CreatedWithReason(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15));
            var r = Run(doc, room, new IsoSettings { ViewTemplateName = "Nope" });

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Created));
            Assert.That(r.Reason, Is.EqualTo("Template 'Nope' not found"));
            Assert.That(ViewOf(doc, r).IsSectionBoxActive, Is.True);
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Create_UnenclosedRoom_SkippedNoBoundary(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = doc.Create.NewRoom(Fixtures.FirstLevel(doc), new UV(50, 50)));
            var r = Run(doc, room, new IsoSettings());

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Skipped));
            Assert.That(r.Reason, Is.EqualTo("Room has no boundary"));
            Assert.That(IsoViewCount(doc), Is.EqualTo(0));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Create_OffsetsLeaveNoHeight_Skipped(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15));
            var r = Run(doc, room, new IsoSettings { BottomOffsetMm = 0, TopOffsetMm = -5000 });

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Skipped));
            Assert.That(r.Reason, Is.EqualTo("Top and bottom offsets leave no height."));
            Assert.That(IsoViewCount(doc), Is.EqualTo(0));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void BoxOnly_HidesNothing(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var (a, fa, n1, n2) = LRooms(doc);
            var r = Run(doc, a, new IsoSettings { Mode = IsoMode.BoxOnly });

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Created), r.Reason);
            var v = ViewOf(doc, r);
            Assert.That(IsoStorage.Read(v)!.HiddenIds, Is.Empty);
            Assert.That(n1.IsHidden(v) || n2.IsHidden(v) || fa.IsHidden(v), Is.False);
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void IsolateThenBoxOnly_UnhidesStored_StoresEmpty(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var (a, fa, n1, n2) = LRooms(doc);
            var first = Run(doc, a, new IsoSettings());
            var v = ViewOf(doc, first);
            Assert.That(n1.IsHidden(v) && n2.IsHidden(v), Is.True, "isolate hides notch furniture");
            Assert.That(IsoStorage.Read(v)!.HiddenIds, Does.Contain(n1.Id).And.Contain(n2.Id));
            Assert.That(fa.IsHidden(v), Is.False);

            var second = Run(doc, a, new IsoSettings { Mode = IsoMode.BoxOnly });
            Assert.That(second.Kind, Is.EqualTo(ResultKind.Updated), second.Reason);
            Assert.That(second.ViewId, Is.EqualTo(first.ViewId));
            Assert.That(n1.IsHidden(v) || n2.IsHidden(v), Is.False, "stored ids unhidden");
            Assert.That(IsoStorage.Read(v)!.HiddenIds, Is.Empty);
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Refresh_KeepsUserHiddenElement(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var (a, fa, n1, n2) = LRooms(doc);
            var created = Run(doc, a, new IsoSettings());
            var v = ViewOf(doc, created);
            Assert.That(n1.IsHidden(v) && n2.IsHidden(v), Is.True, "notch furniture hidden");

            // User hides A's own furniture by hand and moves n1 into room A.
            Fixtures.Tx(doc, () =>
            {
                v.HideElements(new[] { fa.Id });
                ElementTransformUtils.MoveElement(doc, n1.Id, new XYZ(-8, -8, 0));
            });

            RoomResult r = null!;
            Fixtures.Tx(doc, () => r = IsoService.Refresh(doc, v));

            Assert.That(r.Kind, Is.EqualTo(ResultKind.Updated), r.Reason);
            Assert.That(r.ViewId, Is.EqualTo(v.Id.Value));
            Assert.That(n1.IsHidden(v), Is.False, "moved furniture unhidden");
            Assert.That(fa.IsHidden(v), Is.True, "hand-hidden element stays hidden");
            Assert.That(n2.IsHidden(v), Is.True, "outside furniture still hidden");
            var rec = IsoStorage.Read(v)!;
            Assert.That(rec.HiddenIds, Does.Contain(n2.Id));
            Assert.That(rec.HiddenIds, Does.Not.Contain(n1.Id));
            Assert.That(rec.HiddenIds, Does.Not.Contain(fa.Id), "user hides are never stored");
            Assert.That(IsoViewCount(doc), Is.EqualTo(1));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Refresh_DeletedRoom_Skipped(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15));
            var v = ViewOf(doc, Run(doc, room, new IsoSettings()));
            Fixtures.Tx(doc, () => doc.Delete(room.Id));

            RoomResult r = null!;
            Fixtures.Tx(doc, () => r = IsoService.Refresh(doc, v));
            Assert.That(r.Kind, Is.EqualTo(ResultKind.Skipped));
            Assert.That(r.Reason, Is.EqualTo("Room no longer exists"));
            Assert.That(v.IsValidObject, Is.True, "view left as is");

            View3D plain = null!;
            Fixtures.Tx(doc, () => plain = IsoViewFactory.CreateView(doc, "Plain 3D"));
            Fixtures.Tx(doc, () => r = IsoService.Refresh(doc, plain));
            Assert.That(r.Kind, Is.EqualTo(ResultKind.Skipped));
            Assert.That(r.Reason, Is.EqualTo("Not a DID3DISO view"));
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void RunBatch_CancelAfterFirst_KeepsFirst_OneUndo(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room a = null!, b = null!;
            Fixtures.Tx(doc, () =>
            {
                a = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15);
                b = Fixtures.RectRoom(doc, lvl, 30, 0, 45, 15);
            });
            var targets = new[] { Target(doc, a), Target(doc, b) };
            var sink = new FakeSink { CancelAfter = 1 };
            var s = new IsoSettings();

            var report = IsoService.RunBatch(doc, "DID3DISO: Create 3D Iso", targets, t => t.Label,
                t => IsoService.CreateOrUpdate(doc, t, s), sink);

            Assert.That(report.Cancelled, Is.True);
            Assert.That(report.Items, Has.Count.EqualTo(1));
            Assert.That(report.Items[0].Kind, Is.EqualTo(ResultKind.Created), report.Items[0].Reason);
            Assert.That(sink.Reports, Is.EqualTo(new[] { (1, 2, targets[0].Label) }));
            Assert.That(doc.IsModifiable, Is.False, "group closed");
            Assert.That(IsoViewCount(doc), Is.EqualTo(1), "first view kept (group assimilated)");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void RunBatch_OneFails_OthersCommit(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room a = null!, b = null!;
            Fixtures.Tx(doc, () =>
            {
                a = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15);
                b = Fixtures.RectRoom(doc, lvl, 30, 0, 45, 15);
            });
            var items = new[] { Target(doc, a), Target(doc, b), Target(doc, b) };
            var s = new IsoSettings();
            int i = 0;

            var report = IsoService.RunBatch(doc, "DID3DISO: Create 3D Iso", items, t => t.Label, t =>
            {
                if (i++ == 1)
                {
                    IsoViewFactory.CreateView(doc, "Junk view");
                    throw new InvalidOperationException("boom");
                }
                return IsoService.CreateOrUpdate(doc, t, s);
            }, new FakeSink());

            Assert.That(report.Cancelled, Is.False);
            Assert.That(report.Items.Select(x => x.Kind),
                Is.EqualTo(new[] { ResultKind.Created, ResultKind.Failed, ResultKind.Created }));
            Assert.That(report.Items[1].Reason, Is.EqualTo("boom"));
            Assert.That(report.Items[1].Label, Is.EqualTo(items[1].Label));
            Assert.That(IsoViewCount(doc), Is.EqualTo(2));
            var names = new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().Select(v => v.Name);
            Assert.That(names, Does.Not.Contain("Junk view"), "failed item rolled back");
            Assert.That(doc.IsModifiable, Is.False);
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void RunBatch_NothingCommitted_LeavesDocUnchanged(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var report = IsoService.RunBatch(doc, "DID3DISO: Create 3D Iso", new[] { 1, 2 }, x => "item " + x, x =>
            {
                IsoViewFactory.CreateView(doc, "Junk " + x);
                throw new InvalidOperationException("fail " + x);
            }, new FakeSink());

            Assert.That(report.Items.Select(x => x.Kind), Is.EqualTo(new[] { ResultKind.Failed, ResultKind.Failed }));
            Assert.That(IsoViewCount(doc), Is.EqualTo(0));
            Assert.That(new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View>().Select(v => v.Name),
                Has.None.StartsWith("Junk"));
        }
        finally { doc.Close(false); }
    }
    [Test]
    public void LockedView_UpdateAndRefresh_KeepCamera_ApplyBox(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var (room, _, n1, n2) = LRooms(doc);
            var v = ViewOf(doc, Run(doc, room, new IsoSettings()));
            Assert.That(n1.IsHidden(v) && n2.IsHidden(v), Is.True, "notch furniture hidden");
            Fixtures.Tx(doc, () =>
            {
                v.SaveOrientationAndLock();
                ElementTransformUtils.MoveElement(doc, n1.Id, new XYZ(-8, -8, 0)); // n1 moves into room A
            });
            Assert.That(v.IsLocked, Is.True, "view locked");
            var eye = v.GetOrientation().EyePosition;
            var fwd = v.GetOrientation().ForwardDirection;
            double width0 = v.GetSectionBox().Max.X - v.GetSectionBox().Min.X;

            var r = Run(doc, room, new IsoSettings { Viewpoint = Viewpoint.NW, SideMarginMm = 1000 });
            Assert.That(r.Kind, Is.EqualTo(ResultKind.Updated), r.Reason);
            Assert.That(r.Reason, Does.Contain("View is locked; camera kept"));
            Assert.That(v.IsLocked, Is.True, "still locked");
            Assert.That(v.GetOrientation().ForwardDirection.IsAlmostEqualTo(fwd), Is.True, "camera kept");
            Assert.That(v.GetOrientation().EyePosition.IsAlmostEqualTo(eye), Is.True, "eye kept");
            double width1 = v.GetSectionBox().Max.X - v.GetSectionBox().Min.X;
            TestContext.WriteLine($"Locked: width0={width0} width1={width1} reason={r.Reason}");
            Assert.That(width1, Is.GreaterThan(width0 + 1), "section box applied on the locked view");
            Assert.That(n1.IsHidden(v), Is.False, "stored hides undone on the locked view");
            Assert.That(n2.IsHidden(v), Is.True, "isolation applied on the locked view");

            Fixtures.Tx(doc, () => r = IsoService.Refresh(doc, v));
            Assert.That(r.Kind, Is.EqualTo(ResultKind.Updated), r.Reason);
            Assert.That(r.Reason, Does.Contain("View is locked; camera kept"));

            var withTemplate = Run(doc, room, new IsoSettings { ViewTemplateName = "No such template" });
            Assert.That(withTemplate.Kind, Is.EqualTo(ResultKind.Updated), withTemplate.Reason);
            Assert.That(withTemplate.Reason, Does.Contain("Template 'No such template' not found"));
            Assert.That(withTemplate.Reason, Does.Contain("View is locked; camera kept"));

            // An existing template is applied to the locked view too.
            View3D plain = null!;
            Fixtures.Tx(doc, () =>
            {
                plain = IsoViewFactory.CreateView(doc, "Template source");
                plain.CreateViewTemplate().Name = "Iso test template";
            });
            var templated = Run(doc, room, new IsoSettings { ViewTemplateName = "Iso test template" });
            Assert.That(templated.Kind, Is.EqualTo(ResultKind.Updated), templated.Reason);
            Assert.That(templated.Reason, Is.EqualTo("View is locked; camera kept"));
            Assert.That(v.GetOrientation().ForwardDirection.IsAlmostEqualTo(fwd), Is.True, "camera kept after template");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Refresh_CorruptStoredSettings_Skipped(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            Room room = null!;
            Fixtures.Tx(doc, () => room = Fixtures.RectRoom(doc, Fixtures.FirstLevel(doc), 0, 0, 20, 15));
            var v = ViewOf(doc, Run(doc, room, new IsoSettings { Viewpoint = Viewpoint.NW }));
            Assert.That(IsoStorage.Read(v)!.SettingsValid, Is.True);
            var fwd = v.GetOrientation().ForwardDirection;
            Fixtures.Tx(doc, () =>
            {
                var e = v.GetEntity(Autodesk.Revit.DB.ExtensibleStorage.Schema.Lookup(IsoStorage.SchemaGuid));
                e.Set("SettingsJson", "{ corrupt");
                v.SetEntity(e);
            });
            Assert.That(IsoStorage.Read(v)!.SettingsValid, Is.False);

            RoomResult r = null!;
            Fixtures.Tx(doc, () => r = IsoService.Refresh(doc, v));
            Assert.That(r.Kind, Is.EqualTo(ResultKind.Skipped));
            Assert.That(r.Reason, Is.EqualTo("Stored settings unreadable"));
            Assert.That(v.GetOrientation().ForwardDirection.IsAlmostEqualTo(fwd), Is.True, "view untouched");
        }
        finally { doc.Close(false); }
    }
    [Test]
    public void RunBatch_AllSkipped_RollsBackGroup(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            // Each item commits a change but reports Skipped: the group must not be kept (no empty/stray Undo entry).
            var report = IsoService.RunBatch(doc, "DID3DISO: Refresh 3D Iso", new[] { 1, 2 }, x => "item " + x, x =>
            {
                IsoViewFactory.CreateView(doc, "Probe " + x);
                return new RoomResult("item " + x, ResultKind.Skipped, "skip");
            }, new FakeSink());

            Assert.That(report.Items.Select(x => x.Kind), Is.EqualTo(new[] { ResultKind.Skipped, ResultKind.Skipped }));
            Assert.That(new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View>().Select(v => v.Name),
                Has.None.StartsWith("Probe"), "group rolled back");
        }
        finally { doc.Close(false); }
    }
}
