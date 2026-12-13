using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using StoryCADLib.DAL;
using StoryCADLib.Models;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Collaborator.Contracts;

namespace StoryCADTests.DAL;

[TestClass]
public class PreferencesIOTests
{
    /// <summary>
    ///     Tests that WritePreferences saves JSON with the expected values.
    /// </summary>
    [TestMethod]
    public async Task WritePreferences_SavesFileCorrectly()
    {
        // Arrange
        var prefsIo = new PreferencesIo();

        var expectedModel = new PreferencesModel
        {
            FirstName = "Jane",
            LastName = "Doe",
            Email = "jane.doe@example.com",
            BackupOnOpen = true
        };

        // Act
        await prefsIo.WritePreferences(expectedModel);

        // Assert file exists
        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        Assert.IsTrue(File.Exists(filePath), "Preferences.json was not created!");

        // Read raw JSON to confirm
        var rawJson = File.ReadAllText(filePath);
        var actual = JsonSerializer.Deserialize<PreferencesModel>(rawJson);

        Assert.IsNotNull(actual, "Deserialization returned null model!");
        Assert.AreEqual(expectedModel.FirstName, actual.FirstName);
        Assert.AreEqual(expectedModel.LastName, actual.LastName);
        Assert.AreEqual(expectedModel.Email, actual.Email);
        Assert.AreEqual(expectedModel.BackupOnOpen, actual.BackupOnOpen);
    }

    /// <summary>
    ///     Collaborator #49: the writer's Terseness choice survives a restart.
    /// </summary>
    [TestMethod]
    public async Task WritePreferences_RoundTripsCollaboratorTerseness()
    {
        var prefsIo = new PreferencesIo();
        var expectedModel = new PreferencesModel { CollaboratorTerseness = TersenessLevel.Detailed };

        await prefsIo.WritePreferences(expectedModel);

        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        var actual = JsonSerializer.Deserialize<PreferencesModel>(File.ReadAllText(filePath));

        Assert.IsNotNull(actual);
        Assert.AreEqual(TersenessLevel.Detailed, actual.CollaboratorTerseness);
    }

    /// <summary>
    ///     A Preferences.json written before #49 has no CollaboratorTerseness key. The
    ///     constructor default must win, not enum zero (Concise).
    /// </summary>
    [TestMethod]
    public void PreferencesModel_WhenJsonLacksTerseness_DefaultsToBalanced()
    {
        var actual = JsonSerializer.Deserialize<PreferencesModel>("{}");

        Assert.IsNotNull(actual);
        Assert.AreEqual(TersenessLevel.Balanced, actual.CollaboratorTerseness);
    }

    /// <summary>
    ///     #1692: the Show Collaborator choice survives a restart.
    /// </summary>
    [TestMethod]
    public async Task WritePreferences_RoundTripsShowCollaborator()
    {
        var prefsIo = new PreferencesIo();
        var expectedModel = new PreferencesModel { ShowCollaborator = false };

        await prefsIo.WritePreferences(expectedModel);

        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        var actual = JsonSerializer.Deserialize<PreferencesModel>(File.ReadAllText(filePath));

        Assert.IsNotNull(actual);
        Assert.IsFalse(actual.ShowCollaborator);
    }

    /// <summary>
    ///     #1692: a Preferences.json written before this preference has no ShowCollaborator
    ///     key. The constructor default (true) must win, not bool zero (false).
    /// </summary>
    [TestMethod]
    public void PreferencesModel_WhenJsonLacksShowCollaborator_DefaultsToTrue()
    {
        var actual = JsonSerializer.Deserialize<PreferencesModel>("{}");

        Assert.IsNotNull(actual);
        Assert.IsTrue(actual.ShowCollaborator);
    }

