using System.Runtime.InteropServices;
using StoryCADLib.Models;
using StoryCADLib.Services;
using StoryCADLib.ViewModels;

namespace StoryCADTests.Models;

[TestClass]
public class AppStateTests
{
    [TestMethod]
    public void CurrentDocument_WhenSet_StoresValue()
    {
        // Arrange
        var appState = new AppState();
        var model = new StoryModel();
        var document = new StoryDocument(model, Path.Combine(Path.GetTempPath(), "test.stbx"));

        // Act
        appState.CurrentDocument = document;

        // Assert
        Assert.AreSame(document, appState.CurrentDocument);
    }

    [TestMethod]
    public void CurrentDocument_InitiallyNull()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.IsNull(appState.CurrentDocument);
    }

    [TestMethod]
    public void CurrentSaveable_WhenSet_StoresValue()
    {
        // Arrange
        var appState = new AppState();
        var saveable = new TestSaveable();

        // Act
        appState.CurrentSaveable = saveable;

        // Assert
        Assert.AreSame(saveable, appState.CurrentSaveable);
    }

    [TestMethod]
    public void CurrentSaveable_InitiallyNull()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.IsNull(appState.CurrentSaveable);
    }

    [TestMethod]
    public void CurrentSaveable_CanBeSetToNull()
    {
        // Arrange
        var appState = new AppState();
        appState.CurrentSaveable = new TestSaveable();

        // Act
        appState.CurrentSaveable = null;

        // Assert
        Assert.IsNull(appState.CurrentSaveable);
    }

    private class TestSaveable : ISaveable
    {
        public void SaveModel()
        {
        }
    }

    #region RootDirectory override Tests (Issue #1421)

    // The override exists in Debug builds only (Terry, 2026-10-04). CI runs Debug tests in the
    // ui-smoke job and Release tests in the build job, so each test below runs somewhere in CI.
#if DEBUG
    [TestMethod]
    public void RootDirectory_WithOverrideVariableSet_ReturnsOverride()
    {
        // Arrange
        var scratch = Path.Combine(Path.GetTempPath(), "StoryCADAutomation", "run-test");
        Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, scratch);
        try
        {
            // Act & Assert
            Assert.AreEqual(scratch, new AppState().RootDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, null);
        }
    }
#else
    [TestMethod]
    public void RootDirectory_InReleaseBuild_IgnoresOverrideVariable()
    {
        // Arrange
        var scratch = Path.Combine(Path.GetTempPath(), "StoryCADAutomation", "run-test");
        Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, scratch);
        try
        {
            // Act & Assert: the shipped build cannot be redirected by the variable
            Assert.AreNotEqual(scratch, new AppState().RootDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, null);
        }
    }
