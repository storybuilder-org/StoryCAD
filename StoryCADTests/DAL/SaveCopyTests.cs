using StoryCADLib.DAL;

#nullable disable

namespace StoryCADTests.DAL;

/// <summary>
///     The save copy that StoryCAD keeps while it writes a file (#1684).
/// </summary>
[TestClass]
public class SaveCopyTests
{
    private string _folder;
    private string _copyFolder;
    private string _filePath;

    [TestInitialize]
    public void Initialize()
    {
        _folder = Path.Combine(App.ResultsDir, "SaveCopy1684_" + Guid.NewGuid().ToString("N"));
        _copyFolder = Path.Combine(_folder, SaveCopy.FolderName);
        Directory.CreateDirectory(_folder);
        _filePath = Path.Combine(_folder, "Outline.stbx");
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [TestMethod]
    public async Task KeepAsync_FileExists_WritesCopyWithSameText()
    {
        await File.WriteAllTextAsync(_filePath, "{\"a\":1}");

        await SaveCopy.KeepAsync(_filePath, _copyFolder);

        Assert.AreEqual("{\"a\":1}", await File.ReadAllTextAsync(SaveCopy.CopyPath(_filePath, _copyFolder)));
    }

    [TestMethod]
    public async Task KeepAsync_CopyExistsAndFileCorrect_ReplacesCopy()
    {
        await File.WriteAllTextAsync(_filePath, "{\"a\":1}");
        await SaveCopy.KeepAsync(_filePath, _copyFolder);
        await File.WriteAllTextAsync(_filePath, "{\"a\":2}");

        await SaveCopy.KeepAsync(_filePath, _copyFolder);

        Assert.AreEqual("{\"a\":2}", await File.ReadAllTextAsync(SaveCopy.CopyPath(_filePath, _copyFolder)));
    }

    [TestMethod]
    public async Task KeepAsync_CopyExistsAndFileDamaged_DoesNotChangeCopy()
    {
        await File.WriteAllTextAsync(_filePath, "{\"a\":1}");
        await SaveCopy.KeepAsync(_filePath, _copyFolder);
        await File.WriteAllTextAsync(_filePath, "{\"a\":");

        await SaveCopy.KeepAsync(_filePath, _copyFolder);

        Assert.AreEqual("{\"a\":1}", await File.ReadAllTextAsync(SaveCopy.CopyPath(_filePath, _copyFolder)));
    }

    [TestMethod]
    public async Task KeepAsync_FileMissing_WritesNoCopy()
    {
        await SaveCopy.KeepAsync(_filePath, _copyFolder);

        Assert.IsFalse(File.Exists(SaveCopy.CopyPath(_filePath, _copyFolder)));
    }

    [TestMethod]
    public async Task KeepAsync_FileExists_LeavesNoTmpFile()
    {
        await File.WriteAllTextAsync(_filePath, "{\"a\":1}");

        await SaveCopy.KeepAsync(_filePath, _copyFolder);

        Assert.AreEqual(0, Directory.GetFiles(_copyFolder, "*.tmp").Length);
    }

    [TestMethod]
    public async Task WriteInPlaceAsync_FileExists_WritesNewText()
    {
        await File.WriteAllTextAsync(_filePath, "{\"a\":1, \"longer\":\"text\"}");

        await SaveCopy.WriteInPlaceAsync(_filePath, "{\"a\":2}");

        Assert.AreEqual("{\"a\":2}", await File.ReadAllTextAsync(_filePath));
    }

    [TestMethod]
    public async Task Remove_CopyExists_DeletesCopy()
    {
        await File.WriteAllTextAsync(_filePath, "{\"a\":1}");
        await SaveCopy.KeepAsync(_filePath, _copyFolder);

        SaveCopy.Remove(_filePath, _copyFolder);

        Assert.IsFalse(File.Exists(SaveCopy.CopyPath(_filePath, _copyFolder)));
    }

    [TestMethod]
    public void CopyPath_LongFileName_GivesNameOf64CharactersAndExtension()
    {
        var longPath = Path.Combine(_folder, new string('x', 230) + ".stbx");

        var copyName = Path.GetFileName(SaveCopy.CopyPath(longPath, _copyFolder));

        Assert.AreEqual(64 + ".stbx".Length, copyName.Length);
        StringAssert.EndsWith(copyName, ".stbx");
    }

    [TestMethod]
    public void IsDamaged_EmptyText_ReturnsTrue()
    {
        Assert.IsTrue(SaveCopy.IsDamaged(string.Empty));
    }

    [TestMethod]
    public void IsDamaged_WhiteSpaceText_ReturnsTrue()
    {
        Assert.IsTrue(SaveCopy.IsDamaged("  \r\n "));
    }

    [TestMethod]
    public void IsDamaged_CutOffJson_ReturnsTrue()
    {
        Assert.IsTrue(SaveCopy.IsDamaged("{\"a\":[1,2"));
    }

    [TestMethod]
    public void IsDamaged_CorrectJson_ReturnsFalse()
    {
        Assert.IsFalse(SaveCopy.IsDamaged("{\"a\":[1,2]}"));
    }
}