    /// <summary>
    ///     Tests that ReadPreferences loads values from an existing Preferences.json.
    ///     Note that if PreferencesIo still calls Ioc.Default.GetRequiredService
    ///     <T>
    ///         (),
    ///         you may need to remove/comment out that code or wrap it in try/catch.
    /// </summary>
    [TestMethod]
    public async Task ReadPreferences_LoadsFileCorrectly()
    {
        // Arrange: manually create a valid Preferences.json
        var expectedModel = new PreferencesModel
        {
            FirstName = "Alice",
            LastName = "Smith",
            Email = "alice@example.com",
            AutoSave = true,
            AutoSaveInterval = 10
        };
        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        File.WriteAllText(filePath, JsonSerializer.Serialize(expectedModel));

        var prefsIo = new PreferencesIo();

        // Act
        var actual = await prefsIo.ReadPreferences();

        // Assert
        Assert.AreEqual(expectedModel.FirstName, actual.FirstName);
        Assert.AreEqual(expectedModel.LastName, actual.LastName);
        Assert.AreEqual(expectedModel.Email, actual.Email);
        Assert.AreEqual(expectedModel.AutoSave, actual.AutoSave);
        Assert.AreEqual(expectedModel.AutoSaveInterval, actual.AutoSaveInterval);
    }

    /// <summary>
    ///     Tests for some of the issues that can occur in
    ///     https://github.com/storybuilder-org/StoryCAD/issues/973
    /// </summary>
    [TestMethod]
    public async Task ReadPreferences_ReturnsDefault_WhenFileMissing()
    {
        var _sut = new PreferencesIo();
        var model = await _sut.ReadPreferences();

        Assert.IsNotNull(model);
        Assert.AreEqual(ElementTheme.Default, model.ThemePreference);
        Assert.AreSame(model, Ioc.Default.GetRequiredService<PreferenceService>().Model); // service was updated
    }

    /// <summary>
    ///     Tests for some of the issues that can occur in
    ///     https://github.com/storybuilder-org/StoryCAD/issues/973
    /// </summary>
    [TestMethod]
    public async Task ReadPreferences_DeserialisesJson_WhenFilePresent()
    {
        var _sut = new PreferencesIo();

        // arrange
        var expected = new PreferencesModel { ThemePreference = ElementTheme.Dark };
        var json = JsonSerializer.Serialize(expected);
        await File.WriteAllTextAsync(Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory,
            "Preferences.json"), json);

        // act
        var model = await _sut.ReadPreferences();

