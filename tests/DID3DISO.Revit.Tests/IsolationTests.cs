using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using DID3DISO.Core;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

public class IsolationTests
{
    private static readonly double Margin = DID3DISO.Core.Units.MmToFeet(300);
    private static readonly double Bottom = DID3DISO.Core.Units.MmToFeet(150);
    private static readonly double Top = DID3DISO.Core.Units.MmToFeet(-50);

    /// <summary>Walls along consecutive points (closed polyline when <paramref name="closed"/>).</summary>
    private static List<Wall> Walls(Document doc, Level lvl, bool closed, params (double X, double Y)[] pts)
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

    private static DirectShape Furniture(Document doc, double x0, double y0, double x1, double y1) =>
        Fixtures.Box(doc, new XYZ(x0, y0, 0), new XYZ(x1, y1, 3));

    /// <summary>Reads the room, fits the box (side margin + <paramref name="extraBoxFt"/>) and builds the iso view with that section box.</summary>
    private static (View3D View, RoomShape Shape, BoxSpec Box) Setup(Document doc, Room room, double extraBoxFt = 0)
    {
        var target = RoomResolver.Resolve(doc, new[] { room.Id }, new RunReport()).Single();
        var shape = RoomGeometry.Read(target) ?? throw new InvalidOperationException("no room shape");
        var box = BoxFitter.Fit(shape.Outer, shape.MinZ, shape.MaxZ, Margin + extraBoxFt, Bottom, Top);
        View3D view = null!;
        Fixtures.Tx(doc, () =>
        {
            view = IsoViewFactory.CreateView(doc, "Iso " + room.Id);
            IsoViewFactory.ApplySectionBox(view, box);
        });
        return (view, shape, box);
    }

    /// <summary>True when the model bbox of the element lies entirely outside the section box (separated on a box axis).</summary>
    private static bool OutsideBox(Element e, BoxSpec box)
    {
        var bb = e.get_BoundingBox(null);
        if (bb is null) return true;
        double c = Math.Cos(box.AngleRad), s = Math.Sin(box.AngleRad);
        var local = new List<(double X, double Y, double Z)>();
        foreach (var x in new[] { bb.Min.X, bb.Max.X })
        foreach (var y in new[] { bb.Min.Y, bb.Max.Y })
        foreach (var z in new[] { bb.Min.Z, bb.Max.Z })
        {
            double dx = x - box.Center.X, dy = y - box.Center.Y;
            local.Add((dx * c + dy * s, -dx * s + dy * c, z));
        }
        return local.All(p => p.X > box.LocalMax.X) || local.All(p => p.X < box.LocalMin.X)
            || local.All(p => p.Y > box.LocalMax.Y) || local.All(p => p.Y < box.LocalMin.Y)
            || local.All(p => p.Z > box.LocalMax.Z) || local.All(p => p.Z < box.LocalMin.Z);
    }

    /// <summary>Ruling R1: not visible = in the hide set or clipped away entirely by the section box.</summary>
    private static void AssertNotVisible(Document doc, ICollection<ElementId> hide, ElementId id, BoxSpec box, string what) =>
        Assert.That(hide.Contains(id) || OutsideBox(doc.GetElement(id), box), Is.True, $"{what} ({id}) is visible");

    private static void HideAll(Document doc, View3D view, ICollection<ElementId> hide)
    {
        if (hide.Count > 0) Fixtures.Tx(doc, () => view.HideElements(hide));
    }

