using UIKit;
using Uno.UI.Hosting;

namespace StoryCAD.iOS;

public class EntryPoint
{
    // This is the main entry point of the application.
    public static void Main(string[] args)
    {
        // Debug builds only: sends Uno's own log to the system log (see App.InitializeLogging).
        App.InitializeLogging();

        var host =UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseAppleUIKit()
            .Build();

        host.Run();
    }
}
