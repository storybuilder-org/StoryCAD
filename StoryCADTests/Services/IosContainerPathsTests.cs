using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;

#nullable disable

namespace StoryCADTests.Services;

/// <summary>
///     Covers <see cref="IosContainerPaths" />: a path saved from one iPadOS app container must
///     follow the app to the container it has now.
/// </summary>
[TestClass]
public class IosContainerPathsTests
{
    private const string OldContainer =
        "/var/mobile/Containers/Data/Application/11111111-AAAA-BBBB-CCCC-222222222222";

    private const string NewDocuments =
        "/var/mobile/Containers/Data/Application/99999999-DDDD-EEEE-FFFF-000000000000/Documents";

    [TestMethod]
    public void Rebase_PathInOldContainerDocuments_MovesToCurrentDocuments()
    {
        var result = IosContainerPaths.Rebase(OldContainer + "/Documents/StoryCAD/Projects/Hamlet.stbx", NewDocuments);

        Assert.AreEqual(NewDocuments + "/StoryCAD/Projects/Hamlet.stbx", result);
    }

    [TestMethod]
    public void Rebase_DocumentsFolderItself_ReturnsCurrentDocuments()
    {
        Assert.AreEqual(NewDocuments, IosContainerPaths.Rebase(OldContainer + "/Documents", NewDocuments));
    }

    [TestMethod]
    public void Rebase_PathInCurrentContainer_ReturnsSamePath()
    {
        var path = NewDocuments + "/StoryCAD/Backups";

        Assert.AreEqual(path, IosContainerPaths.Rebase(path, NewDocuments));
    }

    [TestMethod]
    public void Rebase_CurrentDocumentsWithTrailingSlash_GivesOneSeparator()
    {
        var result = IosContainerPaths.Rebase(OldContainer + "/Documents/StoryCAD", NewDocuments + "/");

        Assert.AreEqual(NewDocuments + "/StoryCAD", result);
    }

    [TestMethod]
    public void Rebase_PathOutsideDocuments_ReturnsSamePath()
    {
        var path = OldContainer + "/Library/Caches/file.stbx";

        Assert.AreEqual(path, IosContainerPaths.Rebase(path, NewDocuments));
    }

    [TestMethod]
    public void Rebase_FolderThatOnlyStartsWithDocuments_ReturnsSamePath()
    {
        var path = OldContainer + "/DocumentsOld/file.stbx";

        Assert.AreEqual(path, IosContainerPaths.Rebase(path, NewDocuments));
    }

    [TestMethod]
    public void Rebase_PathThatIsNotInAContainer_ReturnsSamePath()
    {
        Assert.AreEqual("/Users/writer/Documents/StoryCAD/Projects",
            IosContainerPaths.Rebase("/Users/writer/Documents/StoryCAD/Projects", NewDocuments));
        Assert.AreEqual(@"C:\Users\writer\Documents\StoryCAD",
            IosContainerPaths.Rebase(@"C:\Users\writer\Documents\StoryCAD", NewDocuments));
    }

    [TestMethod]
    public void Rebase_NullOrEmptyInput_ReturnsInput()
    {
        Assert.IsNull(IosContainerPaths.Rebase(null, NewDocuments));
        Assert.AreEqual(string.Empty, IosContainerPaths.Rebase(string.Empty, NewDocuments));
        Assert.AreEqual(OldContainer + "/Documents/a", IosContainerPaths.Rebase(OldContainer + "/Documents/a", null));
    }

    [TestMethod]
    public void RebasePreferences_OnOtherOperatingSystems_ChangesNothing()
    {
        if (OperatingSystem.IsIOS())
        {
            Assert.Inconclusive("This assertion is for the operating systems that are not iPadOS.");
        }

        var model = new PreferencesModel
        {
            ProjectDirectory = OldContainer + "/Documents/StoryCAD/Projects",
            BackupDirectory = OldContainer + "/Documents/StoryCAD/Backups",
            RecentFiles = [OldContainer + "/Documents/StoryCAD/Projects/Hamlet.stbx"]
        };

        IosContainerPaths.RebasePreferences(model);

        Assert.AreEqual(OldContainer + "/Documents/StoryCAD/Projects", model.ProjectDirectory);
        Assert.AreEqual(OldContainer + "/Documents/StoryCAD/Backups", model.BackupDirectory);
        Assert.AreEqual(OldContainer + "/Documents/StoryCAD/Projects/Hamlet.stbx", model.RecentFiles[0]);
    }

    [TestMethod]
    public void RebasePreferences_NullModel_DoesNotThrow()
    {
        IosContainerPaths.RebasePreferences(null);
    }
}
