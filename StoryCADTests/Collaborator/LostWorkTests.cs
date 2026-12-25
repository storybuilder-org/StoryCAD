using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Collaborator.ViewModels;
using StoryCADLib.Models;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Collaborator.Contracts;
using StoryCADLib.Services.Outline;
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
///     Collaborator #267 section 6: a pick, a held replacement and an accepted Premise must not be
///     lost, and the log names each property that an accept changed. Real service, real view models
///     and a real outline; each test hands the session a known result, so there is no Worker call.
/// </summary>
[TestClass]
public class LostWorkTests
{
    private const string WriterText = "Writer text";
    private const string ModelText = "Model text";

    private StoryCADApi _api;
    private OverviewModel _overview;
    private ProblemModel _problem;
    private WorkflowSession _session;
    private WorkflowSessionService _service;
    private WorkflowViewModel _viewModel;
    private readonly TestLogService _log = new();
    private readonly List<string> _asked = new();
    private bool _answer = true;

    [TestInitialize]
    public async Task Setup()
    {
        _api = new StoryCADApi(
            Ioc.Default.GetRequiredService<OutlineService>(),
            Ioc.Default.GetRequiredService<ListData>(),
            Ioc.Default.GetRequiredService<ControlData>(),
            Ioc.Default.GetRequiredService<ToolsData>());
        Assert.IsTrue((await _api.CreateEmptyOutline("Lost Work", "Author", "0")).IsSuccess);
        var model = _api.CurrentModel;
        Ioc.Default.GetRequiredService<AppState>().CurrentDocument = new StoryDocument(model);
        _overview = model.StoryElements.OfType<OverviewModel>().First();
        _problem = new ProblemModel("The License", model, _overview.Node);
    }

    [TestCleanup]
    public void Cleanup()
    {
        var state = Ioc.Default.GetRequiredService<AppState>();
        state.CurrentSaveable = null;
        state.CurrentDocument = new StoryDocument(new StoryModel());
    }

    private void Propose(params (StoryElement Element, string Label, string Property)[] rows)
    {
        if (_session == null)
        {
            var workflow = new Workflow("SessionTest", "Session Test", "test", StoryItemType.StoryOverview);
            _session = new WorkflowSession(workflow, _api.CurrentModel);
            _service = new WorkflowSessionService(_api, null, CollaboratorSettings.Default, null, _log);
        }
        var result = WorkflowResult.Succeeded();
        foreach (var (element, label, property) in rows)
            result.PendingUpdates.Add(new PendingUpdate(label, element.Uuid, new PropertySpec(property), ModelText));
        _service.SetResult(_session, result);
        _viewModel = new WorkflowViewModel();
        WorkflowViewModelWiring.Wire(_viewModel, null, _service, _session, protect =>
        {
            _asked.Add(string.Join(",", protect.Select(u => u.Key).Order()));
            return Task.FromResult(_answer);
        });
        WorkflowViewModelWiring.Show(_viewModel, null, _session);
    }

    private static async Task Finish(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
            await Task.Delay(20);
        Assert.IsTrue(done(), "the command did not finish");
    }

    #region A pick

    [TestMethod]
    public async Task ResolveInputsAsync_ProtagonistPickedWhileTheProblemIsOpen_FormKeepsThePick()
    {
        var ruth = new CharacterModel("Ruth", _api.CurrentModel, _overview.Node);
        var anna = new CharacterModel("Anna", _api.CurrentModel, _overview.Node);
        var form = Ioc.Default.GetRequiredService<ProblemViewModel>();
        form.Activate(_problem);
        Ioc.Default.GetRequiredService<AppState>().CurrentSaveable = form;
        var session = new WorkflowSession(WorkflowRegistry.Get("ProblemBuilder"), _api.CurrentModel);
        var service = new WorkflowSessionService(_api, null, CollaboratorSettings.Default);

        await Resolve(service, session, prompt => Task.FromResult<Guid?>(prompt.Requirement.ElementLabel switch
        {
            "Problem" => _problem.Uuid,
            "Protagonist" => ruth.Uuid,
            "Antagonist" => anna.Uuid,
            _ => _overview.Uuid
        }));
        Assert.AreEqual(ruth.Uuid, _problem.Protagonist, "the pick is in the outline");

        form.SaveModel();

        Assert.AreEqual(ruth.Uuid, _problem.Protagonist);
        Assert.AreEqual(anna.Uuid, _problem.Antagonist);
    }

    private static Task Resolve(WorkflowSessionService service, WorkflowSession session, Func<InputPrompt, Task<Guid?>> pick) =>
        WorkflowViewModelWiring.ResolveInputsAsync(service, session, pick);

    #endregion

    #region A held replacement

    [TestMethod]
    public async Task AcceptAllCommand_ReplacementHeld_IsNamedInTheQuestionAndWritten()
    {
        _overview.Concept = WriterText;
        _overview.Notes = WriterText;
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _viewModel.AcceptItemAsync("Overview.Concept");

        _viewModel.AcceptAllCommand.Execute(null);
        await Finish(() => _overview.Notes == ModelText);

        Assert.AreEqual(ModelText, _overview.Concept);
        CollectionAssert.AreEqual(new[] { "Overview.Concept,Overview.Notes" }, _asked);
    }

