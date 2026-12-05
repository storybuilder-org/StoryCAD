using StoryCADLib.Services;

#nullable disable

namespace StoryCADTests.Services;

[TestClass]
public class CommandLineLaunchTests
{
    private string _folder;
    private string _outline;

    [TestInitialize]
    public void Setup()
    {
        // A space in the folder name: launchers pass such paths as one argument or as a %20 URI.
        _folder = Path.Combine(Path.GetTempPath(), "StoryCAD launch tests " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _outline = Path.Combine(_folder, "My Story.stbx");
        File.WriteAllText(_outline, "{}");
    }

    [TestCleanup]
    public void Cleanup()
    {
        Directory.Delete(_folder, true);
    }

    [TestMethod]
    public void GetOutlinePath_WithExistingOutline_ReturnsItsFullPath()
    {
        var result = CommandLineLaunch.GetOutlinePath(new[] { _outline });

        Assert.AreEqual(Path.GetFullPath(_outline), result);
    }

    [TestMethod]
    public void GetOutlinePath_WithFileUri_ReturnsLocalPath()
    {
        var uri = new Uri(_outline).AbsoluteUri;
        StringAssert.StartsWith(uri, "file://");
        StringAssert.Contains(uri, "%20");

        var result = CommandLineLaunch.GetOutlinePath(new[] { uri });

        Assert.AreEqual(Path.GetFullPath(_outline), result);
    }

    [TestMethod]
    public void GetOutlinePath_WithRelativePath_ResolvesAgainstCurrentDirectory()
    {
        var previous = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = _folder;

            var result = CommandLineLaunch.GetOutlinePath(new[] { "My Story.stbx" });

            Assert.IsNotNull(result);
            Assert.IsTrue(Path.IsPathRooted(result));
            Assert.AreEqual("My Story.stbx", Path.GetFileName(result));
        }
        finally
        {
            Environment.CurrentDirectory = previous;
        }
    }

    [TestMethod]
    public void GetOutlinePath_WithUppercaseExtension_ReturnsPath()
    {
        var upper = Path.Combine(_folder, "LOUD.STBX");
        File.WriteAllText(upper, "{}");

        var result = CommandLineLaunch.GetOutlinePath(new[] { upper });

        Assert.AreEqual(Path.GetFullPath(upper), result);
    }

    [TestMethod]
    public void GetOutlinePath_WithSwitchesBeforeOutline_SkipsThem()
    {
        var result = CommandLineLaunch.GetOutlinePath(new[] { "--verbose", "-psn_0_12345", _outline });

        Assert.AreEqual(Path.GetFullPath(_outline), result);
    }

    [TestMethod]
    public void GetOutlinePath_WithMissingFile_ReturnsNull()
    {
        var result = CommandLineLaunch.GetOutlinePath(new[] { Path.Combine(_folder, "gone.stbx") });

        Assert.IsNull(result);
    }

    [TestMethod]
    public void GetOutlinePath_WithOtherFileType_ReturnsNull()
    {
        var text = Path.Combine(_folder, "notes.txt");
        File.WriteAllText(text, "notes");

        var result = CommandLineLaunch.GetOutlinePath(new[] { text });

        Assert.IsNull(result);
    }

    [TestMethod]
    public void GetOutlinePath_WithNoArguments_ReturnsNull()
    {
        Assert.IsNull(CommandLineLaunch.GetOutlinePath(Array.Empty<string>()));
        Assert.IsNull(CommandLineLaunch.GetOutlinePath(null));
        Assert.IsNull(CommandLineLaunch.GetOutlinePath(new[] { "", "   ", null }));
    }

    [TestMethod]
    public void GetOutlinePath_WithWebUri_ReturnsNull()
    {
        var result = CommandLineLaunch.GetOutlinePath(new[] { "https://example.com/story.stbx" });

        Assert.IsNull(result);
    }
}