        // assert
        Assert.AreEqual(expected.ThemePreference, model.ThemePreference);
        Assert.AreSame(model, Ioc.Default.GetRequiredService<PreferenceService>().Model);
    }

    /// <summary>
    ///     Pins the pure-read invariant issue #90 D8 (as amended) restates: ReadPreferences()
    ///     must never write, even when StoreUserGuid is empty. GUID provisioning is a separate,
    ///     explicit startup step (PreferenceService.EnsureUserGuidProvisionedAsync), not a side
    ///     effect of the read. Runs against the same headless test fixture path
    ///     (AppState.RootDirectory resolves to the test binary's directory, never a real user's
    ///     roaming preferences folder) the other tests in this class use, so a headless test run
    ///     never touches a real preferences file.
    /// </summary>
    [TestMethod]
    public async Task ReadPreferences_EmptyGuid_DoesNotWriteFile()
    {
        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        var model = new PreferencesModel { StoreUserGuid = string.Empty };
        await File.WriteAllTextAsync(filePath, JsonSerializer.Serialize(model));
        var beforeContent = await File.ReadAllTextAsync(filePath);
        var beforeWriteUtc = File.GetLastWriteTimeUtc(filePath);

        var _sut = new PreferencesIo();
        var actual = await _sut.ReadPreferences();

        Assert.AreEqual(string.Empty, actual.StoreUserGuid ?? string.Empty,
            "sanity check: the fixture's empty GUID round-tripped");
        var afterContent = await File.ReadAllTextAsync(filePath);
        var afterWriteUtc = File.GetLastWriteTimeUtc(filePath);
        Assert.AreEqual(beforeContent, afterContent, "ReadPreferences must not rewrite the file");
        Assert.AreEqual(beforeWriteUtc, afterWriteUtc, "ReadPreferences must not touch the file's mtime");
    }

    /// <summary>
    ///     #1684: a save of Preferences.json that stops partway leaves a damaged file and its
    ///     save copy. ReadPreferences reads the save copy.
    /// </summary>
    [TestMethod]
    public async Task ReadPreferences_DamagedFileWithCopy_ReadsPreviousPreferences()
    {
        var rootDirectory = Ioc.Default.GetRequiredService<AppState>().RootDirectory;
        var filePath = Path.Combine(rootDirectory, "Preferences.json");
        var copyFolder = Path.Combine(rootDirectory, SaveCopy.FolderName);
        var json = JsonSerializer.Serialize(new PreferencesModel { FirstName = "Jane" });
        await File.WriteAllTextAsync(filePath, json);
        try
        {
            await SaveCopy.KeepAsync(filePath, copyFolder);
            await File.WriteAllTextAsync(filePath, json[..(json.Length / 2)]);

            var actual = await new PreferencesIo().ReadPreferences();

            Assert.AreEqual("Jane", actual.FirstName);
        }
        finally
        {
            SaveCopy.Remove(filePath, copyFolder);
            await File.WriteAllTextAsync(filePath, json);
        }
    }

    /// <summary>
    ///     #1730: the starred beat sheets survive a restart.
    /// </summary>
    [TestMethod]
    public async Task StarredBeatSheets_RoundTrip_KeepsNames()
    {
        var prefsIo = new PreferencesIo();
        var expectedModel = new PreferencesModel { StarredBeatSheets = ["Save The Cat", "Story Circle"] };

        await prefsIo.WritePreferences(expectedModel);

        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        var actual = JsonSerializer.Deserialize<PreferencesModel>(File.ReadAllText(filePath));

        Assert.IsNotNull(actual);
        CollectionAssert.AreEqual(new[] { "Save The Cat", "Story Circle" }, actual.StarredBeatSheets);
    }

    /// <summary>
    ///     #1730: a Preferences.json from before the change has no starred beat sheets.
    /// </summary>
    [TestMethod]
    public void StarredBeatSheets_OldFileWithoutKey_IsEmpty()
    {
        var actual = JsonSerializer.Deserialize<PreferencesModel>("{}");

        Assert.IsNotNull(actual);
        Assert.IsNotNull(actual.StarredBeatSheets);
        Assert.AreEqual(0, actual.StarredBeatSheets.Count);
    }

    /// <summary>
    ///     Collaborator #327 part 9: the two switches of the tree run keep their values.
    /// </summary>
    [TestMethod]
    public async Task CollaboratorSwitches_RoundTrip_KeepValues()
    {
        var prefsIo = new PreferencesIo();
        var expectedModel = new PreferencesModel
        {
            CollaboratorFillEveryBeat = false,
            CollaboratorCreateProblems = false
        };

        await prefsIo.WritePreferences(expectedModel);

        var filePath = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "Preferences.json");
        var actual = JsonSerializer.Deserialize<PreferencesModel>(File.ReadAllText(filePath));

        Assert.IsNotNull(actual);
        Assert.IsFalse(actual.CollaboratorFillEveryBeat);
        Assert.IsFalse(actual.CollaboratorCreateProblems);
    }

    /// <summary>
    ///     Collaborator #327 part 9: a Preferences.json from before the change has both switches on.
    /// </summary>
    [TestMethod]
    public void CollaboratorSwitches_OldFile_FirstValueTrue()
    {
        var actual = JsonSerializer.Deserialize<PreferencesModel>("{}");

        Assert.IsNotNull(actual);
        Assert.IsTrue(actual.CollaboratorFillEveryBeat);
        Assert.IsTrue(actual.CollaboratorCreateProblems);
    }
}
