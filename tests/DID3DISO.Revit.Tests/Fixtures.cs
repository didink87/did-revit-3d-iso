using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace DID3DISO.Revit.Tests;

/// <summary>Shared helpers for Revit API tests. All lengths in feet.</summary>
internal static class Fixtures
{
    private const string Template = @"C:\ProgramData\Autodesk\RVT 2026\Templates\English\DefaultMetric.rte";

    public static Document NewDoc(Application app) =>
        File.Exists(Template) ? app.NewProjectDocument(Template) : app.NewProjectDocument(UnitSystem.Metric);

    /// <summary>Deletes warnings (overlapping walls, room enclosure, group edited outside edit mode) so no modal dialog stalls the test Revit.</summary>
    public sealed class DropWarnings : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            foreach (var f in fa.GetFailureMessages())
                if (f.GetSeverity() == FailureSeverity.Warning) fa.DeleteWarning(f);
            return FailureProcessingResult.Continue;
        }
    }

    /// <summary>Runs <paramref name="action"/> in a committed transaction whose warnings are deleted.</summary>
    public static void Tx(Document doc, Action action, string name = "test")
    {
        using var t = new Transaction(doc, name);
        var fho = t.GetFailureHandlingOptions();
        fho.SetFailuresPreprocessor(new DropWarnings());
        t.SetFailureHandlingOptions(fho);
        t.Start();
        action();
        t.Commit();
    }

    public static Level FirstLevel(Document doc) =>
        new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).First();

    /// <summary>Four walls around the rectangle plus a room at its centre. Call inside a transaction.</summary>
    public static Room RectRoom(Document doc, Level lvl, double x0, double y0, double x1, double y1)
    {
        double z = lvl.Elevation;
        var p = new[] { new XYZ(x0, y0, z), new XYZ(x1, y0, z), new XYZ(x1, y1, z), new XYZ(x0, y1, z) };
        for (int i = 0; i < 4; i++)
            Wall.Create(doc, Line.CreateBound(p[i], p[(i + 1) % 4]), lvl.Id, false);
        doc.Regenerate();
        return doc.Create.NewRoom(lvl, new UV((x0 + x1) / 2, (y0 + y1) / 2));
    }

    /// <summary>Generic Model box used as "furniture". Call inside a transaction.</summary>
    public static DirectShape Box(Document doc, XYZ min, XYZ max)
    {
        var loop = new CurveLoop();
        var c = new[] { new XYZ(min.X, min.Y, min.Z), new XYZ(max.X, min.Y, min.Z), new XYZ(max.X, max.Y, min.Z), new XYZ(min.X, max.Y, min.Z) };
        for (int i = 0; i < 4; i++) loop.Append(Line.CreateBound(c[i], c[(i + 1) % 4]));
        var solid = GeometryCreationUtilities.CreateExtrusionGeometry(new[] { loop }, XYZ.BasisZ, max.Z - min.Z);
        var ds = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
        ds.SetShape(new GeometryObject[] { solid });
        return ds;
    }
}
