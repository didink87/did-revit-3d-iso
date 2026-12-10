using Autodesk.Revit.DB;
using DID3DISO.Core;
using Units = DID3DISO.Core.Units;

namespace DID3DISO.Revit;

/// <summary>Progress and cancel channel for <see cref="IsoService.RunBatch{T}"/> (the progress dialog in Task 9).</summary>
public interface IProgressSink
{
    void Report(int done, int total, string label);
    bool IsCancelled { get; }
}

/// <summary>Creates, updates and refreshes DID3DISO views, and runs batches of them as one Undo.</summary>
public static class IsoService
{
    public const string NoBoundary = "Room has no boundary";
    public const string NotIsoView = "Not a DID3DISO view";
    public const string RoomGone = "Room no longer exists";
    public const string SettingsUnreadable = "Stored settings unreadable";
    public const string LockedCameraKept = "View is locked; camera kept";

    /// <summary>
    /// Creates the room's view, or updates the oldest view already carrying its key (name kept).
    /// Call inside an open Transaction. Skips (no change) when the room has no boundary or the offsets leave no height.
    /// </summary>
    public static RoomResult CreateOrUpdate(Document doc, RoomTarget t, IsoSettings s)
    {
        var existing = IsoStorage.FindViews(doc, t.Key);
        return existing.Count > 0 ? Apply(doc, t, s, existing[0]) : Apply(doc, t, s, null);
    }

    /// <summary>Re-applies the stored settings to <paramref name="v"/>. Call inside an open Transaction.
    /// Skipped (view untouched) when the view has no record, its stored settings are unreadable or its room no longer resolves.</summary>
    public static RoomResult Refresh(Document doc, View3D v)
    {
        var rec = IsoStorage.Read(v);
        if (rec is null) return new RoomResult(v.Name, ResultKind.Skipped, NotIsoView);
        if (!rec.SettingsValid) return new RoomResult(v.Name, ResultKind.Skipped, SettingsUnreadable);
        var t = RoomResolver.FromKey(doc, rec.RoomKey);
        if (t is null) return new RoomResult(v.Name, ResultKind.Skipped, RoomGone);
        return Apply(doc, t, rec.Settings, v);
    }

    /// <summary>
    /// Runs <paramref name="work"/> per item inside one TransactionGroup (one Undo), one warning-free Transaction per item.
    /// Cancel is checked before each item; an exception rolls back that item only (Failed with its message).
    /// The group is assimilated when any item committed as Created or Updated, else rolled back (no empty Undo entry). Call outside any transaction.
    /// </summary>
    public static RunReport RunBatch<T>(Document doc, string groupName, IReadOnlyList<T> items, Func<T, string> label,
        Func<T, RoomResult> work, IProgressSink sink)
    {
        var report = new RunReport();
        bool anyCommitted = false;
        using var group = new TransactionGroup(doc, groupName);
        group.Start();
        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (sink.IsCancelled)
                {
                    report.Cancelled = true;
                    break;
                }

                var item = items[i];
                string name = label(item);
                using (var tx = new Transaction(doc, string.IsNullOrWhiteSpace(name) ? groupName : name))
                {
                    var fho = tx.GetFailureHandlingOptions();
                    fho.SetFailuresPreprocessor(new DeleteWarnings());
                    tx.SetFailureHandlingOptions(fho);
                    try
                    {
                        tx.Start();
                        var result = work(item);
                        if (tx.Commit() == TransactionStatus.Committed)
                        {
                            if (result.Kind is ResultKind.Created or ResultKind.Updated) anyCommitted = true;
                            report.Add(result);
                        }
                        else
                        {
                            report.Add(new RoomResult(name, ResultKind.Failed, "The change was rolled back by Revit."));
                        }
                    }
                    catch (Exception ex)
                    {
                        if (tx.GetStatus() == TransactionStatus.Started) tx.RollBack();
                        report.Add(new RoomResult(name, ResultKind.Failed, ex.Message));
                    }
                }
                sink.Report(i + 1, items.Count, name);
            }
        }
        finally
        {
            if (group.GetStatus() == TransactionStatus.Started)
            {
                if (anyCommitted) group.Assimilate();
                else group.RollBack();
            }
        }
        return report;
    }

    /// <summary>Shared create/update path. <paramref name="view"/> null → create. Read and Fit run before any change.</summary>
    private static RoomResult Apply(Document doc, RoomTarget t, IsoSettings s, View3D? view)
    {
        var shape = RoomGeometry.Read(t, out var failure);
        if (shape is null) return new RoomResult(t.Label, ResultKind.Skipped, failure ?? NoBoundary);

        BoxSpec box;
        try
        {
            box = BoxFitter.Fit(shape.Outer, shape.MinZ, shape.MaxZ,
                Units.MmToFeet(s.SideMarginMm), Units.MmToFeet(s.BottomOffsetMm), Units.MmToFeet(s.TopOffsetMm));
        }
        catch (ArgumentException ex)
        {
            return new RoomResult(t.Label, ResultKind.Skipped, ex.Message);
        }

        var kind = ResultKind.Updated;
        if (view is null)
        {
            kind = ResultKind.Created;
            view = IsoViewFactory.CreateView(doc, UniqueName(doc, t, s));
        }
        else
        {
            UnhideStored(doc, view);
        }

        var reasons = new List<string>();
        if (!IsoViewFactory.ApplyTemplate(view, s.ViewTemplateName)) reasons.Add($"Template '{s.ViewTemplateName}' not found");
        IsoViewFactory.ApplySectionBox(view, box);
        // A locked view (locked to tag it) rejects SetOrientation; its section box, template and hiding still apply.
        if (view.IsLocked) reasons.Add(LockedCameraKept);
        else IsoViewFactory.ApplyOrientation(view, box, s.Viewpoint);
        string? reason = reasons.Count > 0 ? string.Join(". ", reasons) : null;

        var hidden = new List<ElementId>();
        if (s.Mode == IsoMode.IsolateRoom)
        {
            doc.Regenerate(); // IsHidden must reflect the unhide above before the hide set is computed
            hidden.AddRange(Isolation.ComputeHideSet(doc, view, shape, box, Units.MmToFeet(s.SideMarginMm)));
            if (hidden.Count > 0) view.HideElements(hidden);
        }
        IsoStorage.Write(view, new IsoRecord(t.Key, s, hidden));
        return new RoomResult(t.Label, kind, reason, view.Id.Value);
    }

    /// <summary>Unhides only the ids DID3DISO stored on the view that still exist and are still hidden (spec 6.6).</summary>
    private static void UnhideStored(Document doc, View3D view)
    {
        var rec = IsoStorage.Read(view);
        if (rec is null) return;
        var ids = rec.HiddenIds.Where(id => doc.GetElement(id) is { } e && e.IsHidden(view)).ToList();
        if (ids.Count > 0) view.UnhideElements(ids);
    }

    private static string UniqueName(Document doc, RoomTarget t, IsoSettings s)
    {
        string roomName = t.Room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? "";
        string baseName = ViewNaming.Format(s.NamePattern, t.Room.Number ?? "", roomName);
        var names = new HashSet<string>(
            new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().Select(v => v.Name),
            StringComparer.OrdinalIgnoreCase);
        return ViewNaming.MakeUnique(baseName, names);
    }

    /// <summary>Deletes warnings so no modal dialog interrupts a batch; errors keep their default handling.</summary>
    private sealed class DeleteWarnings : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            foreach (var f in fa.GetFailureMessages())
                if (f.GetSeverity() == FailureSeverity.Warning) fa.DeleteWarning(f);
            return FailureProcessingResult.Continue;
        }
    }
}
