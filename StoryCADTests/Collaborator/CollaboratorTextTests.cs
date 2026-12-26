using Microsoft.VisualStudio.TestTools.UnitTesting;
using StoryCADLib.Models;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.ViewModels.Tools;

#nullable disable

namespace StoryCADTests.Collaborator;

/// <summary>
///     Collaborator #267: what Collaborator changed last is kept as a fingerprint of the text.
/// </summary>
[TestClass]
public class CollaboratorTextTests
{
    private const string Workflow = "Character Builder";

    private static CharacterModel NewCharacter(string name = "Ruth") => new(name, new StoryModel(), null);

    private static RelationshipModel Relationship(string attitude) =>
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Brother") { Attitude = attitude };

    [TestMethod]
    public void Fingerprint_PlainTextAndSameTextAsRtf_Match()
    {
        const string plain = "Café by the sea - it's open";
        const string rtf = @"{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\pard Caf\'e9 by the sea \'96 it\'92s open\par}";

        Assert.AreEqual(CollaboratorText.Fingerprint(plain), CollaboratorText.Fingerprint(rtf));
    }

    [TestMethod]
    public void Fingerprint_OneWordChanged_DoesNotMatch()
    {
        Assert.AreNotEqual(CollaboratorText.Fingerprint("Ruth is 62."), CollaboratorText.Fingerprint("Ruth is 45."));
    }

    [TestMethod]
    public void Fingerprint_NullAndEmpty_Match()
    {
        Assert.AreEqual(CollaboratorText.Fingerprint(null), CollaboratorText.Fingerprint(string.Empty));
        Assert.AreEqual(CollaboratorText.Fingerprint(Guid.Empty), CollaboratorText.Fingerprint(string.Empty));
    }

    [TestMethod]
    public void Fingerprint_DifferentGuid_DoesNotMatch()
    {
        Assert.AreNotEqual(CollaboratorText.Fingerprint(Guid.NewGuid()), CollaboratorText.Fingerprint(Guid.NewGuid()));
    }

    [TestMethod]
    public void Fingerprint_RelationshipWithOnePartChanged_DoesNotMatch()
    {
        Assert.AreEqual(CollaboratorText.Fingerprint(Relationship("Warm")), CollaboratorText.Fingerprint(Relationship("Warm")));
        Assert.AreNotEqual(CollaboratorText.Fingerprint(Relationship("Warm")), CollaboratorText.Fingerprint(Relationship("Cold")));
    }

    [TestMethod]
    public void CollaboratorValues_ValueUnchanged_IsListedWithItsRecord()
    {
        var ruth = NewCharacter();
        ruth.Flaw = "Pride";
        CollaboratorText.Record(ruth, "Flaw", Workflow);

        var value = CollaboratorText.CollaboratorValues(ruth).Single();

        Assert.AreEqual("Flaw", value.Property);
        Assert.AreEqual(Workflow, value.Record.Workflow);
    }

    [TestMethod]
    public void CollaboratorValues_ItemMoved_KeepsItsOwner()
    {
        var ruth = NewCharacter();
        ruth.TraitList.AddRange(["Loyal", "Blunt"]);
        CollaboratorText.Record(ruth, "TraitList", Workflow, [1]);

        ruth.TraitList.Reverse();

        Assert.AreEqual("Blunt", CollaboratorText.CollaboratorValues(ruth).Single().Item);
    }

    [TestMethod]
    public void RemoveStale_TextChangedThenRestored_IsTheWriters()
    {
        var ruth = NewCharacter();
        ruth.Flaw = "Pride";
        CollaboratorText.Record(ruth, "Flaw", Workflow);

        ruth.Flaw = "Greed";
        CollaboratorText.RemoveStale(ruth);
        ruth.Flaw = "Pride";

        Assert.AreEqual(0, CollaboratorText.CollaboratorValues(ruth).Count);
        Assert.IsNull(ruth.CollaboratorRecords);
    }

