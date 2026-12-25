using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Services.Store;
using StoryCollaborator;
using StoryCollaborator.Models;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Collaborator #327 design part 13.1 item 1: the tree run of Plot the Beat Tree. The visits
///     are answered by the test, so no request leaves it.
/// </summary>
[TestClass]
public class BeatTreeRunTests
{
    private static List<PendingUpdate> RowsOf(WorkflowResult result, string label) =>
        result.PendingUpdates.Where(u => u.ElementLabel == label).ToList();

    [TestMethod]
    public async Task RunAsync_NoStoryProblem_FailsAndChangesNothing()
    {
        var fx = await BeatTreeFixture.CreateAsync(withStoryProblem: false);
        var before = fx.Api.CurrentModel.StoryElements.Count;

        var result = await fx.RunAsync();

        Assert.IsFalse(result.Success);
        Assert.AreEqual("Set the Story Problem on the Story Overview before Plot the Beat Tree.", result.ErrorMessage);
        Assert.AreEqual(0, fx.Visits.Count);
        Assert.AreEqual(before, fx.Api.CurrentModel.StoryElements.Count);
    }

    [TestMethod]
    public async Task RunAsync_ThreeLevels_VisitsInBeatTreeOrder()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        var b = fx.AddProblem("B");
        var c = fx.AddProblem("C");
        var d = fx.AddProblem("D");
        fx.OnBeat(fx.Story, a);
        fx.OnBeat(fx.Story, b);
        fx.OnBeat(a, c);
        fx.OnNoBeat(fx.Story, d);

