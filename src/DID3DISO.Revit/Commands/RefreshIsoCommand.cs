using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace DID3DISO.Revit;

/// <summary>"Refresh 3D Iso": recomputes DID3DISO views (selected, else active, else all after confirmation).</summary>
[Transaction(TransactionMode.Manual)]
public sealed class RefreshIsoCommand : IExternalCommand
{
    private const string GroupName = "DID3DISO: Refresh 3D Iso";

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uiapp = commandData.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) return Result.Cancelled;
        var doc = uidoc.Document;

        // Project Browser selection of DID3DISO views, then the active view.
        IReadOnlyList<View3D> views = uidoc.Selection.GetElementIds()
            .Select(id => doc.GetElement(id)).OfType<View3D>()
            .Where(v => !v.IsTemplate && IsoStorage.Read(v) is not null)
            .OrderBy(v => v.Id.Value)
            .ToList();
        if (views.Count == 0 && uidoc.ActiveView is View3D active && !active.IsTemplate && IsoStorage.Read(active) is not null)
            views = new[] { active };

        if (views.Count == 0)
        {
            views = IsoStorage.FindViews(doc);
            if (views.Count == 0)
            {
                TaskDialog.Show(CommandSupport.Title, "No DID3DISO views in this project.");
                return Result.Cancelled;
            }
            var answer = TaskDialog.Show(CommandSupport.Title, $"Refresh all {views.Count} DID3DISO views?",
                TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No, TaskDialogResult.Yes);
            if (answer != TaskDialogResult.Yes) return Result.Cancelled;
        }

        var report = CommandSupport.RunBatch(uiapp, doc, GroupName, views, v => v.Name, v => IsoService.Refresh(doc, v));
        CommandSupport.ShowSummary(report);
        return Result.Succeeded;
    }
}
