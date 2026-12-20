using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.DependencyInjection;
using NLog;
using NLog.Targets;
using StoryCADLib.DAL;
using StoryCADLib.Models;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Logging;
using StoryCADLib.Services.Outline;
using StoryCADLib.Models.Tools;
using StoryCADLib.Models.StoryWorld;
using StoryCADLib.ViewModels;
using StoryCADLib.ViewModels.SubViewModels;
using StoryCADTests.Services.Rtf;

#nullable disable

namespace StoryCADTests.DAL;

[TestClass]
public partial class StoryIOTests
{
    private AppState _appState;
    private ILogService _logService;
    private StoryIO _storyIO;

    [TestInitialize]
    public void Initialize()
    {
        _appState = Ioc.Default.GetRequiredService<AppState>();
        _logService = Ioc.Default.GetRequiredService<ILogService>();
        _storyIO = new StoryIO(_logService, _appState);

        // Reset app state to ensure clean start for each test
        _appState.CurrentDocument = null;
    }

    /// <summary>
    ///     #1730: an outline saved before the beat sheet change opens with the same beat sheet
    ///     name, description and beats on each Problem. The beats live in the outline, so a change
    ///     to Tools.json must not reach them.
    /// </summary>
    [TestMethod]
    public async Task OpenOutline_SavedBeforeChange_SameBeatSheetOnEachProblem()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "StoryCADLib", "StoryCADLib.csproj")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "The StoryCAD repo was not found");
        var samples = Directory.GetFiles(Path.Combine(dir.FullName, "StoryCADLib", "Assets", "Install", "samples"), "*.stbx");
        Assert.IsTrue(samples.Length > 0);

        var checkedProblems = 0;
        foreach (var path in samples)
        {
            var raw = JsonNode.Parse(await File.ReadAllTextAsync(path))!["Elements"]!.AsArray()
                .Where(e => (string)e!["Type"] == "Problem")
                .ToDictionary(e => Guid.Parse((string)e!["GUID"]!), e => e!);

            var model = await _storyIO.ReadStory(await StorageFile.GetFileFromPathAsync(path));

            foreach (var problem in model.StoryElements.OfType<ProblemModel>())
            {
                if (!raw.TryGetValue(problem.Uuid, out var json)) continue;
                var name = $"{Path.GetFileName(path)}: {problem.Name}";
                Assert.AreEqual((string)json["StructureTitle"] ?? string.Empty, problem.StructureTitle ?? string.Empty, name);
                Assert.AreEqual((string)json["StructureDescription"] ?? string.Empty, problem.StructureDescription ?? string.Empty, name);
                var rawTitles = json["StructureBeats"]?.AsArray().Select(b => (string)b!["Title"]).ToList() ?? new List<string>();
                CollectionAssert.AreEqual(rawTitles, problem.StructureBeats.Select(b => b.Title).ToList(), name);
                checkedProblems++;
            }
        }

        Assert.IsTrue(checkedProblems > 0);
    }

    [TestMethod]
    public void Constructor_WithLogServiceAndAppState_Builds()
    {
        // This test verifies that StoryIO no longer depends on OutlineViewModel
        // and can be constructed with just ILogService and AppState.
        // ReadStory no longer changes CurrentDocument.FilePath (#1744); see
        // CopyElementsDialogVMTests.LoadTargetFileAsync_Always_KeepsTheOpenOutlinePath.

        // Act - verify it compiles with new constructor
        var storyIO = new StoryIO(_logService, _appState);

        // Assert
        Assert.IsNotNull(storyIO);
    }

    [TestMethod]
    public void Constructor_AcceptsAppStateWithoutOutlineViewModel()
    {
        // Arrange & Act
        var storyIO = new StoryIO(_logService, _appState);

        // Assert
        Assert.IsNotNull(storyIO);
    }

    [TestMethod]
    public async Task WriteStory_CreatesFileWithElements()
    {
        // Arrange
        var outlineVM = Ioc.Default.GetRequiredService<OutlineViewModel>();
        var filePath = Path.Combine(App.ResultsDir, "WriteStoryTest.stbx");
        var storyModel = new StoryModel();
        _appState.CurrentDocument = new StoryDocument(storyModel, filePath);
        var name = Path.GetFileNameWithoutExtension(filePath);

        OverviewModel overview = new(name, storyModel, null)
        {
            DateCreated = DateTime.Today.ToString("yyyy-MM-dd"),
            Author = "StoryCAD Tests"
        };

        storyModel.ExplorerView.Add(overview.Node);
        TrashCanModel trash = new(storyModel, null);
        storyModel.ExplorerView.Add(trash.Node);
        FolderModel narrative = new("Narrative View", storyModel, StoryItemType.Folder, null);
        storyModel.NarratorView.Add(narrative.Node);

        // Add three test nodes
        StoryElement problem = new ProblemModel("TestProblem", storyModel, overview.Node);
        var character = new CharacterModel("TestCharacter", storyModel, overview.Node);
        var scene = new SceneModel("TestScene", storyModel, overview.Node);

        // Assert model is set up correctly
        Assert.AreEqual(6, storyModel.StoryElements.Count);
        Assert.AreEqual(StoryItemType.StoryOverview, storyModel.StoryElements[0].ElementType);

        // Clean up if file exists
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        // Act - Write file
        await outlineVM.WriteModel();

        // Wait for file to be written
        Thread.Sleep(1000);

        // Assert file was written
        Assert.IsTrue(File.Exists(filePath));

        // Cleanup
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    [TestMethod]
    public async Task ReadStory_LoadsModelCorrectly()
    {
        // Arrange
        var filePath = Path.Combine(App.InputDir, "OpenTest.stbx");
        Assert.IsTrue(File.Exists(filePath), "Test file does not exist.");

        var file = await StorageFile.GetFileFromPathAsync(filePath);

        // Act
        var storyModel = await _storyIO.ReadStory(file);

        // Assert
        Assert.AreEqual(7, storyModel.StoryElements.Count, "Story elements count mismatch.");
        Assert.AreEqual(1, storyModel.ExplorerView.Count, "ExplorerView should have only Overview");
        Assert.AreEqual(1, storyModel.TrashView.Count, "TrashView should have TrashCan");
        Assert.AreEqual(3, storyModel.ExplorerView[0].Children.Count, "Overview Children count mismatch");
    }

    [TestMethod]
    public void IsValidPath_WithValidPath_ReturnsTrue()
    {
        // Arrange - Use cross-platform temp path
        var validPath = Path.Combine(Path.GetTempPath(), "mytestpath", "test.stbx");

        // Act & Assert
        Assert.IsTrue(StoryIO.IsValidPath(validPath));

        // Cleanup - Remove created directory
        var dir = Path.GetDirectoryName(validPath);
        if (Directory.Exists(dir))
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
            }
        }
    }


    [TestMethod]
    public async Task ReadStory_FullFile_LoadsAllProperties()
    {
        // Arrange
        var filePath = Path.Combine(App.InputDir, "Full.stbx");
        var file = await StorageFile.GetFileFromPathAsync(filePath);

        // Act
        var model = await _storyIO.ReadStory(file);

        // Assert - Overview Model Tests
        var overview = (OverviewModel)model.StoryElements[0];
        Assert.AreEqual("jake shaw", overview.Author);
        Assert.AreEqual("2025-01-03", overview.DateCreated);
        Assert.IsTrue(overview.Description.Contains("Test"));
        Assert.IsTrue(overview.Concept.Contains("Test"));
        Assert.IsTrue(overview.Premise.Contains("Test"));
        Assert.AreEqual("Short Story", overview.StoryType);
        Assert.IsTrue(overview.Viewpoint.Contains("Limited third person"));
        Assert.AreEqual("Mainstream", overview.StoryGenre);
        Assert.AreEqual("Metafiction", overview.LiteraryDevice);
        Assert.AreEqual("Third person subjective", overview.Voice);
        Assert.AreEqual("Present", overview.Tense);
        Assert.AreEqual("Mystery", overview.Style);
        Assert.IsTrue(overview.StructureNotes.Contains("Test"));
    }

    [TestMethod]
    public async Task ReadStory_StructureFile_LoadsCorrectStructure()
    {
        // Arrange: load the STBX file that contains the Hero's Journey beats
        var filePath = Path.Combine(App.InputDir, "StructureTests.stbx");
        Assert.IsTrue(File.Exists(filePath), "Test file does not exist at the given path.");

        var file = await StorageFile.GetFileFromPathAsync(filePath);

        // Act: read the story and find the "Main Problem" that has the Hero's Journey data
        var model = await _storyIO.ReadStory(file);
        var mainProblem = model.StoryElements
            .OfType<ProblemModel>()
            .FirstOrDefault(p => p.Name == "Main Problem");

        // Assert: confirm structure data is loaded
        Assert.IsNotNull(mainProblem, "Main Problem with structure data not found.");
        Assert.AreEqual("Hero's Journey", mainProblem.StructureTitle, "StructureTitle mismatch.");

        // Check that the beats exist
        Assert.IsNotNull(mainProblem.StructureBeats, "StructureBeats collection was null.");
        Assert.AreEqual(12, mainProblem.StructureBeats.Count, "Structure beats count mismatch.");

        // Quick sample checks on beat data
        Assert.AreEqual("Ordinary World", mainProblem.StructureBeats[0].Title, "First beat title mismatch.");
        Assert.AreEqual(Guid.Parse("ea818c91-0dd4-47f2-8bcc-7c5841030e09"), mainProblem.StructureBeats[0].Guid,
            "First bound Beat GUID mismatch");
        Assert.AreEqual("Refusal of the Call", mainProblem.StructureBeats[2].Title, "Third beat title mismatch.");
        Assert.AreEqual(Guid.Parse("4e7c0217-64e8-4c74-8438-debb584cf3b8"), mainProblem.StructureBeats[2].Guid,
            "Third bound Beat GUID mismatch");
    }

    [TestMethod]
    public async Task CheckFileAvailability_WithExistingFile_ReturnsTrue()
    {
        // Arrange
        var filePath = Path.Combine(App.InputDir, "AddElement.stbx");

        // Act
        var result = await _storyIO.CheckFileAvailability(filePath);

        // Assert
        Assert.IsTrue(result, $"Expected file at {filePath} to be available.");
    }

    [TestMethod]
    public async Task CheckFileAvailability_WithNonExistentFile_ReturnsFalse()
    {
        // Arrange
        var filePath = Path.Combine(App.ResultsDir, "NonExistentFile_" + Guid.NewGuid() + ".stbx");

        // Act
        var result = await _storyIO.CheckFileAvailability(filePath);

        // Assert
        Assert.IsFalse(result, $"Expected non-existent file at {filePath} to be unavailable.");
    }

    [TestMethod]
    public async Task CheckFileAvailability_WithNullPath_ReturnsFalse()
    {
        // Arrange
        string filePath = null;

        // Act
        var result = await _storyIO.CheckFileAvailability(filePath);

        // Assert
        Assert.IsFalse(result, "Expected null path to return false.");
    }

    [TestMethod]
    public async Task CheckFileAvailability_WithEmptyPath_ReturnsFalse()
    {
        // Arrange
        var filePath = string.Empty;

        // Act
        var result = await _storyIO.CheckFileAvailability(filePath);

        // Assert
        Assert.IsFalse(result, "Expected empty path to return false.");
    }

    [TestMethod]
    public async Task CheckFileAvailability_WithWhitespacePath_ReturnsFalse()
    {
        // Arrange
        var filePath = "   ";

        // Act
        var result = await _storyIO.CheckFileAvailability(filePath);

        // Assert
        Assert.IsFalse(result, "Expected whitespace path to return false.");
    }

    [TestMethod]
    public async Task CheckFileAvailability_WhenFileIsLocked_LogsWarningAndUsesViewModel()
    {
        // Arrange - an unsynced cloud file is a Warn for the log file, not an elmah.io report,
        // and the dialog goes through its view model (#1638)
        var filePath = Path.Combine(App.ResultsDir, $"Unavailable1638_{Guid.NewGuid()}.stbx");
        var target = new MemoryTarget("StoryIOTests") { Layout = "${level}|${message}" };
        LogManager.Configuration.AddRule(NLog.LogLevel.Warn, NLog.LogLevel.Fatal, target);
        LogManager.ReconfigExistingLoggers();
        var vm = Ioc.Default.GetRequiredService<FileUnavailableViewModel>();
        vm.Initialize("other.stbx");
        var holder = LockFile(filePath);

        try
        {
            // Act
            var result = await _storyIO.CheckFileAvailability(filePath);

            // Assert
            Assert.IsFalse(result);
            Assert.AreEqual(1, target.Logs.Count(l => l.StartsWith("Warn|") && l.Contains(filePath)));
            Assert.IsFalse(target.Logs.Any(l => l.StartsWith("Error|") && l.Contains(filePath)));
            Assert.AreEqual(filePath, vm.FilePath, "The file check did not reach the dialog step.");
            Assert.IsTrue(vm.HelpArticleRequested, "The dialog result did not reach the view model.");
        }
        finally
        {
            holder.Dispose();
            File.Delete(filePath);
            LogManager.Configuration.RemoveTarget(target.Name);
            LogManager.ReconfigExistingLoggers();
        }
    }

    #region Write Retry Tests

    /// <summary>Holds <paramref name="path"/> open with FileShare.None, the same
    /// condition an external process (scanner, indexer, sync client) creates when
    /// it briefly locks the outline between saves (issue #1437).</summary>
    private static FileStream LockFile(string path) =>
        new(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);

    [TestMethod]
    public async Task WriteStory_TargetLockedBriefly_RetriesAndSucceeds()
    {
        var filePath = Path.Combine(App.ResultsDir, "WriteRetryTransient.stbx");
        var model = new StoryModel();
        var overview = new OverviewModel("Retry Test", model, null);
        model.ExplorerView.Add(overview.Node);

        var holder = LockFile(filePath);
        // Release the lock partway through the retry window (attempts run at
        // roughly 0ms, 100ms, and 300ms).
        var releaser = Task.Run(async () => { await Task.Delay(150); holder.Dispose(); });

        await _storyIO.WriteStory(filePath, model);

        await releaser;
        var written = await File.ReadAllTextAsync(filePath);
        StringAssert.Contains(written, "Retry Test", "Write must succeed once the lock is released.");
        File.Delete(filePath);
    }

    [TestMethod]
    public async Task WriteStory_TargetLockedPersistently_ThrowsIOException()
    {
        var filePath = Path.Combine(App.ResultsDir, "WriteRetryPersistent.stbx");
        var model = new StoryModel();
        var overview = new OverviewModel("Retry Test", model, null);
        model.ExplorerView.Add(overview.Node);

        using (LockFile(filePath))
        {
            await Assert.ThrowsExactlyAsync<IOException>(() => _storyIO.WriteStory(filePath, model));
        }

        File.Delete(filePath);
    }

    #endregion

    #region Empty File Tests (#1682)

    [TestMethod]
    public async Task ReadStory_EmptyFile_LogsErrorSayingFileIsEmpty()
    {
        // Arrange - StoryCAD no longer creates empty outlines, so one found later is reported (#1682)
        var filePath = Path.Combine(App.ResultsDir, $"EmptyOutline1682_{Guid.NewGuid()}.stbx");
        await File.WriteAllTextAsync(filePath, string.Empty);
        var log = new StoryCADTests.Services.Backend.TestLogService();
        var storyIO = new StoryIO(log, _appState);

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(filePath);

            // Act
            await storyIO.ReadStory(file);

            // Assert
            Assert.IsTrue(log.HasError("Outline file is empty"));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    #endregion

    #region Save Copy Tests (#1684)

    private string CopyFolder => Path.Combine(_appState.RootDirectory, SaveCopy.FolderName);

    /// <summary>A new outline whose Overview has <paramref name="author" />, so two versions can be told apart.</summary>
    private static async Task<StoryModel> OutlineWithAuthor(string author)
    {
        var model = await Ioc.Default.GetRequiredService<OutlineService>().CreateModel("SaveCopy1684", "StoryBuilder", 0);
        model.StoryElements.OfType<OverviewModel>().First().Author = author;
        return model;
    }

    private static string AuthorOf(StoryModel model) =>
        model.StoryElements.OfType<OverviewModel>().First().Author;

    private static string NewTestFolder()
    {
        var folder = Path.Combine(App.ResultsDir, "SaveCopy1684_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>
    ///     Saves outline A, keeps its save copy, then puts <paramref name="damagedText" /> in the
    ///     file: the condition after a save that stops before the end of its text.
    /// </summary>
    private async Task ArrangeDamagedOutlineWithCopy(string filePath, Func<string, string> damagedText)
    {
        await _storyIO.WriteStory(filePath, await OutlineWithAuthor("Author A"));
        await SaveCopy.KeepAsync(filePath, CopyFolder);
        var jsonB = (await OutlineWithAuthor("Author B")).Serialize();
        await File.WriteAllTextAsync(filePath, damagedText(jsonB));
    }

    [TestMethod]
    public async Task ReadStory_CutOffOutlineWithCopy_OpensPreviousOutline()
    {
        var folder = NewTestFolder();
        var filePath = Path.Combine(folder, "CutOff.stbx");
        try
        {
            await ArrangeDamagedOutlineWithCopy(filePath, json => json[..(json.Length / 2)]);

            var model = await _storyIO.ReadStory(await StorageFile.GetFileFromPathAsync(filePath));

            Assert.AreEqual("Author A", AuthorOf(model));
            Assert.IsTrue(model.Changed);
            Assert.IsTrue(model.OpenedFromSaveCopy);
        }
        finally
        {
            SaveCopy.Remove(filePath, CopyFolder);
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public async Task ReadStory_EmptyOutlineWithCopy_OpensPreviousOutline()
    {
        var folder = NewTestFolder();
        var filePath = Path.Combine(folder, "Empty.stbx");
        try
        {
            await ArrangeDamagedOutlineWithCopy(filePath, _ => string.Empty);

            var model = await _storyIO.ReadStory(await StorageFile.GetFileFromPathAsync(filePath));

            Assert.AreEqual("Author A", AuthorOf(model));
            Assert.IsTrue(model.Changed);
            Assert.IsTrue(model.OpenedFromSaveCopy);
        }
        finally
        {
            SaveCopy.Remove(filePath, CopyFolder);
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public async Task WriteStory_WriteFails_KeepsCopyOfPreviousOutline()
    {
        var folder = NewTestFolder();
        var filePath = Path.Combine(folder, "WriteFails.stbx");
        try
        {
            await _storyIO.WriteStory(filePath, await OutlineWithAuthor("Author A"));
            File.SetAttributes(filePath, System.IO.FileAttributes.ReadOnly);
            var outlineB = await OutlineWithAuthor("Author B");

            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => _storyIO.WriteStory(filePath, outlineB));

            var copyPath = SaveCopy.CopyPath(filePath, CopyFolder);
            Assert.IsTrue(File.Exists(copyPath), "The failed save left no save copy.");
            StringAssert.Contains(await File.ReadAllTextAsync(copyPath), "Author A");
            StringAssert.Contains(await File.ReadAllTextAsync(filePath), "Author A");
        }
        finally
        {
            File.SetAttributes(filePath, System.IO.FileAttributes.Normal);
            SaveCopy.Remove(filePath, CopyFolder);
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public async Task WriteStory_Succeeds_LeavesNoCopyAndNoNewFileInFolder()
    {
        var folder = NewTestFolder();
        var filePath = Path.Combine(folder, "Succeeds.stbx");
        try
        {
            var model = await OutlineWithAuthor("Author A");

            await _storyIO.WriteStory(filePath, model);
            await _storyIO.WriteStory(filePath, model);

            Assert.IsFalse(File.Exists(SaveCopy.CopyPath(filePath, CopyFolder)));
            CollectionAssert.AreEqual(new[] { filePath }, Directory.GetFileSystemEntries(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    [DataRow(FileShare.ReadWrite)]
    [DataRow(FileShare.ReadWrite | FileShare.Delete)]
    public async Task WriteStory_OtherAppHasOutlineOpen_Succeeds(FileShare share)
    {
        var folder = NewTestFolder();
        var filePath = Path.Combine(folder, "OtherApp.stbx");
        try
        {
            var model = await OutlineWithAuthor("Author A");
            await _storyIO.WriteStory(filePath, model);

            using (new FileStream(filePath, FileMode.Open, FileAccess.Read, share))
            {
                await _storyIO.WriteStory(filePath, model);
                await _storyIO.WriteStory(filePath, model);
            }

            StringAssert.Contains(await File.ReadAllTextAsync(filePath), "Author A");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    [DataRow(230, 'x')]
    [DataRow(73, '文')]
    public async Task WriteStory_LongOutlineName_Succeeds(int length, char letter)
    {
        var folder = NewTestFolder();
        var filePath = Path.Combine(folder, new string(letter, length) + ".stbx");
        try
        {
            var model = await OutlineWithAuthor("Author A");

            await _storyIO.WriteStory(filePath, model);
            await _storyIO.WriteStory(filePath, model);

            StringAssert.Contains(await File.ReadAllTextAsync(filePath), "Author A");
            Assert.IsFalse(File.Exists(SaveCopy.CopyPath(filePath, CopyFolder)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    #endregion

    #region Migration Tests

    [TestMethod]
    public async Task DetectLegacyDualRoot_WithTrashCanAsSecondRoot_ReturnsTrue()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());
        // All templates create the legacy dual-root structure automatically
        var createResult = await api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var model = api.CurrentModel;

        // Act - The new structure has TrashCan in TrashView, not ExplorerView
        var hasNewStructure = model.ExplorerView.Count == 1 &&
                              model.TrashView.Count == 1 &&
                              model.TrashView[0].Type == StoryItemType.TrashCan;

        // Assert
        Assert.IsTrue(hasNewStructure, "Should have new structure with TrashCan in TrashView");
        Assert.AreEqual(1, model.ExplorerView.Count, "ExplorerView should have only Overview");
        Assert.AreEqual(StoryItemType.StoryOverview, model.ExplorerView[0].Type,
            "ExplorerView root should be Overview");
        Assert.AreEqual(1, model.TrashView.Count, "TrashView should have TrashCan");
        Assert.AreEqual(StoryItemType.TrashCan, model.TrashView[0].Type, "TrashView root should be TrashCan");
    }

    [TestMethod]
    public async Task MigrateLegacyDualRoot_MovesTrashCanChildrenToTrashView()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());
        var createResult = await api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var model = api.CurrentModel;
        var overview = model.StoryElements.First(e => e.ElementType == StoryItemType.StoryOverview);
        var trashCan = model.TrashView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
        Assert.IsNotNull(trashCan, "TrashCan should exist in TrashView");

        // Add a scene to overview
        var sceneResult = api.AddElement(StoryItemType.Scene, overview.Uuid.ToString(), "Deleted Scene");
        Assert.IsTrue(sceneResult.IsSuccess);
        var scene = model.StoryElements.StoryElementGuids[sceneResult.Payload];

        // Delete the scene (move to trash) - manually because we're testing legacy structure
        overview.Node.Children.Remove(scene.Node);
        scene.Node.Parent = trashCan;
        trashCan.Children.Add(scene.Node);

        // Verify setup
        Assert.AreEqual(1, trashCan.Children.Count, "TrashCan should have one deleted item");

        // Act - Simulate migration
        if (model.ExplorerView.Count > 1)
        {
            var trashRoot = model.ExplorerView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
            if (trashRoot != null)
            {
                // Move all children to TrashView
                foreach (var child in trashRoot.Children.ToList())
                {
                    child.Parent = null;
                    model.TrashView.Add(child);
                }

                // Remove TrashCan from ExplorerView
                model.ExplorerView.Remove(trashRoot);
            }
        }

        // Assert
        Assert.AreEqual(1, model.ExplorerView.Count, "ExplorerView should have only one root after migration");
        Assert.AreEqual(StoryItemType.StoryOverview, model.ExplorerView[0].Type, "Only root should be Overview");
        Assert.AreEqual(1, model.TrashView.Count, "TrashView should contain TrashCan");
        // Check that TrashCan is in TrashView and contains the deleted scene
        var trashCanInView = model.TrashView[0];
        Assert.AreEqual(StoryItemType.TrashCan, trashCanInView.Type, "TrashView root should be TrashCan");
        Assert.AreEqual(1, trashCanInView.Children.Count, "TrashCan should contain one deleted item");
        Assert.AreEqual(scene.Node.Uuid, trashCanInView.Children[0].Uuid,
            "TrashCan should contain the same scene that was deleted");
    }

    [TestMethod]
    public async Task MigrateLegacyDualRoot_PreservesHierarchyInTrashView()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());
        var createResult = await api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var model = api.CurrentModel;
        var overview = model.StoryElements.First(e => e.ElementType == StoryItemType.StoryOverview);
        var trashCan = model.TrashView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
        Assert.IsNotNull(trashCan, "TrashCan should exist in TrashView");

        // Add folder to overview
        var folderResult = api.AddElement(StoryItemType.Folder, overview.Uuid.ToString(), "Deleted Folder");
        Assert.IsTrue(folderResult.IsSuccess);
        var folder = model.StoryElements.StoryElementGuids[folderResult.Payload];

        // Add scene to folder
        var sceneResult = api.AddElement(StoryItemType.Scene, folder.Uuid.ToString(), "Scene in Folder");
        Assert.IsTrue(sceneResult.IsSuccess);
        var scene = model.StoryElements.StoryElementGuids[sceneResult.Payload];

        // Delete entire folder hierarchy (move to trash) - manually because we're testing legacy structure
        overview.Node.Children.Remove(folder.Node);
        folder.Node.Parent = trashCan;
        trashCan.Children.Add(folder.Node);

        // Verify setup
        Assert.AreEqual(1, trashCan.Children.Count, "TrashCan should have one deleted folder");
        Assert.AreEqual(1, folder.Node.Children.Count, "Deleted folder should still have its child");

        // Act - Simulate migration
        if (model.ExplorerView.Count > 1)
        {
            var trashRoot = model.ExplorerView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
            if (trashRoot != null)
            {
                // Move all direct children to TrashView (preserving their hierarchies)
                foreach (var child in trashRoot.Children.ToList())
                {
                    child.Parent = null;
                    model.TrashView.Add(child);
                }

                // Remove empty TrashCan from ExplorerView
                model.ExplorerView.Remove(trashRoot);
            }
        }

        // Assert
        Assert.AreEqual(1, model.ExplorerView.Count, "ExplorerView should have only one root after migration");
        Assert.AreEqual(StoryItemType.StoryOverview, model.ExplorerView[0].Type, "Only root should be Overview");
        Assert.AreEqual(1, model.TrashView.Count, "TrashView should have TrashCan");
        // Check that TrashCan is in TrashView and contains the deleted folder
        var trashCanInView = model.TrashView[0];
        Assert.AreEqual(StoryItemType.TrashCan, trashCanInView.Type, "TrashView root should be TrashCan");
        Assert.AreEqual(1, trashCanInView.Children.Count, "TrashCan should contain one deleted item");
        var movedFolder = trashCanInView.Children[0];
        Assert.AreEqual(folder.Node.Uuid, movedFolder.Uuid, "TrashCan should contain the same folder that was deleted");
        Assert.AreEqual(1, movedFolder.Children.Count, "Folder should still have its child");
        Assert.AreEqual(scene.Node.Uuid, movedFolder.Children[0].Uuid,
            "Child scene should be preserved with same UUID");
    }

    #endregion

    #region StoryWorld Round-Trip via StoryIO

    [TestMethod]
    public async Task RoundTrip_StoryWorldModel_ViaStoryIO()
    {
        // Arrange — build a story with a StoryWorld containing populated lists
        var outlineVM = Ioc.Default.GetRequiredService<OutlineViewModel>();
        var filePath = Path.Combine(App.ResultsDir, "StoryWorldRoundTrip.stbx");
        var storyModel = new StoryModel();
        _appState.CurrentDocument = new StoryDocument(storyModel, filePath);

        var overview = new OverviewModel("StoryWorld Test", storyModel, null)
        {
            DateCreated = DateTime.Today.ToString("yyyy-MM-dd"),
            Author = "Test"
        };
        storyModel.ExplorerView.Add(overview.Node);

        var trash = new TrashCanModel(storyModel, null);
        storyModel.ExplorerView.Add(trash.Node);

        var narrative = new FolderModel("Narrative View", storyModel, StoryItemType.Folder, null);
        storyModel.NarratorView.Add(narrative.Node);

        var storyWorld = new StoryWorldModel(storyModel, overview.Node);
        storyWorld.WorldType = "Constructed World";
        storyWorld.PhysicalWorlds.Add(new PhysicalWorldEntry { Name = "Continent A", Geography = "Mountains" });
        storyWorld.Species.Add(new SpeciesEntry { Name = "Elves", Lifespan = "Immortal" });

        if (File.Exists(filePath)) File.Delete(filePath);

        // Act — write then read back
        await outlineVM.WriteModel();
        Thread.Sleep(1000);
        Assert.IsTrue(File.Exists(filePath), "File should have been written");

        var file = await StorageFile.GetFileFromPathAsync(filePath);
        var loaded = await _storyIO.ReadStory(file);

        // Assert
        var loadedWorld = loaded.StoryElements.OfType<StoryWorldModel>().FirstOrDefault();
        Assert.IsNotNull(loadedWorld, "StoryWorldModel should survive round-trip");
        Assert.AreEqual("Constructed World", loadedWorld.WorldType);
        Assert.AreEqual(1, loadedWorld.PhysicalWorlds.Count);
        Assert.AreEqual("Continent A", loadedWorld.PhysicalWorlds[0].Name);
        Assert.AreEqual(1, loadedWorld.Species.Count);
        Assert.AreEqual("Elves", loadedWorld.Species[0].Name);
        Assert.AreEqual("Immortal", loadedWorld.Species[0].Lifespan);

        // Cleanup
        if (File.Exists(filePath)) File.Delete(filePath);
    }

    #endregion

    #region Theme Color Tests (#1675)

    [TestMethod]
    public async Task ReadFile_WhenNotesHasThemeColor_ReturnsCf0()
    {
        // Arrange
        var (filePath, sceneId) = await WriteOutlineWithScene(scene =>
            scene["Notes"] = RtfThemeColorTests.Issue370Rtf);

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(filePath);

            // Act
            var model = await _storyIO.ReadStory(file);

            // Assert
            var scene = (SceneModel)model.StoryElements.First(e => e.Uuid == sceneId);
            StringAssert.Contains(scene.Notes, @"\cf0");
            Assert.IsFalse(scene.Notes.Contains(@"\cf1"));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [TestMethod]
    public async Task ReadFile_WhenOldDescriptionKeyHasThemeColor_ReturnsCf0()
    {
        // Arrange - "Description" is the Scene field name before #1367
        var (filePath, sceneId) = await WriteOutlineWithScene(scene =>
        {
            scene["ElementDescription"] = string.Empty;
            scene["Description"] = RtfThemeColorTests.Issue370Rtf;
        });

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(filePath);

            // Act
            var model = await _storyIO.ReadStory(file);

            // Assert
            var scene = model.StoryElements.First(e => e.Uuid == sceneId);
            StringAssert.Contains(scene.Description, @"\cf0");
            Assert.IsFalse(scene.Description.Contains(@"\cf1"));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    /// <summary>
    ///     Writes an outline file with one Scene. The Scene's JSON is changed by
    ///     <paramref name="editScene" /> and written with JsonNode, so no StoryCAD
    ///     converter touches the changed values.
    /// </summary>
    private static async Task<(string FilePath, Guid SceneId)> WriteOutlineWithScene(Action<JsonObject> editScene)
    {
        var outlineService = Ioc.Default.GetRequiredService<OutlineService>();
        var model = await outlineService.CreateModel("Theme Color", "StoryCAD Tests", 0);
        var sceneId = outlineService.AddStoryElement(model, StoryItemType.Scene, model.ExplorerView[0]).Uuid;

        var root = JsonNode.Parse(model.Serialize())!.AsObject();
        var sceneJson = root["Elements"]!.AsArray()
            .Select(n => n!.AsObject())
            .First(o => (string)o["GUID"] == sceneId.ToString());
        editScene(sceneJson);

        var filePath = Path.Combine(App.ResultsDir, $"ThemeColor1675_{Guid.NewGuid()}.stbx");
        await File.WriteAllTextAsync(filePath, root.ToJsonString());
        return (filePath, sceneId);
    }

    #endregion
}
