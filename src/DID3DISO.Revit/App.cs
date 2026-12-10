using Autodesk.Revit.UI;

namespace DID3DISO.Revit;

public class App : IExternalApplication
{
    public Result OnStartup(UIControlledApplication application) => Result.Succeeded;

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;
}
