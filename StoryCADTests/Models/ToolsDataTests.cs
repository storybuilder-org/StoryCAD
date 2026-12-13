using CommunityToolkit.Mvvm.DependencyInjection;
using StoryCADLib.Models;
using StoryCADLib.Models.Tools;

namespace StoryCADTests.Models;

[TestClass]
public class ToolsDataTests
{
    [TestMethod]
    public void ResolveTopicPath_UnixRootedPath_ReturnsOriginalPath()
    {
        if (OperatingSystem.IsWindows()) return;

        string unixPath = "/Users/foo/bar.txt";
        string result = ToolsData.ResolveTopicPath(unixPath);
        Assert.AreEqual(unixPath, result);
    }

    [TestMethod]
    public void ResolveTopicPath_WindowsRootedPath_ReturnsOriginalPath()
    {
        if (!OperatingSystem.IsWindows()) return;

        string windowsPath = @"C:\Users\foo\bar.txt";
        string result = ToolsData.ResolveTopicPath(windowsPath);
        Assert.AreEqual(windowsPath, result);
    }

    [TestMethod]
    public void ResolveTopicPath_BareFilename_CombinesWithTempPath()
    {
        string bareFilename = "bar.txt";
        string result = ToolsData.ResolveTopicPath(bareFilename);
        string expected = Path.Combine(Path.GetTempPath(), bareFilename);
        Assert.AreEqual(expected, result);
    }

    #region Issue #1730: beat sheet links, facts and new sheets

    private const string CustomSheet = "Custom Beat Sheet";
    private const string LoadSheet = "Load Custom Beat Sheet from file...";

    // Design part 5.9: link, genres, focus and size of each beat sheet.
    private static readonly (string Name, string Link, string[] Genres, string Focus, string Size)[] DesignTable =
    {
        ("Three Act Play", "https://www.gutenberg.org/ebooks/1974", [], "Plot", "Full"),
        ("Seven Point Story Structure", "https://writingexcuses.com/writing-excuses-7-41-seven-point-story-structure/", [], "Plot", "Full"),
        ("Save The Cat", "https://savethecat.com/products/books/save-the-cat-the-last-book-on-screenwriting-youll-ever-need", [], "Both", "Full"),
        ("W-Diagram", "https://archive.org/details/completeguidetow00kubi", [], "Plot", "Full"),
        ("Hero's Journey", "https://www.jcf.org/learn/joseph-campbell-collected-works", [], "Both", "Full"),
        ("Subplot/Complication Beat Sheet (Mini)", "https://writers.com/subplots-in-fiction", [], "Plot", "Mini"),
        ("Save The Cat (Mini)", "https://savethecat.com/get-started", [], "Both", "Mini"),
        ("Character Arc (Mini)", "https://www.helpingwritersbecomeauthors.com/write-character-arcs/", [], "Character", "Mini"),
        ("Romantic Subplot Beat Sheet (Mini)", "https://mythicscribes.com/plot/romantic-thread/", ["Romance", "Historical Romance"], "Both", "Mini"),
        ("Story Circle", "https://channel101.fandom.com/wiki/Story_Structure_101:_Super_Basic_Shit", [], "Both", "Full"),
        ("Freytag's Pyramid", "https://archive.org/details/freytagstechniqu00freyuoft", [], "Plot", "Full"),
        ("Fichtean Curve", "https://reedsy.com/blog/guide/story-structure/fichtean-curve/", [], "Plot", "Full"),
        ("Romancing the Beat", "https://gwenhayes.com/book/romancing-the-beat/", ["Romance", "Historical Romance"], "Both", "Full"),
        ("Mystery Beat Sheet", "https://jordynkross.com/demystifying-the-beats/", ["Mystery Thriller"], "Plot", "Full"),
    };

    private static readonly string[] TodayNames =
    {
        "Three Act Play", "Seven Point Story Structure", "Save The Cat", "W-Diagram", "Hero's Journey",
        "Subplot/Complication Beat Sheet (Mini)", "Save The Cat (Mini)", "Character Arc (Mini)",
        "Romantic Subplot Beat Sheet (Mini)"
    };

    // Pull request 1 added four sheets; pull request 2 adds Mystery Beat Sheet.
    private static readonly string[] NewNames = { "Story Circle", "Freytag's Pyramid", "Fichtean Curve", "Romancing the Beat", "Mystery Beat Sheet" };

    private static List<BeatSheetModel> BeatSheets() =>
        Ioc.Default.GetRequiredService<ToolsData>().BeatSheetSource
            .Where(b => b.PlotPatternName != CustomSheet && b.PlotPatternName != LoadSheet)
            .ToList();

