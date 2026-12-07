using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Models.StoryWorld;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Outline;
using StoryCADLib.ViewModels;
using StoryCADLib.ViewModels.Tools;
using StoryCollaborator;
using StoryCollaborator.Workflows;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Issue #260 StoryCAD proposal: the "input" request field, one JSON object built for a
///     migrated workflow. FlawBackstory and CharacterBuilder share the character,
///     relatedProblems, lists, storyContext shape (see
///     devdocs/issue_260_json_input_storycad_proposal.md section 2a). SettingBuilder has its
///     own setting, relatedScenes, lists, storyContext shape.
/// </summary>
[TestClass]
public class WorkflowInputBuilderTests
{
    private static StoryCADApi CreateApi() => new(
        Ioc.Default.GetRequiredService<OutlineService>(),
        Ioc.Default.GetRequiredService<ListData>(),
        Ioc.Default.GetRequiredService<ControlData>(),
        Ioc.Default.GetRequiredService<ToolsData>());

    private static async Task<StoryCADApi> NewOutline()
    {
        var api = CreateApi();
        var create = await api.CreateEmptyOutline("Input Test", "Author", "0");
        Assert.IsTrue(create.IsSuccess, create.ErrorMessage);
        return api;
    }

    private static OverviewModel Overview(StoryCADApi api) =>
        api.CurrentModel.StoryElements.OfType<OverviewModel>().First();

