using StoryCADLib.Models;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Collaborator.Contracts;
using StoryCADLib.Services.Store;
using StoryCADLib.ViewModels;
using StoryCADLib.ViewModels.Tools;
using StoryCollaborator.Models;
using StoryCollaborator.Workflows;

namespace StoryCollaborator;

/// <summary>Collaborator #327: the beat sheet of a Problem above the visited Problem.</summary>
internal sealed record SheetAbove(string Name, int BeatCount);

/// <summary>Collaborator #327 design part 8.1: the run facts of one visit.</summary>
internal sealed record BeatTreeRunFacts(int Level, IReadOnlyList<SheetAbove> SheetsAbove, string Stubs, bool ProblemsAllowed);

/// <summary>
/// Collaborator #327 design part 5.2 item 3: one visit of a tree run. The Problem can be a stub
/// that is not in the outline; its Uuid is then its run key.
/// </summary>
internal sealed record BeatTreeVisit(ProblemModel Problem, int Level, BeatTreeRunFacts Facts, CandidateSet Candidates);

/// <summary>Collaborator #327 design part 6.5: a free Scene that agrees with the Problem but is on no beat.</summary>
internal sealed record ExtraScene(Guid SceneGuid, string Reason);

/// <summary>
/// Collaborator #327 design part 5.2 item 4: the answer of one visit. <paramref name="Error"/>
/// is set when the visit failed; then the other values are empty.
/// </summary>
internal sealed record VisitResult(
    List<BeatInfo> Beats,
    string? StructureTitle,
    string? StructureDescription,
    List<ExtraScene> ExtraScenes,
    ProxyCostInfo? Cost,
    string? Error);

/// <summary>
/// Collaborator #327: Plot the Beat Tree. Runs Problem Beats on the Story Problem and on each
/// Problem below it, in the Beat Tree window's order, and turns every answer into review rows.
/// Each row carries its own rules (<see cref="TreeRowRule"/>), so Accept applies it with the stub
/// mode of its visit, not with the flags of the session's workflow. A Problem that a visit
/// proposes (a stub, or a free Problem on a beat) is visited in the same run.
/// </summary>
internal sealed class BeatTreeRun
{
    internal const string NoStoryProblemMessage =
        "Set the Story Problem on the Story Overview before Plot the Beat Tree.";

    private static readonly PropertySpec BeatsSpec = new("StructureBeats", WriteVia.BeatSheet, JsonKey: "beats");
    private static readonly PropertySpec NoBeatSpec = new("NoBeat", WriteVia.BeatSheet);

    private readonly IStoryCADAPI _api;
    private readonly CollaboratorSettings _settings;
    private readonly Func<BeatTreeVisit, Task<VisitResult>> _visitAsync;
    private readonly Action<string> _status;
    private readonly WorkflowRunner _planner;

    /// <param name="api">Reads the outline. A tree run writes nothing; Accept writes.</param>
    /// <param name="model">The outline.</param>
    /// <param name="settings">The two switches "Fill every beat" and "Create Problems".</param>
    /// <param name="visitAsync">Sends one visit. In StoryCAD, <see cref="WorkflowRunner.RunVisitAsync"/>.</param>
    /// <param name="status">Shows a status line while the run goes on.</param>
    public BeatTreeRun(
        IStoryCADAPI api,
        StoryModel model,
        CollaboratorSettings settings,
        Func<BeatTreeVisit, Task<VisitResult>> visitAsync,
        Action<string> status)
    {
        _api = api;
        _settings = settings ?? CollaboratorSettings.Default;
        _visitAsync = visitAsync;
        _status = status ?? (_ => { });
        _planner = new WorkflowRunner(model, WorkflowRegistry.Get("ProblemBeats")!, api);
    }

    private sealed record Node(ProblemModel Problem, int Level, bool IsRunKey, string? ParentRowKey, IReadOnlyList<SheetAbove> Above);

