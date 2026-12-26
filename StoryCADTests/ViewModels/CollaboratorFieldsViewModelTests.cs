using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Services;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Messages;
using StoryCADLib.ViewModels;

#nullable disable

namespace StoryCADTests.ViewModels;

/// <summary>Collaborator #267 section 3: the line above the form.</summary>
[TestClass]
public class CollaboratorFieldsViewModelTests
{
    private const string Workflow = "Character Builder";

    private StoryModel _model;
    private CharacterModel _ruth;
    private CollaboratorFieldsViewModel _line;

    [TestInitialize]
    public void Setup()
    {
        _model = new StoryModel();
        Ioc.Default.GetRequiredService<AppState>().CurrentDocument = new StoryDocument(_model);
        _ruth = new CharacterModel("Ruth", _model, null) { Flaw = "Pride", Description = "A pilot" };
        _line = new CollaboratorFieldsViewModel(Ioc.Default.GetRequiredService<AppState>());
    }

    [TestCleanup]
    public void Cleanup()
    {
        WeakReferenceMessenger.Default.UnregisterAll(_line);
        var state = Ioc.Default.GetRequiredService<AppState>();
        state.CurrentSaveable = null;
        state.CurrentDocument = new StoryDocument(new StoryModel());
    }

    [TestMethod]
    public void Show_NothingFromCollaborator_IsHidden()
    {
        _line.Show(_ruth);
        Assert.AreEqual(Visibility.Collapsed, _line.Visibility);

        _line.Show(null);
        Assert.AreEqual(Visibility.Collapsed, _line.Visibility);
    }

    [TestMethod]
    public void Show_TwoFields_NamesThemAsTheFormDoes()
    {
        CollaboratorText.Record(_ruth, "Description", Workflow);
        CollaboratorText.Record(_ruth, "Flaw", Workflow);

        _line.Show(_ruth);

        Assert.AreEqual(Visibility.Visible, _line.Visibility);
        Assert.AreEqual("Collaborator was the last to change 2 things here", _line.Header);
        var date = DateTime.Now.ToString("MMMM d, yyyy");
        CollectionAssert.AreEqual(new[] { $"Character Sketch ({Workflow}, {date})", $"Flaw ({Workflow}, {date})" }, _line.Fields);
    }

    [TestMethod]
    public void Show_OneRelationshipOfTwo_IsNamedByItsPartner()
    {
        var anna = new CharacterModel("Anna", _model, null);
        var miguel = new CharacterModel("Miguel", _model, null);
        _ruth.RelationshipList.Add(new RelationshipModel(anna.Uuid, "Sister"));
        _ruth.RelationshipList.Add(new RelationshipModel(miguel.Uuid, "Rival"));
        CollaboratorText.Record(_ruth, "RelationshipList", Workflow, [1]);

        _line.Show(_ruth);

        StringAssert.StartsWith(_line.Fields.Single(), "Relationships: Miguel (");
        Assert.AreEqual("Collaborator was the last to change 1 thing here", _line.Header);
    }

    [TestMethod]
    public void Refresh_WriterChangedTheFieldOnTheForm_ItLeavesTheList()
    {
        CollaboratorText.Record(_ruth, "Flaw", Workflow);
        var form = Ioc.Default.GetRequiredService<CharacterViewModel>();
        form.Activate(_ruth);
        Ioc.Default.GetRequiredService<AppState>().CurrentSaveable = form;
        _line.Show(_ruth);

        Ioc.Default.GetRequiredService<EditFlushService>().FlushCurrentEdits();
        _line.Refresh();
        Assert.AreEqual(1, _line.Fields.Count, "saving an unchanged form changes nothing");

        form.Flaw = "Greed";
        Ioc.Default.GetRequiredService<EditFlushService>().FlushCurrentEdits();
        _line.Refresh();

        Assert.AreEqual(Visibility.Collapsed, _line.Visibility);
        Assert.IsNull(_ruth.CollaboratorRecords);
    }

    [TestMethod]
    public void CollaboratorFieldsChangedMessage_AfterAnAccept_ShowsTheNewField()
    {
        _line.Show(_ruth);
        CollaboratorText.Record(_ruth, "Flaw", Workflow);

        WeakReferenceMessenger.Default.Send(new CollaboratorFieldsChangedMessage());

        Assert.AreEqual(1, _line.Fields.Count);
    }
}