    private static CharacterModel AddCharacter(StoryCADApi api, string name)
    {
        var add = api.AddElement(StoryItemType.Character, Overview(api).Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        return (CharacterModel)api.GetStoryElement(add.Payload).Payload;
    }

    private static ProblemModel AddProblem(StoryCADApi api, string name)
    {
        var add = api.AddElement(StoryItemType.Problem, Overview(api).Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        return (ProblemModel)api.GetStoryElement(add.Payload).Payload;
    }

    private static SettingModel AddSetting(StoryCADApi api, string name)
    {
        var add = api.AddElement(StoryItemType.Setting, Overview(api).Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        return (SettingModel)api.GetStoryElement(add.Payload).Payload;
    }

    private static SceneModel AddScene(StoryCADApi api, string name)
    {
        var add = api.AddElement(StoryItemType.Scene, Overview(api).Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        return (SceneModel)api.GetStoryElement(add.Payload).Payload;
    }

    private static StoryWorldModel AddStoryWorld(StoryCADApi api, string name)
    {
        var add = api.AddElement(StoryItemType.StoryWorld, Overview(api).Uuid.ToString(), name);
        Assert.IsTrue(add.IsSuccess, add.ErrorMessage);
        return (StoryWorldModel)api.GetStoryElement(add.Payload).Payload;
    }

    private static WorkflowRunner Runner(StoryCADApi api, string label) =>
        new(api.CurrentModel, WorkflowRegistry.Get(label), api);

    /// <summary>Recursively asserts no string in the JSON tree starts with an RTF header.</summary>
    private static void AssertNoRtf(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var pair in obj)
                    AssertNoRtf(pair.Value);
                break;
            case JsonArray arr:
                foreach (var item in arr)
                    AssertNoRtf(item);
                break;
            case JsonValue val when val.TryGetValue(out string s):
                Assert.IsFalse(s != null && s.StartsWith(@"{\rtf"), $"RTF leaked into the input object: {s}");
                break;
        }
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_CharacterIsProtagonist_ResolvesProtagonistCharacter()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Mira");
        character.Description = "A sketch";
        character.Role = "Detective";
        character.StoryRole = "Protagonist";
        character.Flaw = "Pride";
        character.BackStory = "Grew up poor";

        var problem = AddProblem(api, "The Heist");
        problem.Protagonist = character.Uuid;
        problem.ProtGoal = "Steal the painting";

        var body = Runner(api, "FlawBackstory").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        Assert.IsNotNull(body.Input, "FlawBackstory declares a JsonInput property list; input must be built");

        var characterObj = body.Input["character"].AsObject();
        Assert.AreEqual(character.Uuid.ToString(), characterObj["GUID"].GetValue<string>());
        Assert.AreEqual("Mira", characterObj["Name"].GetValue<string>());
        CollectionAssert.AreEquivalent(
            new[] { "GUID", "Name", "Description", "Role", "StoryRole", "Flaw", "BackStory" },
            characterObj.Select(p => p.Key).ToList());

        var related = body.Input["relatedProblems"].AsArray();
        Assert.AreEqual(1, related.Count);
        var problemObj = related[0].AsObject();
        Assert.AreEqual(problem.Uuid.ToString(), problemObj["GUID"].GetValue<string>());

        var protagonistCharacter = problemObj["protagonistCharacter"].AsObject();
        Assert.AreEqual(character.Uuid.ToString(), protagonistCharacter["GUID"].GetValue<string>());
        Assert.AreEqual("Mira", protagonistCharacter["Name"].GetValue<string>());
        Assert.AreEqual(2, protagonistCharacter.Count, "a resolved character carries GUID and Name only");

        CollectionAssert.AreEquivalent(
            new[]
            {
                "GUID", "Name", "ProblemCategory", "ProblemType", "ConflictType",
                "Protagonist", "ProtGoal", "ProtMotive", "ProtConflict",
                "Antagonist", "AntagGoal", "AntagMotive", "AntagConflict",
                "Premise", "Outcome", "Theme", "Notes",
                "protagonistCharacter", "antagonistCharacter"
            },
            problemObj.Select(p => p.Key).ToList(),
            "no property outside the registry lists may appear");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_PersonVsSelfProblem_ResolvesBothSeatsToSameCharacter()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Solo");
        var problem = AddProblem(api, "Inner Struggle");
        problem.Protagonist = character.Uuid;
        problem.Antagonist = character.Uuid;
        problem.ConflictType = "Person vs. Self";

        var body = Runner(api, "FlawBackstory").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        var problemObj = body.Input["relatedProblems"].AsArray()[0].AsObject();
        var prot = problemObj["protagonistCharacter"].AsObject();
        var antag = problemObj["antagonistCharacter"].AsObject();

        Assert.AreEqual(character.Uuid.ToString(), prot["GUID"].GetValue<string>());
        Assert.AreEqual(character.Uuid.ToString(), antag["GUID"].GetValue<string>());
        Assert.AreEqual("Solo", prot["Name"].GetValue<string>());
        Assert.AreEqual("Solo", antag["Name"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_NoAntagonist_SetsAntagonistCharacterNull()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Lone");
        var problem = AddProblem(api, "Solo Problem");
        problem.Protagonist = character.Uuid;
        // Antagonist left at Guid.Empty -- never set.

        var body = Runner(api, "FlawBackstory").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        var problemObj = body.Input["relatedProblems"].AsArray()[0].AsObject();
        Assert.IsTrue(problemObj.ContainsKey("antagonistCharacter"), "the key must be present");
        Assert.IsNull(problemObj["antagonistCharacter"], "an unresolved reference is JSON null, never an absent key");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_RtfInNestedStrings_StripsRtf()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Ray");
        character.Description = @"{\rtf1\ansi Plain description}";

        var problem = AddProblem(api, "The Case");
        problem.Protagonist = character.Uuid;
        problem.ProtGoal = @"{\rtf1\ansi Steal the painting}";

        var body = Runner(api, "FlawBackstory").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        AssertNoRtf(body.Input);
        StringAssert.Contains(body.Input.ToJsonString(), "Plain description");
        StringAssert.Contains(body.Input.ToJsonString(), "Steal the painting");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_FlawBackstory_InputHasFourTopLevelKeys()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Nell");

        var body = Runner(api, "FlawBackstory").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        Assert.IsNotNull(body.Input);
        using var doc = JsonDocument.Parse(body.Input.ToJsonString());
        Assert.AreEqual(JsonValueKind.Object, doc.RootElement.ValueKind);

        CollectionAssert.AreEquivalent(
            new[] { "character", "relatedProblems", "lists", "storyContext" },
            body.Input.Select(p => p.Key).ToList());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_NoJsonInputDeclared_LeavesInputNull()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Anyone");

        // CharacterInterview is conversational and has not migrated to the "input" object.
        var body = Runner(api, "CharacterInterview").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        Assert.IsNull(body.Input, "a workflow without a JsonInput property list gets no input field");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_CharacterBuilder_InputHasFourTopLevelKeysAndCharacterKeysMatchSpec()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Nell");

        var body = Runner(api, "CharacterBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        Assert.IsNotNull(body.Input, "CharacterBuilder declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "character", "relatedProblems", "lists", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        var characterObj = body.Input["character"].AsObject();
        CollectionAssert.AreEquivalent(
            WorkflowRegistry.Get("CharacterBuilder").JsonInput["Target"].ToList(),
            characterObj.Select(p => p.Key).ToList());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_CharacterBuilder_TraitListArrivesAsJsonArray()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Traity");
        character.TraitList = new List<string> { "Brave", "Stubborn" };

        var body = Runner(api, "CharacterBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        var traitList = body.Input["character"].AsObject()["TraitList"].AsArray();
        CollectionAssert.AreEqual(
            new[] { "Brave", "Stubborn" },
            traitList.Select(v => v.GetValue<string>()).ToList());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_CharacterBuilder_AdventurousnessArrivesUnderCorrectSpelling()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Daring");
        character.Adventurousness = "High";

        var body = Runner(api, "CharacterBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character });

        var characterObj = body.Input["character"].AsObject();
        Assert.AreEqual("High", characterObj["Adventurousness"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SettingUsedByOneScene_ResolvesRelatedSceneAndCast()
    {
        var api = await NewOutline();
        var setting = AddSetting(api, "The Old Mill");
        setting.Description = "Abandoned and damp";
        setting.Locale = "Countryside";

        var scene = AddScene(api, "Confrontation");
        scene.Setting = setting.Uuid;
        scene.Description = "They meet at last";
        var alice = AddCharacter(api, "Alice");
        var bob = AddCharacter(api, "Bob");
        scene.CastMembers = new List<Guid> { alice.Uuid, bob.Uuid };

        var body = Runner(api, "SettingBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Setting"] = setting });

        Assert.IsNotNull(body.Input, "SettingBuilder declares a JsonInput property list; input must be built");

        var related = body.Input["relatedScenes"].AsArray();
        Assert.AreEqual(1, related.Count);
        var sceneObj = related[0].AsObject();
        Assert.AreEqual(scene.Uuid.ToString(), sceneObj["GUID"].GetValue<string>());
        Assert.AreEqual("Confrontation", sceneObj["Name"].GetValue<string>());
        Assert.AreEqual("They meet at last", sceneObj["Description"].GetValue<string>());

        var castMembers = sceneObj["CastMembers"].AsArray().Select(v => v.GetValue<string>()).ToList();
        CollectionAssert.AreEquivalent(new[] { alice.Uuid.ToString(), bob.Uuid.ToString() }, castMembers);

        var cast = sceneObj["cast"].AsArray();
        Assert.AreEqual(2, cast.Count);
        var castNames = cast.Select(c => c.AsObject()["Name"].GetValue<string>()).ToList();
        CollectionAssert.AreEquivalent(new[] { "Alice", "Bob" }, castNames);
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SettingUsedByNoScene_RelatedScenesIsEmptyArray()
    {
        var api = await NewOutline();
        var setting = AddSetting(api, "Unused Attic");

        var body = Runner(api, "SettingBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Setting"] = setting });

        var related = body.Input["relatedScenes"].AsArray();
        Assert.AreEqual(0, related.Count);
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SceneInTrashUsesSetting_ExcludedFromRelatedScenes()
    {
        var api = await NewOutline();
        var setting = AddSetting(api, "The Vault");
        var liveScene = AddScene(api, "Live Scene");
        liveScene.Setting = setting.Uuid;
        var trashedScene = AddScene(api, "Trashed Scene");
        trashedScene.Setting = setting.Uuid;

        var delete = await api.DeleteElement(trashedScene.Uuid);
        Assert.IsTrue(delete.IsSuccess, delete.ErrorMessage);

        var body = Runner(api, "SettingBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Setting"] = setting });

        var related = body.Input["relatedScenes"].AsArray();
        Assert.AreEqual(1, related.Count, "the trashed scene must not appear alongside the live one");
        Assert.AreEqual(liveScene.Uuid.ToString(), related[0].AsObject()["GUID"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SettingBuilder_InputHasFourTopLevelKeysAndSettingKeysMatchSpec()
    {
        var api = await NewOutline();
        var setting = AddSetting(api, "Harbor Town");

        var body = Runner(api, "SettingBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Setting"] = setting });

        Assert.IsNotNull(body.Input, "SettingBuilder declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "setting", "relatedScenes", "lists", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        var settingObj = body.Input["setting"].AsObject();
        CollectionAssert.AreEquivalent(
            WorkflowRegistry.Get("SettingBuilder").JsonInput["Target"].ToList(),
            settingObj.Select(p => p.Key).ToList());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_CastMemberGuidDoesNotResolveToCharacter_KeptInCastMembersSkippedFromCast()
    {
        var api = await NewOutline();
        var setting = AddSetting(api, "Ruined Chapel");
        var scene = AddScene(api, "Standoff");
        scene.Setting = setting.Uuid;
        var alice = AddCharacter(api, "Alice");
        var missingGuid = Guid.NewGuid();
        scene.CastMembers = new List<Guid> { alice.Uuid, missingGuid };

        var body = Runner(api, "SettingBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Setting"] = setting });

        var sceneObj = body.Input["relatedScenes"].AsArray()[0].AsObject();
        var castMembers = sceneObj["CastMembers"].AsArray().Select(v => v.GetValue<string>()).ToList();
        CollectionAssert.AreEquivalent(new[] { alice.Uuid.ToString(), missingGuid.ToString() }, castMembers);

        var cast = sceneObj["cast"].AsArray();
        Assert.AreEqual(1, cast.Count, "an unresolved GUID is skipped from cast, but stays in CastMembers");
        Assert.AreEqual("Alice", cast[0].AsObject()["Name"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SceneWithEmptyCastMembers_CastIsEmptyArray()
    {
        var api = await NewOutline();
        var setting = AddSetting(api, "Quiet Library");
        var scene = AddScene(api, "Reading");
        scene.Setting = setting.Uuid;
        // CastMembers left at its constructor default: an empty list.

        var body = Runner(api, "SettingBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Setting"] = setting });

        var sceneObj = body.Input["relatedScenes"].AsArray()[0].AsObject();
        Assert.AreEqual(0, sceneObj["cast"].AsArray().Count);
        Assert.AreEqual(0, sceneObj["CastMembers"].AsArray().Count);
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_Premise_InputHasOverviewAndStoryContext()
    {
        var api = await NewOutline();
        var overview = Overview(api);
        overview.Concept = "A detective story";
        overview.Premise = "A detective hunts a killer";

        var body = Runner(api, "Premise").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Overview"] = overview });

        Assert.IsNotNull(body.Input, "Premise declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "overview", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        var overviewObj = body.Input["overview"].AsObject();
        Assert.AreEqual(overview.Uuid.ToString(), overviewObj["GUID"].GetValue<string>());
        Assert.AreEqual("A detective hunts a killer", overviewObj["Premise"].GetValue<string>());
        CollectionAssert.AreEquivalent(
            WorkflowRegistry.Get("Premise").JsonInput["Target"].ToList(),
            overviewObj.Select(p => p.Key).ToList());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_StoryForm_InputHasGenreAndStoryTypeLists()
    {
        var api = await NewOutline();
        var overview = Overview(api);

        var body = Runner(api, "StoryForm").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Overview"] = overview });

        Assert.IsNotNull(body.Input, "StoryForm declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "overview", "lists", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        // Decision 5: Genre and StoryType are declared example lists, so the model sees the
        // closed lists it selects from -- rather than the two empty strings it saw before.
        var lists = body.Input["lists"].AsObject();
        CollectionAssert.AreEquivalent(new[] { "Genre", "StoryType" }, lists.Select(p => p.Key).ToList());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_StoryProblem_ResolvesProtagonistUnderProblemAntagonistIsNull()
    {
        var api = await NewOutline();
        var overview = Overview(api);
        var problem = AddProblem(api, "The Heist");
        var character = AddCharacter(api, "Mira");
        problem.Protagonist = character.Uuid;

        var body = Runner(api, "StoryProblem").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement>
            {
                ["Overview"] = overview, ["Problem"] = problem, ["Protagonist"] = character
            });

        Assert.IsNotNull(body.Input, "StoryProblem declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "overview", "problem", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        var problemObj = body.Input["problem"].AsObject();
        var prot = problemObj["protagonistCharacter"].AsObject();
        Assert.AreEqual(character.Uuid.ToString(), prot["GUID"].GetValue<string>());
        Assert.IsNull(problemObj["antagonistCharacter"], "no Antagonist was set");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_StoryProblem_NoProblemGathered_ProblemKeyIsNull()
    {
        var api = await NewOutline();
        var overview = Overview(api);

        var body = Runner(api, "StoryProblem").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Overview"] = overview });

        Assert.IsTrue(body.Input.ContainsKey("problem"), "the key must be present");
        Assert.IsNull(body.Input["problem"], "no Problem gathered means no seats either");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_InnerOuterProblems_ResolvesProtagonistUnderOuterProblem()
    {
        var api = await NewOutline();
        var outer = AddProblem(api, "Stop the Bomb");
        var inner = AddProblem(api, "Trust Issues");
        var character = AddCharacter(api, "Jax");
        outer.Protagonist = character.Uuid;

        var body = Runner(api, "InnerOuterProblems").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement>
            {
                ["OuterProblem"] = outer, ["InnerProblem"] = inner, ["Protagonist"] = character
            });

        Assert.IsNotNull(body.Input, "InnerOuterProblems declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "outerProblem", "innerProblem", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        var outerObj = body.Input["outerProblem"].AsObject();
        var prot = outerObj["protagonistCharacter"].AsObject();
        Assert.AreEqual("Jax", prot["Name"].GetValue<string>());

        var innerObj = body.Input["innerProblem"].AsObject();
        Assert.AreEqual(inner.Uuid.ToString(), innerObj["GUID"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_Relationship_InputHasCharacterAndPartnerButNoCharacterChoicesKey()
    {
        var api = await NewOutline();
        var character = AddCharacter(api, "Ann");
        character.TraitList = new List<string> { "Loyal" };
        var partner = AddCharacter(api, "Bo");

        var body = Runner(api, "Relationship").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Character"] = character, ["Partner"] = partner });

        Assert.IsNotNull(body.Input, "Relationship declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "character", "partner", "lists", "storyContext" },
            body.Input.Select(p => p.Key).ToList());
        Assert.IsFalse(body.Input.ContainsKey("characterChoices"),
            "decision 2: characterChoices is dropped from the input object");

        var characterObj = body.Input["character"].AsObject();
        CollectionAssert.AreEqual(
            new[] { "Loyal" },
            characterObj["TraitList"].AsArray().Select(v => v.GetValue<string>()).ToList());

        // The registry's own CharacterChoices CollectionInput (an Arg) is left untouched.
        Assert.IsTrue(body.Args.ContainsKey("CharacterChoices"),
            "the existing Args-based CharacterChoices must still be sent until the template migrates");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_DefineStoryWorld_CulturesSerializeAsObjectArrayNoStoryProblem()
    {
        var api = await NewOutline();
        var world = AddStoryWorld(api, "Astoria");
        world.Cultures = new List<CultureEntry> { new() { Name = "Dockworkers", Values = "Loyalty" } };

        var body = Runner(api, "DefineStoryWorld").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["StoryWorld"] = world });

        Assert.IsNotNull(body.Input, "DefineStoryWorld declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "storyWorld", "storyProblem", "relatedSettings", "relatedResearch", "lists", "storyContext" },
            body.Input.Select(p => p.Key).ToList());

        var cultures = body.Input["storyWorld"].AsObject()["Cultures"].AsArray();
        Assert.AreEqual(1, cultures.Count);
        Assert.AreEqual("Dockworkers", cultures[0].AsObject()["Name"].GetValue<string>());
        Assert.AreEqual("Loyalty", cultures[0].AsObject()["Values"].GetValue<string>());

        Assert.IsNull(body.Input["storyProblem"],
            "no Problem gathered (Overview.StoryProblem empty) means no story problem seat");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_DefineStoryWorld_ResolvesProblemProtagonist()
    {
        var api = await NewOutline();
        var world = AddStoryWorld(api, "Astoria");
        var problem = AddProblem(api, "The Long War");
        var character = AddCharacter(api, "Kel");
        problem.Protagonist = character.Uuid;
        character.Ethnic = "Coastal";

        var body = Runner(api, "DefineStoryWorld").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement>
            {
                ["StoryWorld"] = world, ["Problem"] = problem, ["Protagonist"] = character
            });

        var storyProblem = body.Input["storyProblem"].AsObject();
        var prot = storyProblem["protagonistCharacter"].AsObject();
        Assert.AreEqual("Kel", prot["Name"].GetValue<string>());
        Assert.AreEqual("Coastal", prot["Ethnic"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SceneBuilder_OrphanScene_SettingAndViewpointUseElementSuffix()
    {
        var api = await NewOutline();
        var scene = AddScene(api, "Cold Open");
        var setting = AddSetting(api, "Diner");
        scene.Setting = setting.Uuid;
        var viewpoint = AddCharacter(api, "Nora");
        scene.ViewpointCharacter = viewpoint.Uuid;
        AddProblem(api, "Unrelated Problem"); // gives problemChoices something to offer

        var body = Runner(api, "SceneBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Scene"] = scene });

        Assert.IsNotNull(body.Input, "SceneBuilder declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[]
            {
                "scene", "owningProblem", "contributingProblems", "storyProblem", "precedingScene",
                "nextScene", "characterChoices", "settingChoices", "problemChoices", "lists", "storyContext"
            },
            body.Input.Select(p => p.Key).ToList());

        Assert.IsNull(body.Input["owningProblem"], "an orphan Scene has no owning Problem");
        Assert.AreEqual(0, body.Input["contributingProblems"].AsArray().Count);
        Assert.IsTrue(body.Input["problemChoices"].AsArray().Count > 0, "an orphan Scene offers every Problem as a choice");

        // Decision 4: Setting and ViewpointCharacter are case-only labels away from their own
        // GUID property, so the resolved reference is named settingElement / viewpointCharacterElement.
        var sceneObj = body.Input["scene"].AsObject();
        Assert.AreEqual("Diner", sceneObj["settingElement"].AsObject()["Name"].GetValue<string>());
        Assert.AreEqual("Nora", sceneObj["viewpointCharacterElement"].AsObject()["Name"].GetValue<string>());
        Assert.IsFalse(sceneObj.ContainsKey("setting"), "decision 4: the label is settingElement, not setting");
        Assert.IsFalse(sceneObj.ContainsKey("viewpointCharacter"), "decision 4: the resolved label is viewpointCharacterElement");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_SceneBuilder_SceneOnBeatSheet_OwningProblemExcludedFromContributing()
    {
        var api = await NewOutline();
        var problem = AddProblem(api, "The Long Con");
        var scene = AddScene(api, "The Reveal");

        var create = api.CreateBeat(problem.Uuid, "Beat 1", "Opening beat");
        Assert.IsTrue(create.IsSuccess, create.ErrorMessage);
        var assign = api.AssignElementToBeat(problem.Uuid, 0, scene.Uuid);
        Assert.IsTrue(assign.IsSuccess, assign.ErrorMessage);

        var body = Runner(api, "SceneBuilder").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Scene"] = scene, ["Problem"] = problem });

        var owningProblem = body.Input["owningProblem"].AsObject();
        Assert.AreEqual(problem.Uuid.ToString(), owningProblem["GUID"].GetValue<string>());
        var beats = owningProblem["StructureBeats"].AsArray();
        Assert.AreEqual(1, beats.Count);
        Assert.AreEqual(scene.Uuid.ToString(), beats[0].AsObject()["BoundGUID"].GetValue<string>());

        Assert.AreEqual(0, body.Input["contributingProblems"].AsArray().Count,
            "the owning Problem is not repeated in contributingProblems (decision 3)");
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_ProblemBeats_StructureBeatsResolveBoundElement()
    {
        var api = await NewOutline();
        var problem = AddProblem(api, "The Trial");
        var character = AddCharacter(api, "Defendant");
        problem.Protagonist = character.Uuid;
        problem.Antagonist = character.Uuid;
        var overview = Overview(api);
        var scene = AddScene(api, "Opening Statement");

        var create = api.CreateBeat(problem.Uuid, "Setup", "Establish the stakes");
        Assert.IsTrue(create.IsSuccess, create.ErrorMessage);
        var assign = api.AssignElementToBeat(problem.Uuid, 0, scene.Uuid);
        Assert.IsTrue(assign.IsSuccess, assign.ErrorMessage);
        var create2 = api.CreateBeat(problem.Uuid, "Empty Beat", "Nothing yet");
        Assert.IsTrue(create2.IsSuccess, create2.ErrorMessage);

        var body = Runner(api, "ProblemBeats").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement>
            {
                ["Problem"] = problem, ["Overview"] = overview,
                ["Protagonist"] = character, ["Antagonist"] = character
            });

        Assert.IsNotNull(body.Input, "ProblemBeats declares a JsonInput property list; input must be built");
        CollectionAssert.AreEquivalent(
            new[] { "problem", "sceneChoices", "problemChoices", "characterChoices", "lists", "storyContext", "beatSheets", "run" },
            body.Input.Select(p => p.Key).ToList());

        var problemObj = body.Input["problem"].AsObject();
        var beats = problemObj["StructureBeats"].AsArray();
        Assert.AreEqual(2, beats.Count);
        var boundElement = beats[0].AsObject()["boundElement"].AsObject();
        Assert.AreEqual(scene.Uuid.ToString(), boundElement["GUID"].GetValue<string>());
        Assert.AreEqual("Opening Statement", boundElement["Name"].GetValue<string>());
        Assert.IsNull(beats[1].AsObject()["boundElement"], "an empty beat has no bound element");

        // Person vs. Self: both seats resolve to the same character.
        Assert.AreEqual(character.Uuid.ToString(), problemObj["protagonistCharacter"].AsObject()["GUID"].GetValue<string>());
        Assert.AreEqual(character.Uuid.ToString(), problemObj["antagonistCharacter"].AsObject()["GUID"].GetValue<string>());
    }

    [TestMethod]
    public async Task BuildWorkflowRequestBody_ProblemBeats_NoSheet_StructureBeatsIsEmptyArray()
    {
        var api = await NewOutline();
        var problem = AddProblem(api, "Untouched Problem");

        var body = Runner(api, "ProblemBeats").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Problem"] = problem });

        var beats = body.Input["problem"].AsObject()["StructureBeats"].AsArray();
        Assert.AreEqual(0, beats.Count);
    }

    [TestMethod]
    public async Task BuildProblemBeatsInput_SceneChoices_NarrativeOrderPlacedOnAndTrash()
    {
        var api = await NewOutline();
        var model = api.CurrentModel;
        var problem = AddProblem(api, "The Trial");
        var other = AddProblem(api, "The Appeal");
        var character = AddCharacter(api, "Defendant");
        problem.Protagonist = character.Uuid;
        problem.Antagonist = character.Uuid;
        var overview = Overview(api);

        var first = AddScene(api, "First");
        var second = AddScene(api, "Second");
        var inSection = AddScene(api, "In Section");
        var outside = AddScene(api, "Outside");
        var trashed = AddScene(api, "Trashed");

        // Narrative view: Second, then a Section holding In Section, then First.
        var narrative = model.NarratorView[0];
        _ = new StoryNodeItem(second, narrative);
        var section = new FolderModel("Act One", model, StoryItemType.Section, narrative);
        _ = new StoryNodeItem(inSection, section.Node);
        _ = new StoryNodeItem(first, narrative);

        // Outside sits on the Appeal's sheet; Trashed goes to the trash.
        other.StructureBeats.Add(new StructureBeat("Row", "") { Guid = outside.Uuid });
        other.StructureBeats.Add(new StructureBeat("Row", "") { Guid = second.Uuid });
        var delete = await api.DeleteElement(trashed.Uuid);
        Assert.IsTrue(delete.IsSuccess, delete.ErrorMessage);

        var body = Runner(api, "ProblemBeats").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement>
            {
                ["Problem"] = problem, ["Overview"] = overview,
                ["Protagonist"] = character, ["Antagonist"] = character
            });

        CollectionAssert.AreEquivalent(
            new[] { "problem", "sceneChoices", "problemChoices", "characterChoices", "lists", "storyContext", "beatSheets", "run" },
            body.Input.Select(p => p.Key).ToList());

        var choices = body.Input["sceneChoices"].AsArray().Select(n => n.AsObject()).ToList();
        CollectionAssert.AreEqual(
            new[] { "Second", "In Section", "First", "Outside" },
            choices.Select(c => c["Name"].GetValue<string>()).ToList(),
            "Narrative order first (a Section's scene at its depth), the rest after; the trashed Scene is absent");
        CollectionAssert.AreEqual(
            new[] { true, true, true, false },
            choices.Select(c => c["inNarrativeView"].GetValue<bool>()).ToList());

        CollectionAssert.AreEqual(new[] { "The Appeal" },
            choices[0]["placedOn"].AsArray().Select(n => n.GetValue<string>()).ToList());
        Assert.AreEqual(0, choices[1]["placedOn"].AsArray().Count, "a Scene on no sheet has an empty array");
        CollectionAssert.AreEqual(new[] { "The Appeal" },
            choices[3]["placedOn"].AsArray().Select(n => n.GetValue<string>()).ToList());
        Assert.IsTrue(choices.All(c => c.ContainsKey("GUID") && c.ContainsKey("Description")));
    }

    [TestMethod]
    public void BuildProxyPayload_BodyInputNull_OmitsInputKey()
    {
        var body = new WorkflowProxyBody();

        var payload = WorkflowRunner.BuildProxyPayload("CharacterBuilder", body, false);

        using var doc = JsonDocument.Parse(payload);
        Assert.IsFalse(doc.RootElement.TryGetProperty("input", out _),
            "a workflow with no input built must omit the wire key entirely");
    }

    [TestMethod]
    public void BuildProxyPayload_BodyInputSet_IncludesInputKey()
    {
        var body = new WorkflowProxyBody { Input = new JsonObject { ["character"] = "x" } };

        var payload = WorkflowRunner.BuildProxyPayload("FlawBackstory", body, false);

        using var doc = JsonDocument.Parse(payload);
        Assert.IsTrue(doc.RootElement.TryGetProperty("input", out var input));
        Assert.AreEqual("x", input.GetProperty("character").GetString());
    }

    /// <summary>
    ///     The builder reads each listed name by its JSON key, and a name that matches no property
    ///     comes back as an empty string. So a misspelled registry entry would send empty data
    ///     instead of failing. Every name in every JsonInput property list, under every key every
    ///     migrated workflow declares, must match a real property of the type that key means.
    ///     "Target" always means the declaring workflow's own PrimaryElementType; every other key
    ///     is a fixed name (see WorkflowInputBuilder's shape methods) whose target type does not
    ///     change from one workflow to the next, even though the property list under it does.
    /// </summary>
    [TestMethod]
    public void JsonInput_EveryPropertyName_MatchesAModelProperty()
    {
        var targetTypes = new Dictionary<StoryItemType, Type>
        {
            [StoryItemType.Character] = typeof(CharacterModel),
            [StoryItemType.Problem] = typeof(ProblemModel),
            [StoryItemType.Setting] = typeof(SettingModel),
            [StoryItemType.Scene] = typeof(SceneModel),
            [StoryItemType.StoryOverview] = typeof(OverviewModel),
            [StoryItemType.StoryWorld] = typeof(StoryWorldModel)
        };

        var keyTypes = new Dictionary<string, Type>
        {
            ["RelatedProblem"] = typeof(ProblemModel),
            ["ResolvedCharacter"] = typeof(CharacterModel),
            ["RelatedScene"] = typeof(SceneModel),
            ["Problem"] = typeof(ProblemModel),
            ["OuterProblem"] = typeof(ProblemModel),
            ["InnerProblem"] = typeof(ProblemModel),
            ["SceneCharacter"] = typeof(CharacterModel),
            ["NeighborScene"] = typeof(SceneModel),
            ["SceneStoryProblem"] = typeof(ProblemModel),
            ["SettingElement"] = typeof(SettingModel),
            ["SettingChoice"] = typeof(SettingModel),
            ["ProblemChoice"] = typeof(ProblemModel),
            ["SceneChoice"] = typeof(SceneModel),
            ["CharacterChoice"] = typeof(CharacterModel),
            ["Setting"] = typeof(SettingModel),
            ["Research"] = typeof(StoryElement)
        };

        var migrated = WorkflowRegistry.All.Where(w => w.JsonInput != null).ToList();
        Assert.IsTrue(migrated.Count > 0, "at least one workflow declares JsonInput");

        foreach (var workflow in migrated)
        {
            foreach (var (key, names) in workflow.JsonInput!.PropertyLists)
            {
                Type targetType;
                if (key == "Target")
                {
                    Assert.IsTrue(targetTypes.TryGetValue(workflow.PrimaryElementType, out targetType),
                        $"{workflow.Label}: add {workflow.PrimaryElementType} to this test's targetTypes map");
                }
                else
                {
                    Assert.IsTrue(keyTypes.TryGetValue(key, out targetType),
                        $"{workflow.Label}: add \"{key}\" to this test's keyTypes map");
                }

                AssertAllResolve(workflow.Label, key, targetType, names);
            }
        }
    }

    private static void AssertAllResolve(string label, string list, Type type, IReadOnlyList<string> names)
    {
        foreach (var name in names)
        {
            var found = type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Any(p => p.Name == name ||
                          (p.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute), true)
                              .FirstOrDefault() as System.Text.Json.Serialization.JsonPropertyNameAttribute)?.Name == name);
            Assert.IsTrue(found, $"{label}.{list}: \"{name}\" matches no property of {type.Name}");
        }
    }

    // Collaborator #327 part 8: the beat sheets, the run facts, problem.elements and onNoBeatOf.

    private static JsonObject ProblemBeatsInput(StoryCADApi api, ProblemModel problem) =>
        Runner(api, "ProblemBeats").BuildWorkflowRequestBody(
            new Dictionary<string, StoryElement> { ["Problem"] = problem, ["Overview"] = Overview(api) }).Input;

    private static List<string> SheetNames(JsonObject input) =>
        input["beatSheets"].AsArray().Select(n => n["name"].GetValue<string>()).ToList();

    private static List<string> Strings(JsonNode node) =>
        node.AsArray().Select(n => n.GetValue<string>()).ToList();

    private static List<string> StarredBeatSheets() =>
        Ioc.Default.GetRequiredService<PreferenceService>().Model.StarredBeatSheets;

    [TestMethod]
    public async Task BuildProblemBeatsInput_BeatSheets_FilteredByGenreFocusAndSize()
    {
        var api = await NewOutline();
        var overview = Overview(api);
        overview.StoryGenre = "Mystery Thriller";
        var hero = AddCharacter(api, "Hero");
        var villain = AddCharacter(api, "Villain");
        var story = AddProblem(api, "The murder");
        story.Protagonist = hero.Uuid;
        story.Antagonist = villain.Uuid;
        overview.StoryProblem = story.Uuid;
        var doubt = AddProblem(api, "The hero's doubt");
        doubt.Protagonist = hero.Uuid;
        doubt.Antagonist = hero.Uuid;

        var storySheets = ProblemBeatsInput(api, story)["beatSheets"].AsArray().Select(n => n.AsObject()).ToList();

        Assert.IsTrue(storySheets.Count > 0);
        foreach (var sheet in storySheets)
        {
            var name = sheet["name"].GetValue<string>();
            CollectionAssert.AreEquivalent(
                new[] { "name", "description", "beats", "focus", "size", "genres", "starred" },
                sheet.Select(p => p.Key).ToList(), name);
            Assert.AreEqual("Full", sheet["size"].GetValue<string>(), $"{name}: the Story Problem gets a full sheet");
            Assert.AreNotEqual("Character", sheet["focus"].GetValue<string>(), $"{name}: a plot Problem gets no character sheet");
            var genres = Strings(sheet["genres"]);
            Assert.IsTrue(genres.Count == 0 || genres.Contains("Mystery Thriller"), $"{name}: genre");
            var beats = sheet["beats"].AsArray().Select(n => n.AsObject()).ToList();
            Assert.IsTrue(beats.Count > 0, $"{name}: beats");
            Assert.IsTrue(beats.All(b => b.ContainsKey("name") && b.ContainsKey("notes")), $"{name}: each beat has name and notes");
        }
        var storyNames = storySheets.Select(s => s["name"].GetValue<string>()).ToList();
        CollectionAssert.Contains(storyNames, "Save The Cat");
        CollectionAssert.DoesNotContain(storyNames, "Romancing the Beat", "a Romance sheet is not offered for a mystery");
        CollectionAssert.DoesNotContain(storyNames, "Custom Beat Sheet");

        CollectionAssert.AreEquivalent(
            new[] { "Save The Cat (Mini)", "Character Arc (Mini)" },
            SheetNames(ProblemBeatsInput(api, doubt)),
            "a Problem in one person, below the Story Problem: Mini sheets with the focus Character or Both");
    }

    [TestMethod]
    public async Task BuildProblemBeatsInput_BeatSheets_StarredMarked()
    {
        var api = await NewOutline();
        var overview = Overview(api);
        var story = AddProblem(api, "The murder");
        story.Protagonist = AddCharacter(api, "Hero").Uuid;
        story.Antagonist = AddCharacter(api, "Villain").Uuid;
        overview.StoryProblem = story.Uuid;
        StarredBeatSheets().Clear();
        StarredBeatSheets().Add("Save The Cat");
        try
        {
            var sheets = ProblemBeatsInput(api, story)["beatSheets"].AsArray().Select(n => n.AsObject()).ToList();

            CollectionAssert.AreEqual(
                new[] { "Save The Cat" },
                sheets.Where(s => s["starred"].GetValue<bool>()).Select(s => s["name"].GetValue<string>()).ToList());
            Assert.IsTrue(sheets.Count > 1);
        }
        finally
        {
            StarredBeatSheets().Clear();
        }
    }

    [TestMethod]
    public void BuildProblemBeatsInput_FilterRemovesAll_OffersAll()
    {
        var all = new List<WorkflowInputBuilder.BeatSheetOffer>
        {
            new("Plot Sheet", "A full sheet for the plot.", new List<(string, string)> { ("Start", "") },
                "Plot", "Full", new List<string>(), false),
            new("Romance Sheet", "A full sheet for a romance.", new List<(string, string)> { ("Meet", "") },
                "Both", "Full", new List<string> { "Romance" }, false)
        };

        var offered = WorkflowInputBuilder.FilterBeatSheets(all, "Western", isStoryProblem: false,
            problemFocus: "Character", out var offeredAll);

        Assert.IsTrue(offeredAll);
        CollectionAssert.AreEqual(all, offered);
        Assert.AreEqual("No beat sheet agrees with this Problem; all beat sheets were offered.",
            WorkflowInputBuilder.AllBeatSheetsOfferedStatus);
    }

    /// <summary>
    ///     Part 8.2 item 7 through the request body: when no beat sheet agrees, every sheet is
    ///     offered and the body carries the status line for the run. Today's Tools.json always has
    ///     a sheet that agrees, so the test gives each sheet a size that no Problem asks for, and
    ///     puts the sizes back after.
    /// </summary>
    [TestMethod]
    public async Task BuildProblemBeatsInput_FilterRemovesAll_StatusLineReachesTheBody()
    {
        var api = await NewOutline();
        var overview = Overview(api);
        var story = AddProblem(api, "The murder");
        overview.StoryProblem = story.Uuid;
        var sheets = Ioc.Default.GetRequiredService<ToolsData>().BeatSheetSource;
        var sizes = sheets.Select(s => s.Size).ToList();
        try
        {
            foreach (var sheet in sheets)
                sheet.Size = "None";

            var body = Runner(api, "ProblemBeats").BuildWorkflowRequestBody(
                new Dictionary<string, StoryElement> { ["Problem"] = story, ["Overview"] = overview });

            CollectionAssert.Contains(body.StatusLines, WorkflowInputBuilder.AllBeatSheetsOfferedStatus);
            Assert.IsTrue(SheetNames(body.Input).Count > 0, "every sheet is offered");
        }
        finally
        {
            for (var i = 0; i < sheets.Count; i++)
                sheets[i].Size = sizes[i];
        }
    }

    [TestMethod]
    public async Task BuildProblemBeatsInput_Run_LevelSheetsAboveAndCounts()
    {
        var api = await NewOutline();
        var overview = Overview(api);
        var story = AddProblem(api, "Story");
        overview.StoryProblem = story.Uuid;
        story.StructureTitle = "Save The Cat";
        Assert.IsTrue(api.CreateBeat(story.Uuid, "Opening Image", "").IsSuccess);
        Assert.IsTrue(api.CreateBeat(story.Uuid, "Catalyst", "").IsSuccess);
        var child = AddProblem(api, "Child");
        Assert.IsTrue(api.AssignElementToBeat(story.Uuid, 1, child.Uuid).IsSuccess);
        child.StructureTitle = "Character Arc (Mini)";
        Assert.IsTrue(api.CreateBeat(child.Uuid, "Want", "").IsSuccess);
        var grandchild = AddProblem(api, "Grandchild");
        Assert.IsTrue(api.AssignElementToBeat(child.Uuid, 0, grandchild.Uuid).IsSuccess);
        Assert.AreEqual(child.Uuid, grandchild.BoundStructure);
        var loose = AddProblem(api, "Loose");
        AddScene(api, "One");
        AddScene(api, "Two");
        var problemCount = api.CurrentModel.StoryElements.OfType<ProblemModel>().Count();
        var sceneCount = api.CurrentModel.StoryElements.OfType<SceneModel>().Count();

        var run = ProblemBeatsInput(api, grandchild)["run"].AsObject();

        Assert.AreEqual(3, run["level"].GetValue<int>());
        var above = run["sheetsAbove"].AsArray().Select(n => n.AsObject()).ToList();
        CollectionAssert.AreEqual(new[] { "Save The Cat", "Character Arc (Mini)" },
            above.Select(s => s["name"].GetValue<string>()).ToList(), "from the Story Problem down");
        CollectionAssert.AreEqual(new[] { 2, 1 }, above.Select(s => s["beatCount"].GetValue<int>()).ToList());
        Assert.AreEqual(sceneCount, run["sceneCount"].GetValue<int>());
        Assert.AreEqual(problemCount, run["problemCount"].GetValue<int>());
        Assert.AreEqual("all", run["stubs"].GetValue<string>());
        Assert.IsTrue(run["problemsAllowed"].GetValue<bool>());

        var storyRun = ProblemBeatsInput(api, story)["run"].AsObject();
        Assert.AreEqual(1, storyRun["level"].GetValue<int>());
        Assert.AreEqual(0, storyRun["sheetsAbove"].AsArray().Count);

        var looseRun = ProblemBeatsInput(api, loose)["run"].AsObject();
        Assert.AreEqual(2, looseRun["level"].GetValue<int>(), "a Problem outside the tree is on level 2");
        Assert.AreEqual(0, looseRun["sheetsAbove"].AsArray().Count);
    }

    [TestMethod]
    public async Task BuildProblemBeatsInput_SceneOnNoBeat_HasOnNoBeatOf()
    {
        var api = await NewOutline();
        var rival = AddProblem(api, "The rival");
        var target = AddProblem(api, "The heist");
        var onNoBeat = AddScene(api, "Late night at the lab");
        var onBeat = AddScene(api, "The vault");
        var free = AddScene(api, "A quiet morning");
        Assert.IsTrue(api.AddElementToProblem(rival.Uuid, onNoBeat.Uuid).IsSuccess);
        Assert.IsTrue(api.CreateBeat(rival.Uuid, "Pinch", "").IsSuccess);
        Assert.IsTrue(api.AssignElementToBeat(rival.Uuid, 0, onBeat.Uuid).IsSuccess);

        var choices = ProblemBeatsInput(api, target)["sceneChoices"].AsArray()
            .Select(n => n.AsObject()).ToDictionary(c => c["Name"].GetValue<string>());

        CollectionAssert.AreEqual(new[] { "The rival" }, Strings(choices["Late night at the lab"]["onNoBeatOf"]));
        Assert.AreEqual(0, Strings(choices["Late night at the lab"]["placedOn"]).Count);
        Assert.AreEqual(0, Strings(choices["The vault"]["onNoBeatOf"]).Count, "a Scene on a beat is not on no beat");
        CollectionAssert.AreEqual(new[] { "The rival" }, Strings(choices["The vault"]["placedOn"]));
        Assert.AreEqual(0, Strings(choices["A quiet morning"]["onNoBeatOf"]).Count);
    }

    [TestMethod]
    public async Task BuildProblemBeatsInput_Problem_HasElements()
    {
        var api = await NewOutline();
        var problem = AddProblem(api, "The heist");
        var onBeat = AddScene(api, "The vault");
        var onNoBeat = AddScene(api, "Late night at the lab");
        var child = AddProblem(api, "The rival's scheme");
        Assert.IsTrue(api.CreateBeat(problem.Uuid, "Break-in", "").IsSuccess);
        Assert.IsTrue(api.AssignElementToBeat(problem.Uuid, 0, onBeat.Uuid).IsSuccess);
        Assert.IsTrue(api.AddElementToProblem(problem.Uuid, onNoBeat.Uuid).IsSuccess);
        Assert.IsTrue(api.AddElementToProblem(problem.Uuid, child.Uuid).IsSuccess);
        AddScene(api, "Not this Problem's");

        var elements = ProblemBeatsInput(api, problem)["problem"]["elements"].AsArray().Select(n => n.AsObject()).ToList();

        CollectionAssert.AreEquivalent(
            new[] { onBeat.Uuid.ToString(), onNoBeat.Uuid.ToString(), child.Uuid.ToString() },
            elements.Select(e => e["GUID"].GetValue<string>()).ToList());
        Assert.IsTrue(elements.All(e => e.ContainsKey("Description")));
    }

    // Collaborator #327 part 8.3 item 1: a visit of the tree run sends the candidates and the
    // run facts of the visit, not the ones the outline would give.
    [TestMethod]
    public async Task BuildProblemBeatsInput_Visit_UsesCandidatesOfVisit()
    {
        var api = await NewOutline();
        var problem = AddProblem(api, "The heist");
        var offered = AddScene(api, "Offered");
        AddScene(api, "Not offered");
        var freeProblem = AddProblem(api, "Free problem");
        var visit = new BeatTreeVisit(
            problem,
            3,
            new BeatTreeRunFacts(3, new List<SheetAbove> { new("Save The Cat", 15), new("Save The Cat (Mini)", 8) }, "scenes", false),
            new CandidateSet(new HashSet<Guid> { offered.Uuid }, new HashSet<Guid> { freeProblem.Uuid }));

        var input = WorkflowInputBuilder.BuildProblemBeatsInput(problem, visit, api, api.CurrentModel);

        CollectionAssert.AreEqual(new[] { "Offered" },
            input["sceneChoices"].AsArray().Select(n => n["Name"].GetValue<string>()).ToList());
        Assert.AreEqual(0, input["problemChoices"].AsArray().Count, "problemsAllowed is false, so no Problem is offered");
        var run = input["run"].AsObject();
        Assert.AreEqual(3, run["level"].GetValue<int>());
        Assert.AreEqual("scenes", run["stubs"].GetValue<string>());
        Assert.IsFalse(run["problemsAllowed"].GetValue<bool>());
        CollectionAssert.AreEqual(new[] { "Save The Cat", "Save The Cat (Mini)" },
            run["sheetsAbove"].AsArray().Select(n => n["name"].GetValue<string>()).ToList());
        Assert.IsTrue(input.ContainsKey("beatSheets"));
    }
}
