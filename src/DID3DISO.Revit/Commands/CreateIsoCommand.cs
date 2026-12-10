using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>"3D Iso Room": one isometric 3D view per selected (or picked) room tag / room.</summary>
[Transaction(TransactionMode.Manual)]
public sealed class CreateIsoCommand : IExternalCommand
{
    private const string GroupName = "DID3DISO: Create 3D Iso";

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uiapp = commandData.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) return Result.Cancelled;
        var doc = uidoc.Document;

        var ids = uidoc.Selection.GetElementIds().Where(id => IsRoomOrTag(doc.GetElement(id))).ToList();
        if (ids.Count == 0)
        {
            try
            {
                ids = uidoc.Selection.PickObjects(ObjectType.Element, new RoomOrTagFilter(),
                        "Select room tags or rooms, then Finish")
                    .Select(r => r.ElementId).ToList();
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
            if (ids.Count == 0) return Result.Cancelled;
        }

        var dialog = new SettingsWindow(SettingsStore.Load(SettingsStore.DefaultPath), IsoViewFactory.TemplateNames(doc));
        new WindowInteropHelper(dialog) { Owner = uiapp.MainWindowHandle };
        if (dialog.ShowDialog() != true || dialog.Result is not { } settings) return Result.Cancelled;
        try { SettingsStore.Save(SettingsStore.DefaultPath, settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* remembering is best effort */ }

        var report = new RunReport();
        var targets = RoomResolver.Resolve(doc, ids, report);
        if (targets.Count > 0)
        {
            var batch = CommandSupport.RunBatch(uiapp, doc, GroupName, targets, t => t.Label,
                t => IsoService.CreateOrUpdate(doc, t, settings));
            CommandSupport.Merge(report, batch);
            OpenLastView(uidoc, batch);
        }
        CommandSupport.ShowSummary(report);
        return Result.Succeeded;
    }

    private static void OpenLastView(UIDocument uidoc, RunReport batch)
    {
        var last = batch.Items.LastOrDefault(r => r.ViewId is not null && r.Kind is ResultKind.Created or ResultKind.Updated);
        if (last?.ViewId is { } id && uidoc.Document.GetElement(new ElementId(id)) is View3D view)
            uidoc.ActiveView = view;
    }

    private static bool IsRoomOrTag(Element? e) => e is RoomTag or Room;

    private sealed class RoomOrTagFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) => IsRoomOrTag(elem);
        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
