using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Models.StoryWorld;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Outline;
using StoryCADLib.ViewModels;
using StoryCADLib.ViewModels.Tools;
using StoryCollaborator;
using StoryCollaborator.Models;
using StoryCollaborator.Workflows;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Collaborator #267: an accepted value is recorded as Collaborator's, item by item for a
///     property that holds items. Real StoryCADApi and a real outline.
/// </summary>
[TestClass]
public class CollaboratorRecordTests
{
    private static (StoryCADApi Api, StoryModel Model, WorkflowRunner Runner) Arrange(string label = "Test")
    {
        var model = new StoryModel();
        var api = new StoryCADApi(
            Ioc.Default.GetRequiredService<OutlineService>(),
            Ioc.Default.GetRequiredService<ListData>(),
            Ioc.Default.GetRequiredService<ControlData>(),
            Ioc.Default.GetRequiredService<ToolsData>()) { CurrentModel = model };
        var workflow = new Workflow(label, "Test Workflow", "test", StoryItemType.Character)
        {
            CreatesScenesForBeats = true,
            CreatesProblemsForBeats = true
        };
        return (api, model, new WorkflowRunner(model, workflow, api));
    }

    private static void Accept(WorkflowRunner runner, StoryElement element, PropertySpec spec, object value)
    {
        var result = WorkflowResult.Succeeded();
        result.PendingUpdates.Add(new PendingUpdate("Element", element.Uuid, spec, value));
        runner.ApplyUpdates(result, new Dictionary<string, StoryElement>());
    }

    private static List<string> Recorded(StoryElement element) =>
        CollaboratorText.CollaboratorValues(element).Select(v => v.Property).ToList();

    private static List<object> Items(StoryElement element, string property) =>
        CollaboratorText.CollaboratorValues(element).Where(v => v.Property == property).Select(v => v.Item).ToList();

