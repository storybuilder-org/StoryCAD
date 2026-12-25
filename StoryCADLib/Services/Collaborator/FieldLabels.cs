using StoryCADLib.Models.StoryWorld;
using StoryCADLib.ViewModels.Tools;

namespace StoryCADLib.Services.Collaborator;

/// <summary>
///     Collaborator #267: the name of a property as its form shows it, and the name of an item in a
///     property that holds items. Where a form has two fields with one name, the label says which.
/// </summary>
public static class FieldLabels
{
    private static readonly Dictionary<string, string> Shared = new()
    {
        ["Name"] = "Name", ["Notes"] = "Notes", ["Premise"] = "Premise",
        ["Protagonist"] = "Protagonist", ["Antagonist"] = "Antagonist", ["Outcome"] = "Outcome"
    };

    private static readonly Dictionary<StoryItemType, Dictionary<string, string>> ByType = new()
    {
        [StoryItemType.StoryOverview] = new()
        {
            ["Name"] = "Title", ["Description"] = "Story Idea", ["Concept"] = "Concept", ["StoryType"] = "Type",
            ["StoryGenre"] = "Genre", ["Viewpoint"] = "Viewpoint", ["ViewpointCharacter"] = "Viewpoint Character",
            ["LiteraryDevice"] = "Literary Technique", ["Voice"] = "Voice", ["Tense"] = "Tense", ["Style"] = "Style",
            ["Tone"] = "Tone", ["StructureNotes"] = "Structure Notes", ["StoryProblem"] = "Story Problem"
        },
        [StoryItemType.Problem] = new()
        {
            ["Description"] = "Story Question", ["ProblemType"] = "Problem Type", ["ConflictType"] = "Conflict Type",
            ["ProblemCategory"] = "Problem Category", ["Subject"] = "Subject", ["ProblemSource"] = "Problem Source",
            ["ProtGoal"] = "Protagonist: Goal", ["ProtMotive"] = "Protagonist: Motivation",
            ["ProtConflict"] = "Protagonist: Conflict", ["AntagGoal"] = "Antagonist: Goal",
            ["AntagMotive"] = "Antagonist: Motivation", ["AntagConflict"] = "Antagonist: Conflict",
            ["Method"] = "Method", ["Theme"] = "Theme", ["StructureTitle"] = "Beat Sheet",
            ["StructureDescription"] = "Beat Sheet Description", ["StructureBeats"] = "Beats"
        },
        [StoryItemType.Character] = new()
        {
            ["Role"] = "Role", ["StoryRole"] = "Story Role", ["Archetype"] = "Archetype",
            ["Description"] = "Character Sketch", ["Age"] = "Age", ["Sex"] = "Sex", ["CharHeight"] = "Height",
            ["Weight"] = "Weight", ["Eyes"] = "Eye Color", ["Hair"] = "Hair Color", ["Build"] = "Build",
            ["Complexion"] = "Complexion", ["Race"] = "Race", ["Nationality"] = "Nationality",
            ["Health"] = "General Health", ["PhysNotes"] = "Physical Notes", ["Appearance"] = "Appearance",
            ["RelationshipList"] = "Relationships", ["Flaw"] = "Flaw", ["BackStory"] = "Backstory",
            ["Economic"] = "Economic", ["Education"] = "Education", ["Ethnic"] = "Ethnic", ["Religion"] = "Religion",
            ["Enneagram"] = "Personality Type", ["Intelligence"] = "Intelligence", ["Values"] = "Values",
            ["Focus"] = "Focus", ["Abnormality"] = "Abnormality", ["PsychNotes"] = "Psych Notes",
            ["Adventurousness"] = "Adventurousness", ["Aggression"] = "Aggression", ["Confidence"] = "Confidence",
            ["Conscientiousness"] = "Conscientiousness", ["Creativity"] = "Creativity", ["Dominance"] = "Dominance",
            ["Enthusiasm"] = "Enthusiasm", ["Assurance"] = "Self Assurance", ["Sensitivity"] = "Sensitivity",
            ["Shrewdness"] = "Shrewdness", ["Sociability"] = "Sociability", ["Stability"] = "Stability",
            ["TraitList"] = "Traits"
        },
        [StoryItemType.Scene] = new()
        {
            ["Date"] = "Date", ["Time"] = "Time", ["ViewpointCharacter"] = "Viewpoint Character",
            ["Setting"] = "Setting", ["SceneType"] = "Scene Type", ["Description"] = "Scene Sketch",
            ["CastMembers"] = "Cast", ["ScenePurpose"] = "Purpose of Scene", ["ValueExchange"] = "Value Exchange",
            ["Events"] = "What Happens", ["Consequences"] = "The Consequence", ["Significance"] = "Why It Matters",
            ["Realization"] = "The Realization", ["ProtagEmotion"] = "Protagonist: Feelings",
            ["ProtagGoal"] = "Protagonist's Goal", ["Opposition"] = "Opposition",
            ["AntagEmotion"] = "Antagonist: Feelings", ["AntagGoal"] = "Antagonist's Goal",
            ["Emotion"] = "Emotional Response", ["Review"] = "Review and Thought", ["NewGoal"] = "New Goal"
        },
        [StoryItemType.Setting] = new()
        {
            ["Locale"] = "Locale", ["Season"] = "Season", ["Period"] = "Period", ["Lighting"] = "Lighting",
            ["Weather"] = "Weather", ["Temperature"] = "Temperature", ["Props"] = "Props",
            ["Description"] = "Setting Summary", ["Sights"] = "Sights", ["Sounds"] = "Sounds", ["Touch"] = "Touch",
            ["SmellTaste"] = "Smell/Taste"
        },
        [StoryItemType.StoryWorld] = new()
        {
            ["WorldType"] = "World Type", ["Description"] = "World tell", ["Ontology"] = "Ontology",
            ["WorldRelation"] = "World Relation", ["RuleTransparency"] = "Rule Transparency",
            ["ScaleOfDifference"] = "Scale of Difference", ["AgencySource"] = "Agency Source",
            ["ToneLogic"] = "Tone Logic", ["FoundingEvents"] = "Founding Events",
            ["MajorConflicts"] = "Major Conflicts", ["Eras"] = "Eras",
            ["TechnologicalShifts"] = "Technological Shifts", ["LostKnowledge"] = "Lost Knowledge",
            ["SystemType"] = "System Type", ["Source"] = "Source", ["Rules"] = "Rules",
            ["Limitations"] = "Limitations", ["Cost"] = "Cost", ["Practitioners"] = "Practitioners",
            ["SocialImpact"] = "Social Impact", ["Cultures"] = "Cultures", ["PhysicalWorlds"] = "Physical Worlds"
        }
    };

