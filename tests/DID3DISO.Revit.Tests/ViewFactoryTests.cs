using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using DID3DISO.Core;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

public class ViewFactoryTests
{
    private const double Eps = 1e-6;

    private static readonly BoxSpec Spec =
        new(new Vec2(10, 5), Math.PI / 6, new Vec3(-3, -2, -1), new Vec3(3, 2, 4));

    private static void AssertXyz(XYZ expected, XYZ actual, string what) =>
        Assert.That(actual.IsAlmostEqualTo(expected, Eps), Is.True, $"{what}: expected {expected}, got {actual}");

    private static XYZ X(Vec3 v) => new(v.X, v.Y, v.Z);

    [Test]
    public void ApplySectionBox_Rotated_MatchesSpec(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            View3D v = null!;
            Fixtures.Tx(doc, () =>
            {
                v = IsoViewFactory.CreateView(doc, "Box Test");
                IsoViewFactory.ApplySectionBox(v, Spec);
            });
            Assert.That(v.Name, Is.EqualTo("Box Test"));
            Assert.That(v.DetailLevel, Is.EqualTo(ViewDetailLevel.Fine));
            Assert.That(v.CropBoxActive, Is.False);
            Assert.That(v.IsSectionBoxActive, Is.True);

            var got = v.GetSectionBox();
            double c = Math.Cos(Spec.AngleRad), s = Math.Sin(Spec.AngleRad);
            AssertXyz(new XYZ(10, 5, 0), got.Transform.Origin, "origin");
            AssertXyz(new XYZ(c, s, 0), got.Transform.BasisX, "basisX");
            AssertXyz(new XYZ(-s, c, 0), got.Transform.BasisY, "basisY");
            AssertXyz(XYZ.BasisZ, got.Transform.BasisZ, "basisZ");
            AssertXyz(new XYZ(-3, -2, -1), got.Min, "min");
            AssertXyz(new XYZ(3, 2, 4), got.Max, "max");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void ApplyOrientation_SE_ForwardMatchesCore(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            View3D v = null!;
            Fixtures.Tx(doc, () =>
            {
                v = IsoViewFactory.CreateView(doc, "Orient Test");
                IsoViewFactory.ApplySectionBox(v, Spec);
                IsoViewFactory.ApplyOrientation(v, Spec, Viewpoint.SE);
            });
            var (fwd, up) = IsoOrientation.Compute(Viewpoint.SE, Spec.AngleRad);
            var o = v.GetOrientation();
            AssertXyz(X(fwd), o.ForwardDirection, "forward");
            AssertXyz(X(up), o.UpDirection, "up");

            double diag = (Spec.LocalMax - Spec.LocalMin).Length;
            var eye = X(Spec.WorldCenter) - X(fwd) * (2 * diag);
            AssertXyz(eye, o.EyePosition, "eye");
        }
        finally { doc.Close(false); }
    }

    [Test]
    public void ApplyTemplate_UnknownName_ReturnsFalse_NoThrow(Application app)
    {
        var doc = Fixtures.NewDoc(app);
        try
        {
            bool unknown = true, none = false, empty = false;
            View3D v = null!;
            Fixtures.Tx(doc, () =>
            {
                v = IsoViewFactory.CreateView(doc, "Template Test");
                Assert.DoesNotThrow(() => unknown = IsoViewFactory.ApplyTemplate(v, "No Such Template 9f3c"));
                none = IsoViewFactory.ApplyTemplate(v, null);
                empty = IsoViewFactory.ApplyTemplate(v, "");
            });
            Assert.That(unknown, Is.False);
            Assert.That(none, Is.True);
            Assert.That(empty, Is.True);
            Assert.That(v.ViewTemplateId, Is.EqualTo(ElementId.InvalidElementId));
            Assert.That(IsoViewFactory.TemplateNames(doc), Is.Ordered.Using((IComparer<string>)StringComparer.OrdinalIgnoreCase));
        }
        finally { doc.Close(false); }
    }
}
