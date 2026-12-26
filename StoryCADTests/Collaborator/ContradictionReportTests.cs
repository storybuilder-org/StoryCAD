using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Outline;
using StoryCADLib.Services.Collaborator.Contracts;
using StoryCADLib.ViewModels;
using StoryCADLib.ViewModels.Tools;
using StoryCADTests.Services.Backend;
using StoryCollaborator;
using StoryCollaborator.Models;
using StoryCollaborator.Services;
using StoryCollaborator.Workflows;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Collaborator #267 section 4. The samples are written for these tests in the formats that the
///     model used on 2026-12-25.
/// </summary>
[TestClass]
public class ContradictionReportTests
{
    private const string Sketch = "Ruth is 45 and still works the harbor.";

    private StoryModel _model;
    private CharacterModel _ruth;
    private StoryCADApi _api;
    private readonly TestLogService _log = new();

    [TestInitialize]
    public void Setup()
    {
        _model = new StoryModel();
        _ruth = new CharacterModel("Ruth", _model, null) { Age = "62", Description = Sketch };
        _api = new StoryCADApi(
            Ioc.Default.GetRequiredService<OutlineService>(),
            Ioc.Default.GetRequiredService<ListData>(),
            Ioc.Default.GetRequiredService<ControlData>(),
            Ioc.Default.GetRequiredService<ToolsData>()) { CurrentModel = _model };
    }

    private List<Contradiction> Parse(string faults)
    {
        var workflow = new Workflow("Test", "Test Workflow", "test", StoryItemType.Character);
        var runner = new WorkflowRunner(_model, workflow, _api, null, null, _log);
        using var json = JsonDocument.Parse($"{{\"faults\": {faults}}}");
        return runner.ParseContradictions(json.RootElement, _ruth.Uuid);
    }

    private string Report(string faults, params PendingUpdate[] open) =>
        new ContradictionReport(_model, [_ruth], open, new Dictionary<string, string>()).Build(Parse(faults));

    #region Reading

    [TestMethod]
    [DataRow("""["62", "Ruth is 45 and still works the harbor."]""")]
    [DataRow("""{"value": "62", "input": "Ruth is 45 and still works the harbor."}""")]
    [DataRow("""{"property": "Age", "value": "62", "input": "Ruth is 45 and still works the harbor."}""")]
    [DataRow("""{"property_value": "62", "conflicting_input": "Ruth is 45 and still works the harbor."}""")]
    [DataRow("""{"Age": "62", "input": "Ruth is 45 and still works the harbor."}""")]
    [DataRow("""{"one": "62", "two": "Ruth is 45 and still works the harbor."}""")]
    public void Build_EachFormatTheModelUses_NamesBothProperties(string fault)
    {
        var report = Report($"[{fault}]");

        StringAssert.StartsWith(report, ContradictionReport.Opening);
        StringAssert.Contains(report, "**Age of Ruth:** 62\n" + ContradictionReport.NoRecord);
        StringAssert.Contains(report, $"**Character Sketch of Ruth:** {Sketch}\n" + ContradictionReport.NoRecord);
    }

    [TestMethod]
    public void ParseContradictions_OneSideOrFailedStep_IsLoggedAndNotShown()
    {
        Assert.AreEqual(0, Parse("""[["only one"], ["step summary", "timed out"], "text"]""").Count);
        Assert.AreEqual(3, _log.LogCalls.Count);
        Assert.IsFalse(_log.LogCalls.Any(c => c.message.Contains("only one")), "the log holds no story text");
    }

    [TestMethod]
    public void ParseContradictions_NoFaults_IsEmpty()
    {
        Assert.AreEqual(0, Parse("[]").Count);
    }

    #endregion

    #region Finding the property

    [TestMethod]
    public void Build_NameAtTheStartOfTheText_FindsTheProperty()
    {
        StringAssert.Contains(Report("""[["Age: 61", "something the model made up"]]"""), "**Age of Ruth:** Age: 61");
    }

    [TestMethod]
    public void Build_PartOfALongerText_FindsThePropertyOnlyWhenLongEnough()
    {
        StringAssert.Contains(Report("""[["still works the harbor", "x"]]"""), "**Character Sketch of Ruth:**");
        Assert.IsFalse(Report("""[["the harbor", "x"]]""").Contains("**"));
    }

    [TestMethod]
    public void Build_TextNotFound_ShowsTheWordsAndNothingAboutWhoChangedThem()
    {
        Assert.AreEqual($"{ContradictionReport.Opening}\n\nmade up\n\nalso made up", Report("""[["made up", "also made up"]]"""));
    }

    [TestMethod]
    public void Build_TextInTwoProperties_ShowsNoName()
    {
        _ruth.Flaw = "Pride";
        _ruth.BackStory = "Pride";

        Assert.IsFalse(Report("""[["Pride", "x"]]""").Contains("**"));
    }

    [TestMethod]
    public void Build_PremiseInBothPlaces_CountsAsOne()
    {
        var problem = new ProblemModel("The License", _model, null) { Premise = "Ruth loses her license." };
        _ = new OverviewModel("Story", _model, null) { Premise = "Ruth loses her license.", StoryProblem = problem.Uuid };

        StringAssert.Contains(Report("""[["Ruth loses her license.", "x"]]"""), "**Premise of The License:**");
    }

