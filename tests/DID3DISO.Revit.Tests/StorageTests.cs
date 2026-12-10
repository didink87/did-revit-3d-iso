using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using DID3DISO.Core;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

public class StorageTests
{
    [Test]
    public void Storage_RoundTrip(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var lvl = Fixtures.FirstLevel(doc);
            var settings = new IsoSettings
            {
                Mode = IsoMode.BoxOnly,
                Viewpoint = Viewpoint.NW,
                SideMarginMm = 450,
                ViewTemplateName = "My 3D",
                NamePattern = "ISO {Number}",
            };
            View3D v = null!;
            IList<ElementId> hidden = null!;
            Fixtures.Tx(doc, () =>
            {
                var a = Fixtures.Box(doc, new XYZ(0, 0, 0), new XYZ(1, 1, 1));
                var b = Fixtures.Box(doc, new XYZ(2, 0, 0), new XYZ(3, 1, 1));
                hidden = new List<ElementId> { a.Id, b.Id };
                v = IsoViewFactory.CreateView(doc, "Storage Test");
                IsoStorage.Write(v, new IsoRecord("room-key-1", settings, hidden));
            });

            var r = IsoStorage.Read(v);
            Assert.That(r, Is.Not.Null);
            Assert.That(r!.RoomKey, Is.EqualTo("room-key-1"));
            Assert.That(r.Settings, Is.EqualTo(settings));
            Assert.That(r.HiddenIds, Is.EqualTo(hidden));

            Assert.That(IsoStorage.Read(PlanOf(doc, lvl)), Is.Null);
            Assert.That(IsoStorage.FindViews(doc).Select(x => x.Id), Is.EqualTo(new[] { v.Id }));
        }
        finally { doc.Close(false); }
    }

    private static View PlanOf(Document doc, Level lvl) =>
        new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>()
            .First(p => !p.IsTemplate && p.GenLevel?.Id == lvl.Id);

    [Test]
    public void FindViews_ByKey_OrderedById(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            var s = new IsoSettings();
            View3D a = null!, b = null!, other = null!;
            Fixtures.Tx(doc, () =>
            {
                a = IsoViewFactory.CreateView(doc, "Key A1");
                other = IsoViewFactory.CreateView(doc, "Key B");
                b = IsoViewFactory.CreateView(doc, "Key A2");
                // Write in reverse id order so insertion order cannot satisfy the test by accident.
                IsoStorage.Write(b, new IsoRecord("key-a", s, new List<ElementId>()));
                IsoStorage.Write(other, new IsoRecord("key-b", s, new List<ElementId>()));
                IsoStorage.Write(a, new IsoRecord("key-a", s, new List<ElementId>()));
            });

            var found = IsoStorage.FindViews(doc, "key-a").Select(x => x.Id.Value).ToList();
            Assert.That(found, Is.EqualTo(new[] { a.Id.Value, b.Id.Value }));
            Assert.That(found, Is.Ordered);
            Assert.That(IsoStorage.FindViews(doc, "key-b").Select(x => x.Id), Is.EqualTo(new[] { other.Id }));
            Assert.That(IsoStorage.FindViews(doc, "missing"), Is.Empty);
            Assert.That(IsoStorage.FindViews(doc), Has.Count.EqualTo(3));
        }
        finally { doc.Close(false); }
    }
}
