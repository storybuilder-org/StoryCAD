using StoryCADLib.Models;
using StoryCADLib.ViewModels;

namespace StoryCADLib.Services.Outline;

/// <summary>
///     One Problem of the beat tree. Parent is null and BeatIndex is -1 for the Story Problem.
///     BeatIndex is also -1 for a Problem on no beat of its parent.
/// </summary>
public sealed record BeatTreeNode(ProblemModel Problem, int Level, ProblemModel Parent, int BeatIndex);

/// <summary>
///     Issue #1732: the order of the Problems in the beat tree. The Beat Tree window, the API and
///     Collaborator's Plot the Beat Tree use these rules, so that they cannot disagree.
///     The Story Problem comes first. After each Problem come the Problems on its beats, in beat
///     order, then its Problems on no beat, each followed by its own Problems. A Problem in the
///     trash is skipped.
/// </summary>
public static class BeatTreeOrder
{
    /// <summary>The Story Problem, or null when the outline has none or it is in the trash.</summary>
    public static ProblemModel StoryProblem(StoryModel model)
    {
        var overview = model.StoryElements.OfType<OverviewModel>().FirstOrDefault();
        return overview == null ? null : FindProblem(model, overview.StoryProblem);
    }

    /// <summary>
    ///     The Problems directly under a Problem, which need not be in the tree. BeatIndex is -1
    ///     for a Problem on no beat.
    /// </summary>
    public static IReadOnlyList<(ProblemModel Child, int BeatIndex)> Children(StoryModel model, ProblemModel problem)
    {
        var children = new List<(ProblemModel, int)>();
        var beats = problem.StructureBeats;
        for (var i = 0; i < (beats?.Count ?? 0); i++)
        {
            if (FindProblem(model, beats[i].Guid) is { } onBeat)
            {
                children.Add((onBeat, i));
            }
        }

        foreach (var guid in ElementsOnNoBeat(problem))
        {
            if (FindProblem(model, guid) is { } onNoBeat)
            {
                children.Add((onNoBeat, -1));
            }
        }

        return children;
    }

    /// <summary>
    ///     The whole tree in order. Each Problem appears once, so an outline that holds a loop
    ///     ends too. Empty when there is no Story Problem.
    /// </summary>
    public static IReadOnlyList<BeatTreeNode> Walk(StoryModel model)
    {
        var nodes = new List<BeatTreeNode>();
        if (StoryProblem(model) is { } story)
        {
            Add(model, new BeatTreeNode(story, 1, null, -1), nodes, new HashSet<Guid>());
        }

        return nodes;
    }

    private static void Add(StoryModel model, BeatTreeNode node, List<BeatTreeNode> nodes, HashSet<Guid> seen)
    {
        if (!seen.Add(node.Problem.Uuid))
        {
            return;
        }

        nodes.Add(node);
        foreach (var (child, beatIndex) in Children(model, node.Problem))
        {
            Add(model, new BeatTreeNode(child, node.Level + 1, node.Problem, beatIndex), nodes, seen);
        }
    }

    /// <summary>
    ///     The structure elements of a Problem that none of its beats has, in the sequence of the list.
    /// </summary>
    internal static IReadOnlyList<Guid> ElementsOnNoBeat(ProblemModel problem)
    {
        if (problem.StructureElements == null)
        {
            return new List<Guid>();
        }

        var onBeats = (problem.StructureBeats ?? new()).Select(b => b.Guid).ToHashSet();
        return problem.StructureElements.Where(g => !onBeats.Contains(g)).ToList();
    }

    private static ProblemModel FindProblem(StoryModel model, Guid guid) =>
        guid != Guid.Empty &&
        model.StoryElements.StoryElementGuids.TryGetValue(guid, out var element) &&
        element is ProblemModel problem && !IsInTrash(problem)
            ? problem
            : null;

    private static bool IsInTrash(StoryElement element) =>
        element.Node != null && StoryNodeItem.RootNodeType(element.Node) == StoryItemType.TrashCan;
}