    [Test]
    public void Isolate_KeepsSharedWall_HidesNeighbourFurniture(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            List<Wall> outer = null!; Wall shared = null!; Room a = null!;
            DirectShape fa = null!, fb = null!;
            Fixtures.Tx(doc, () =>
            {
                outer = Walls(doc, lvl, true, (0, 0), (35, 0), (35, 15), (0, 15));
                shared = Walls(doc, lvl, false, (20, 0), (20, 15))[0];
                doc.Regenerate();
                a = doc.Create.NewRoom(lvl, new UV(10, 7.5));
                doc.Create.NewRoom(lvl, new UV(27.5, 7.5));
                fa = Furniture(doc, 5, 5, 8, 8);
                fb = Furniture(doc, 25, 5, 28, 8);
            });
            var (view, shape, box) = Setup(doc, a);
            var hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            TestContext.WriteLine($"Shared: hide=[{string.Join(",", hide)}] shared={shared.Id} fa={fa.Id} fb={fb.Id} far={outer[1].Id}");

            Assert.That(hide, Does.Not.Contain(shared.Id), "shared wall");
            Assert.That(hide, Does.Not.Contain(fa.Id), "A's furniture");
            Assert.That(hide, Does.Not.Contain(outer[0].Id), "bottom wall bounds A");
            AssertNotVisible(doc, hide, fb.Id, box, "B's furniture");
            AssertNotVisible(doc, hide, outer[1].Id, box, "B's far wall x=35");
            HideAll(doc, view, hide);
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Isolate_LRoom_HidesFurnitureInNotchNeighbour(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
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
            var (view, shape, box) = Setup(doc, a);
            Assert.That(Geometry2D.Contains(box.WorldFootprint(), new Vec2(15, 15)), Is.True, "notch lies inside the box");

            var hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            TestContext.WriteLine($"L: hide=[{string.Join(",", hide)}] fa={fa.Id} n1={n1.Id} n2={n2.Id}");
            Assert.That(hide, Does.Contain(n1.Id), "notch furniture");
            Assert.That(hide, Does.Contain(n2.Id), "second notch furniture");
            Assert.That(hide, Does.Not.Contain(fa.Id), "A's furniture");

            // R2: an element the user hid by hand is never part of the hide set.
            Fixtures.Tx(doc, () => view.HideElements(new[] { n2.Id }));
            hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            Assert.That(hide, Does.Contain(n1.Id));
            Assert.That(hide, Does.Not.Contain(n2.Id), "hand-hidden element");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void ArcRoom_KeepsArcWall(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room a = null!; Wall arcWall = null!; DirectShape bulge = null!, corner = null!;
            Fixtures.Tx(doc, () =>
            {
                Walls(doc, lvl, false, (20, 15), (20, 0), (0, 0), (0, 15));
                // Circle centre (10, 7.5), R 12.5; apex (10, 20).
                arcWall = Wall.Create(doc, Arc.Create(new XYZ(0, 15, 0), new XYZ(20, 15, 0), new XYZ(10, 20, 0)), lvl.Id, false);
                doc.Regenerate();
                a = doc.Create.NewRoom(lvl, new UV(10, 7.5));
                bulge = Furniture(doc, 9, 17.5, 11, 19);
                corner = Furniture(doc, 0.5, 19, 1.5, 20);
            });
            var (view, shape, box) = Setup(doc, a);
            Assert.That(Geometry2D.Contains(box.WorldFootprint(), new Vec2(10, 20)), Is.True, "arc apex inside box footprint");

            var hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            TestContext.WriteLine($"Arc: hide=[{string.Join(",", hide)}] arc={arcWall.Id} bulge={bulge.Id} corner={corner.Id}");
            Assert.That(hide, Does.Not.Contain(arcWall.Id), "arc wall");
            Assert.That(hide, Does.Not.Contain(bulge.Id), "furniture in the arc bulge");
            Assert.That(hide, Does.Contain(corner.Id), "box corner beyond the arc");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void Group_HiddenOnlyWhenNoMemberKept(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room a = null!;
            DirectShape i1 = null!, i2 = null!, o1 = null!, o2 = null!, o3 = null!, o4 = null!;
            Group g1 = null!, g2 = null!, g3 = null!, g4 = null!;
            Fixtures.Tx(doc, () =>
            {
                a = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15);
                i1 = Furniture(doc, 5, 5, 7, 7);
                i2 = Furniture(doc, 10, 10, 11, 11);
                o1 = Furniture(doc, 25, 5, 26, 6);
                o2 = Furniture(doc, 25, 10, 26, 11);
                o3 = Furniture(doc, 27, 10, 28, 11);
                o4 = Furniture(doc, 27, 2, 28, 3);
            });
            Fixtures.Tx(doc, () =>
            {
                g1 = doc.Create.NewGroup(new[] { i1.Id, o1.Id });
                g2 = doc.Create.NewGroup(new[] { o2.Id, o3.Id });
                g4 = doc.Create.NewGroup(new[] { i2.Id });
            });
            Fixtures.Tx(doc, () => g3 = doc.Create.NewGroup(new[] { g4.Id, o4.Id }));

            // Box 10 ft wider than the prism so the outside members are candidates.
            var (view, shape, box) = Setup(doc, a, extraBoxFt: 10);
            var hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            TestContext.WriteLine($"Group: hide=[{string.Join(",", hide)}] g1={g1.Id} g2={g2.Id} g3={g3.Id} g4={g4.Id} i1={i1.Id} i2={i2.Id} o={o1.Id},{o2.Id},{o3.Id},{o4.Id}");

            Assert.That(hide, Does.Contain(o1.Id), "outside member of a kept group");
            Assert.That(hide, Does.Contain(o2.Id));
            Assert.That(hide, Does.Contain(o3.Id));
            Assert.That(hide, Does.Contain(o4.Id));
            // R4: a group with no kept member is hidden. Revit 2026 reports CanBeHidden(view) == false for model groups,
            // so it can only be in the hide set when Revit allows it; its members are hidden individually either way.
            Assert.That(hide.Contains(g2.Id) || !g2.CanBeHidden(view), Is.True, "group with no kept member");
            Assert.That(hide, Does.Not.Contain(i1.Id));
            Assert.That(hide, Does.Not.Contain(i2.Id));
            Assert.That(hide, Does.Not.Contain(g1.Id), "group with a kept member");
            Assert.That(hide, Does.Not.Contain(g4.Id), "nested group with a kept member");
            Assert.That(hide, Does.Not.Contain(g3.Id), "group whose nested group has a kept member");

            // Hiding a group together with its members must be accepted by Revit (Task 8 does exactly this).
            HideAll(doc, view, hide);
            Assert.That(o1.IsHidden(view) && o2.IsHidden(view) && o3.IsHidden(view) && o4.IsHidden(view), Is.True, "outside members hidden");
            Assert.That(i1.IsHidden(view) || i2.IsHidden(view), Is.False, "kept members visible");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void NeverHidesLevelsGridsRoomsOrLinks(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            Room a = null!, b = null!; Grid grid = null!;
            Fixtures.Tx(doc, () =>
            {
                a = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15);
                b = Fixtures.RectRoom(doc, lvl, 24, 0, 30, 15);
                grid = Grid.Create(doc, Line.CreateBound(new XYZ(-5, 7.5, 0), new XYZ(40, 7.5, 0)));
            });
            var bWalls = new FilteredElementCollector(doc).OfClass(typeof(Wall)).Cast<Wall>()
                .Where(w => w.get_BoundingBox(null).Min.X > 23).Select(w => w.Id).ToList();
            Assert.That(bWalls, Has.Count.EqualTo(4));

            var (view, shape, box) = Setup(doc, a, extraBoxFt: 12);
            var hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            TestContext.WriteLine($"Never: hide=[{string.Join(",", hide)}] lvl={lvl.Id} grid={grid.Id} a={a.Id} b={b.Id} bWalls={string.Join(",", bWalls)}");

            Assert.That(hide, Is.SupersetOf(bWalls), "neighbour walls are hidden");
            Assert.That(hide, Does.Not.Contain(lvl.Id));
            Assert.That(hide, Does.Not.Contain(grid.Id));
            Assert.That(hide, Does.Not.Contain(a.Id));
            Assert.That(hide, Does.Not.Contain(b.Id));
            var never = new[] { BuiltInCategory.OST_Levels, BuiltInCategory.OST_Grids, BuiltInCategory.OST_Rooms, BuiltInCategory.OST_RvtLinks };
            foreach (var id in hide)
            {
                var cat = doc.GetElement(id).Category;
                Assert.That(cat is not null && never.Contains(cat.BuiltInCategory), Is.False, $"{id} category {cat?.Name}");
            }
            HideAll(doc, view, hide);
        }
        finally { doc.Close(false); }
    }

    private const string GenericModelTemplate = @"C:\ProgramData\Autodesk\RVT 2026\Family Templates\English\Metric Generic Model.rft";

    /// <summary>Solid box extrusion 0..size x 0..size x 0..height in a family document. Call inside a transaction.</summary>
    private static void FamilyBox(Document fam, double size, double height)
    {
        var p = new[] { new XYZ(0, 0, 0), new XYZ(size, 0, 0), new XYZ(size, size, 0), new XYZ(0, size, 0) };
        var arr = new CurveArray();
        for (int i = 0; i < 4; i++) arr.Append(Line.CreateBound(p[i], p[(i + 1) % 4]));
        var profile = new CurveArrArray();
        profile.Append(arr);
        var sp = SketchPlane.Create(fam, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, XYZ.Zero));
        fam.FamilyCreate.NewExtrusion(true, profile, sp, height);
    }