    [TestMethod]
    public void RemoveStale_OneItemDeleted_LeavesTheOthers()
    {
        var ruth = NewCharacter();
        ruth.TraitList.AddRange(["Loyal", "Blunt"]);
        CollaboratorText.Record(ruth, "TraitList", Workflow, [0, 1]);

        ruth.TraitList.RemoveAt(0);
        CollaboratorText.RemoveStale(ruth);

        Assert.AreEqual("Blunt", CollaboratorText.CollaboratorValues(ruth).Single().Item);
    }

    [TestMethod]
    public void RemoveStale_NeverChangesTheDictionaryInUse()
    {
        var ruth = NewCharacter();
        ruth.Flaw = "Pride";
        ruth.BackStory = "Maine";
        CollaboratorText.Record(ruth, "Flaw", Workflow);
        CollaboratorText.Record(ruth, "BackStory", Workflow);
        var inUse = ruth.CollaboratorRecords;

        ruth.Flaw = "Greed";
        CollaboratorText.RemoveStale(ruth);

        Assert.AreEqual(2, inUse.Count, "a background save may be reading it");
        Assert.AreEqual(1, ruth.CollaboratorRecords.Count);
    }

    [TestMethod]
    public void MatchPremiseRecords_OnlyTheProblemHasARecord_BothHaveIt()
    {
        var model = new StoryModel();
        var overview = new OverviewModel("Story", model, null) { Premise = "A premise" };
        var problem = new ProblemModel("Problem", model, null) { Premise = "A premise" };
        CollaboratorText.Record(problem, "Premise", Workflow);

        CollaboratorText.MatchPremiseRecords(overview, problem);

        Assert.AreEqual(1, CollaboratorText.CollaboratorValues(overview).Count);
        Assert.AreEqual(1, CollaboratorText.CollaboratorValues(problem).Count);
    }

    [TestMethod]
    public void MatchPremiseRecords_WriterChangedThePremise_NeitherHasARecord()
    {
        var model = new StoryModel();
        var overview = new OverviewModel("Story", model, null) { Premise = "A premise" };
        var problem = new ProblemModel("Problem", model, null) { Premise = "A premise" };
        CollaboratorText.Record(overview, "Premise", Workflow);
        CollaboratorText.Record(problem, "Premise", Workflow);

        overview.Premise = problem.Premise = "The writer's premise";
        CollaboratorText.MatchPremiseRecords(overview, problem);
        overview.Premise = problem.Premise = "A premise";
        CollaboratorText.MatchPremiseRecords(overview, problem);

        Assert.AreEqual(0, CollaboratorText.CollaboratorValues(overview).Count);
        Assert.AreEqual(0, CollaboratorText.CollaboratorValues(problem).Count);
    }

    [TestMethod]
    public void Serialize_RecordSurvivesAndIsAbsentWhenThereIsNone()
    {
        var ruth = NewCharacter();
        ruth.Flaw = "Pride";
        Assert.IsFalse(ruth.Serialize().Contains("CollaboratorRecords"));
        Assert.AreEqual(0, CollaboratorText.CollaboratorValues(StoryElement.Deserialize(ruth.Serialize())).Count);

        CollaboratorText.Record(ruth, "Flaw", Workflow);
        var copy = StoryElement.Deserialize(ruth.Serialize());

        Assert.AreEqual(Workflow, CollaboratorText.CollaboratorValues(copy).Single().Record.Workflow);
    }

    [TestMethod]
    public void Fingerprint_BeatSurvivesSerialization()
    {
        var model = new StoryModel();
        var problem = new ProblemModel("Problem", model, null);
        problem.StructureBeats.Add(new StructureBeat("Hook", "It opens") { Guid = Guid.NewGuid() });
        CollaboratorText.Record(problem, "StructureBeats", Workflow, [0]);

        var copy = StoryElement.Deserialize(problem.Serialize());

        Assert.AreEqual(1, CollaboratorText.CollaboratorValues(copy).Count);
    }
}
