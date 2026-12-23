#if WINDOWS10_0_22621_0_OR_GREATER
namespace StoryCADTests.Automation;

/// <summary>
///     The runner's default path to StoryCAD.exe (#1708): it must name the Windows target
///     folder that the build makes, or the runner looks for the app in a folder that does not exist.
/// </summary>
[TestClass]
public class ProgramTests
{
    [TestMethod]
    public void DefaultAppPath_InThisCheckout_UsesTheTestsWindowsTarget()
    {
        // The tests and the app are built for the same Windows target, so the folder
        // this test runs from names that target: ...\bin\x64\Debug\<target>\
        var testsTarget = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));

        // ...\StoryCAD\bin\x64\Debug\<target>\win-x64\StoryCAD.exe
        var appTarget = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(StoryCADAutomation.Program.DefaultAppPath())));

        Assert.AreEqual(testsTarget, appTarget);
    }
}
#endif