    public async Task<WorkflowResult> RunAsync()
    {
        var story = FindStoryProblem();
        if (story == null)
            return WorkflowResult.Failed(NoStoryProblemMessage);

        var result = WorkflowResult.Succeeded();
        var rows = new List<PendingUpdate>();
        var extraRows = new Dictionary<Guid, PendingUpdate>();
        var boundScenes = new HashSet<Guid>();
        var proposedProblems = new HashSet<Guid>();
        var owned = OwnedElements();
        var seen = new HashSet<Guid>();
        var queue = new List<Node> { new(story, 1, false, null, Array.Empty<SheetAbove>()) };
        var total = CountTree(story);
        var visitNumber = 0;
        long costMicro = 0;
        int tokensIn = 0, tokensOut = 0;
        string? costModel = null;
        var anyCost = false;

        while (queue.Count > 0)
        {
            var node = queue[0];
            queue.RemoveAt(0);
            if (!seen.Add(node.Problem.Uuid))
                continue;

            visitNumber++;
            total = Math.Max(total, visitNumber + queue.Count);
            var problem = node.Problem;
            var label = $"P{visitNumber:D3}";
            Status(result, $"Visiting {visitNumber} of {total}: {problem.Name}");
            if (node.Level > 3)
                Status(result, $"{problem.Name} is on level {node.Level}. This workflow proposes no Problem below level 3.");

            var proposedChildren = new List<(int BeatIndex, Node Child)>();
            var sheetName = problem.StructureTitle;
            var beatCount = problem.StructureBeats?.Count ?? 0;

            if (string.IsNullOrWhiteSpace(problem.ProblemCategory))
            {
                Status(result, $"No request for {problem.Name}: set its Problem Category first.");
            }
            else if (problem.Protagonist == Guid.Empty || problem.Antagonist == Guid.Empty)
            {
                Status(result, $"No request for {problem.Name}: set its protagonist and antagonist first.");
            }
            else
            {
                var problemsAllowed = node.Level < 3;
                var stubs = !_settings.FillEveryBeat ? "none"
                    : !_settings.CreateProblems || node.Level >= 3 ? "scenes"
                    : "all";
                var candidates = CandidatesFor(problem, problemsAllowed, proposedProblems);
                var facts = new BeatTreeRunFacts(node.Level, node.Above, stubs, problemsAllowed);

                VisitResult answer;
                try
                {
                    answer = await _visitAsync(new BeatTreeVisit(problem, node.Level, facts, candidates));
                }
                catch (OutOfCreditsException)
                {
                    Status(result, "The tree run stopped: no credits are left.");
                    break;
                }

                if (answer.Cost != null)
                {
                    anyCost = true;
                    costMicro += answer.Cost.CostMicrodollars;
                    tokensIn += answer.Cost.InputTokens;
                    tokensOut += answer.Cost.OutputTokens;
                    costModel ??= answer.Cost.Model;
                }

                if (answer.Error != null)
                {
                    Status(result, $"{problem.Name}: {answer.Error}");
                }
                else
                {
                    var allowScene = stubs is "all" or "scenes";
                    var allowProblem = stubs == "all";
                    var rule = new TreeRowRule(problem.Uuid, node.IsRunKey, allowScene, allowProblem, node.ParentRowKey);
                    var existing = node.IsRunKey
                        ? new List<StructureBeat>()
                        : (problem.StructureBeats ?? new()).ToList();

                    if (!string.IsNullOrWhiteSpace(answer.StructureTitle) && string.IsNullOrWhiteSpace(problem.StructureTitle))
                    {
                        rows.Add(new PendingUpdate(label, problem.Uuid, new PropertySpec("StructureTitle"), answer.StructureTitle.Trim())
                        {
                            DisplayNameOverride = $"{problem.Name}: Beat sheet",
                            TreeRule = rule
                        });
                        sheetName = answer.StructureTitle.Trim();
                    }

                    if (!string.IsNullOrWhiteSpace(answer.StructureDescription) && string.IsNullOrWhiteSpace(problem.StructureDescription))
                    {
                        rows.Add(new PendingUpdate(label, problem.Uuid, new PropertySpec("StructureDescription"), answer.StructureDescription.Trim())
                        {
                            DisplayNameOverride = $"{problem.Name}: Beat sheet description",
                            TreeRule = rule
                        });
                    }

                    if (existing.Count == 0)
                        beatCount = answer.Beats.Count;

                    var plan = _planner.PlanBeatSheetMerge(problem.Uuid, answer.Beats, existing, candidates, allowScene, allowProblem);
                    foreach (var row in plan)
                    {
                        switch (row.Outcome)
                        {
                            case BeatRowOutcome.Bind:
                            case BeatRowOutcome.Create:
                            case BeatRowOutcome.CreateProblem:
                            {
                                var binds = row.Outcome == BeatRowOutcome.Bind;
                                var makesProblem = row.Outcome == BeatRowOutcome.CreateProblem;
                                var value = new BeatRowValue(
                                    row.Index, row.Title, answer.Beats[row.Index], answer.Beats,
                                    binds ? row.ElementGuid : null,
                                    row.ElementName,
                                    binds ? _planner.ElementTypeNameOf(row.ElementGuid!.Value) : null)
                                {
                                    StubRunKey = makesProblem ? Guid.NewGuid() : null
                                };
                                var update = new PendingUpdate(label, problem.Uuid, BeatsSpec, value)
                                {
                                    BeatRowIndex = row.Index,
                                    DisplayNameOverride = $"{problem.Name}: Beat {row.Index + 1}: {row.Title}",
                                    TreeRule = rule
                                };
                                rows.Add(update);

                                if (binds && FindProblem(row.ElementGuid!.Value) is { } boundProblem)
                                {
                                    proposedProblems.Add(boundProblem.Uuid);
                                    proposedChildren.Add((row.Index, new Node(boundProblem, node.Level + 1, false, update.Key, null!)));
                                }
                                else if (binds)
                                {
                                    boundScenes.Add(row.ElementGuid!.Value);
                                }
                                else if (makesProblem)
                                {
                                    var stub = NewStub(value.StubRunKey!.Value, answer.Beats[row.Index], problem);
                                    proposedChildren.Add((row.Index, new Node(stub, node.Level + 1, true, update.Key, null!)));
                                }
                                break;
                            }
                            case BeatRowOutcome.Refuse:
                                result.StatusMessages.Add($"{problem.Name}: beat {row.Index + 1} left unassigned");
                                break;
                        }
                    }

                    var proposedHere = new HashSet<Guid>(plan.Where(r => r.Outcome == BeatRowOutcome.Bind)
                        .Select(r => r.ElementGuid!.Value));
                    var noBeatIndex = 0;
                    foreach (var extra in answer.ExtraScenes ?? new())
                    {
                        // Part 7.4 item 2: a free Scene only, and not one this visit puts on a beat.
                        // Part 5.8 item 2: the first visit that names a Scene keeps it.
                        if (owned.Contains(extra.SceneGuid) || proposedHere.Contains(extra.SceneGuid)
                            || extraRows.ContainsKey(extra.SceneGuid)
                            || _api.GetStoryElement(extra.SceneGuid) is not { IsSuccess: true, Payload: SceneModel scene })
                        {
                            continue;
                        }

                        noBeatIndex++;
                        extraRows[extra.SceneGuid] = new PendingUpdate(label, problem.Uuid, NoBeatSpec,
                            new NoBeatValue(extra.SceneGuid, extra.Reason ?? string.Empty))
                        {
                            BeatRowIndex = noBeatIndex,
                            DisplayNameOverride = $"{problem.Name}: On no beat: {scene.Name}",
                            TreeRule = rule
                        };
                    }
                }
            }

            // Part 5.3 item 5: the Problems on its beats in beat order (a proposed Problem at the
            // position of its beat), then the Problems on no beat, at the start of the list.
            var above = node.Above.ToList();
            if (!string.IsNullOrWhiteSpace(sheetName))
                above.Add(new SheetAbove(sheetName, beatCount));
            var children = new List<(int BeatIndex, Node Child)>();
            if (!node.IsRunKey)
            {
                var beats = problem.StructureBeats ?? new();
                for (var i = 0; i < beats.Count; i++)
                {
                    if (FindProblem(beats[i].Guid) is { } onBeat)
                        children.Add((i, new Node(onBeat, node.Level + 1, false, null, above)));
                }
            }
            children.AddRange(proposedChildren.Select(c => (c.BeatIndex, c.Child with { Above = above })));
            children = children.OrderBy(c => c.BeatIndex).ToList();
            if (!node.IsRunKey)
            {
                var onNoBeat = _api.GetElementsOnNoBeat(problem.Uuid);
                if (onNoBeat.IsSuccess && onNoBeat.Payload != null)
                {
                    foreach (var (guid, _, _) in onNoBeat.Payload)
                    {
                        if (FindProblem(guid) is { } child)
                            children.Add((int.MaxValue, new Node(child, node.Level + 1, false, null, above)));
                    }
                }
            }

            var fresh = children.Where(c => !seen.Contains(c.Child.Problem.Uuid)).Select(c => c.Child).ToList();
            total += proposedChildren.Count;
            queue.InsertRange(0, fresh);
        }

        // Part 5.8 item 1: a Scene on a beat of any visit is not also on no beat.
        foreach (var scene in boundScenes)
            extraRows.Remove(scene);

        rows.AddRange(extraRows.Values);
        foreach (var row in rows)
        {
            result.PendingUpdates.Add(row);
            result.UpdatedProperties[row.Key] = _planner.FormatDisplayValue(row);
        }

        if (anyCost)
            result.Cost = new ProxyCostInfo("BeatTreePlot", costModel ?? string.Empty, tokensIn, tokensOut, costMicro);
        return result;
    }

