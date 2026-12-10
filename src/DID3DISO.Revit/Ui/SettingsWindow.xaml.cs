using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DID3DISO.Core;

namespace DID3DISO.Revit;

/// <summary>Settings dialog of "3D Iso Room". <see cref="Result"/> is set when the user clicks Create.</summary>
public partial class SettingsWindow : Window
{
    public const string NoTemplate = "<None>";

    public IsoSettings? Result { get; private set; }

    public SettingsWindow(IsoSettings initial, IReadOnlyList<string> templateNames)
    {
        InitializeComponent();

        ModeIsolate.IsChecked = initial.Mode == IsoMode.IsolateRoom;
        ModeBoxOnly.IsChecked = initial.Mode == IsoMode.BoxOnly;

        ViewpointCombo.ItemsSource = Enum.GetValues<Viewpoint>();
        ViewpointCombo.SelectedItem = initial.Viewpoint;

        SideMarginBox.Text = Format(initial.SideMarginMm);
        BottomOffsetBox.Text = Format(initial.BottomOffsetMm);
        TopOffsetBox.Text = Format(initial.TopOffsetMm);

        var templates = new List<string> { NoTemplate };
        templates.AddRange(templateNames);
        TemplateCombo.ItemsSource = templates;
        // A stored template that no longer exists in this project falls back to <None>.
        int index = string.IsNullOrEmpty(initial.ViewTemplateName) ? -1 : templates.IndexOf(initial.ViewTemplateName, 1);
        TemplateCombo.SelectedIndex = index > 0 ? index : 0;

        NamePatternBox.Text = initial.NamePattern;
        Validate();
    }

    /// <summary>Builds <see cref="Result"/> from the inputs; false (Result unchanged) when an input is invalid.</summary>
    internal bool Accept()
    {
        var s = TryBuild(out _);
        if (s is null) return false;
        Result = s;
        return true;
    }

    private void OnCreate(object sender, RoutedEventArgs e)
    {
        if (Accept()) DialogResult = true;
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e) => Validate();

    private void Validate()
    {
        // TextChanged can fire while the constructor is still filling the boxes.
        if (CreateButton is null || ErrorText is null) return;
        TryBuild(out string? error);
        CreateButton.IsEnabled = error is null;
        ErrorText.Text = error ?? "";
        ErrorText.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private IsoSettings? TryBuild(out string? error)
    {
        error = null;
        if (!TryParse(SideMarginBox.Text, out double side) || side < 0)
            error = "Side margin must be a number of 0 or more.";
        else if (!TryParse(BottomOffsetBox.Text, out _))
            error = "Bottom offset must be a number.";
        else if (!TryParse(TopOffsetBox.Text, out _))
            error = "Top offset must be a number.";
        else if (string.IsNullOrWhiteSpace(NamePatternBox.Text))
            error = "Name pattern must not be empty.";
        if (error is not null) return null;

        TryParse(BottomOffsetBox.Text, out double bottom);
        TryParse(TopOffsetBox.Text, out double top);
        string? template = TemplateCombo.SelectedItem as string;
        return new IsoSettings
        {
            Mode = ModeBoxOnly.IsChecked == true ? IsoMode.BoxOnly : IsoMode.IsolateRoom,
            Viewpoint = ViewpointCombo.SelectedItem is Viewpoint vp ? vp : Viewpoint.SE,
            SideMarginMm = side,
            BottomOffsetMm = bottom,
            TopOffsetMm = top,
            ViewTemplateName = template is null || template == NoTemplate ? null : template,
            NamePattern = NamePatternBox.Text.Trim(),
        };
    }

    private static string Format(double mm) => mm.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Accepts "12.5" (invariant) or the current culture's decimal separator; rejects NaN/Infinity.</summary>
    internal static bool TryParse(string? text, out double value)
    {
        const NumberStyles styles = NumberStyles.Float;
        text = text?.Trim();
        bool ok = double.TryParse(text, styles, CultureInfo.InvariantCulture, out value)
                  || double.TryParse(text, styles, CultureInfo.CurrentCulture, out value);
        return ok && double.IsFinite(value);
    }
}
