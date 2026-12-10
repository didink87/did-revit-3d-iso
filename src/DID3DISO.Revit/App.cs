using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;

namespace DID3DISO.Revit;

public class App : IExternalApplication
{
    // Shared with the other DID add-ins: one "DID" tab, one "View" panel.
    public const string TabName = "DID";
    public const string PanelName = "View";

    public Result OnStartup(UIControlledApplication application)
    {
        try { application.CreateRibbonTab(TabName); }
        catch (Autodesk.Revit.Exceptions.ArgumentException) { /* tab already created by another DID add-in */ }

        var panel = application.GetRibbonPanels(TabName).FirstOrDefault(p => p.Name == PanelName)
                    ?? application.CreateRibbonPanel(TabName, PanelName);
        var asm = typeof(App).Assembly;
        var large = LoadIcon(asm, "icon32.png");
        var small = LoadIcon(asm, "icon16.png");
        string availability = typeof(ProjectDocumentAvailability).FullName!;

        panel.AddItem(new PushButtonData("DID3DISO_Create", "3D Iso Room", asm.Location, typeof(CreateIsoCommand).FullName)
        {
            LargeImage = large,
            Image = small,
            ToolTip = "Create an isometric 3D view for each selected room tag, cut and isolated to the room.",
            AvailabilityClassName = availability,
        });
        panel.AddItem(new PushButtonData("DID3DISO_Refresh", "Refresh 3D Iso", asm.Location, typeof(RefreshIsoCommand).FullName)
        {
            LargeImage = large,
            Image = small,
            ToolTip = "Recompute section box and hidden elements of DID3DISO views.",
            AvailabilityClassName = availability,
        });
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;

    /// <summary>Embedded PNG from Resources/; null (button without icon) if missing.</summary>
    private static BitmapImage? LoadIcon(Assembly asm, string name)
    {
        using var s = asm.GetManifestResourceStream($"DID3DISO.Revit.Resources.{name}");
        if (s is null) return null;
        var img = new BitmapImage();
        img.BeginInit();
        img.StreamSource = s;
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.EndInit();
        img.Freeze();
        return img;
    }
}
