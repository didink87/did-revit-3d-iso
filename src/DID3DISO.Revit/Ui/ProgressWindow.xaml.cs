using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace DID3DISO.Revit;

/// <summary>
/// Modeless progress window for a batch running on the Revit thread. <see cref="Report"/> pumps the dispatcher,
/// so a Cancel click (or closing the window) is seen between rooms (spec 8b.3).
/// </summary>
public partial class ProgressWindow : Window, IProgressSink
{
    private bool _finished;

    public bool IsCancelled { get; private set; }

    public ProgressWindow(int total)
    {
        InitializeComponent();
        Bar.Maximum = Math.Max(total, 1);
        StatusText.Text = $"Room 0/{total}";
    }

    public void Report(int done, int total, string label)
    {
        Bar.Maximum = Math.Max(total, 1);
        Bar.Value = done;
        if (!IsCancelled) StatusText.Text = $"Room {done}/{total}: {label}";
        Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
    }

    /// <summary>Closes the window at the end of the batch without counting it as a cancel.</summary>
    public void Finish()
    {
        _finished = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e) => RequestCancel();

    /// <summary>The close box acts as Cancel; the window stays until <see cref="Finish"/> so Report never hits a closed window.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_finished)
        {
            RequestCancel();
            e.Cancel = true;
        }
        base.OnClosing(e);
    }

    private void RequestCancel()
    {
        IsCancelled = true;
        CancelButton.IsEnabled = false;
        StatusText.Text = "Cancelling after the current room...";
    }
}