    /// <summary>True when the property has a label of its own.</summary>
    public static bool Has(StoryItemType type, string property) => Find(type, property) != null;

    /// <summary>The label of a property; its own name when it has no label.</summary>
    public static string For(StoryItemType type, string property) => Find(type, property) ?? property;

    /// <summary>
    ///     The property that a name stands for: the property's own name or its label. Null when the
    ///     name is neither.
    /// </summary>
    public static string PropertyNamed(StoryElement element, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || element == null)
            return null;
        name = name.Trim();
        if (Has(element.ElementType, name) && element.GetType().GetProperty(name) != null)
            return name;
        var labels = Shared.Concat(ByType.GetValueOrDefault(element.ElementType) ?? []);
        return labels.LastOrDefault(p => string.Equals(p.Value, name, StringComparison.OrdinalIgnoreCase)).Key;
    }

    /// <summary>The name of one item: the partner, trait, cast member, purpose, beat, culture or world.</summary>
    public static string ForItem(object item, StoryModel model) => item switch
    {
        string s => s,
        Guid guid => NameOf(guid, model),
        RelationshipModel relationship => NameOf(relationship.PartnerUuid, model),
        StructureBeat beat => beat.Title,
        CultureEntry culture => culture.Name,
        PhysicalWorldEntry world => world.Name,
        _ => string.Empty
    };

    private static string NameOf(Guid guid, StoryModel model) =>
        model?.StoryElements?.StoryElementGuids?.TryGetValue(guid, out var element) == true ? element.Name : string.Empty;

    private static string Find(StoryItemType type, string property)
    {
        if (property == null)
            return null;
        return ByType.GetValueOrDefault(type)?.GetValueOrDefault(property) ?? Shared.GetValueOrDefault(property);
    }
}