#endif

    [TestMethod]
    public void RootDirectory_WithOverrideVariableUnset_DoesNotUseOverride()
    {
        // Arrange
        Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, null);

        // Act
        var root = new AppState().RootDirectory;

        // Assert
        Assert.IsFalse(string.IsNullOrWhiteSpace(root));
        Assert.IsFalse(root.Contains("StoryCADAutomation", StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region CurrentViewType Tests (Issue #1146)

    [TestMethod]
    public void CurrentViewType_WhenSet_StoresValue()
    {
        // Arrange
        var appState = new AppState();

        // Act
        appState.CurrentViewType = StoryViewType.NarratorView;

        // Assert
        Assert.AreEqual(StoryViewType.NarratorView, appState.CurrentViewType);
    }

    [TestMethod]
    public void CurrentViewType_InitiallyDefault()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert - enum defaults to first value (0 = ExplorerView)
        Assert.AreEqual(default(StoryViewType), appState.CurrentViewType);
    }

    #endregion

    #region CurrentNode Tests (Issue #1146)

    [TestMethod]
    public void CurrentNode_WhenSet_StoresValue()
    {
        // Arrange
        var appState = new AppState();
        var model = new StoryModel();
        var node = new StoryNodeItem(new OverviewModel("Test", model, null), null);

        // Act
        appState.CurrentNode = node;

        // Assert
        Assert.AreSame(node, appState.CurrentNode);
    }

    [TestMethod]
    public void CurrentNode_InitiallyNull()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.IsNull(appState.CurrentNode);
    }

    [TestMethod]
    public void CurrentNode_CanBeSetToNull()
    {
        // Arrange
        var appState = new AppState();
        var model = new StoryModel();
        var node = new StoryNodeItem(new OverviewModel("Test", model, null), null);
        appState.CurrentNode = node;

        // Act
        appState.CurrentNode = null;

        // Assert
        Assert.IsNull(appState.CurrentNode);
    }

    #endregion

    #region RightTappedNode Tests (Issue #1146)

    [TestMethod]
    public void RightTappedNode_WhenSet_StoresValue()
    {
        // Arrange
        var appState = new AppState();
        var model = new StoryModel();
        var node = new StoryNodeItem(new OverviewModel("Test", model, null), null);

        // Act
        appState.RightTappedNode = node;

        // Assert
        Assert.AreSame(node, appState.RightTappedNode);
    }

    [TestMethod]
    public void RightTappedNode_InitiallyNull()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.IsNull(appState.RightTappedNode);
    }

    [TestMethod]
    public void RightTappedNode_CanBeSetToNull()
    {
        // Arrange
        var appState = new AppState();
        var model = new StoryModel();
        var node = new StoryNodeItem(new OverviewModel("Test", model, null), null);
        appState.RightTappedNode = node;

        // Act
        appState.RightTappedNode = null;

        // Assert
        Assert.IsNull(appState.RightTappedNode);
    }

    #endregion

    #region DeveloperBuild Tests (Issue #1448)

    [TestMethod]
    public void DeveloperBuild_EnvPresentAndUnpackaged_ReturnsTrueWithoutThrowing()
    {
        // EnvPresent = true with no debugger forces evaluation of the package-revision
        // term. The test host runs unpackaged (EnableMsixTooling=false), so
        // Package.Current has no identity there; before the #1448 fix this getter
        // threw InvalidOperationException under exactly these conditions.
        var appState = new AppState { EnvPresent = true };

        bool result = appState.DeveloperBuild;

        Assert.IsTrue(result);
    }

    #endregion

    #region Platform / VersionWithPlatform Tests (Issue #1428)

    [TestMethod]
    public void Platform_ReturnsCodeFromKnownSet()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert - only Win, Mac, Linux, iOS and the Unknown fallback are shipped codes.
        CollectionAssert.Contains(new[] { "Win", "Mac", "Linux", "iOS", "Unknown" }, appState.Platform,
            $"Platform returned an unexpected code: '{appState.Platform}'");
    }

    [TestMethod]
    public void Platform_OnMacOS_ReturnsMac()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Assert.Inconclusive("macOS-only assertion; this run is on another OS.");
        }

        Assert.AreEqual("Mac", new AppState().Platform);
    }

    [TestMethod]
    public void Platform_OnWindows_ReturnsWin()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Inconclusive("Windows-only assertion; this run is on another OS.");
        }

        Assert.AreEqual("Win", new AppState().Platform);
    }

    [TestMethod]
    public void Platform_OnLinux_ReturnsLinux()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            Assert.Inconclusive("Linux-only assertion; this run is on another OS.");
        }

        Assert.AreEqual("Linux", new AppState().Platform);
    }

    [TestMethod]
    public void VersionWithPlatform_AppendsPlatformCodeToVersion()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.AreEqual($"{appState.Version}-{appState.Platform}", appState.VersionWithPlatform);
    }

    [TestMethod]
    public void Version_StaysUnsuffixed()
    {
        // The suffix must not leak into Version itself - that value is written to
        // .stbx LastVersion and compared against the stored preferences version,
        // so a suffix there would fire a spurious version change on every upgrade.
        var appState = new AppState();

        Assert.IsFalse(appState.Version.Contains('-'),
            $"Version should carry no platform suffix but was '{appState.Version}'");
    }

    [TestMethod]
    public void WithPlatform_WhenVersionSupplied_AppendsPlatformCode()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.AreEqual($"4.1.0.0-{appState.Platform}", appState.WithPlatform("4.1.0.0"));
    }

    [TestMethod]
    public void WithPlatform_WhenVersionEmpty_ReturnsEmpty()
    {
        // A first-run install has no previous version; it must stay empty rather
        // than becoming a bare "-Mac".
        var appState = new AppState();

        Assert.AreEqual(string.Empty, appState.WithPlatform(""));
    }

    [TestMethod]
    public void WithPlatform_WhenVersionNull_ReturnsEmpty()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert
        Assert.AreEqual(string.Empty, appState.WithPlatform(null));
    }

    #endregion

    #region IsClosing Tests (Issue #1293)

    [TestMethod]
    public void IsClosing_InitiallyFalse()
    {
        // Arrange
        var appState = new AppState();

        // Act & Assert - should default to false
        Assert.IsFalse(appState.IsClosing);
    }

    [TestMethod]
    public void IsClosing_WhenSetTrue_StoresValue()
    {
        // Arrange
        var appState = new AppState();

        // Act
        appState.IsClosing = true;

        // Assert
        Assert.IsTrue(appState.IsClosing);
    }

    [TestMethod]
    public void IsClosing_CanBeResetToFalse()
    {
        // Arrange
        var appState = new AppState();
        appState.IsClosing = true;

        // Act
        appState.IsClosing = false;

        // Assert
        Assert.IsFalse(appState.IsClosing);
    }

    #endregion

    [TestMethod]
    public void RootDirectory_Headless_HonorsOverrideVariable()
    {
        var before = Environment.GetEnvironmentVariable(AppState.RootDirectoryOverrideVariable);
        var folder = Path.Combine(Path.GetTempPath(), "StoryCADHeadlessRoot");
        try
        {
            Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, folder);

            var appState = new AppState { Headless = true };

            Assert.AreEqual(folder, appState.RootDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, before);
        }
    }

    [TestMethod]
    public void RootDirectory_NotHeadless_HonorsOverrideOnlyInDebug()
    {
        var before = Environment.GetEnvironmentVariable(AppState.RootDirectoryOverrideVariable);
        var folder = Path.Combine(Path.GetTempPath(), "StoryCADWindowRoot");
        try
        {
            Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, folder);

            var appState = new AppState { Headless = false };

#if DEBUG
            // The UI automation runner is a windowed Debug build (#1421).
            Assert.AreEqual(folder, appState.RootDirectory);
#else
            Assert.AreNotEqual(folder, appState.RootDirectory, "a shipped windowed app ignores the variable");
#endif
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppState.RootDirectoryOverrideVariable, before);
        }
    }
}