    [TestMethod]
    public void ApplyUpdates_Scalar_IsRecordedWithTheWorkflow()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);

        Accept(runner, ruth, new PropertySpec("Flaw"), "Pride");

        var value = CollaboratorText.CollaboratorValues(ruth).Single();
        Assert.AreEqual("Flaw", value.Property);
        Assert.AreEqual("Test Workflow", value.Record.Workflow);
        Assert.IsTrue(runner.LastApplyChanged);
    }

    [TestMethod]
    public void ApplyUpdates_WorldType_RecordsTheSixSettings()
    {
        var (_, model, runner) = Arrange();
        var world = new StoryWorldModel("World", model, null);

        Accept(runner, world, new PropertySpec("WorldType"), "Consensus Reality");

        CollectionAssert.IsSubsetOf(
            new[] { "WorldType", "Ontology", "WorldRelation", "RuleTransparency", "ScaleOfDifference", "AgencySource", "ToneLogic" },
            Recorded(world));
    }

    [TestMethod]
    public void ApplyUpdates_TraitsWithOneOfTheWriters_RecordsOnlyTheNewTrait()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);
        ruth.TraitList.Add("Loyal");

        Accept(runner, ruth, new PropertySpec("TraitList", WriteVia.SimpleList), new List<string> { "Loyal", "Blunt" });

        CollectionAssert.AreEqual(new object[] { "Blunt" }, Items(ruth, "TraitList"));
    }

    [TestMethod]
    public void ApplyUpdates_RelationshipAddedToTheWriters_RecordsOnlyTheNewOne()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);
        var anna = new CharacterModel("Anna", model, null);
        var miguel = new CharacterModel("Miguel", model, null);
        ruth.RelationshipList.Add(new RelationshipModel(anna.Uuid, "Sister"));

        Accept(runner, ruth, new PropertySpec("RelationshipList", WriteVia.Relationships),
            new List<RelationshipInfo> { new(miguel.Uuid, "Rival", InverseRelationType: "Rival") });

        Assert.AreEqual(miguel.Uuid, ((RelationshipModel)Items(ruth, "RelationshipList").Single()).PartnerUuid);
        Assert.AreEqual(1, Items(miguel, "RelationshipList").Count, "the partner's side");
    }

    [TestMethod]
    public void ApplyUpdates_RelationshipThatExists_ChangesNothing()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);
        var anna = new CharacterModel("Anna", model, null);
        ruth.RelationshipList.Add(new RelationshipModel(anna.Uuid, "Sister"));

        Accept(runner, ruth, new PropertySpec("RelationshipList", WriteVia.Relationships),
            new List<RelationshipInfo> { new(anna.Uuid, "Rival") });

        Assert.IsFalse(runner.LastApplyChanged);
        Assert.AreEqual(0, Recorded(ruth).Count);
    }

    [TestMethod]
    public void ApplyUpdates_CastMemberAddedToTheWriters_RecordsOnlyTheNewOne()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);
        var anna = new CharacterModel("Anna", model, null);
        var scene = new SceneModel("Scene", model, null);
        scene.CastMembers.Add(ruth.Uuid);

        Accept(runner, scene, new PropertySpec("CastMembers", WriteVia.CastMembers), new List<Guid> { anna.Uuid });

        CollectionAssert.AreEqual(new object[] { anna.Uuid }, Items(scene, "CastMembers"));
    }

    [TestMethod]
    public void ApplyUpdates_CultureCollaboratorAddsTo_IsCollaboratorsUntilTheWriterChangesIt()
    {
        var (_, model, runner) = Arrange();
        var world = new StoryWorldModel("World", model, null);
        world.Cultures.Add(new CultureEntry { Name = "Harbor folk", Values = "Thrift" });
        world.Cultures.Add(new CultureEntry { Name = "Hill folk", Values = "Pride" });
        var proposed = new List<JsonElement>
        {
            JsonSerializer.SerializeToElement(new { Name = "Harbor folk", Customs = "Blessing the boats" }),
            JsonSerializer.SerializeToElement(new { Name = "Hill folk" })
        };

        Accept(runner, world, new PropertySpec("Cultures", WriteVia.TypedList, ListEntryType: typeof(CultureEntry)), proposed);
        Assert.AreEqual("Harbor folk", ((CultureEntry)Items(world, "Cultures").Single()).Name);

        world.Cultures.First(c => c.Name == "Harbor folk").Values = "Thrift and luck";
        CollaboratorText.RemoveStale(world);
        Assert.AreEqual(0, Items(world, "Cultures").Count);
    }

    [TestMethod]
    public void ApplyBeatRow_BeatWithTheWritersDescription_IsCollaborators()
    {
        var (_, model, runner) = Arrange();
        var problem = new ProblemModel("Problem", model, null);
        var scene = new SceneModel("Scene", model, null);
        problem.StructureBeats.Add(new StructureBeat("Hook", "The writer's words"));
        problem.StructureBeats.Add(new StructureBeat("End", "The writer's words"));
        var sheet = new List<BeatInfo> { new("Hook", "", AssignedElement: scene.Uuid), new("End", "") };

        Assert.IsTrue(runner.ApplyBeatRow(problem.Uuid, new BeatRowValue(0, "Hook", sheet[0], sheet, scene.Uuid, null, null), WorkflowResult.Succeeded()));

        Assert.AreEqual("Hook", ((StructureBeat)Items(problem, "StructureBeats").Single()).Title);
    }

    [TestMethod]
    public void ApplyBeatRow_NewScene_ItsFilledPropertiesAreRecorded()
    {
        var (_, model, runner) = Arrange();
        var overview = new OverviewModel("Story", model, null);
        model.ExplorerView.Add(overview.Node);
        var problem = new ProblemModel("Problem", model, overview.Node);
        problem.StructureBeats.Add(new StructureBeat("Hook", ""));
        var sheet = new List<BeatInfo> { new("Hook", "", SceneName: "Diesel at dawn") { SceneDescription = "He shares his fuel." } };

        Assert.IsTrue(runner.ApplyBeatRow(problem.Uuid, new BeatRowValue(0, "Hook", sheet[0], sheet, null, null, null), WorkflowResult.Succeeded()));

        var scene = model.StoryElements.OfType<SceneModel>().Single();
        CollectionAssert.AreEquivalent(new[] { "Name", "Description" }, Recorded(scene));
    }

    [TestMethod]
    public void SerializeElementOutbound_ElementWithRecords_LeavesThemOut()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);
        Accept(runner, ruth, new PropertySpec("Flaw"), "Pride");

        Assert.IsFalse(runner.SerializeElementOutbound(ruth).ContainsKey("CollaboratorRecords"));
    }

    [TestMethod]
    public void ClassifyScalarUpdates_ValueRecordedInAnEarlierSession_IsProtect()
    {
        var (_, model, runner) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null);
        Accept(runner, ruth, new PropertySpec("Flaw"), "Pride");
        var next = WorkflowResult.Succeeded();
        next.PendingUpdates.Add(new PendingUpdate("Character", ruth.Uuid, new PropertySpec("Flaw"), "Greed"));

        runner.ClassifyScalarUpdates(next, new Dictionary<string, string>(), "CharacterBuilder");

        Assert.AreEqual(UpdateKind.Protect, next.PendingUpdates.Single().Kind);
    }

    [TestMethod]
    public void RecordCollaboratorValue_KnownProperty_Succeeds_UnknownFails()
    {
        var (api, model, _) = Arrange();
        var ruth = new CharacterModel("Ruth", model, null) { Flaw = "Pride" };
        ruth.TraitList.Add("Loyal");

        Assert.IsTrue(api.RecordCollaboratorValue(ruth.Uuid, "Flaw", "Test").IsSuccess);
        Assert.IsTrue(api.RecordCollaboratorValue(ruth.Uuid, "TraitList", "Test", [0]).IsSuccess);
        Assert.IsFalse(api.RecordCollaboratorValue(ruth.Uuid, "TraitList", "Test", [1]).IsSuccess);
        Assert.IsFalse(api.RecordCollaboratorValue(ruth.Uuid, "NoSuchProperty", "Test").IsSuccess);
        Assert.IsFalse(api.RecordCollaboratorValue(Guid.NewGuid(), "Flaw", "Test").IsSuccess);
    }
}
