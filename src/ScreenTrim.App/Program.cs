using Velopack;

namespace ScreenTrim.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Must come first: the installer and updater start the app to run these hooks, then exit it.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => AutoStart.Set(false))
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