    #endregion

    #region Who changed it

    [TestMethod]
    public void Build_WithARecord_SaysCollaboratorChangedIt()
    {
        CollaboratorText.Record(_ruth, "Age", "Character Builder");

        StringAssert.Contains(Report($$"""[["62", "{{Sketch}}"]]"""), "62\n" + ContradictionReport.ChangedLast);
    }

    [TestMethod]
    public void Build_TraitsWithTwoOwners_NamesCollaboratorsOnes()
    {
        _ruth.TraitList.AddRange(["Cautious", "Loyal", "Patient"]);
        CollaboratorText.Record(_ruth, "TraitList", "Character Builder", [0, 2]);

        var report = Report("""[{"value": ["Cautious", "Loyal", "Patient"], "input": "x"}]""");

        StringAssert.Contains(report, "**Traits of Ruth:** Cautious, Loyal, Patient\n" +
            "Collaborator changed \"Cautious\" and \"Patient\" last. It has no record of changing \"Loyal\".");
    }

    #endregion

    #region Showing

    [TestMethod]
    public void Build_ReportedFromEachSide_IsShownOnce()
    {
        var report = Report($$"""[["62", "{{Sketch}}"], ["{{Sketch}}", "Age: 62"]]""");

        Assert.AreEqual(1, report.Split(ContradictionReport.Opening).Length - 1);
    }

    [TestMethod]
    public void Build_TwoAboutTheSameProperty_AreBothShown()
    {
        _ruth.Flaw = "She trusts nobody younger.";

        var report = Report($$"""[["62", "{{Sketch}}"], ["62", "She trusts nobody younger."]]""");

        Assert.AreEqual(2, report.Split(ContradictionReport.Opening).Length - 1);
    }

    [TestMethod]
    public void Build_LongText_IsCut()
    {
        var report = Report($$"""[["{{new string('a', 300)}}", "x"]]""");

        StringAssert.Contains(report, new string('a', 200) + "...");
        Assert.IsFalse(report.Contains(new string('a', 201)));
    }

    [TestMethod]
    public void Build_TextInAnOpenSuggestion_SaysSo()
    {
        var open = new PendingUpdate("Character", _ruth.Uuid, new PropertySpec("Flaw"), "She cannot swim.");

        StringAssert.Contains(Report("""[["She cannot swim.", "x"]]""", open),
            "**Flaw of Ruth:** She cannot swim.\n" + ContradictionReport.NotAccepted);
    }

    [TestMethod]
    public void Build_ProtagonistWithNoProblem_HasItsOwnMessage()
    {
        _ruth.StoryRole = "Protagonist";

        Assert.AreEqual("Ruth is marked as Protagonist, but no Problem names this character.",
            Report("""[["Protagonist", []]]"""));
    }

    [TestMethod]
    public void SetResult_SuggestionsAndAContradiction_TheContradictionIsLast()
    {
        var workflow = new Workflow("Test", "Test Workflow", "test", StoryItemType.Character);
        var session = new WorkflowSession(workflow, _model);
        var result = WorkflowResult.Succeeded();
        result.PendingUpdates.Add(new PendingUpdate("Character", _ruth.Uuid, new PropertySpec("Flaw"), "Pride"));
        result.Contradictions.AddRange(Parse($$"""[["62", "{{Sketch}}"]]"""));

        new WorkflowSessionService(_api, null, CollaboratorSettings.Default).SetResult(session, result);

        StringAssert.StartsWith(session.Messages.Last().Text, ContradictionReport.Opening);
    }

    [TestMethod]
    public async Task RunAsync_BeatTreeVisitReportsAContradiction_TheResultHasIt()
    {
        var tree = await BeatTreeFixture.CreateAsync();
        var contradiction = new Contradiction(
            new ContradictionSide(null, ["a"]), new ContradictionSide(null, ["b"]), tree.Story.Uuid);
        tree.Answers[tree.Story.Name] = _ => BeatTreeFixture.Empty() with { Contradictions = [contradiction] };

        var result = await tree.RunAsync();

        CollectionAssert.Contains(result.Contradictions, contradiction);
    }

    #endregion

    #region Labels

    [TestMethod]
    public void Has_EveryPropertyAWorkflowWrites_HasALabel()
    {
        var missing = WorkflowRegistry.All
            .SelectMany(w => w.GetIO().Outputs)
            .SelectMany(o => o.PropertiesToUpdate.Select(p => (o.ElementType, p.Property)))
            .Concat(new[] { "Ontology", "WorldRelation", "RuleTransparency", "ScaleOfDifference", "AgencySource", "ToneLogic" }
                .Select(p => (StoryItemType.StoryWorld, p)))
            .Where(p => !FieldLabels.Has(p.Item1, p.Item2)).Distinct().ToList();

        Assert.AreEqual(0, missing.Count, string.Join(", ", missing));
    }

    #endregion
}
