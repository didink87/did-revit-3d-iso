using System.Runtime.InteropServices;
using System.Windows.Interop;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>Enables the DID3DISO buttons only in project documents (disabled in family documents and with no document).</summary>
public sealed class ProjectDocumentAvailability : IExternalCommandAvailability
{
    public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories) =>
        applicationData.ActiveUIDocument?.Document is { IsFamilyDocument: false };
}

/// <summary>Shared plumbing of the two commands: batch with progress window, summary dialog.</summary>
internal static class CommandSupport
{
    public const string Title = "DID3DISO";

    private sealed class NoProgress : IProgressSink
    {
        public void Report(int done, int total, string label) { }
        public bool IsCancelled => false;
    }

    /// <summary>
    /// Runs <see cref="IsoService.RunBatch{T}"/>; a progress window is shown only for more than one item.
    /// While it is open, Revit's main window is disabled (as under a modal dialog) so the dispatcher pump
    /// in <see cref="ProgressWindow.Report"/> lets only the Cancel button through.
    /// </summary>
    public static RunReport RunBatch<T>(UIApplication uiapp, Document doc, string groupName, IReadOnlyList<T> items,
        Func<T, string> label, Func<T, RoomResult> work)
    {
        if (items.Count <= 1)
            return IsoService.RunBatch(doc, groupName, items, label, work, new NoProgress());

        var owner = uiapp.MainWindowHandle;
        var window = new ProgressWindow(items.Count);
        new WindowInteropHelper(window) { Owner = owner };
        window.Show();
        EnableWindow(owner, false);
        try
        {
            window.Report(0, items.Count, "Starting..."); // paints the window before the first room runs
            return IsoService.RunBatch(doc, groupName, items, label, work, window);
        }
        finally
        {
            EnableWindow(owner, true);
            window.Finish();
        }
    }

    /// <summary>Appends <paramref name="batch"/> to <paramref name="into"/> (resolver skips first, then batch results).</summary>
    public static RunReport Merge(RunReport into, RunReport batch)
    {
        foreach (var r in batch.Items) into.Add(r);
        into.Cancelled |= batch.Cancelled;
        return into;
    }

    public static void ShowSummary(RunReport report) => TaskDialog.Show(Title, report.Summary());

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(IntPtr hWnd, [MarshalAs(UnmanagedType.Bool)] bool enable);
}