        await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "A", "C", "B", "D" }, fx.VisitedNames());
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 2, 2 }, fx.Visits.Select(v => v.Level).ToList());
    }

    [TestMethod]
    public async Task RunAsync_Loop_VisitsEachProblemOnce()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnBeat(fx.Story, a);
        // An old file can hold a loop; OutlineService refuses a new one, so the test writes it.
        a.StructureBeats.Add(new StoryCADLib.ViewModels.Tools.StructureBeat("Back", "") { Guid = fx.Story.Uuid });

        await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "A" }, fx.VisitedNames());
    }

    [TestMethod]
    public async Task RunAsync_EmptyCategory_NoRequestAndVisitsChildProblems()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A", category: "");
        var c = fx.AddProblem("C");
        fx.OnBeat(fx.Story, a);
        fx.OnBeat(a, c);

        await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "C" }, fx.VisitedNames());
        CollectionAssert.Contains(fx.Status, "No request for A: set its Problem Category first.");
    }

    [TestMethod]
    public async Task RunAsync_NoProtagonist_NoRequestWithStatus()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        a.Protagonist = Guid.Empty;
        fx.OnBeat(fx.Story, a);

        await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder" }, fx.VisitedNames());
        CollectionAssert.Contains(fx.Status, "No request for A: set its protagonist and antagonist first.");
    }

    [TestMethod]
    public async Task RunAsync_VisitFails_GoesOnWithOtherProblems()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        var b = fx.AddProblem("B");
        fx.OnBeat(fx.Story, a);
        fx.OnBeat(fx.Story, b);
        fx.Answers["A"] = _ => new VisitResult(new List<BeatInfo>(), null, null, new List<ExtraScene>(), null, "The model is busy.");
        fx.Answers["B"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)", new BeatInfo("Opening Image", "", SceneName: "Dawn"));

        var result = await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "A", "B" }, fx.VisitedNames());
        Assert.IsTrue(fx.Status.Any(s => s.Contains("The model is busy.")));
        Assert.AreEqual(0, RowsOf(result, "P002").Count, "the failed visit makes no rows");
        Assert.IsTrue(RowsOf(result, "P003").Count > 0);
    }

    [TestMethod]
    public async Task RunAsync_OutOfCredits_StopsAndKeepsEarlierRows()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        var b = fx.AddProblem("B");
        fx.OnBeat(fx.Story, a);
        fx.OnBeat(fx.Story, b);
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat", new BeatInfo("Opening Image", "", SceneName: "Dawn"));
        fx.Answers["A"] = _ => throw new OutOfCreditsException();

        var result = await fx.RunAsync();

        Assert.IsTrue(result.Success);
        CollectionAssert.AreEqual(new[] { "The murder", "A" }, fx.VisitedNames());
        CollectionAssert.Contains(fx.Status, "The tree run stopped: no credits are left.");
        Assert.IsTrue(RowsOf(result, "P001").Count > 0, "the rows before the stop stay");
    }

    [TestMethod]
    public async Task RunAsync_StatusBeforeEachVisit_NamesTheProblem()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnBeat(fx.Story, a);

        await fx.RunAsync();

        CollectionAssert.Contains(fx.Status, "Visiting 1 of 2: The murder");
        CollectionAssert.Contains(fx.Status, "Visiting 2 of 2: A");
    }

    [TestMethod]
    public async Task RunAsync_LevelFour_StatusLine()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        var b = fx.AddProblem("B");
        var c = fx.AddProblem("C");
        fx.OnBeat(fx.Story, a);
        fx.OnBeat(a, b);
        fx.OnBeat(b, c);

        await fx.RunAsync();

        CollectionAssert.Contains(fx.Status, "C is on level 4. This workflow proposes no Problem below level 3.");
    }

    [TestMethod]
    public async Task RunAsync_LevelThree_NoProblemCandidateAndNoProblemRow()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        var b = fx.AddProblem("B");
        fx.AddProblem("Free");
        fx.OnBeat(fx.Story, a);
        fx.OnBeat(a, b);
        fx.Answers["B"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)",
            new BeatInfo("Opening Image", "", ProblemName: "Deeper", ProblemCategory: "Complication"),
            new BeatInfo("Catalyst", "", SceneName: "The call"));

        var result = await fx.RunAsync();

        var visitB = fx.Visits.Single(v => v.Problem.Name == "B");
        Assert.AreEqual(3, visitB.Level);
        Assert.AreEqual(0, visitB.Candidates.Problems.Count);
        Assert.IsFalse(visitB.Facts.ProblemsAllowed);
        Assert.AreEqual("scenes", visitB.Facts.Stubs);
        var rowsB = RowsOf(result, "P003").Where(u => u.Value is BeatRowValue).Select(u => (BeatRowValue)u.Value).ToList();
        Assert.IsFalse(rowsB.Any(r => !string.IsNullOrWhiteSpace(r.Row.ProblemName)), "no Problem row on level 3");
        Assert.AreEqual(1, rowsB.Count, "the Scene stub stays");
    }

    [TestMethod]
    public async Task RunAsync_FillEveryBeatOff_StubRowsRefused()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        fx.Settings.FillEveryBeat = false;
        var free = fx.AddScene("Free", "Mara finds the body.");
        fx.Answers["The murder"] = v => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Opening Image", "", AssignedElement: free.Uuid),
            new BeatInfo("Catalyst", "", SceneName: "The call"),
            new BeatInfo("Debate", "", ProblemName: "Rival", ProblemCategory: "Complication"));

        var result = await fx.RunAsync();

        Assert.AreEqual("none", fx.Visits[0].Facts.Stubs);
        var rows = RowsOf(result, "P001").Where(u => u.Value is BeatRowValue).Select(u => (BeatRowValue)u.Value).ToList();
        Assert.AreEqual(1, rows.Count, "only the bind of an existing Scene");
        Assert.AreEqual(free.Uuid, rows[0].BindGuid);
    }

    [TestMethod]
    public async Task RunAsync_CreateProblemsOff_ProblemStubRowsRefused()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        fx.Settings.CreateProblems = false;
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Catalyst", "", SceneName: "The call"),
            new BeatInfo("Debate", "", ProblemName: "Rival", ProblemCategory: "Complication"));

        var result = await fx.RunAsync();

        Assert.AreEqual("scenes", fx.Visits[0].Facts.Stubs);
        var rows = RowsOf(result, "P001").Where(u => u.Value is BeatRowValue).Select(u => (BeatRowValue)u.Value).ToList();
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual("The call", rows[0].Row.SceneName);
        Assert.AreEqual(1, fx.Visits.Count, "no stub Problem to visit");
    }

    [TestMethod]
    public async Task RunAsync_ProposedStub_VisitedInSameRun()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Debate", "", ProblemName: "Rival", ProblemDescription: "A rival wants the case.", ProblemCategory: "Complication"));

        await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "Rival" }, fx.VisitedNames());
        var stub = fx.Visits[1].Problem;
        Assert.AreEqual(2, fx.Visits[1].Level);
        Assert.AreEqual("Complication", stub.ProblemCategory);
        Assert.AreEqual("A rival wants the case.", stub.Description);
        Assert.AreEqual(fx.Hero.Uuid, stub.Protagonist);
        Assert.AreEqual(fx.Villain.Uuid, stub.Antagonist);
        Assert.IsFalse(fx.Api.CurrentModel.StoryElements.Any(e => e.Uuid == stub.Uuid), "the stub is not in the outline");
        CollectionAssert.AreEqual(new[] { "Save The Cat" }, fx.Visits[1].Facts.SheetsAbove.Select(s => s.Name).ToList());
    }

    [TestMethod]
    public async Task RunAsync_StubProblem_RowsUseRunKey()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Debate", "", ProblemName: "Rival", ProblemCategory: "Complication"));
        fx.Answers["Rival"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)",
            new BeatInfo("Opening Image", "", SceneName: "The rival's office"));

        var result = await fx.RunAsync();

        var parentRow = RowsOf(result, "P001").Single(u => u.Value is BeatRowValue);
        var runKey = ((BeatRowValue)parentRow.Value).StubRunKey;
        Assert.IsTrue(runKey.HasValue);
        var childRows = RowsOf(result, "P002");
        Assert.IsTrue(childRows.Count > 0);
        foreach (var row in childRows)
        {
            Assert.AreEqual(runKey.Value, row.ElementUuid);
            Assert.IsTrue(row.TreeRule.IsRunKey);
            Assert.AreEqual(runKey.Value, row.TreeRule.ProblemKey);
            Assert.AreEqual(parentRow.Key, row.TreeRule.ParentRowKey);
        }
    }

    [TestMethod]
    public async Task RunAsync_ProposedFreeProblem_VisitedAndNotOfferedAgain()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnBeat(fx.Story, a);
        Assert.IsTrue(fx.Api.CreateBeat(fx.Story.Uuid, "Beat 2", "").IsSuccess);
        var free = fx.AddProblem("Free");
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Opening Image", ""),
            new BeatInfo("Debate", "", AssignedElement: free.Uuid));

        var result = await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "A", "Free" }, fx.VisitedNames(),
            "the proposed Problem is visited at the position of its beat, after the Problem on beat 1");
        var bindRow = RowsOf(result, "P001").Single(u => u.Value is BeatRowValue r && r.BindGuid == free.Uuid);
        var visitFree = fx.Visits.Single(v => v.Problem.Name == "Free");
        Assert.AreEqual(free.Uuid, visitFree.Problem.Uuid);
        Assert.IsFalse(fx.Visits.Single(v => v.Problem.Name == "A").Candidates.Problems.Contains(free.Uuid),
            "a Problem goes on the beats of one Problem only");
        foreach (var row in RowsOf(result, "P003"))
        {
            Assert.IsFalse(row.TreeRule.IsRunKey);
            Assert.AreEqual(bindRow.Key, row.TreeRule.ParentRowKey);
        }
    }

    [TestMethod]
    public async Task RunAsync_ProposedStubAndProblemOnNoBeat_StubIsVisitedFirst()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        fx.OnNoBeat(fx.Story, fx.AddProblem("Waiting"));
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat",
            new BeatInfo("Debate", "", ProblemName: "Rival", ProblemCategory: "Complication"));

        await fx.RunAsync();

        CollectionAssert.AreEqual(new[] { "The murder", "Rival", "Waiting" }, fx.VisitedNames());
    }

    [TestMethod]
    public async Task RunAsync_ExtraScene_RowForFirstProblemOnly()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnBeat(fx.Story, a);
        var x = fx.AddScene("X", "Mara reads the ledger.");
        fx.Answers["The murder"] = _ => BeatTreeFixture.Empty() with { ExtraScenes = new List<ExtraScene> { new(x.Uuid, "It shows the smuggling.") } };
        fx.Answers["A"] = _ => BeatTreeFixture.Empty() with { ExtraScenes = new List<ExtraScene> { new(x.Uuid, "It also fits here.") } };

        var result = await fx.RunAsync();

        var noBeat = result.PendingUpdates.Where(u => u.Value is NoBeatValue).ToList();
        Assert.AreEqual(1, noBeat.Count);
        Assert.AreEqual("P001", noBeat[0].ElementLabel);
        Assert.AreEqual("It shows the smuggling.", ((NoBeatValue)noBeat[0].Value).Reason);
    }

    [TestMethod]
    public async Task RunAsync_ExtraSceneThenBeat_ExtraSceneRowRemoved()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnBeat(fx.Story, a);
        var x = fx.AddScene("X", "Mara reads the ledger.");
        fx.Answers["The murder"] = _ => BeatTreeFixture.Empty() with { ExtraScenes = new List<ExtraScene> { new(x.Uuid, "It shows the smuggling.") } };
        fx.Answers["A"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)", new BeatInfo("Opening Image", "", AssignedElement: x.Uuid));

        var result = await fx.RunAsync();

        Assert.IsFalse(result.PendingUpdates.Any(u => u.Value is NoBeatValue), "the Scene is on a beat, not on no beat");
        Assert.IsTrue(RowsOf(result, "P002").Any(u => u.Value is BeatRowValue r && r.BindGuid == x.Uuid));
    }

    [TestMethod]
    public async Task RunAsync_TwoProblems_KeysDoNotCollide()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnNoBeat(fx.Story, a);
        fx.Answers["The murder"] = _ => BeatTreeFixture.Sheet("Save The Cat", new BeatInfo("Opening Image", "", SceneName: "Dawn"));
        fx.Answers["A"] = _ => BeatTreeFixture.Sheet("Save The Cat (Mini)", new BeatInfo("Opening Image", "", SceneName: "Dusk"));

        var result = await fx.RunAsync();

        var keys = result.PendingUpdates.Select(u => u.Key).ToList();
        Assert.AreEqual(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        CollectionAssert.Contains(keys, "P001.StructureBeats[00]");
        CollectionAssert.Contains(keys, "P001.StructureTitle");
        CollectionAssert.Contains(keys, "P002.StructureTitle");
        var sorted = keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        var lastP001 = sorted.FindLastIndex(k => k.StartsWith("P001."));
        var firstP002 = sorted.FindIndex(k => k.StartsWith("P002."));
        Assert.IsTrue(lastP001 < firstP002, "the rows of each Problem are together");
        Assert.AreEqual("The murder: Beat 1: Opening Image",
            result.PendingUpdates.Single(u => u.Key == "P001.StructureBeats[00]").DisplayNameOverride);
        Assert.AreEqual("A: Beat sheet", result.PendingUpdates.Single(u => u.Key == "P002.StructureTitle").DisplayNameOverride);
    }

    [TestMethod]
    public async Task RunAsync_Costs_AreAdded()
    {
        var fx = await BeatTreeFixture.CreateAsync();
        var a = fx.AddProblem("A");
        fx.OnBeat(fx.Story, a);
        fx.Answers["The murder"] = _ => BeatTreeFixture.Empty() with { Cost = new ProxyCostInfo("ProblemBeats", "m", 10, 5, 100) };
        fx.Answers["A"] = _ => BeatTreeFixture.Empty() with { Cost = new ProxyCostInfo("ProblemBeats", "m", 20, 7, 250) };

        var result = await fx.RunAsync();

        Assert.IsNotNull(result.Cost);
        Assert.AreEqual(350, result.Cost.CostMicrodollars);
        Assert.AreEqual(30, result.Cost.InputTokens);
        Assert.AreEqual(12, result.Cost.OutputTokens);
    }
}
