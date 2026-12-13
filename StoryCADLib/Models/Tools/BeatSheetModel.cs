namespace StoryCADLib.Models.Tools;

/// <summary>
///     A beat sheet from Tools.json, with its writing-craft link and the facts Collaborator filters
///     on (#1730). A custom item ("Custom Beat Sheet", "Load Custom Beat Sheet from file...") has
///     empty values.
/// </summary>
public class BeatSheetModel : PlotPatternModel
{
    /// <summary>The URL of the writing-craft source of the beat sheet.</summary>
    public string Link = string.Empty;

    /// <summary>Entries of the Genre list. Empty means the sheet fits any genre.</summary>
    public List<string> Genres = new();

    /// <summary>Plot, Character or Both.</summary>
    public string Focus = string.Empty;

    /// <summary>Full or Mini.</summary>
    public string Size = string.Empty;

    public BeatSheetModel(string name) : base(name)
    {
    }
}
