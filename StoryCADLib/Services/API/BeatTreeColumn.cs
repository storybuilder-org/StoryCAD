namespace StoryCADLib.Services.API;

/// <summary>
///     One Problem of the beat tree, as a column of the Beat Tree window (issue #1732).
///     Number is for reading only: a change to the beats can change the order of the columns.
///     ProblemGuid is what the beat calls take.
/// </summary>
/// <param name="Number">The place of the column. Column 1 is the Story Problem.</param>
/// <param name="Level">1 for the Story Problem, 2 for a Problem directly under it, and so on, at the first place the tree reaches it.</param>
/// <param name="ProblemGuid">The GUID of the Problem.</param>
/// <param name="ProblemName">The name of the Problem.</param>
/// <param name="BeatSheetName">The name of the beat sheet. Empty when the Problem has none.</param>
/// <param name="Beats">The beats, in order.</param>
/// <param name="ElementsOnNoBeat">The Scenes and Problems that belong to the Problem and are on none of its beats.</param>
public sealed record BeatTreeColumn(
    int Number,
    int Level,
    Guid ProblemGuid,
    string ProblemName,
    string BeatSheetName,
    IReadOnlyList<BeatTreeBeat> Beats,
    IReadOnlyList<BeatTreeElement> ElementsOnNoBeat);

/// <summary>
///     One beat of a column. Index starts at 0. Element is null when nothing is on the beat.
///     An old file can have an element in the trash on a beat; it is given here, as the window shows it.
/// </summary>
public sealed record BeatTreeBeat(int Index, string Title, string Description, BeatTreeElement Element);

/// <summary>A Scene or a Problem in the beat tree. Type is "Scene" or "Problem".</summary>
public sealed record BeatTreeElement(Guid Guid, string Name, string Type);
