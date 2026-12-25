namespace StoryCADLib.Models;

/// <summary>
///     Collaborator #267: says that Collaborator was the last to change one value of a story
///     element. It holds no story text. The value has not changed since while its fingerprint
///     matches (<see cref="Services.Collaborator.CollaboratorText" />).
/// </summary>
/// <remarks>A class with setters, because the XAML type table of an element's page assigns them.</remarks>
public sealed class CollaboratorRecord
{
    /// <summary>A code computed from the text, as the writer sees it.</summary>
    public string Fingerprint { get; set; }

    /// <summary>The title of the workflow that wrote it.</summary>
    public string Workflow { get; set; }

    /// <summary>When the writer accepted it (UTC).</summary>
    public DateTime Accepted { get; set; }
}
