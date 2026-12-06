using StoryCADLib.ViewModels.Tools;

#nullable disable

namespace StoryCADTests.ViewModels.Tools;

[TestClass]
public class TopicsViewModelTests
{
    // Tools > Topic Information opens these two files from StoryCADLib's resources (#1721).
    [TestMethod]
    [DataRow("Bibliog.txt")]
    [DataRow("Symbols.txt")]
    public void ReadTopicResource_WithTopicFile_ReturnsText(string fileName)
    {
        // Act
        var text = TopicsViewModel.ReadTopicResource(fileName);

        // Assert
        Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"{fileName} gave no text");
    }

    [TestMethod]
    public void ReadTopicResource_WithBibliography_HasNoMisspelledNames()
    {
        // Act
        var text = TopicsViewModel.ReadTopicResource("Bibliog.txt");

        // Assert
        foreach (var misspelled in new[] { "Brickham", "Bantom", "Nobel, William", "Baren, Renee", "Caroll, David" })
        {
            Assert.IsFalse(text.Contains(misspelled), $"Bibliog.txt still has '{misspelled}'");
        }
    }
}
