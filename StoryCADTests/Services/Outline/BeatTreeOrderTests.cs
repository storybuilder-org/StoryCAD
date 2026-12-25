using CommunityToolkit.Mvvm.DependencyInjection;
using StoryCADLib.Models;
using StoryCADLib.Services.Outline;
using StoryCADLib.ViewModels;

#nullable disable

namespace StoryCADTests.Services.Outline;

/// <summary>
///     Tests for the order of the Problems in the beat tree (issue #1732). The Beat Tree window,
///     the API and Plot the Beat Tree use these rules.
/// </summary>
[TestClass]
public class BeatTreeOrderTests
{
    private OutlineService _outlineService;
    private StoryModel _model;
    private StoryNodeItem _overviewNode;
    private OverviewModel _overview;
    private ProblemModel _story;

    [TestInitialize]
    public async Task TestInitialize()
    {
        _outlineService = Ioc.Default.GetRequiredService<OutlineService>();
        _model = await _outlineService.CreateModel("Beat Tree", "Author", 0);
        _overviewNode = _model.ExplorerView.First();
        _overview = _model.StoryElements.OfType<OverviewModel>().First();
        _story = NewProblem("Story Problem", 4);
        _overview.StoryProblem = _story.Uuid;
    }

    private ProblemModel NewProblem(string name, int beats = 0)
    {
        var problem = (ProblemModel)_outlineService.AddStoryElement(_model, StoryItemType.Problem, _overviewNode);
        problem.Name = name;
        for (var i = 0; i < beats; i++)
        {
            _outlineService.CreateBeat(problem, $"Beat {i}", "Description");
        }

        return problem;
    }

    private string WalkNames() => string.Join(", ", BeatTreeOrder.Walk(_model).Select(n => n.Problem.Name));

    [TestMethod]
    public void Walk_ThreeLevels_GivesOrderLevelParentAndBeatIndex()
    {
        // Arrange
        var late = NewProblem("Late");
        var early = NewProblem("Early", 2);
        var deep = NewProblem("Deep");
        _outlineService.AssignElementToBeat(_model, _story, 3, late.Uuid);
        _outlineService.AssignElementToBeat(_model, _story, 1, early.Uuid);
        _outlineService.AssignElementToBeat(_model, early, 1, deep.Uuid);

        // Act
        var nodes = BeatTreeOrder.Walk(_model);

        // Assert
        CollectionAssert.AreEqual(new[]
        {
            new BeatTreeNode(_story, 1, null, -1),
            new BeatTreeNode(early, 2, _story, 1),
            new BeatTreeNode(deep, 3, early, 1),
            new BeatTreeNode(late, 2, _story, 3)
        }, nodes.ToList());
    }

    [TestMethod]
    public void Walk_ChildOnNoBeat_ComesAfterChildrenOnBeats()
    {
        var waiting = NewProblem("Waiting");
        var onBeat = NewProblem("On a beat");
        _outlineService.AddStructureElement(_model, _story, waiting.Uuid);
        _outlineService.AssignElementToBeat(_model, _story, 2, onBeat.Uuid);

        var nodes = BeatTreeOrder.Walk(_model);

        CollectionAssert.AreEqual(new[]
        {
            new BeatTreeNode(_story, 1, null, -1),
            new BeatTreeNode(onBeat, 2, _story, 2),
            new BeatTreeNode(waiting, 2, _story, -1)
        }, nodes.ToList());
    }

    [TestMethod]
    public void Walk_Loop_GivesEachProblemOnce()
    {
        var a = NewProblem("A", 1);
        var b = NewProblem("B", 1);
        _outlineService.AssignElementToBeat(_model, _story, 0, a.Uuid);
        _outlineService.AssignElementToBeat(_model, a, 0, b.Uuid);
        // A loop, written as an old file can hold it: B holds A, and A holds B.
        b.StructureBeats[0].Guid = a.Uuid;
        b.StructureElements.Add(a.Uuid);

        Assert.AreEqual("Story Problem, A, B", WalkNames());
    }

    [TestMethod]
    public void Walk_NoStoryProblem_IsEmpty()
    {
        _overview.StoryProblem = Guid.Empty;

        Assert.AreEqual(0, BeatTreeOrder.Walk(_model).Count);
        Assert.IsNull(BeatTreeOrder.StoryProblem(_model));
    }

    [TestMethod]
    public void Walk_StoryProblemInTrash_IsEmpty()
    {
        _outlineService.MoveToTrash(_story, _model);
        // An old file can still name a Problem that is in the trash.
        _overview.StoryProblem = _story.Uuid;

        Assert.AreEqual(0, BeatTreeOrder.Walk(_model).Count);
    }

    [TestMethod]
    public void Children_ProblemOutsideTree_GivesItsProblems()
    {
        var outside = NewProblem("Outside", 1);
        var child = NewProblem("Child");
        _outlineService.AssignElementToBeat(_model, outside, 0, child.Uuid);

        var children = BeatTreeOrder.Children(_model, outside);

        Assert.AreEqual((child, 0), children.Single());
        Assert.AreEqual("Story Problem", WalkNames());
    }

    [TestMethod]
    public void Children_ProblemInTrash_IsSkipped()
    {
        var child = NewProblem("Child");
        _outlineService.MoveToTrash(child, _model);
        // An old file can still have a Problem of the trash on a beat.
        _story.StructureBeats[0].Guid = child.Uuid;

        Assert.AreEqual(0, BeatTreeOrder.Children(_model, _story).Count);
    }
}
