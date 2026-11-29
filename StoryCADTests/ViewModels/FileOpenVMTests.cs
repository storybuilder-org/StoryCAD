using CommunityToolkit.Mvvm.DependencyInjection;
using StoryCADLib.ViewModels;

namespace StoryCADTests.ViewModels;

[TestClass]
public partial class FileOpenVMTests
{
    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void FileOpenVM_CanBeCreatedFromIoC()
    {
        // Arrange & Act
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();

        // Assert
        Assert.IsNotNull(fileOpenVM);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void FileOpenVM_InitializesPropertiesCorrectly()
    {
        // Arrange & Act
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();

        // Assert
        Assert.IsNotNull(fileOpenVM.SampleNames);
        Assert.IsTrue(fileOpenVM.SampleNames.Count > 0, "Should have sample stories loaded");
        Assert.AreEqual(-1, fileOpenVM.SelectedRecentIndex);
        Assert.AreEqual(string.Empty, fileOpenVM.OutlineName);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void ProjectTemplateNames_IsInitialized()
    {
        // Arrange & Act
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();

        // Assert
        Assert.IsNotNull(fileOpenVM.ProjectTemplateNames);
        Assert.AreEqual(6, fileOpenVM.ProjectTemplateNames.Count);
        Assert.AreEqual("Blank Outline", fileOpenVM.ProjectTemplateNames[0]);
        Assert.AreEqual("Overview and Story Problem", fileOpenVM.ProjectTemplateNames[1]);
        Assert.AreEqual("Folders", fileOpenVM.ProjectTemplateNames[2]);
        Assert.AreEqual("External and Internal Problems", fileOpenVM.ProjectTemplateNames[3]);
        Assert.AreEqual("Protagonist and Antagonist", fileOpenVM.ProjectTemplateNames[4]);
        Assert.AreEqual("Problems and Characters", fileOpenVM.ProjectTemplateNames[5]);
    }

    #region File Open menu lists and selected rows (#1716)

    private string _tempFolder;

    [TestCleanup]
    public void ResetMenuLists()
    {
        // FileOpenVM is a singleton: leave it as a new one would be for the next test.
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        fileOpenVM.SetMenuLists([], []);
        fileOpenVM.SelectedRecentIndex = -1;

        if (_tempFolder != null && Directory.Exists(_tempFolder))
        {
            Directory.Delete(_tempFolder, true);
        }
    }

    /// <summary>
    ///     Makes three outline paths in a temporary folder. The file of each path exists,
    ///     but for the one at <paramref name="missing" /> (0-based; -1 for none).
    /// </summary>
    private string[] MakeRecentFiles(int missing)
    {
        _tempFolder = Path.Combine(Path.GetTempPath(), "FileOpenVMTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempFolder);
        var paths = new string[3];
        for (var i = 0; i < paths.Length; i++)
        {
            paths[i] = Path.Combine(_tempFolder, $"Outline{i + 1}.stbx");
            if (i != missing)
            {
                File.WriteAllText(paths[i], string.Empty);
            }
        }

        return paths;
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SetMenuLists_WithBackups_SelectsNewestBackup()
    {
        // Arrange: a row chosen at an earlier opening
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        fileOpenVM.SelectedBackupIndex = 2;

        // Act
        fileOpenVM.SetMenuLists([], ["newest.zip", "middle.zip", "oldest.zip"]);

        // Assert
        Assert.AreEqual(0, fileOpenVM.SelectedBackupIndex);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SetMenuLists_WithNoBackups_SelectsNoBackup()
    {
        // Arrange
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        fileOpenVM.SelectedBackupIndex = 0;

        // Act
        fileOpenVM.SetMenuLists([], []);

        // Assert
        Assert.AreEqual(-1, fileOpenVM.SelectedBackupIndex);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SetMenuLists_RecentRowNoLongerInList_SelectsNoRecentFile()
    {
        // Arrange: row 2 was chosen when the list had three rows; now it has two
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        var recentFiles = MakeRecentFiles(missing: 0);
        fileOpenVM.SelectedRecentIndex = 2;

        // Act
        fileOpenVM.SetMenuLists(recentFiles, []);

        // Assert
        Assert.AreEqual(-1, fileOpenVM.SelectedRecentIndex);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SetMenuLists_RecentRowStillInList_KeepsIt()
    {
        // Arrange
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        var recentFiles = MakeRecentFiles(missing: -1);
        fileOpenVM.SelectedRecentIndex = 1;

        // Act
        fileOpenVM.SetMenuLists(recentFiles, []);

        // Assert
        Assert.AreEqual(1, fileOpenVM.SelectedRecentIndex);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SetMenuLists_MissingRecentFile_IsNotInRecentPaths()
    {
        // Arrange
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        var recentFiles = MakeRecentFiles(missing: 0);

        // Act
        fileOpenVM.SetMenuLists(recentFiles, []);

        // Assert
        CollectionAssert.AreEqual(new[] { recentFiles[1], recentFiles[2] }, fileOpenVM.RecentPaths);
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SelectedBackupPath_EmptyListIndexZero_ReturnsNull()
    {
        // Arrange: the state that ended StoryCAD in #1716
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        fileOpenVM.SetMenuLists([], []);
        fileOpenVM.SelectedBackupIndex = 0;

        // Act & Assert
        Assert.IsNull(fileOpenVM.SelectedBackupPath());
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SelectedBackupPath_IndexEqualsLength_ReturnsNull()
    {
        // Arrange
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        fileOpenVM.SetMenuLists([], ["newest.zip", "middle.zip", "oldest.zip"]);
        fileOpenVM.SelectedBackupIndex = 3;

        // Act & Assert
        Assert.IsNull(fileOpenVM.SelectedBackupPath());
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SelectedBackupPath_ValidIndex_ReturnsThatPath()
    {
        // Arrange
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        fileOpenVM.SetMenuLists([], ["newest.zip", "middle.zip", "oldest.zip"]);
        fileOpenVM.SelectedBackupIndex = 1;

        // Act & Assert
        Assert.AreEqual("middle.zip", fileOpenVM.SelectedBackupPath());
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SelectedRecentPath_FirstFileMissing_ReturnsFileOfRow()
    {
        // Arrange: the menu shows files 2 and 3; the second row is file 3
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        var recentFiles = MakeRecentFiles(missing: 0);
        fileOpenVM.SetMenuLists(recentFiles, []);
        fileOpenVM.SelectedRecentIndex = 1;

        // Act & Assert
        Assert.AreEqual(recentFiles[2], fileOpenVM.SelectedRecentPath());
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SelectedRecentPath_MiddleFileMissing_ReturnsFileOfRow()
    {
        // Arrange: the menu shows files 1 and 3; the second row is file 3
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        var recentFiles = MakeRecentFiles(missing: 1);
        fileOpenVM.SetMenuLists(recentFiles, []);
        fileOpenVM.SelectedRecentIndex = 1;

        // Act & Assert
        Assert.AreEqual(recentFiles[2], fileOpenVM.SelectedRecentPath());
    }

    [TestMethod]
    [TestCategory("CrossPlatform")]
    public void SelectedRecentPath_IndexEqualsRowCount_ReturnsNull()
    {
        // Arrange
        var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
        var recentFiles = MakeRecentFiles(missing: -1);
        fileOpenVM.SetMenuLists(recentFiles, []);
        fileOpenVM.SelectedRecentIndex = 3;

        // Act & Assert
        Assert.IsNull(fileOpenVM.SelectedRecentPath());
    }

    #endregion
}