    // The lines go to the window as the run goes on; the result does not repeat them.
    private void Status(WorkflowResult result, string text) => _status(text);

    private ProblemModel? FindStoryProblem()
    {
        var overviews = _api.GetElementsByType(StoryItemType.StoryOverview);
        if (!overviews.IsSuccess || overviews.Payload?.FirstOrDefault() is not OverviewModel overview
            || overview.StoryProblem == Guid.Empty)
        {
            return null;
        }

        return FindProblem(overview.StoryProblem);
    }

    private ProblemModel? FindProblem(Guid guid)
    {
        if (guid == Guid.Empty)
            return null;
        var found = _api.GetStoryElement(guid);
        return found is { IsSuccess: true, Payload: ProblemModel problem } && !IsInTrash(problem) ? problem : null;
    }

    private static bool IsInTrash(StoryElement element) =>
        element.Node != null && StoryNodeItem.RootNodeType(element.Node) == StoryItemType.TrashCan;

    /// <summary>The number of Problems in the beat tree before the run proposes any.</summary>
    private int CountTree(ProblemModel story)
    {
        var seen = new HashSet<Guid>();
        var stack = new Stack<ProblemModel>();
        stack.Push(story);
        while (stack.Count > 0)
        {
            var problem = stack.Pop();
            if (!seen.Add(problem.Uuid))
                continue;
            foreach (var beat in problem.StructureBeats ?? new())
            {
                if (FindProblem(beat.Guid) is { } child)
                    stack.Push(child);
            }

            var onNoBeat = _api.GetElementsOnNoBeat(problem.Uuid);
            if (onNoBeat.IsSuccess && onNoBeat.Payload != null)
            {
                foreach (var (guid, _, _) in onNoBeat.Payload)
                {
                    if (FindProblem(guid) is { } child)
                        stack.Push(child);
                }
            }
        }

        return seen.Count;
    }

