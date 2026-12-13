using CommunityToolkit.Mvvm.Messaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Services.Messages;
using StoryCollaborator;
using StoryCollaborator.Models;
using StoryCollaborator.Services;
using StoryCollaborator.Workflows;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Collaborator #327 design part 13.1 item 2: accepting and skipping the rows of a tree run
///     (part 7.5) and the update of the Beat Tree window (part 7.6). The design names
///     PerBeatAcceptTests for these tests; they share the tree-run fixture, so they sit here.
/// </summary>
[TestClass]
public class BeatTreeAcceptTests
{
    private sealed class Rig
    {
        public BeatTreeFixture Fx;
        public WorkflowSession Session;
        public WorkflowSessionService Service;
        public WorkflowResult Result;
    }

    private static async Task<Rig> ArrangeAsync(Action<BeatTreeFixture> arrange, bool reverseRows = false)
    {
        var fx = await BeatTreeFixture.CreateAsync();
        arrange(fx);
        var result = await fx.RunAsync();
        Assert.IsTrue(result.Success, result.ErrorMessage);
        if (reverseRows)
            result.PendingUpdates.Reverse();
        var rig = new Rig
        {
            Fx = fx,
            Result = result,
            Session = new WorkflowSession(WorkflowRegistry.Get("BeatTreePlot"), fx.Api.CurrentModel),
            Service = new WorkflowSessionService(fx.Api, null, fx.Settings)
        };
        rig.Service.SetResult(rig.Session, result);
        return rig;
    }

