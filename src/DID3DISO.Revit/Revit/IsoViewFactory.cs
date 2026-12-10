using Autodesk.Revit.DB;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>Creates isometric 3D views and fits their section box, camera and template. Call inside a transaction (except TemplateNames).</summary>
public static class IsoViewFactory
{
    /// <summary>New isometric 3D view (first 3D view family type), Fine detail, crop box off.</summary>
    public static View3D CreateView(Document doc, string name)
    {
        var vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
            .FirstOrDefault(t => t.ViewFamily == ViewFamily.ThreeDimensional)
            ?? throw new InvalidOperationException("The document has no 3D view type.");
        var v = View3D.CreateIsometric(doc, vft.Id);
        v.Name = name;
        v.DetailLevel = ViewDetailLevel.Fine;
        v.CropBoxActive = false;
        return v;
    }

    /// <summary>Section box rotated by the box angle about +Z, origin at (Center, 0); local Z is world Z.</summary>
    public static void ApplySectionBox(View3D v, BoxSpec box)
    {
        double c = Math.Cos(box.AngleRad), s = Math.Sin(box.AngleRad);
        var t = Transform.Identity;
        t.Origin = new XYZ(box.Center.X, box.Center.Y, 0);
        t.BasisX = new XYZ(c, s, 0);
        t.BasisY = new XYZ(-s, c, 0);
        t.BasisZ = XYZ.BasisZ;
        v.SetSectionBox(new BoundingBoxXYZ { Transform = t, Min = ToXyz(box.LocalMin), Max = ToXyz(box.LocalMax) });
        v.IsSectionBoxActive = true;
    }

    /// <summary>Isometric camera from <paramref name="vp"/>; eye = WorldCenter - Forward * 2 * box diagonal.</summary>
    public static void ApplyOrientation(View3D v, BoxSpec box, Viewpoint vp)
    {
        var (forward, up) = IsoOrientation.Compute(vp, box.AngleRad);
        double diagonal = (box.LocalMax - box.LocalMin).Length;
        var eye = ToXyz(box.WorldCenter - forward * (2 * diagonal));
        v.SetOrientation(new ViewOrientation3D(eye, ToXyz(up), ToXyz(forward)));
    }

    /// <summary>Copies the parameters of the 3D view template named <paramref name="templateName"/> onto the view
    /// (the view is not bound to the template). Null/empty name: no-op, true. Unknown name: false.</summary>
    public static bool ApplyTemplate(View3D v, string? templateName)
    {
        if (string.IsNullOrEmpty(templateName)) return true;
        var template = Templates3D(v.Document).FirstOrDefault(t => t.Name == templateName);
        if (template is null) return false;
        v.ApplyViewTemplateParameters(template);
        return true;
    }

    /// <summary>Names of the 3D view templates in the document, sorted (case-insensitive).</summary>
    public static IReadOnlyList<string> TemplateNames(Document doc) =>
        Templates3D(doc).Select(t => t.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    private static IEnumerable<View> Templates3D(Document doc) =>
        new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View>()
            .Where(t => t.IsTemplate && t.ViewType == ViewType.ThreeD);

    private static XYZ ToXyz(Vec3 p) => new(p.X, p.Y, p.Z);
}