    [TestMethod]
    public void BeatSheets_Count_Is14()
    {
        // 9 sheets from before #1730, 4 from pull request 1 and Mystery Beat Sheet from pull request 2.
        Assert.AreEqual(14, BeatSheets().Count);
    }

    [TestMethod]
    public void BeatSheets_TodayNames_AllPresent()
    {
        var names = BeatSheets().Select(b => b.PlotPatternName).ToList();
        foreach (var name in TodayNames)
            CollectionAssert.Contains(names, name, $"Beat sheet '{name}' is missing or renamed");
    }

    [TestMethod]
    public void BeatSheets_NewNames_AllPresent()
    {
        var names = BeatSheets().Select(b => b.PlotPatternName).ToList();
        foreach (var name in NewNames)
            CollectionAssert.Contains(names, name, $"New beat sheet '{name}' is missing");
    }

    [TestMethod]
    public void BeatSheets_Each_HasHttpsLink()
    {
        foreach (var sheet in BeatSheets())
        {
            Assert.IsTrue(Uri.TryCreate(sheet.Link, UriKind.Absolute, out var uri), $"{sheet.PlotPatternName}: no link");
            Assert.AreEqual("https", uri.Scheme, $"{sheet.PlotPatternName}: link is not https");
        }
    }

    [TestMethod]
    public void BeatSheets_Each_HasFocusPlotCharacterOrBoth()
    {
        foreach (var sheet in BeatSheets())
            CollectionAssert.Contains(new[] { "Plot", "Character", "Both" }, sheet.Focus, sheet.PlotPatternName);
    }

    [TestMethod]
    public void BeatSheets_Each_HasSizeFullOrMini()
    {
        foreach (var sheet in BeatSheets())
            CollectionAssert.Contains(new[] { "Full", "Mini" }, sheet.Size, sheet.PlotPatternName);
    }

    [TestMethod]
    public void BeatSheets_Size_MiniOnlyWhenNameEndsWithMini()
    {
        foreach (var sheet in BeatSheets())
        {
            var endsWithMini = sheet.PlotPatternName.EndsWith("(Mini)", StringComparison.Ordinal);
            Assert.AreEqual(endsWithMini, sheet.Size == "Mini", sheet.PlotPatternName);
        }
    }

    [TestMethod]
    public void BeatSheets_EachGenre_IsInGenreList()
    {
        var genres = Ioc.Default.GetRequiredService<ListData>().ListControlSource["Genre"];
        foreach (var sheet in BeatSheets())
        foreach (var genre in sheet.Genres)
            CollectionAssert.Contains(genres, genre, $"{sheet.PlotPatternName}: '{genre}' is not in the Genre list");
    }

    [TestMethod]
    public void BeatSheets_Facts_MatchDesignTable()
    {
        var sheets = BeatSheets().ToDictionary(b => b.PlotPatternName);
        foreach (var row in DesignTable)
        {
            Assert.IsTrue(sheets.TryGetValue(row.Name, out var sheet), $"Beat sheet '{row.Name}' is missing");
            Assert.AreEqual(row.Link, sheet.Link, $"{row.Name}: link");
            CollectionAssert.AreEqual(row.Genres, sheet.Genres, $"{row.Name}: genres");
            Assert.AreEqual(row.Focus, sheet.Focus, $"{row.Name}: focus");
            Assert.AreEqual(row.Size, sheet.Size, $"{row.Name}: size");
        }
    }

    [TestMethod]
    public void CustomItems_HaveNoLinkAndNoFacts()
    {
        var all = Ioc.Default.GetRequiredService<ToolsData>().BeatSheetSource;
        foreach (var name in new[] { CustomSheet, LoadSheet })
        {
            var item = all.Single(b => b.PlotPatternName == name);
            Assert.AreEqual(string.Empty, item.Link, name);
            Assert.AreEqual(0, item.Genres.Count, name);
            Assert.AreEqual(string.Empty, item.Focus, name);
            Assert.AreEqual(string.Empty, item.Size, name);
        }
    }

    [TestMethod]
    public void WDiagram_Description_HasNoBibliography()
    {
        var wDiagram = BeatSheets().Single(b => b.PlotPatternName == "W-Diagram");
        Assert.IsFalse(wDiagram.PlotPatternNotes.Contains("bibliography", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void MasterPlots_StillLoad()
    {
        var masterPlots = Ioc.Default.GetRequiredService<ToolsData>().MasterPlotsSource;
        Assert.IsTrue(masterPlots.Count > 0);
        Assert.IsTrue(masterPlots.All(p => p.PlotPatternScenes.Count > 0));
    }

    #endregion
}