    /// <summary>"Desk" family (2x2 ft) containing a shared nested "chair" (1x1 ft) placed at (+17, 0). Returns the .rfa path.</summary>
    private static string DeskWithSharedChair(Application app, string dir)
    {
        string chairPath = Path.Combine(dir, "DID Chair.rfa"), deskPath = Path.Combine(dir, "DID Desk.rfa");
        var chair = app.NewFamilyDocument(GenericModelTemplate);
        try
        {
            Fixtures.Tx(chair, () =>
            {
                chair.OwnerFamily.get_Parameter(BuiltInParameter.FAMILY_SHARED).Set(1);
                FamilyBox(chair, 1, 1.5);
            });
            chair.SaveAs(chairPath);
        }
        finally { chair.Close(false); }

        var desk = app.NewFamilyDocument(GenericModelTemplate);
        try
        {
            Fixtures.Tx(desk, () =>
            {
                FamilyBox(desk, 2, 2.5);
                desk.LoadFamily(chairPath, out Family chairFam);
                var sym = (FamilySymbol)desk.GetElement(chairFam.GetFamilySymbolIds().First());
                sym.Activate();
                desk.FamilyCreate.NewFamilyInstance(new XYZ(17, 0, 0), sym, Autodesk.Revit.DB.Structure.StructuralType.NonStructural);
            });
            desk.SaveAs(deskPath);
        }
        finally { desk.Close(false); }
        return deskPath;
    }