    /// <summary>The Story Problem proposes the stub Problem "Rival", which gets a sheet with one Scene stub.</summary>
    private static void StubWithScene(BeatTreeFixture fx)
    {
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Debate", "", ProblemName: "Rival", ProblemDescription: "A rival wants the case.", ProblemCategory: "Complication"));
        fx.Answers["Rival"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)",
            new BeatInfo("Opening Image", "", SceneName: "The rival's office", SceneDescription: "The rival plans."));
    }

    private static ProblemModel ProblemNamed(Rig rig, string name) =>
        rig.Fx.Api.CurrentModel.StoryElements.OfType<ProblemModel>().SingleOrDefault(p => p.Name == name);

    private static ProposalSessionStatus StatusOf(Rig rig, string key) => rig.Session.Proposals.Get(key).Status;

    [TestMethod]
    public async Task AcceptChildRow_ParentStubNotAccepted_AcceptsParentFirst()
    {
        var rig = await ArrangeAsync(StubWithScene);

        var accepted = await rig.Service.AcceptAsync(rig.Session, "P002.StructureBeats[00]");

        Assert.IsTrue(accepted);
        var rival = ProblemNamed(rig, "Rival");
        Assert.IsNotNull(rival, "the parent row ran first and made the Problem");
        Assert.AreEqual(ProposalSessionStatus.Accepted, StatusOf(rig, "P001.StructureBeats[00]"));
        Assert.AreEqual(1, rival.StructureBeats.Count);
        var scene = rig.Fx.Api.CurrentModel.StoryElements.OfType<SceneModel>().Single(s => s.Name == "The rival's office");
        Assert.AreEqual(scene.Uuid, rival.StructureBeats[0].Guid);
        Assert.IsTrue(rig.Session.RunKeys.ContainsValue(rival.Uuid));
    }

    [TestMethod]
    public async Task SkipStubRow_SkipsItsRowsAndRowsBelow()
    {
        var rig = await ArrangeAsync(fx =>
        {
            StubWithScene(fx);
            fx.Answers["Rival"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)",
                new BeatInfo("Opening Image", "", ProblemName: "Deeper", ProblemCategory: "Sequence"));
            fx.Answers["Deeper"] = _ => BeatTreeFixture.Sheet("Character Arc (Mini)",
                new BeatInfo("Starting Point/Flaw", "", SceneName: "Doubt"));
        });
        var below = rig.Result.PendingUpdates.Where(u => u.ElementLabel is "P002" or "P003").Select(u => u.Key).ToList();
        Assert.IsTrue(below.Count >= 4);

        Assert.IsTrue(rig.Service.Skip(rig.Session, "P001.StructureBeats[00]"));

        foreach (var key in below)
            Assert.AreEqual(ProposalSessionStatus.Skipped, StatusOf(rig, key), key);
        Assert.IsNull(ProblemNamed(rig, "Rival"));
    }

    [TestMethod]
    public async Task SkipFreeProblemBind_SkipsItsBeatSheetAndBeats()
    {
        ProblemModel free = null;
        var rig = await ArrangeAsync(fx =>
        {
            free = fx.AddProblem("Free");
            fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
                new BeatInfo("Debate", "", AssignedElement: free.Uuid));
            fx.Answers["Free"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)",
                new BeatInfo("Opening Image", "", SceneName: "A quiet morning"));
        });
        var freeRows = rig.Result.PendingUpdates.Where(u => u.ElementLabel == "P002").Select(u => u.Key).ToList();
        CollectionAssert.Contains(freeRows, "P002.StructureTitle");
        CollectionAssert.Contains(freeRows, "P002.StructureBeats[00]");

        Assert.IsTrue(rig.Service.Skip(rig.Session, "P001.StructureBeats[00]"));

        foreach (var key in freeRows)
            Assert.AreEqual(ProposalSessionStatus.Skipped, StatusOf(rig, key), key);
        Assert.AreEqual(0, free.StructureBeats.Count);
    }

    [TestMethod]
    public async Task AcceptAll_AppliesParentBeforeChildProblems()
    {
        // The child's rows come first in the list, so only the key order puts the parent first.
        var rig = await ArrangeAsync(StubWithScene, reverseRows: true);

        await rig.Service.AcceptAllAsync(rig.Session, overwrite: false);

        var rival = ProblemNamed(rig, "Rival");
        Assert.IsNotNull(rival);
        Assert.AreEqual("Save The Cat (Mini)", rival.StructureTitle);
        Assert.AreEqual(1, rival.StructureBeats.Count);
        Assert.AreNotEqual(Guid.Empty, rival.StructureBeats[0].Guid, "the child row found the Problem its parent row made");
        Assert.AreEqual(rival.Uuid, rig.Fx.Story.StructureBeats[0].Guid);
    }

    [TestMethod]
    public async Task ApplyTreeRow_RunKeyNotAccepted_Refuses()
    {
        var rig = await ArrangeAsync(StubWithScene);
        var child = rig.Result.PendingUpdates.Single(u => u.Key == "P002.StructureBeats[00]");
        var runner = new WorkflowRunner(rig.Fx.Api.CurrentModel, WorkflowRegistry.Get("BeatTreePlot"), rig.Fx.Api)
        {
            RunKeys = new Dictionary<Guid, Guid>()
        };
        var slice = WorkflowResult.Succeeded();
        slice.PendingUpdates.Add(child);

        var applied = runner.ApplyUpdates(slice, new Dictionary<string, StoryElement>());

        Assert.AreEqual(0, applied);
        Assert.IsTrue(slice.StatusMessages.Any(m => m.Contains("the Problem of this row is not accepted")));
    }

    [TestMethod]
    public async Task ApplyTreeRow_UsesFlagsOfRowNotOfWorkflow()
    {
        var rig = await ArrangeAsync(fx =>
            fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
                new BeatInfo("Opening Image", "", SceneName: "Dawn")));
        Assert.IsFalse(rig.Session.Workflow.CreatesScenesForBeats, "Plot the Beat Tree sets no stub flag");
        var row = rig.Result.PendingUpdates.Single(u => u.Key == "P001.StructureBeats[00]");
        var refused = row with { TreeRule = row.TreeRule with { AllowSceneStub = false } };
        var runner = new WorkflowRunner(rig.Fx.Api.CurrentModel, rig.Session.Workflow, rig.Fx.Api)
        {
            RunKeys = new Dictionary<Guid, Guid>()
        };

        var noSlice = WorkflowResult.Succeeded();
        noSlice.PendingUpdates.Add(refused);
        Assert.AreEqual(0, runner.ApplyUpdates(noSlice, new Dictionary<string, StoryElement>()), "the row's own rule refuses the stub");

        var yesSlice = WorkflowResult.Succeeded();
        yesSlice.PendingUpdates.Add(row);
        Assert.AreEqual(1, runner.ApplyUpdates(yesSlice, new Dictionary<string, StoryElement>()), "the row's own rule lets the stub in");
        Assert.IsTrue(rig.Fx.Api.CurrentModel.StoryElements.OfType<SceneModel>().Any(s => s.Name == "Dawn"));
    }

    [TestMethod]
    public async Task AcceptTitleRow_StubAccepted_WritesTitleOnNewProblem()
    {
        var rig = await ArrangeAsync(StubWithScene);

        Assert.IsTrue(await rig.Service.AcceptAsync(rig.Session, "P002.StructureTitle"));

        var rival = ProblemNamed(rig, "Rival");
        Assert.IsNotNull(rival);
        Assert.AreEqual("Save The Cat (Mini)", rival.StructureTitle);
    }

    [TestMethod]
    public async Task AcceptNoBeatRow_AddsSceneOnNoBeat()
    {
        SceneModel x = null;
        var rig = await ArrangeAsync(fx =>
        {
            x = fx.AddScene("X", "Mara reads the ledger.");
            fx.Answers["The murder"] = _ => BeatTreeFixture.Empty() with
            {
                ExtraScenes = new List<ExtraScene> { new(x.Uuid, "It shows the smuggling.") }
            };
        });
        var row = rig.Result.PendingUpdates.Single(u => u.Value is NoBeatValue);
        Assert.AreEqual("P001.NoBeat[01]", row.Key);
        Assert.AreEqual("The murder: On no beat: X", row.DisplayNameOverride);
        Assert.AreEqual("It shows the smuggling.", rig.Result.UpdatedProperties[row.Key]);

        Assert.IsTrue(await rig.Service.AcceptAsync(rig.Session, row.Key));

        CollectionAssert.Contains(rig.Fx.Story.StructureElements, x.Uuid);
        Assert.IsFalse(rig.Fx.Story.StructureBeats.Any(b => b.Guid == x.Uuid));
    }

    [TestMethod]
    public async Task ApplyRow_SendsStructureChangedMessage()
    {
        var rig = await ArrangeAsync(fx =>
            fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
                new BeatInfo("Opening Image", "", SceneName: "Dawn")));
        var recipient = new object();
        var changed = new List<Guid>();
        WeakReferenceMessenger.Default.Register<object, StructureChangedMessage>(recipient, (_, m) => changed.Add(m.ProblemGuid));
        try
        {
            Assert.IsTrue(await rig.Service.AcceptAsync(rig.Session, "P001.StructureBeats[00]"));
        }
        finally
        {
            WeakReferenceMessenger.Default.UnregisterAll(recipient);
        }

        CollectionAssert.Contains(changed, rig.Fx.Story.Uuid);
    }
}