    [TestMethod]
    public async Task AcceptAllCommand_ReplacementHeldAndWriterSaysNo_StaysOpen()
    {
        _answer = false;
        _overview.Concept = WriterText;
        _overview.Notes = WriterText;
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _viewModel.AcceptItemAsync("Overview.Concept");

        _viewModel.AcceptAllCommand.Execute(null);
        await Finish(() => _asked.Count == 1);
        await Task.Delay(50);

        Assert.AreEqual(WriterText, _overview.Concept);
        Assert.AreEqual(ProposalSessionStatus.Open, _session.Proposals.Get("Overview.Concept").Status);
        Assert.AreEqual(2, _session.Result.PendingUpdates.Count);
    }

    [TestMethod]
    public async Task AcceptAllAsync_ReplacementHeld_WritesIt()
    {
        _overview.Concept = WriterText;
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _service.AcceptAsync(_session, "Overview.Concept");

        await _service.AcceptAllAsync(_session, overwrite: true);

        Assert.AreEqual(ModelText, _overview.Concept);
    }

    [TestMethod]
    public async Task TryAgainAsync_RunFails_HeldReplacementIsOpenAgain()
    {
        _overview.Concept = WriterText;
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _service.AcceptAsync(_session, "Overview.Concept");

        // The session holds no input element, so the run stops before any Worker call.
        await _service.TryAgainAsync(_session);

        Assert.AreEqual(ProposalSessionStatus.Open, _session.Proposals.Get("Overview.Concept").Status);
        Assert.IsTrue(_session.Result.PendingUpdates.Any(u => u.Key == "Overview.Concept"));
    }

    [TestMethod]
    public async Task AcceptAllAsync_HeldReplacementRevisedInTheChat_WritesTheNewerText()
    {
        _overview.Concept = WriterText;
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _service.AcceptAsync(_session, "Overview.Concept");
        Assert.IsTrue(_session.Proposals.TryApplyPatch("Overview.Concept", "Newer text", out _));
        _session.Result.PendingUpdates.Add(_session.Proposals.Get("Overview.Concept").Update);

        await _service.AcceptAllAsync(_session, overwrite: true);

        Assert.AreEqual("Newer text", _overview.Concept);
    }

    #endregion

    #region The Premise

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AcceptAllAsync_PremiseDiffersOnTheOtherElement_BothGetItAndTheFormKeepsIt(bool onOverview)
    {
        _overview.StoryProblem = _problem.Uuid;
        _overview.Premise = _problem.Premise = WriterText;
        Propose(onOverview ? (_overview, "Overview", "Premise") : (_problem, "Problem", "Premise"));
        await _service.AcceptAllAsync(_session, overwrite: true);

        var form = Ioc.Default.GetRequiredService<OverviewViewModel>();
        form.Activate(_overview);
        form.SaveModel();

        Assert.AreEqual(ModelText, _overview.Premise);
        Assert.AreEqual(ModelText, _problem.Premise);
        Assert.AreEqual(1, CollaboratorText.CollaboratorValues(_overview).Count);
        Assert.AreEqual(1, CollaboratorText.CollaboratorValues(_problem).Count);
    }

    [TestMethod]
    public void SetResult_WritersPremiseIsOnTheStoryProblemOnly_IsProtect()
    {
        _overview.StoryProblem = _problem.Uuid;
        _problem.Premise = WriterText;

        Propose((_overview, "Overview", "Premise"));

        Assert.AreEqual(UpdateKind.Protect, _session.Result.PendingUpdates.Single().Kind);
    }

    [TestMethod]
    public async Task AcceptAllAsync_NoStoryProblem_WritesOnlyTheOverview()
    {
        Propose((_overview, "Overview", "Premise"));
        await _service.AcceptAllAsync(_session, overwrite: false);

        Assert.AreEqual(ModelText, _overview.Premise);
        Assert.IsTrue(string.IsNullOrEmpty(_problem.Premise));
    }

    [TestMethod]
    public async Task SaveModel_WriterChangesThePremiseAndPutsItBack_NeitherPlaceHasARecord()
    {
        _overview.StoryProblem = _problem.Uuid;
        Propose((_overview, "Overview", "Premise"));
        await _service.AcceptAllAsync(_session, overwrite: false);
        var form = Ioc.Default.GetRequiredService<OverviewViewModel>();
        form.Activate(_overview);

        form.Premise = WriterText;
        form.SaveModel();
        form.Premise = ModelText;
        form.SaveModel();

        Assert.AreEqual(ModelText, _problem.Premise);
        Assert.AreEqual(0, CollaboratorText.CollaboratorValues(_overview).Count);
        Assert.AreEqual(0, CollaboratorText.CollaboratorValues(_problem).Count);
    }

    #endregion

    #region The log

    [TestMethod]
    public async Task AcceptAllAsync_TwoProperties_LogsEachWithTheWorkflowAndNoText()
    {
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _service.AcceptAllAsync(_session, overwrite: false);

        var lines = _log.LogCalls.Select(c => c.message).Where(m => m.StartsWith("Applied update:")).ToList();
        CollectionAssert.AreEqual(new[]
        {
            "Applied update: Overview.Concept, from workflow: Session Test",
            "Applied update: Overview.Notes, from workflow: Session Test"
        }, lines);
        Assert.IsFalse(_log.LogCalls.Any(c => c.message.Contains(ModelText)));
    }

    [TestMethod]
    public async Task AcceptAsync_OneProperty_LogsOneLine()
    {
        Propose((_overview, "Overview", "Concept"), (_overview, "Overview", "Notes"));
        await _service.AcceptAsync(_session, "Overview.Concept");

        Assert.AreEqual(1, _log.LogCalls.Count(c => c.message.StartsWith("Applied update:")));
    }

    #endregion
}