    [Test]
    public void NestedSharedComponent_FollowsParent(Application app)
    {
        string dir = Path.Combine(Path.GetTempPath(), "did3diso-nested-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var doc = Fixtures.NewDoc(app);
        try
        {
            var deskPath = DeskWithSharedChair(app, dir);
            var lvl = Fixtures.FirstLevel(doc);
            Room a = null!; FamilyInstance inDesk = null!, outDesk = null!;
            Fixtures.Tx(doc, () =>
            {
                a = Fixtures.RectRoom(doc, lvl, 0, 0, 20, 15);
                doc.LoadFamily(deskPath, out Family deskFam);
                var sym = (FamilySymbol)doc.GetElement(deskFam.GetFamilySymbolIds().First());
                sym.Activate();
                var st = Autodesk.Revit.DB.Structure.StructuralType.NonStructural;
                inDesk = doc.Create.NewFamilyInstance(new XYZ(5, 5, 0), sym, lvl, st);   // chair at x 22..23: outside the prism
                outDesk = doc.Create.NewFamilyInstance(new XYZ(5, 20, 0), sym, lvl, st); // desk and chair outside the prism
            });
            var inChair = inDesk.GetSubComponentIds().Single();
            var outChair = outDesk.GetSubComponentIds().Single();
            Assert.That(((FamilyInstance)doc.GetElement(inChair)).SuperComponent?.Id, Is.EqualTo(inDesk.Id), "chair is a shared nested component");

            var (view, shape, box) = Setup(doc, a, extraBoxFt: 10);
            Assert.That(OutsideBox(doc.GetElement(inChair), box), Is.False, "chair lies inside the box");
            var hide = Isolation.ComputeHideSet(doc, view, shape, box, Margin);
            TestContext.WriteLine($"Nested: hide=[{string.Join(",", hide)}] inDesk={inDesk.Id} inChair={inChair} outDesk={outDesk.Id} outChair={outChair}");

            Assert.That(hide, Does.Not.Contain(inDesk.Id), "desk inside the room");
            Assert.That(hide, Does.Not.Contain(inChair), "chair follows its kept desk although outside the prism");
            Assert.That(hide, Does.Contain(outDesk.Id), "desk outside the room");
            Assert.That(hide, Does.Contain(outChair), "chair follows its hidden desk");
            HideAll(doc, view, hide);
        }
        finally
        {
            doc.Close(false);
            try { Directory.Delete(dir, true); } catch { }
        }
    }
    private const string Lib = @"C:\ProgramData\Autodesk\RVT 2026\Libraries\English\US\";

    /// <summary>First symbol of <paramref name="cat"/> in the doc, else the first symbol of the library family at <paramref name="libFile"/>. Call inside a transaction.</summary>
    private static FamilySymbol SymbolOf(Document doc, BuiltInCategory cat, string libFile)
    {
        var sym = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(cat).Cast<FamilySymbol>().FirstOrDefault();
        if (sym is null)
        {
            Assert.That(File.Exists(Lib + libFile), Is.True, "library family " + libFile);
            doc.LoadFamily(Lib + libFile, out Family fam);
            sym = (FamilySymbol)doc.GetElement(fam.GetFamilySymbolIds().First());
        }
        if (!sym.IsActive) sym.Activate();
        return sym;
    }

    [Test]
    public void Isolate_SideMarginZero_KeepsDoorAndWindowHostedInBoundaryWall(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            List<Wall> walls = null!; Room a = null!; FamilyInstance door = null!, window = null!; DirectShape outside = null!;
            Fixtures.Tx(doc, () =>
            {
                walls = Walls(doc, lvl, true, (0, 0), (20, 0), (20, 15), (0, 15));
                // Thick walls (~2.5 ft): the window frame and door stay inside the wall, clear of the room prism.
                var thick = (WallType)walls[0].WallType.Duplicate("Thick test wall");
                var cs = thick.GetCompoundStructure();
                int core = cs.GetFirstCoreLayerIndex();
                cs.SetLayerWidth(core, cs.GetLayerWidth(core) + 2.0);
                thick.SetCompoundStructure(cs);
                foreach (var w in walls) w.ChangeTypeId(thick.Id);
                doc.Regenerate();
                a = doc.Create.NewRoom(lvl, new UV(10, 7.5));
                var st = Autodesk.Revit.DB.Structure.StructuralType.NonStructural;
                door = doc.Create.NewFamilyInstance(new XYZ(10, 0, lvl.Elevation), SymbolOf(doc, BuiltInCategory.OST_Doors, @"Doors\M_Door-Single-Panel.rfa"), walls[0], lvl, st);
                window = doc.Create.NewFamilyInstance(new XYZ(20, 7.5, lvl.Elevation + 3), SymbolOf(doc, BuiltInCategory.OST_Windows, @"Windows\M_Window-Fixed.rfa"), walls[1], lvl, st);
                outside = Furniture(doc, 22, 5, 22.5, 6); // just beyond the right wall's outer face, inside the enlarged box
            });

            // Isolation margin 0 (the user's side margin); the box is enlarged so the inserts are surely candidates.
            var target = RoomResolver.Resolve(doc, new[] { a.Id }, new RunReport()).Single();
            var shape = RoomGeometry.Read(target) ?? throw new InvalidOperationException("no room shape");
            var box = BoxFitter.Fit(shape.Outer, shape.MinZ, shape.MaxZ, 4, Bottom, Top);
            View3D view = null!;
            Fixtures.Tx(doc, () =>
            {
                view = IsoViewFactory.CreateView(doc, "Iso hosted");
                IsoViewFactory.ApplySectionBox(view, box);
            });
            Assert.That(OutsideBox(door, box) || OutsideBox(window, box) || OutsideBox(outside, box), Is.False, "door, window and control lie in the box");
            TestContext.WriteLine($"Wall width {walls[0].Width:F3} ft");

            var hide = Isolation.ComputeHideSet(doc, view, shape, box, 0);
            TestContext.WriteLine($"Hosted: hide=[{string.Join(",", hide)}] door={door.Id} window={window.Id} outside={outside.Id}");

            Assert.That(hide, Does.Not.Contain(door.Id), "door hosted in a boundary wall");
            Assert.That(hide, Does.Not.Contain(window.Id), "window hosted in a boundary wall");
            Assert.That(hide, Does.Not.Contain(walls[0].Id), "boundary wall");
            Assert.That(hide, Does.Contain(outside.Id), "element outside the room");
            HideAll(doc, view, hide);
        }
        finally { doc.Close(false); }
    }
}