    /// <summary>Every element that a live Problem holds, on a beat or on no beat.</summary>
    private HashSet<Guid> OwnedElements()
    {
        var owned = new HashSet<Guid>();
        var problems = _api.GetElementsByType(StoryItemType.Problem);
        if (!problems.IsSuccess || problems.Payload == null)
            return owned;
        foreach (var problem in problems.Payload.OfType<ProblemModel>().Where(p => !IsInTrash(p)))
        {
            foreach (var guid in problem.StructureElements ?? new())
                owned.Add(guid);
            foreach (var beat in problem.StructureBeats ?? new())
            {
                if (beat.Guid != Guid.Empty)
                    owned.Add(beat.Guid);
            }
        }

        return owned;
    }

    /// <summary>
    /// Part 5.5: the candidates of a visit. A stub Problem is not in the outline, so it gets the
    /// free elements. A free Problem that an earlier visit proposed is not offered again, and a
    /// visit that may propose no Problem gets no Problem.
    /// </summary>
    private CandidateSet CandidatesFor(ProblemModel problem, bool problemsAllowed, HashSet<Guid> proposedProblems)
    {
        var all = WorkflowRunner.GetCandidates(_api, problem.Uuid, includePlacedScenes: true);
        var problems = problemsAllowed
            ? new HashSet<Guid>(all.Problems.Where(g => !proposedProblems.Contains(g)))
            : new HashSet<Guid>();
        return new CandidateSet(new HashSet<Guid>(all.Scenes), problems);
    }

    /// <summary>
    /// Part 5.6 item 2: a stub Problem for its own visit. The constructor does not add it to the
    /// outline. The protagonist and the antagonist are the parent's, as CreateProblemStub copies them.
    /// </summary>
    private static ProblemModel NewStub(Guid runKey, BeatInfo beat, ProblemModel parent) => new()
    {
        Uuid = runKey,
        Name = beat.ProblemName?.Trim() ?? string.Empty,
        Description = beat.ProblemDescription?.Trim() ?? string.Empty,
        ProblemCategory = beat.ProblemCategory?.Trim() ?? string.Empty,
        Protagonist = parent.Protagonist,
        Antagonist = parent.Antagonist,
        StructureTitle = string.Empty,
        StructureBeats = new System.Collections.ObjectModel.ObservableCollection<StructureBeat>(),
        StructureElements = new List<Guid>()
    };
}
