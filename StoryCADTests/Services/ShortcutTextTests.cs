using StoryCADLib.Services;

#nullable disable

namespace StoryCADTests.Services;

[TestClass]
public class ShortcutTextTests
{
    [TestMethod]
    [DataRow("Save Story                      ⌘S", "Save Story                      Ctrl+S")]
    [DataRow("Save Story As                   ⇧⌘S", "Save Story As                   Ctrl+Shift+S")]
    [DataRow("Print Reports                   ⌘⇧P", "Print Reports                   Ctrl+Shift+P")]
    [DataRow("Add folder         ⌥F", "Add folder         Alt+F")]
    [DataRow("Preferences (⌘,)", "Preferences (Ctrl+,)")]
    [DataRow("Quit                            ⌘Q", "Quit                            Ctrl+Q")]
    public void ToPcShortcuts_WithMacGlyphs_SpellsOutModifiers(string mac, string expected)
    {
        Assert.AreEqual(expected, ShortcutText.ToPcShortcuts(mac));
    }

    [TestMethod]
    [DataRow("Close Story")]
    [DataRow("Help (F1)")]
    [DataRow("Open/Create file                Ctrl+O")]
    [DataRow("")]
    [DataRow(null)]
    public void ToPcShortcuts_WithoutMacGlyphs_ReturnsTextUnchanged(string text)
    {
        Assert.AreEqual(text, ShortcutText.ToPcShortcuts(text));
    }
}
