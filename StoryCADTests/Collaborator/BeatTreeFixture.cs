using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Collaborator.Contracts;
using StoryCADLib.Services.Outline;
using StoryCADLib.ViewModels;
using StoryCollaborator;
using StoryCollaborator.Models;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Collaborator #327: a real outline with a Story Problem, and a tree run whose visits are
///     answered by the test (design part 5.2 item 6). No request leaves the test.
/// </summary>
internal sealed class BeatTreeFixture
{
    public StoryCADApi Api;
    public OverviewModel Overview;
    public CharacterModel Hero;
    public CharacterModel Villain;
    public ProblemModel Story;
    public CollaboratorSettings Settings = new();
    public readonly List<BeatTreeVisit> Visits = new();
    public readonly List<string> Status = new();

    /// <summary>The answer for a visit, by the name of the visited Problem. No entry: an empty answer.</summary>
    public readonly Dictionary<string, Func<BeatTreeVisit, VisitResult>> Answers = new();

    public static async Task<BeatTreeFixture> CreateAsync(bool withStoryProblem = true)
    {
        var fx = new BeatTreeFixture
        {
            Api = new StoryCADApi(
                Ioc.Default.GetRequiredService<OutlineService>(),
                Ioc.Default.GetRequiredService<ListData>(),
                Ioc.Default.GetRequiredService<ControlData>(),
                Ioc.Default.GetRequiredService<ToolsData>())
        };
        var create = await fx.Api.CreateEmptyOutline("Beat Tree Test", "Author", "0");
        Assert.IsTrue(create.IsSuccess, create.ErrorMessage);
        fx.Overview = fx.Api.CurrentModel.StoryElements.OfType<OverviewModel>().First();
        fx.Hero = fx.AddCharacter("Hero");
        fx.Villain = fx.AddCharacter("Villain");
        if (withStoryProblem)
        {
            fx.Story = fx.AddProblem("The murder", "Story problem");
            fx.Overview.StoryProblem = fx.Story.Uuid;
        }

        return fx;
    }

    public CharacterModel AddCharacter(string name)
    {
        var add = Api.AddElement(StoryItemType.Character, Overview.Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        return (CharacterModel)Api.GetStoryElement(add.Payload).Payload;
    }

    /// <summary>A Problem with a category, the hero against the villain, and no beats.</summary>
    public ProblemModel AddProblem(string name, string category = "Complication")
    {
        var add = Api.AddElement(StoryItemType.Problem, Overview.Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        var problem = (ProblemModel)Api.GetStoryElement(add.Payload).Payload;
        problem.ProblemCategory = category;
        problem.Protagonist = Hero.Uuid;
        problem.Antagonist = Villain.Uuid;
        return problem;
    }

    public SceneModel AddScene(string name, string description = "")
    {
        var add = Api.AddElement(StoryItemType.Scene, Overview.Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        var scene = (SceneModel)Api.GetStoryElement(add.Payload).Payload;
        scene.Description = description;
        return scene;
    }

    /// <summary>Gives <paramref name="parent" /> a beat and puts <paramref name="element" /> on it.</summary>
    public void OnBeat(ProblemModel parent, StoryElement element)
    {
        Assert.IsTrue(Api.CreateBeat(parent.Uuid, $"Beat {parent.StructureBeats.Count + 1}", "").IsSuccess);
        var assign = Api.AssignElementToBeat(parent.Uuid, parent.StructureBeats.Count - 1, element.Uuid);
        Assert.IsTrue(assign.IsSuccess, assign.ErrorMessage);
    }

    public void OnNoBeat(ProblemModel parent, StoryElement element)
    {
        var add = Api.AddElementToProblem(parent.Uuid, element.Uuid);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
    }

    public BeatTreeRun NewRun() => new(Api, Api.CurrentModel, Settings, VisitAsync, Status.Add);

    public Task<WorkflowResult> RunAsync() => NewRun().RunAsync();

    private Task<VisitResult> VisitAsync(BeatTreeVisit visit)
    {
        Visits.Add(visit);
        return Task.FromResult(Answers.TryGetValue(visit.Problem.Name, out var answer)
            ? answer(visit)
            : Empty());
    }

    public static VisitResult Empty() => new(new List<BeatInfo>(), null, null, new List<ExtraScene>(), null, null);

    /// <summary>An answer that puts a new sheet with these beats on the Problem.</summary>
    public static VisitResult Sheet(string title, params BeatInfo[] beats) =>
        new(beats.ToList(), title, $"{title} fits this Problem.", new List<ExtraScene>(), null, null);

    public List<string> VisitedNames() => Visits.Select(v => v.Problem.Name).ToList();
}
