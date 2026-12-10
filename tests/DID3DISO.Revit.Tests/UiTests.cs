using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using DID3DISO.Core;
using NUnit.Framework;

namespace DID3DISO.Revit.Tests;

/// <summary>WPF windows built without ShowDialog (no modal loop in the test Revit); the dispatcher is pumped instead.</summary>
public class UiTests
{
    private static void Pump(FrameworkElement e)
    {
        e.Measure(new Size(800, 600));
        e.Arrange(new Rect(0, 0, 800, 600));
        e.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
    }

    private static void Click(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    [Test]
    public void SettingsWindow_InvalidNumber_DisablesCreate()
    {
        var w = new SettingsWindow(new IsoSettings(), new[] { "T1" });
        try
        {
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.True, "defaults are valid");

            w.SideMarginBox.Text = "abc";
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.False, "non-numeric side margin");

            w.SideMarginBox.Text = "-1";
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.False, "negative side margin");

            w.SideMarginBox.Text = "250";
            w.TopOffsetBox.Text = "1e";
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.False, "non-numeric top offset");

            w.TopOffsetBox.Text = "-80";
            w.BottomOffsetBox.Text = "-20";
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.True, "negative offsets are allowed");

            w.NamePatternBox.Text = "  ";
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.False, "empty name pattern");

            w.NamePatternBox.Text = "ISO {Number}";
            Pump(w);
            Assert.That(w.CreateButton.IsEnabled, Is.True);
        }
        finally { w.Close(); }
    }

    [Test]
    public void SettingsWindow_Result_ReflectsInputs()
    {
        var initial = new IsoSettings { ViewTemplateName = "T2", Viewpoint = Viewpoint.NE };
        var w = new SettingsWindow(initial, new[] { "T1", "T2" });
        try
        {
            Pump(w);
            Assert.That(w.TemplateCombo.Items[0], Is.EqualTo(SettingsWindow.NoTemplate));
            Assert.That(w.TemplateCombo.SelectedItem, Is.EqualTo("T2"), "initial template selected");
            Assert.That(w.ViewpointCombo.SelectedItem, Is.EqualTo(Viewpoint.NE), "initial viewpoint selected");
            Assert.That(w.Result, Is.Null, "no result before Create");

            w.ModeBoxOnly.IsChecked = true;
            w.ViewpointCombo.SelectedItem = Viewpoint.NW;
            w.SideMarginBox.Text = "450";
            w.BottomOffsetBox.Text = "-25.5";
            w.TopOffsetBox.Text = "100";
            w.TemplateCombo.SelectedIndex = 0; // <None>
            w.NamePatternBox.Text = "ISO {Number}-{Name}";
            Pump(w);

            Assert.That(w.Accept(), Is.True);
            Assert.That(w.Result, Is.EqualTo(new IsoSettings
            {
                Mode = IsoMode.BoxOnly,
                Viewpoint = Viewpoint.NW,
                SideMarginMm = 450,
                BottomOffsetMm = -25.5,
                TopOffsetMm = 100,
                ViewTemplateName = null,
                NamePattern = "ISO {Number}-{Name}",
            }));
        }
        finally { w.Close(); }
    }

    [Test]
    public void ProgressWindow_CancelClick_SetsIsCancelled()
    {
        var w = new ProgressWindow(3);
        try
        {
            Pump(w);
            w.Report(1, 3, "101 Office");
            Assert.That(w.StatusText.Text, Is.EqualTo("Room 1/3: 101 Office"));
            Assert.That(w.Bar.Maximum, Is.EqualTo(3));
            Assert.That(w.Bar.Value, Is.EqualTo(1));
            Assert.That(w.IsCancelled, Is.False);

            Click(w.CancelButton);
            Assert.That(w.IsCancelled, Is.True);
        }
        finally { w.Finish(); }
    }
}
