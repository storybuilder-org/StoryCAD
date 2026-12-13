using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using StoryCADLib.Models;
using StoryCADLib.ViewModels;
using StoryCADLib.Services.Collaborator.Contracts;

namespace StoryCollaborator.Services;

/// <summary>
/// Collaborator #174: resolve owner Problem and beat-neighbor Scenes for Scene Summary.
/// Full elements for the gather map; no StoryContext prose.
/// </summary>
public sealed class SceneStructureNeighborResolver
{
    private readonly IStoryCADAPI _api;
    private readonly ILogger<SceneStructureNeighborResolver>? _logger;

    public SceneStructureNeighborResolver(IStoryCADAPI api, ILogger<SceneStructureNeighborResolver>? logger = null)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _logger = logger;
    }

    /// <summary>
    /// Collaborator #208: owner state for SceneBuilder. It was kept separate from Scene
    /// Summary's OwnerState so that workflow was unchanged; #211 deleted Scene Summary.
    /// </summary>
    public enum SceneBuilderOwnerState
    {
        None,
        UniqueSubproblem,
        ExplorerParentSubproblem,
        AmbiguousSubproblems,
        EmptyCategoryBail
    }

    public sealed class NeighborPair
    {
        public SceneModel? PrecedingScene { get; init; }
        public SceneModel? NextScene { get; init; }
    }

    public sealed class SceneBuilderResolveResult
    {
        public IReadOnlyList<ProblemModel> ContributingProblems { get; init; } = Array.Empty<ProblemModel>();
        public ProblemModel? OwnerProblem { get; init; }
        public SceneModel? PrecedingScene { get; init; }
        public SceneModel? NextScene { get; init; }
        public SceneBuilderOwnerState OwnerState { get; init; }
        public string? BailReason { get; init; }
        public IReadOnlyList<string> StatusLines { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// Problems whose structure assigns <paramref name="sceneGuid"/> on any beat.
    /// </summary>
    public IReadOnlyList<ProblemModel> FindStructureOwners(
        Guid sceneGuid,
        List<string>? statusLines = null,
        string scanLabel = "Scene Builder")
    {
        var owners = new List<ProblemModel>();
        var problemsResult = _api.GetElementsByType(StoryItemType.Problem);
        if (!problemsResult.IsSuccess || problemsResult.Payload == null)
        {
            statusLines?.Add($"{scanLabel}: could not list Problems for structure scan.");
            _logger?.LogWarning("FindStructureOwners: GetElementsByType(Problem) failed: {Msg}",
                problemsResult.ErrorMessage);
            return owners;
        }

        foreach (var el in problemsResult.Payload)
        {
            if (el is not ProblemModel problem)
                continue;

            var structure = _api.GetProblemStructure(problem.Uuid);
            if (!structure.IsSuccess || structure.Payload.Beats == null)
            {
                _logger?.LogDebug("FindStructureOwners: skip Problem {Name} (structure failed)", problem.Name);
                continue;
            }

            foreach (var beat in structure.Payload.Beats)
            {
                if (beat.LinkedElement is Guid linked && linked == sceneGuid)
                {
                    owners.Add(problem);
                    break;
                }
            }
        }

        return owners;
    }

    /// <summary>
    /// Collaborator #327: Problems that are not in the trash and that hold <paramref name="sceneGuid"/>
    /// in StructureElements on no beat.
    /// </summary>
    public IReadOnlyList<ProblemModel> FindNoBeatOwners(Guid sceneGuid)
    {
        var owners = new List<ProblemModel>();
        var problemsResult = _api.GetElementsByType(StoryItemType.Problem);
        if (!problemsResult.IsSuccess || problemsResult.Payload == null)
            return owners;

        foreach (var problem in problemsResult.Payload.OfType<ProblemModel>())
        {
            if (problem.Node != null && StoryNodeItem.RootNodeType(problem.Node) == StoryItemType.TrashCan)
                continue;
            if (problem.StructureElements?.Contains(sceneGuid) != true)
                continue;
            if (problem.StructureBeats?.Any(b => b.Guid == sceneGuid) == true)
                continue;
            owners.Add(problem);
        }

        return owners;
    }

    /// <summary>
    /// Explorer parent when parent node resolves to a Problem.
    /// </summary>
    public ProblemModel? GetExplorerParentProblem(StoryElement scene)
    {
        var parentUuid = scene.Node?.Parent?.Uuid ?? Guid.Empty;
        if (parentUuid == Guid.Empty)
            return null;

        var result = _api.GetStoryElement(parentUuid);
        if (result.IsSuccess && result.Payload is ProblemModel problem)
            return problem;

        return null;
    }

    /// <summary>
    /// Immediate previous and next neighbor Scenes on the owner sheet (1+1).
    /// Prev/next Problem slots expand to last/first nested Scene.
    /// </summary>
    public NeighborPair FindNeighbors(ProblemModel owner, Guid sceneGuid)
    {
        if (owner == null)
            return new NeighborPair();

        var structure = _api.GetProblemStructure(owner.Uuid);
        if (!structure.IsSuccess || structure.Payload.Beats == null)
            return new NeighborPair();

        var beats = structure.Payload.Beats.ToList();
        int index = -1;
        for (int i = 0; i < beats.Count; i++)
        {
            if (beats[i].LinkedElement is Guid g && g == sceneGuid)
            {
                index = i;
                break; // first hit if duplicate on one sheet
            }
        }

        if (index < 0)
            return new NeighborPair();

        if (beats.Count(b => b.LinkedElement is Guid g && g == sceneGuid) > 1)
            _logger?.LogDebug("FindNeighbors: Scene {Guid} appears more than once on {Problem}; using first index",
                sceneGuid, owner.Name);

        SceneModel? preceding = null;
        if (index > 0)
            preceding = ResolvePrecedingFromLinked(beats[index - 1].LinkedElement);

        SceneModel? next = null;
        if (index < beats.Count - 1)
            next = ResolveNextFromLinked(beats[index + 1].LinkedElement);

        return new NeighborPair { PrecedingScene = preceding, NextScene = next };
    }

    /// <summary>
    /// Resolve previous slot: Scene as-is; Problem → last Scene under that structure.
    /// </summary>
    public SceneModel? ResolvePrecedingFromLinked(Guid? linked)
    {
        if (linked is not Guid guid || guid == Guid.Empty)
            return null;

        var elResult = _api.GetStoryElement(guid);
        if (!elResult.IsSuccess || elResult.Payload == null)
            return null;

        if (elResult.Payload is SceneModel scene)
            return scene;

        if (elResult.Payload is ProblemModel problem)
            return LastSceneInStructure(problem, new HashSet<Guid>());

        return null;
    }

    /// <summary>
    /// Resolve next slot: Scene as-is; Problem → first Scene under that structure.
    /// </summary>
    public SceneModel? ResolveNextFromLinked(Guid? linked)
    {
        if (linked is not Guid guid || guid == Guid.Empty)
            return null;

        var elResult = _api.GetStoryElement(guid);
        if (!elResult.IsSuccess || elResult.Payload == null)
            return null;

        if (elResult.Payload is SceneModel scene)
            return scene;

        if (elResult.Payload is ProblemModel problem)
            return FirstSceneInStructure(problem, new HashSet<Guid>());

        return null;
    }

    // Fix FindNeighbors to use ResolvePreceding/NextFromLinked
    // (rewritten below in patch if needed)

    public SceneModel? LastSceneInStructure(ProblemModel problem, HashSet<Guid> visited)
    {
        if (problem == null)
            return null;
        if (!visited.Add(problem.Uuid))
            return null;

        var structure = _api.GetProblemStructure(problem.Uuid);
        if (!structure.IsSuccess || structure.Payload.Beats == null)
            return null;

        SceneModel? last = null;
        foreach (var beat in structure.Payload.Beats)
        {
            if (beat.LinkedElement is not Guid guid || guid == Guid.Empty)
                continue;

            var elResult = _api.GetStoryElement(guid);
            if (!elResult.IsSuccess || elResult.Payload == null)
                continue;

            if (elResult.Payload is SceneModel scene)
            {
                last = scene;
            }
            else if (elResult.Payload is ProblemModel nested)
            {
                var nestedLast = LastSceneInStructure(nested, visited);
                if (nestedLast != null)
                    last = nestedLast;
            }
        }

        return last;
    }

    public SceneModel? FirstSceneInStructure(ProblemModel problem, HashSet<Guid> visited)
    {
        if (problem == null)
            return null;
        if (!visited.Add(problem.Uuid))
            return null;

        var structure = _api.GetProblemStructure(problem.Uuid);
        if (!structure.IsSuccess || structure.Payload.Beats == null)
            return null;

        foreach (var beat in structure.Payload.Beats)
        {
            if (beat.LinkedElement is not Guid guid || guid == Guid.Empty)
                continue;

            var elResult = _api.GetStoryElement(guid);
            if (!elResult.IsSuccess || elResult.Payload == null)
                continue;

            if (elResult.Payload is SceneModel scene)
                return scene;

            if (elResult.Payload is ProblemModel nested)
            {
                var nestedFirst = FirstSceneInStructure(nested, visited);
                if (nestedFirst != null)
                    return nestedFirst;
            }
        }

        return null;
    }

    public const string SceneBuilderEmptyCategoryBailMessage =
        "Set Problem Category on the owning problem before Scene Builder.";

    /// <summary>
    /// Collaborator #208: contributing Problems, owning problem, Story Problem / empty-category bail,
    /// and 1+1 neighbors from OwnerProblem when the Scene GUID is on that sheet.
    /// </summary>
    public SceneBuilderResolveResult ResolveForSceneBuilder(StoryElement scene)
    {
        if (scene == null || scene.ElementType != StoryItemType.Scene)
        {
            return new SceneBuilderResolveResult
            {
                OwnerState = SceneBuilderOwnerState.None,
                StatusLines = new[] { "Scene Builder: no Scene element; owner omitted." }
            };
        }

        var status = new List<string>();
        var beatOwners = FindStructureOwners(scene.Uuid, status, "Scene Builder");
        var explorerParent = GetExplorerParentProblem(scene);
        // Collaborator #327 part 10.1: a Scene that no beat holds, under no Problem in the
        // explorer, belongs to the Problems that hold it on no beat.
        var owners = beatOwners.Count == 0 && explorerParent == null
            ? FindNoBeatOwners(scene.Uuid)
            : beatOwners;
        var overviewStoryProblem = GetOverviewStoryProblemUuid();
        var (state, owner, bail) = ResolveSceneBuilderOwner(owners, explorerParent, overviewStoryProblem);

        if (state is SceneBuilderOwnerState.EmptyCategoryBail)
        {
            if (owner != null)
                status.Add($"Scene Builder: owner Problem = {owner.Name}");
            if (!string.IsNullOrEmpty(bail))
                status.Add(bail);
            return new SceneBuilderResolveResult
            {
                ContributingProblems = owners,
                OwnerProblem = owner,
                OwnerState = state,
                BailReason = bail,
                StatusLines = status
            };
        }

        SceneModel? preceding = null;
        SceneModel? next = null;
        if (owner != null)
        {
            bool onSheet = beatOwners.Any(o => o.Uuid == owner.Uuid);
            if (onSheet)
            {
                var neighbors = FindNeighbors(owner, scene.Uuid);
                preceding = neighbors.PrecedingScene;
                next = neighbors.NextScene;
            }

            status.Add($"Scene Builder: owner Problem = {owner.Name}");
            status.Add(preceding != null
                ? $"Scene Builder: preceding Scene = {preceding.Name}"
                : "Scene Builder: preceding Scene = (none)");
            status.Add(next != null
                ? $"Scene Builder: next Scene = {next.Name}"
                : "Scene Builder: next Scene = (none)");
        }
        else if (state == SceneBuilderOwnerState.AmbiguousSubproblems)
        {
            var names = string.Join(", ", owners.Where(o => !IsStoryProblem(o, overviewStoryProblem)).Select(p => p.Name));
            status.Add($"Scene Builder: ambiguous subproblems ({owners.Count} contributing): {names}. Neighbors omitted.");
        }
        else
        {
            status.Add("Scene Builder: no owner Problem (orphan); neighbors omitted.");
        }

        status.Add($"Scene Builder: contributing Problems = {owners.Count}");

        return new SceneBuilderResolveResult
        {
            ContributingProblems = owners,
            OwnerProblem = owner,
            PrecedingScene = preceding,
            NextScene = next,
            OwnerState = state,
            StatusLines = status
        };
    }

    internal Guid GetOverviewStoryProblemUuid()
    {
        var result = _api.GetElementsByType(StoryItemType.StoryOverview);
        if (!result.IsSuccess || result.Payload == null || result.Payload.Count == 0)
            return Guid.Empty;
        if (result.Payload[0] is OverviewModel overview)
            return overview.StoryProblem;
        return Guid.Empty;
    }

    /// <summary>
    /// Collaborator #246: the Spine is Overview.StoryProblem only. ProblemCategory is not identity.
    /// </summary>
    internal bool IsStoryProblem(ProblemModel problem, Guid overviewStoryProblem)
    {
        return overviewStoryProblem != Guid.Empty && problem.Uuid == overviewStoryProblem;
    }

    internal (SceneBuilderOwnerState State, ProblemModel? Owner, string? BailReason)
        ResolveSceneBuilderOwner(
            IReadOnlyList<ProblemModel> owners,
            ProblemModel? explorerParent,
            Guid overviewStoryProblem)
    {
        bool IsSp(ProblemModel p) => IsStoryProblem(p, overviewStoryProblem);
        var ownerList = owners?.ToList() ?? new List<ProblemModel>();

        // Collaborator #246: explorer parent with a blank category still aborts, unless one
        // categorized structure owner can stand in (same fall-through as #208).
        if (explorerParent != null && string.IsNullOrWhiteSpace(explorerParent.ProblemCategory))
        {
            var categorized = ownerList
                .Where(p => !string.IsNullOrWhiteSpace(p.ProblemCategory))
                .ToList();
            if (categorized.Count == 1)
                return (SceneBuilderOwnerState.UniqueSubproblem, categorized[0], null);
            return (SceneBuilderOwnerState.EmptyCategoryBail, explorerParent, SceneBuilderEmptyCategoryBailMessage);
        }

        if (explorerParent != null)
            return (SceneBuilderOwnerState.ExplorerParentSubproblem, explorerParent, null);

        if (ownerList.Count == 0)
            return (SceneBuilderOwnerState.None, null, null);

        var categorizedOwners = ownerList
            .Where(p => !string.IsNullOrWhiteSpace(p.ProblemCategory))
            .ToList();
        if (categorizedOwners.Count == 0)
            return (SceneBuilderOwnerState.EmptyCategoryBail, ownerList[0], SceneBuilderEmptyCategoryBailMessage);

        var nonSpine = categorizedOwners.Where(o => !IsSp(o)).ToList();
        if (nonSpine.Count >= 2)
            return (SceneBuilderOwnerState.AmbiguousSubproblems, null, null);
        if (nonSpine.Count == 1)
            return (SceneBuilderOwnerState.UniqueSubproblem, nonSpine[0], null);

        return (SceneBuilderOwnerState.UniqueSubproblem, categorizedOwners[0], null);
    }
}
