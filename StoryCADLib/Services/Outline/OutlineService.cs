#pragma warning disable CS8632 // Nullable annotations used without nullable context
using System.Collections.ObjectModel;
using System.Text.Json;
using StoryCADLib.DAL;
using StoryCADLib.Services.Locking;
using StoryCADLib.Services.Search;
using StoryCADLib.ViewModels.Tools;

namespace StoryCADLib.Services.Outline;

/// <summary>
///     Service for interfacing with outlines at a low level.
/// </summary>
public class OutlineService
{
    private readonly ILogService _log = Ioc.Default.GetRequiredService<ILogService>();

    /// <summary>
    ///     Creates a new story model from a template.
    /// </summary>
    /// <param name="name">name of the outline, i.e. old man and the sea</param>
    /// <param name="author">Creator of the outline</param>
    /// <param name="selectedTemplateIndex">Legacy template index. Prefer the <see cref="OutlineTemplate"/> overload.</param>
    /// <returns>A story outline variable.</returns>
    internal Task<StoryModel> CreateModel(string name, string author, int selectedTemplateIndex)
        => CreateModel(name, author, (OutlineTemplate)selectedTemplateIndex);

    /// <summary>
    ///     Creates a new story model from a template.
    /// </summary>
    /// <param name="name">name of the outline, i.e. old man and the sea</param>
    /// <param name="author">Creator of the outline</param>
    /// <param name="template">The template to build the outline from.</param>
    /// <returns>A story outline variable.</returns>
    internal Task<StoryModel> CreateModel(string name, string author, OutlineTemplate template)
    {
        _log.Log(LogLevel.Info, $"Creating new model: {name} by {author} with template {template}");

        StoryModel model = new();

        var today = DateTime.Today.ToString("yyyy-MM-dd");
        OverviewModel overview = new(name, model, null)
        {
            DateCreated = today,
            DateModified = today, // a new outline's Last Changed is its creation date
            Author = author
        };
        model.ExplorerView.Add(overview.Node);

        TrashCanModel trash = new(model, null);
        model.TrashView.Add(trash.Node); // Add to TrashView instead of ExplorerView

        FolderModel narrative = new("Narrative View", model,
            StoryItemType.Folder, null);
        model.NarratorView.Add(narrative.Node);

        // branch on template type
        switch (template)
        {
            case OutlineTemplate.BlankOutline:
                break;

            case OutlineTemplate.OverviewAndStoryProblem:
            {
                StoryElement storyProblem = new ProblemModel("Story Problem", model, overview.Node);
                StoryElement storyProtag = new CharacterModel("Protagonist", model, storyProblem.Node);
                StoryElement storyAntag = new CharacterModel("Antagonist", model, storyProblem.Node);

                overview.StoryProblem = storyProblem.Uuid;
                var problem = (ProblemModel)storyProblem;
                problem.Protagonist = storyProtag.Uuid;
                problem.Antagonist = storyAntag.Uuid;
                problem.Premise =
                    """
                    Your [protagonist] in a situation [genre, setting] wants something [goal], which brings him
                    into [conflict] with a second character [antagonist]. After a series of conflicts [additional
                    problems], the final battle [climax scene] erupts, and the [protagonist] finally resolves the
                    conflict [outcome].
                    """;
                storyProblem.Node.IsExpanded = true;
                break;
            }

            case OutlineTemplate.Folders:
            {
                StoryElement problems = new FolderModel("Problems", model, StoryItemType.Folder, overview.Node);
                StoryElement characters = new FolderModel("Characters", model, StoryItemType.Folder, overview.Node);
                StoryElement settings = new FolderModel("Settings", model, StoryItemType.Folder, overview.Node);
                StoryElement scenes = new FolderModel("Scenes", model, StoryItemType.Folder, overview.Node);

                problems.Node.IsExpanded = true;
                characters.Node.IsExpanded = true;
                settings.Node.IsExpanded = true;
                scenes.Node.IsExpanded = true;
                break;
            }

            case OutlineTemplate.ExternalAndInternalProblems:
            {
                StoryElement external = new ProblemModel("External Problem", model, overview.Node);
                StoryElement protag = new CharacterModel("Protagonist", model, external.Node);
                StoryElement antag = new CharacterModel("Antagonist", model, external.Node);

                overview.StoryProblem = external.Uuid;
                var extProb = (ProblemModel)external;
                extProb.Name = "External Problem";
                extProb.Protagonist = protag.Uuid;
                extProb.Antagonist = antag.Uuid;
                extProb.Premise =
                    """
                    Your [protagonist] in a situation [genre, setting] wants something [goal], which brings him
                    into [conflict] with a second character [antagonist]. After a series of conflicts [additional
                    problems], the final battle [climax scene] erupts, and the [protagonist] finally resolves the
                    conflict [outcome].
                    """;
                external.Node.IsExpanded = true;

                StoryElement internalProb = new ProblemModel("Internal Problem", model, overview.Node);
                var intProb = (ProblemModel)internalProb;
                intProb.Protagonist = protag.Uuid;
                intProb.Antagonist = protag.Uuid;
                intProb.ConflictType = "Person vs. Self";
                intProb.Premise =
                    """
                    Your [protagonist] grapples with an [internal conflict] and is their own antagonist,
                    marred by self-doubt and fears or having a [goal] that masks this conflict rather than
                    a real need. The [climax scene] is often a moment of introspection in which he or she
                    makes a decision or discovery that resolves the internal conflict [outcome]. Resolving
                    this problem may enable your [protagonist] to resolve another (external) problem.
                    """;
                break;
            }

            case OutlineTemplate.ProtagonistAndAntagonist:
            {
                StoryElement protag = new CharacterModel("Protagonist", model, overview.Node);
                StoryElement antag = new CharacterModel("Antagonist", model, overview.Node);
                protag.Node.IsExpanded = true;

                StoryElement storyProblem = new ProblemModel("Story Problem", model, protag.Node);
                overview.StoryProblem = storyProblem.Uuid;
                var problem = (ProblemModel)storyProblem;
                problem.Protagonist = protag.Uuid;
                problem.Antagonist = antag.Uuid;
                problem.Premise =
                    """
                    Your [protagonist] in a situation [genre, setting] wants something [goal], which brings him
                    into [conflict] with a second character [antagonist]. After a series of conflicts [additional
                    problems], the final battle [climax scene] erupts, and the [protagonist] finally resolves the
                    conflict [outcome].
                    """;
                break;
            }

            case OutlineTemplate.ProblemsAndCharacters:
            {
                StoryElement problemsFolder = new FolderModel("Problems", model, StoryItemType.Folder, overview.Node);
                StoryElement charactersFolder =
                    new FolderModel("Characters", model, StoryItemType.Folder, overview.Node);
                StoryElement settingsFolder = new FolderModel("Settings", model, StoryItemType.Folder, overview.Node);
                StoryElement scenesFolder = new FolderModel("Scenes", model, StoryItemType.Folder, overview.Node);

                StoryElement external = new ProblemModel("External Problem", model, problemsFolder.Node);
                StoryElement protag = new CharacterModel("Protagonist", model, charactersFolder.Node);
                StoryElement antag = new CharacterModel("Antagonist", model, charactersFolder.Node);

                overview.StoryProblem = external.Uuid;
                var extProb = (ProblemModel)external;
                extProb.Name = "External Problem";
                extProb.Protagonist = protag.Uuid;
                extProb.Antagonist = antag.Uuid;
                extProb.Premise =
                    """
                    Your [protagonist] in a situation [genre, setting] wants something [goal], which brings him
                    into [conflict] with a second character [antagonist]. After a series of conflicts [additional
                    problems], the final battle [climax scene] erupts, and the [protagonist] finally resolves the
                    conflict [outcome].
                    """;
                external.Node.IsExpanded = true;
                settingsFolder.Node.IsExpanded = true;
                scenesFolder.Node.IsExpanded = true;

                StoryElement internalProb = new ProblemModel("Internal Problem", model, problemsFolder.Node);
                var intProb = (ProblemModel)internalProb;
                intProb.Protagonist = protag.Uuid;
                intProb.Antagonist = protag.Uuid;
                intProb.ConflictType = "Person vs. Self";
                intProb.Premise =
                    """
                    Your [protagonist] grapples with an [internal conflict] and is their own antagonist,
                    marred by self-doubt and fears or having a [goal] that masks this conflict rather than
                    a real need. The [climax scene] is often a moment of introspection in which he or she
                    makes a decision or discovery that resolves the internal conflict [outcome]. Resolving
                    this problem may enable your [protagonist] to resolve another (external) problem.
                    """;
                break;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(template));
        }

        // Collaborator #261: the template's seated Characters get their Story Role.
        foreach (var seatedProblem in model.StoryElements.OfType<ProblemModel>().ToList())
        {
            if (seatedProblem.Protagonist != Guid.Empty || seatedProblem.Antagonist != Guid.Empty)
                StoryRoleRule.ApplySeats(model, seatedProblem);
        }

        // Reset Changed flag after template creation
        // Template creation adds nodes which trigger change events, but a newly created model shouldn't be marked as changed
        model.Changed = false;

        _log.Log(LogLevel.Info, $"Model created, element count {model.StoryElements.Count}");
        return Task.FromResult(model);
    }


    /// <summary>
    ///     Writes the StoryModel JSON file to disk.
    ///     Returns true if write is successful or throws an exception.
    /// </summary>
    internal async Task<bool> WriteModel(StoryModel model, string file)
    {
        _log.Log(LogLevel.Info, $"Writing model to {file}");
        // Every save path (menu, auto-save, API, exit) stamps Last Changed here.
        if (model.ExplorerView.Count > 0
            && model.StoryElements.StoryElementGuids.TryGetValue(model.ExplorerView[0].Uuid, out var root)
            && root is OverviewModel overview)
        {
            overview.DateModified = DateTime.Today.ToString("yyyy-MM-dd");
        }

        var wtr = Ioc.Default.GetRequiredService<StoryIO>();
        await wtr.WriteStory(file, model);
        _log.Log(LogLevel.Info, "Model write success.");
        return true;
    }

    /// <summary>
    ///     Opens a StoryCAD Outline File.
    /// </summary>
    /// <param name="path">Path to Outline</param>
    /// <returns>StoryModel Object</returns>
    /// <exception cref="FileNotFoundException">Thrown if path doesn't exist.</exception>
    internal async Task<StoryModel> OpenFile(string path)
    {
        _log.Log(LogLevel.Info, $"Opening file {path}");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Cannot file Outline File: " + path);
        }

        var file = await StorageFile.GetFileFromPathAsync(path);
        var storyIO = Ioc.Default.GetRequiredService<StoryIO>();
        var model = await storyIO.ReadStory(file);
        _log.Log(LogLevel.Info, $"Opened model contains {model.StoryElements.Count} elements.");
        try
        {
            NormalizeStructure(model);
        }
        catch (Exception ex)
        {
            // The outline still opens; the structure lists stay as the file gave them.
            _log.LogException(LogLevel.Error, ex, "NormalizeStructure failed");
        }

        return model;
    }

    /// <summary>
    ///     Sets the current view type for the story model and updates the CurrentView accordingly.
    /// </summary>
    /// <param name="model">The StoryModel to update</param>
    /// <param name="viewType">The desired view type (Explorer or Narrator)</param>
    /// <exception cref="ArgumentNullException">Thrown when model is null</exception>
    /// <exception cref="ArgumentException">Thrown when viewType is invalid</exception>
    internal void SetCurrentView(StoryModel model, StoryViewType viewType)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }


        using (var serializationLock = new SerializationLock(_log))
        {
            switch (viewType)
            {
                case StoryViewType.ExplorerView:
                    model.CurrentView = model.ExplorerView;
                    model.CurrentViewType = StoryViewType.ExplorerView;
                    break;
                case StoryViewType.NarratorView:
                    model.CurrentView = model.NarratorView;
                    model.CurrentViewType = StoryViewType.NarratorView;
                    break;
                default:
                    throw new ArgumentException($"Unsupported view type: {viewType}", nameof(viewType));
            }

            _log.Log(LogLevel.Info, $"View switched to {viewType}");
        }
    }

    /// <summary>
    ///     Adds a new StoryElement to the StoryModel.
    /// </summary>
    /// <param name="model">StoryModel we are using</param>
    /// <param name="typeToAdd">Type of StoryElement that should be created</param>
    /// <param name="parent">Parent of the node we are creating</param>
    /// <returns>Newly created StoryElement</returns>
    internal StoryElement AddStoryElement(StoryModel model, StoryItemType typeToAdd, StoryNodeItem parent)
    {
        _log.Log(LogLevel.Info, "AddStoryElement called.");
        if (parent == null)
        {
            throw new ArgumentNullException(nameof(parent));
        }

        if (model == null || model.StoryElements.Count == 0)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (StoryNodeItem.RootNodeType(parent) == StoryItemType.TrashCan)
        {
            throw new InvalidOperationException("Cannot add a new node to the Trash Can.");
        }

        // StoryWorld is a singleton - only one per story
        if (typeToAdd == StoryItemType.StoryWorld && StoryWorldExists(model))
        {
            _log.Log(LogLevel.Warn, "StoryWorld already exists - only one allowed per story");
            return null;
        }

        StoryElement newElement = typeToAdd switch
        {
            StoryItemType.Folder => new FolderModel("New Folder",model,StoryItemType.Folder, parent),
            StoryItemType.Section => new FolderModel("New Section", model, StoryItemType.Folder, parent),
            StoryItemType.Problem => new ProblemModel(model, parent),
            StoryItemType.Character => new CharacterModel(model, parent),
            StoryItemType.Setting => new SettingModel(model, parent),
            StoryItemType.Scene => new SceneModel(model, parent),
            StoryItemType.Web => new WebModel(model, parent),
            StoryItemType.Notes => new FolderModel("New Note", model, StoryItemType.Notes, parent),
            StoryItemType.StoryWorld => new StoryWorldModel(model, parent),
            _ => throw new InvalidOperationException("Cannot add a new element of type " + typeToAdd)
        };
        _log.Log(LogLevel.Info, "AddStoryElement completed.");
        return newElement;
    }

    /// <summary>
    ///     Checks if a StoryWorld element already exists in the model.
    ///     StoryWorld is a singleton - only one per story.
    /// </summary>
    /// <param name="model">The StoryModel to check</param>
    /// <returns>True if a StoryWorld exists, false otherwise</returns>
    internal bool StoryWorldExists(StoryModel model)
    {
        return model.StoryElements.Any(e => e.ElementType == StoryItemType.StoryWorld);
    }

    /// <summary>
    ///     Finds if an element can be safely deleted.
    /// </summary>
    internal List<StoryElement> FindElementReferences(StoryModel model, Guid elementGuid)
    {
        _log.Log(LogLevel.Info, $"FindElementReferences called for element {elementGuid}.");

        // Use GetByGuid with the model parameter for stateless operation
        var elementToDelete = StoryElement.GetByGuid(elementGuid, model);

        if (elementToDelete == null || elementToDelete.Node == null)
        {
            _log.Log(LogLevel.Warn, $"Element {elementGuid} not found or has no associated Node.");
            return new List<StoryElement>();
        }

        if (StoryNodeItem.RootNodeType(elementToDelete.Node) == StoryItemType.TrashCan)
        {
            throw new InvalidOperationException("Cannot delete a node from the Trash Can.");
        }

        if (elementToDelete.Node.IsRoot)
        {
            throw new InvalidOperationException("Cannot delete a root node.");
        }

        List<StoryElement> foundNodes = new();
        foreach (var element in model.StoryElements)
        {
            // Skip checking the element against itself
            if (element.Uuid == elementGuid)
            {
                continue;
            }

            if (Ioc.Default.GetRequiredService<SearchService>().SearchUuid(element.Node, elementGuid, model))
            {
                foundNodes.Add(element);
            }
        }

        _log.Log(LogLevel.Info, $"FindElementReferences completed. Found {foundNodes.Count} references.");
        return foundNodes;
    }

    /// <summary>
    ///     Removes a reference to an element from the StoryModel.
    /// </summary>
    /// <param name="elementToRemove">Element you are removing references to</param>
    /// <param name="model">StoryModel you are updating</param>
    /// <returns>bool indicating success</returns>
    internal bool RemoveReferenceToElement(Guid elementToRemove, StoryModel model)
    {
        _log.Log(LogLevel.Info, $"RemoveReferenceToElement called for element {elementToRemove}.");
        if (elementToRemove == Guid.Empty)
        {
            throw new ArgumentNullException(nameof(elementToRemove));
        }

        if (model == null || model.StoryElements.Count == 0)
        {
            throw new ArgumentNullException(nameof(model));
        }

        foreach (var element in model.StoryElements)
        {
            Ioc.Default.GetRequiredService<SearchService>()
                .SearchUuid(element.Node, elementToRemove, model, true);
        }

        _log.Log(LogLevel.Info, "RemoveReferenceToElement completed.");
        return true;
    }


    /// <summary>
    ///     Adds a relationship between two elements.
    /// </summary>
    /// <param name="Model">StoryModel</param>
    /// <param name="source">Character you want to add relationship to.</param>
    /// <param name="recipient">Relationship character is with</param>
    /// <param name="desc">Short RelationType (the "is a ___ to" slot)</param>
    /// <param name="mirror">Create same relationship on recipient</param>
    /// <param name="trait">Dyad Trait</param>
    /// <param name="attitude">Dyad Attitude</param>
    /// <param name="notes">Relationship Notes (plain text)</param>
    /// <returns></returns>
    internal bool AddRelationship(
        StoryModel Model, Guid source, Guid recipient, string desc, bool mirror = false,
        string trait = "", string attitude = "", string notes = "")
    {
        _log.Log(LogLevel.Info, $"AddRelationship called from {source} to {recipient}.");
        if (source == Guid.Empty)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (recipient == Guid.Empty)
        {
            throw new ArgumentNullException(nameof(recipient));
        }

        var sourceElement = Model.StoryElements.StoryElementGuids[source];
        var recipientElement = Model.StoryElements.StoryElementGuids[recipient];

        if (sourceElement.ElementType != StoryItemType.Character)
        {
            throw new InvalidOperationException("Source must be a character.");
        }

        if (recipientElement.ElementType != StoryItemType.Character)
        {
            throw new InvalidOperationException("Recipient must be a character.");
        }

        // Check for duplicate relationship before adding
        var sourceCharacter = (CharacterModel)sourceElement;
        foreach (var existingRel in sourceCharacter.RelationshipList)
        {
            if (existingRel.PartnerUuid == recipient &&
                existingRel.RelationType == desc &&
                existingRel.Trait == string.Empty &&
                existingRel.Attitude == string.Empty)
            {
                _log.Log(LogLevel.Info, $"Duplicate relationship from {source} to {recipient} not added.");
                return true; // Return true but don't add duplicate
            }
        }

        RelationshipModel relationship = BuildRelationship(recipient, recipientElement, desc, trait, attitude, notes);
        sourceCharacter.RelationshipList.Add(relationship);
        Model.Changed = true;

        if (mirror)
        {
            // Check for duplicate in mirror relationship too
            var recipientCharacter = (CharacterModel)recipientElement;
            var mirrorExists = false;
            foreach (var existingRel in recipientCharacter.RelationshipList)
            {
                if (existingRel.PartnerUuid == source &&
                    existingRel.RelationType == desc &&
                    existingRel.Trait == string.Empty &&
                    existingRel.Attitude == string.Empty)
                {
                    mirrorExists = true;
                    break;
                }
            }

            if (!mirrorExists)
            {
                RelationshipModel mirrorRelationship = BuildRelationship(
                    source, sourceElement, desc, trait, attitude, notes);
                recipientCharacter.RelationshipList.Add(mirrorRelationship);
            }
        }

        _log.Log(LogLevel.Info, $"AddRelationship completed from {source} to {recipient}.");
        return true;
    }

    private static RelationshipModel BuildRelationship(
        Guid partnerUuid, StoryElement partner, string relationType,
        string trait, string attitude, string notes) =>
        new(partnerUuid, relationType ?? string.Empty)
        {
            Partner = partner,
            Trait = trait ?? string.Empty,
            Attitude = attitude ?? string.Empty,
            Notes = notes ?? string.Empty
        };

    /// <summary>
    ///     Adds a new cast member to a scene.
    /// </summary>
    /// <param name="Model">The story model containing the elements.</param>
    /// <param name="source">Scene element you are adding the cast member to.</param>
    /// <param name="castMember">Cast member you want to add.</param>
    /// <returns>True if the cast member was added successfully.</returns>
    internal bool AddCastMember(StoryModel Model, StoryElement source, Guid castMember)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        _log.Log(LogLevel.Info, $"AddCastMember called for cast member {castMember} on source {source.Uuid}.");

        if (castMember == Guid.Empty)
        {
            throw new ArgumentNullException(nameof(castMember));
        }

        if (source.ElementType != StoryItemType.Scene)
        {
            throw new InvalidOperationException("Source must be a scene.");
        }

        var character = Model.StoryElements.StoryElementGuids[castMember];
        if (character.ElementType != StoryItemType.Character)
        {
            throw new InvalidOperationException("castMember must be a character.");
        }

        if (((SceneModel)source).CastMembers.Contains(castMember))
        {
            _log.Log(LogLevel.Info, $"AddCastMember completed: cast member {castMember} already exists.");
            return true;
        }

        ((SceneModel)source).CastMembers.Add(castMember);
        Model.Changed = true;
        _log.Log(LogLevel.Info, $"AddCastMember completed for cast member {castMember}.");
        return true;
    }

    /// <summary>
    ///     Resolves the <see cref="StoryImage"/> list an element stores its attached
    ///     pictures in, or null when the element type does not support images.
    ///     Images live on Character, Setting, Scene, and Notes elements; a
    ///     <see cref="FolderModel"/> that is a plain Folder/Section (not Notes)
    ///     deliberately has no Images tab.
    /// </summary>
    private static List<StoryImage> GetImageList(StoryElement source) => source switch
    {
        CharacterModel character => character.Images,
        SettingModel setting => setting.Images,
        SceneModel scene => scene.Images,
        FolderModel { ElementType: StoryItemType.Notes } notes => notes.Images,
        _ => null
    };

    /// <summary>
    ///     Attaches an image to a story element. Validated/logged entry point for the
    ///     API, mirroring <see cref="AddCastMember"/>; the editing UI mutates its
    ///     gallery snapshot directly instead. Adding by a duplicate
    ///     <see cref="StoryImage.Id"/> is a no-op (returns true, like AddCastMember).
    /// </summary>
    /// <param name="model">The story model that owns the element (marked changed on success).</param>
    /// <param name="source">The element to attach the image to.</param>
    /// <param name="image">The image to attach; must have a non-empty Id.</param>
    /// <returns>True if the image was added or already present.</returns>
    internal bool AddImage(StoryModel model, StoryElement source, StoryImage image)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        _log.Log(LogLevel.Info, $"AddImage called on source {source.Uuid}.");

        if (image == null)
        {
            throw new ArgumentNullException(nameof(image));
        }

        if (image.Id == Guid.Empty)
        {
            throw new ArgumentException("Image Id must not be empty.", nameof(image));
        }

        if (string.IsNullOrEmpty(image.ImageData))
        {
            throw new ArgumentException("Image ImageData must not be empty.", nameof(image));
        }

        var images = GetImageList(source);
        if (images == null)
        {
            throw new InvalidOperationException("Element does not support images.");
        }

        if (images.Any(existing => existing.Id == image.Id))
        {
            _log.Log(LogLevel.Info, $"AddImage: image {image.Id} already present; not added.");
            return true;
        }

        images.Add(image);
        model.Changed = true;
        _log.Log(LogLevel.Info, $"AddImage completed for image {image.Id}.");
        return true;
    }

    /// <summary>
    ///     Removes the image with the given Id from a story element.
    /// </summary>
    /// <param name="model">The story model that owns the element (marked changed on removal).</param>
    /// <param name="source">The element to remove the image from.</param>
    /// <param name="imageId">The Id of the image to remove.</param>
    /// <returns>True if an image was removed; false if no image had that Id.</returns>
    internal bool RemoveImage(StoryModel model, StoryElement source, Guid imageId)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        _log.Log(LogLevel.Info, $"RemoveImage called for image {imageId} on source {source.Uuid}.");

        if (imageId == Guid.Empty)
        {
            throw new ArgumentException("Image id must not be empty.", nameof(imageId));
        }

        var images = GetImageList(source);
        if (images == null)
        {
            throw new InvalidOperationException("Element does not support images.");
        }

        var existing = images.FirstOrDefault(image => image.Id == imageId);
        if (existing == null)
        {
            _log.Log(LogLevel.Info, $"RemoveImage: image {imageId} not found.");
            return false;
        }

        images.Remove(existing);
        model.Changed = true;
        _log.Log(LogLevel.Info, $"RemoveImage completed for image {imageId}.");
        return true;
    }

    /// <summary>
    ///     Updates the caption of the image with the given Id on a story element.
    ///     A null caption is stored as an empty string, matching the StoryImage default.
    /// </summary>
    /// <param name="model">The story model that owns the element (marked changed on update).</param>
    /// <param name="source">The element whose image caption is being updated.</param>
    /// <param name="imageId">The Id of the image to update.</param>
    /// <param name="caption">The new caption.</param>
    /// <returns>True if the caption was updated; false if no image had that Id.</returns>
    internal bool UpdateImageCaption(StoryModel model, StoryElement source, Guid imageId, string caption)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        _log.Log(LogLevel.Info, $"UpdateImageCaption called for image {imageId} on source {source.Uuid}.");

        if (imageId == Guid.Empty)
        {
            throw new ArgumentException("Image id must not be empty.", nameof(imageId));
        }

        var images = GetImageList(source);
        if (images == null)
        {
            throw new InvalidOperationException("Element does not support images.");
        }

        var existing = images.FirstOrDefault(image => image.Id == imageId);
        if (existing == null)
        {
            _log.Log(LogLevel.Info, $"UpdateImageCaption: image {imageId} not found.");
            return false;
        }

        existing.Caption = caption ?? string.Empty;
        model.Changed = true;
        _log.Log(LogLevel.Info, $"UpdateImageCaption completed for image {imageId}.");
        return true;
    }

    internal SceneModel ConvertProblemToScene(StoryModel model, ProblemModel problem)
    {
        _log.Log(LogLevel.Info, $"ConvertProblemToScene called for {problem.Uuid}.");

        var parent = problem.Node.Parent;
        var index = parent.Children.IndexOf(problem.Node);

        // remove the old node from the tree
        parent.Children.RemoveAt(index);

        // create the new scene and insert it in the same slot
        var scene = new SceneModel(model, parent); // ctor adds its node to parent
        parent.Children.Remove(scene.Node); // detach the auto-added node
        parent.Children.Insert(index, scene.Node); // re-insert at original position

        // preserve identifiers
        scene.Name = problem.Name;
        scene.Uuid = problem.Uuid;
        scene.Node.Uuid = problem.Node.Uuid;

        // preserve node state
        scene.Node.IsExpanded = problem.Node.IsExpanded;
        scene.Node.IsSelected = problem.Node.IsSelected;

        // move any children
        foreach (var child in problem.Node.Children.ToList())
        {
            scene.Node.Children.Add(child);
            child.Parent = scene.Node;
        }

        model.StoryElements.StoryElementGuids.Remove(problem.Uuid);


        scene.Protagonist = problem.Protagonist;
        scene.ProtagGoal = problem.ProtGoal;
        scene.Antagonist = problem.Antagonist;
        scene.AntagGoal = problem.AntagGoal;
        scene.Opposition = problem.ProtConflict;
        scene.Outcome = problem.Outcome;
        scene.Notes = problem.Notes;

        // clean up model references
        model.ExplorerView.Remove(problem.Node); // mirrors the reverse conversion
        // delete every element whose Uuid matches problem.Uuid
        for (var i = model.StoryElements.Count - 1; i >= 0; i--)
        {
            if (model.StoryElements[i].Uuid == problem.Uuid)
            {
                model.StoryElements.RemoveAt(i);
            }
        }

        model.StoryElements.Add(scene); // register the new element

        model.ExplorerView.Remove(problem.Node);
        scene.Node.Parent.IsExpanded = true; // expand the parent node
        scene.Name = problem.Name;
        scene.Node.Name = problem.Name;
        model.Changed = true;
        _log.Log(LogLevel.Info, $"ConvertProblemToScene completed for {scene.Uuid}.");
        return scene;
    }


    /// <summary>
    ///     Convert a Scene element to a Problem element.
    /// </summary>
    internal ProblemModel ConvertSceneToProblem(StoryModel model, SceneModel scene)
    {
        _log.Log(LogLevel.Info, $"ConvertSceneToProblem called for {scene.Uuid}.");

        var parent = scene.Node.Parent;
        var index = parent.Children.IndexOf(scene.Node);

        // remove the old scene node from the tree
        parent.Children.RemoveAt(index);

        // create the replacement problem and put it back in the same slot
        var problem = new ProblemModel(model, parent); // ctor appends its node
        parent.Children.Remove(problem.Node); // detach
        parent.Children.Insert(index, problem.Node); // re-insert at original pos

        // preserve identifiers
        problem.Uuid = scene.Uuid;
        problem.Node.Uuid = scene.Node.Uuid;

        // preserve node state
        problem.Node.IsExpanded = scene.Node.IsExpanded;
        problem.Node.IsSelected = scene.Node.IsSelected;

        // move children
        foreach (var child in scene.Node.Children.ToList())
        {
            problem.Node.Children.Add(child);
            child.Parent = problem.Node;
        }

        model.StoryElements.StoryElementGuids.Remove(scene.Uuid);

        // copy basic fields
        problem.Protagonist = scene.Protagonist;
        problem.ProtGoal = scene.ProtagGoal;
        problem.Antagonist = scene.Antagonist;
        problem.AntagGoal = scene.AntagGoal;
        problem.ProtConflict = scene.Opposition;
        problem.Outcome = scene.Outcome;
        problem.Notes = scene.Notes;

        // Collaborator #261: the copied seats give their Characters a Story Role.
        StoryRoleRule.ApplySeats(model, problem);

        // clean up model references
        model.StoryElements.Remove(scene);
        for (var i = model.StoryElements.Count - 1; i >= 0; i--)
        {
            if (model.StoryElements[i].Uuid == scene.Uuid)
            {
                model.StoryElements.RemoveAt(i);
            }
        }

        model.ExplorerView.Remove(scene.Node); // mirrors the reverse conversion
        model.StoryElements.Add(problem); // register the new element

        model.ExplorerView.Remove(scene.Node);
        problem.Name = scene.Name;
        problem.Node.Name = scene.Name;
        scene.Node.Parent.IsExpanded = true; // expand the parent node
        model.Changed = true;
        _log.Log(LogLevel.Info, $"ConvertSceneToProblem completed for {problem.Uuid}.");
        return problem;
    }

    /// <summary>
    ///     Assigns an element to a beat in a ProblemModel.
    /// </summary>
    /// <param name="Model">StoryModel</param>
    /// <param name="Parent">Problem Element that contains the beatsheet you wish to bind to</param>
    /// <param name="Index">Index of beat you are binding to</param>
    /// <param name="DesiredBind">Guid of Element you want to bind to, MUST be scene or problem element</param>
    internal void AssignElementToBeat(StoryModel Model, ProblemModel Parent, int Index, Guid DesiredBind)
    {
        //Check params
        if (Model == null)
        {
            throw new ArgumentNullException(nameof(Model));
        }

        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        if (DesiredBind == Guid.Empty)
        {
            throw new ArgumentNullException(nameof(DesiredBind));
        }

        //Check Index is valid
        if (Index < 0 || Index >= Parent.StructureBeats.Count)
        {
            throw new InvalidOperationException("Index is out of bounds.");
        }

        //Get desired bind element
        if (!Model.StoryElements.StoryElementGuids.TryGetValue(DesiredBind, out var DesiredBindElement))
        {
            throw new NullReferenceException($"GUID: {DesiredBind} does not exist within StoryModel");
        }

        //Check we are binding the correct element type
        if (DesiredBindElement.ElementType != StoryItemType.Problem &&
            DesiredBindElement.ElementType != StoryItemType.Scene)
        {
            throw new InvalidOperationException("You can only bind Scene or Problem Elements.");
        }

        //Checks for a Problem: not itself, not the Story Problem
        ProblemModel boundProblem = null;
        if (DesiredBindElement.ElementType == StoryItemType.Problem)
        {
            boundProblem = (ProblemModel)DesiredBindElement;

            //Cannot assign a problem to itself
            if (boundProblem.Uuid == Parent.Uuid)
            {
                throw new InvalidOperationException("Cannot assign a Problem as a beat on itself.");
            }

            //Cannot assign the Story Problem to any beat
            var overview = Model.StoryElements.OfType<OverviewModel>().FirstOrDefault();
            if (overview != null && boundProblem.Uuid == overview.StoryProblem)
            {
                throw new InvalidOperationException("Cannot assign the Story Problem to a beat.");
            }

            //Cannot put a Problem in a Problem that is under it
            if (IsUnder(Model, Parent, boundProblem))
            {
                throw new InvalidOperationException("Cannot put a Problem in its own descendant.");
            }
        }

        var old = Parent.StructureBeats[Index].Guid;
        if (old == DesiredBind)
        {
            return;
        }

        //A Problem belongs to one Problem and is on one beat.
        //A Scene has no such check: it can be on many beats and in many Problems.
        if (boundProblem != null)
        {
            RemoveFromOtherProblems(Model, Parent, DesiredBind);
            foreach (var beat in Parent.StructureBeats.Where(b => b.Guid == DesiredBind))
            {
                beat.Guid = Guid.Empty;
            }
        }

        //Bind
        Parent.StructureBeats[Index].Guid = DesiredBind;
        if (!Parent.StructureElements.Contains(DesiredBind))
        {
            Parent.StructureElements.Add(DesiredBind);
        }

        if (boundProblem != null)
        {
            boundProblem.BoundStructure = Parent.Uuid;
        }

        //The element that the beat had stays in the Problem, on no beat
        if (old != Guid.Empty)
        {
            LeaveBeat(Parent, old);
        }
    }

    /// <summary>
    ///     Checks if a Problem is already assigned as a beat elsewhere.
    ///     Returns the containing ProblemModel if so, null if not.
    /// </summary>
    internal ProblemModel GetExistingBeatAssignment(ProblemModel problem)
    {
        if (problem.BoundStructure == Guid.Empty)
            return null;

        var appState = Ioc.Default.GetRequiredService<AppState>();
        if (appState.CurrentDocument == null)
            return null;

        if (appState.CurrentDocument.Model.StoryElements.StoryElementGuids.TryGetValue(problem.BoundStructure, out var element) &&
            element is ProblemModel containingProblem)
        {
            return containingProblem;
        }

        return null;
    }

    /// <summary>
    ///     Takes the element off a beat. The element stays a structure element of the Problem, on no beat.
    /// </summary>
    /// <param name="Model">Story model</param>
    /// <param name="Parent">Problem Element with beatsheet</param>
    /// <param name="Index">Index you want to unbind from</param>
    internal void UnasignBeat(StoryModel Model, ProblemModel Parent, int Index)
    {
        //Check params
        if (Model == null)
        {
            throw new ArgumentNullException(nameof(Model));
        }

        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        //Check Index is valid
        if (Index < 0 || Index >= Parent.StructureBeats.Count)
        {
            throw new InvalidOperationException("Index is out of bounds.");
        }

        //unbind. The element stays in the Problem, on no beat.
        var old = Parent.StructureBeats[Index].Guid;
        Parent.StructureBeats[Index].Guid = Guid.Empty;
        if (old != Guid.Empty)
        {
            LeaveBeat(Parent, old);
        }
    }

    /// <summary>
    ///     Add beat to a ProblemModel.
    /// </summary>
    /// <param name="Parent">The problem model to add the beat to.</param>
    /// <param name="Title">The title of the beat.</param>
    /// <param name="Description">The description of the beat.</param>
    /// <exception cref="ArgumentNullException">Thrown when Parent is null.</exception>
    internal void CreateBeat(ProblemModel Parent, string Title, string Description)
    {
        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        //Create and add beat.
        Parent.StructureBeats.Add(new StructureBeat(Title, Description));
    }

    /// <summary>
    ///     Deletes a beat.
    /// </summary>
    /// <param name="Model">The story model containing the elements.</param>
    /// <param name="Parent">The problem model containing the beat.</param>
    /// <param name="Index">The index of the beat to delete.</param>
    /// <param name="keepElement">
    ///     True: the element of the beat stays in the Problem, on no beat.
    ///     False: the element leaves the Problem, unless another beat of the Problem has it.
    /// </param>
    internal void DeleteBeat(StoryModel Model, ProblemModel Parent, int Index, bool keepElement = true)
    {
        if (Model == null)
        {
            throw new ArgumentNullException(nameof(Model));
        }

        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        if (Index < 0 || Index >= Parent.StructureBeats.Count)
        {
            throw new ArgumentOutOfRangeException("Index is invalid");
        }

        var old = Parent.StructureBeats[Index].Guid;
        Parent.StructureBeats.RemoveAt(Index);
        if (old == Guid.Empty)
        {
            return;
        }

        if (keepElement)
        {
            LeaveBeat(Parent, old);
        }
        else if (Parent.StructureBeats.All(b => b.Guid != old))
        {
            RemoveMember(Model, Parent, old);
        }
    }

    /// <summary>
    ///     Sets basic information about the beat sheet/creates a new one.
    ///     If one exists, its beats are replaced. The elements that were on the beats
    ///     stay in the Problem, on no beat, in the sequence of the beats.
    /// </summary>
    /// <param name="Model">The story model containing the elements.</param>
    /// <param name="Parent">Problem element you are trying to add the beat sheet to.</param>
    /// <param name="Description">Description of your beat sheet, i.e. what is its structure?</param>
    /// <param name="Title">
    ///     This is the title of your beat sheet.
    ///     If it is not "Custom Beat Sheet" it will not be editable within the StoryCAD app.
    /// </param>
    /// <param name="Beats">Beats that this sheet will contain, can be added later. Each beat starts empty.</param>
    public void SetBeatSheet(StoryModel Model, ProblemModel Parent, string Description,
        string Title, ObservableCollection<StructureBeat> Beats = null)
    {
        var onBeats = Parent.StructureBeats
            .Select(b => b.Guid)
            .Where(g => g != Guid.Empty)
            .Distinct()
            .ToList();

        //Keep the collection object: each screen that shows this Problem has it.
        Parent.StructureBeats.Clear();
        foreach (var guid in onBeats)
        {
            LeaveBeat(Parent, guid);
        }

        Parent.StructureTitle = Title;
        Parent.StructureDescription = Description;

        if (Beats == null)
        {
            return;
        }

        foreach (var beat in Beats.ToList())
        {
            beat.Guid = Guid.Empty;
            Parent.StructureBeats.Add(beat);
        }
    }

    #region Structure elements (issue #1546)

    /// <summary>
    ///     True when the element is in the trash.
    /// </summary>
    internal bool IsInTrash(StoryElement element) =>
        element?.Node != null && StoryNodeItem.RootNodeType(element.Node) == StoryItemType.TrashCan;

    /// <summary>
    ///     Called when an element is taken off a beat. If no beat of the Problem has the element,
    ///     the element moves to the end of the list, so the newest element on no beat is last.
    /// </summary>
    private static void LeaveBeat(ProblemModel parent, Guid element)
    {
        if (parent.StructureBeats.Any(b => b.Guid == element))
        {
            return;
        }

        if (parent.StructureElements.Remove(element))
        {
            parent.StructureElements.Add(element);
        }
    }

    /// <summary>
    ///     Takes an element out of a Problem: off each beat and out of the list.
    /// </summary>
    private static void RemoveMember(StoryModel model, ProblemModel parent, Guid element)
    {
        foreach (var beat in parent.StructureBeats.Where(b => b.Guid == element))
        {
            beat.Guid = Guid.Empty;
        }

        if (!parent.StructureElements.Remove(element))
        {
            return;
        }

        if (model.StoryElements.StoryElementGuids.TryGetValue(element, out var removed) &&
            removed is ProblemModel problem)
        {
            problem.BoundStructure = Guid.Empty;
        }
    }

    /// <summary>
    ///     Takes a Problem out of each Problem but one. The search reads the lists and not BoundStructure,
    ///     because the trash clears BoundStructure of the children of a trashed Problem.
    /// </summary>
    private static void RemoveFromOtherProblems(StoryModel model, ProblemModel parent, Guid element)
    {
        foreach (var other in model.StoryElements.OfType<ProblemModel>().ToList())
        {
            if (other.Uuid != parent.Uuid && other.StructureElements != null &&
                other.StructureElements.Contains(element))
            {
                RemoveMember(model, other, element);
            }
        }
    }

    /// <summary>
    ///     True when <paramref name="problem" /> is under <paramref name="candidate" />: the walk
    ///     up from <paramref name="problem" /> through each BoundStructure reaches the candidate.
    ///     A file from before issue #1546 can hold a loop, so the walk stops at a Problem it has seen.
    /// </summary>
    private static bool IsUnder(StoryModel model, ProblemModel problem, ProblemModel candidate)
    {
        var seen = new HashSet<Guid>();
        var parent = problem.BoundStructure;
        while (parent != Guid.Empty)
        {
            if (parent == candidate.Uuid)
            {
                return true;
            }

            if (!seen.Add(parent))
            {
                return false;
            }

            parent = model.StoryElements.StoryElementGuids.TryGetValue(parent, out var next) && next is ProblemModel p
                ? p.BoundStructure
                : Guid.Empty;
        }

        return false;
    }

    /// <summary>
    ///     Gives a Scene or a Problem to a Problem, on no beat.
    /// </summary>
    /// <param name="Model">The story model containing the elements.</param>
    /// <param name="Parent">The Problem that gets the element.</param>
    /// <param name="Element">The GUID of a Scene or a Problem.</param>
    internal void AddStructureElement(StoryModel Model, ProblemModel Parent, Guid Element)
    {
        if (Model == null)
        {
            throw new ArgumentNullException(nameof(Model));
        }

        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        if (!Model.StoryElements.StoryElementGuids.TryGetValue(Element, out var element))
        {
            throw new NullReferenceException($"GUID: {Element} does not exist within StoryModel");
        }

        if (element.ElementType != StoryItemType.Problem && element.ElementType != StoryItemType.Scene)
        {
            throw new InvalidOperationException("You can only bind Scene or Problem Elements.");
        }

        if (Element == Parent.Uuid)
        {
            throw new InvalidOperationException("Cannot assign a Problem as a beat on itself.");
        }

        var overview = Model.StoryElements.OfType<OverviewModel>().FirstOrDefault();
        if (overview != null && Element == overview.StoryProblem)
        {
            throw new InvalidOperationException("Cannot assign the Story Problem to a beat.");
        }

        if (element is ProblemModel candidate && IsUnder(Model, Parent, candidate))
        {
            throw new InvalidOperationException("Cannot put a Problem in its own descendant.");
        }

        if (Parent.StructureElements.Contains(Element))
        {
            return;
        }

        if (element is ProblemModel problem)
        {
            RemoveFromOtherProblems(Model, Parent, Element);
            Parent.StructureElements.Add(Element);
            problem.BoundStructure = Parent.Uuid;
            return;
        }

        Parent.StructureElements.Add(Element);
    }

    /// <summary>
    ///     Takes a Scene or a Problem out of a Problem, and off each beat of that Problem.
    /// </summary>
    internal void RemoveStructureElement(StoryModel Model, ProblemModel Parent, Guid Element)
    {
        if (Model == null)
        {
            throw new ArgumentNullException(nameof(Model));
        }

        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        RemoveMember(Model, Parent, Element);
    }

    /// <summary>
    ///     Moves the element of one beat to another beat of the same Problem.
    ///     The element that the other beat had stays in the Problem, on no beat.
    /// </summary>
    internal void MoveBeatElement(StoryModel Model, ProblemModel Parent, int FromIndex, int ToIndex)
    {
        if (Model == null)
        {
            throw new ArgumentNullException(nameof(Model));
        }

        if (Parent == null)
        {
            throw new ArgumentNullException(nameof(Parent));
        }

        if (FromIndex < 0 || FromIndex >= Parent.StructureBeats.Count ||
            ToIndex < 0 || ToIndex >= Parent.StructureBeats.Count)
        {
            throw new InvalidOperationException("Index is out of bounds.");
        }

        var moved = Parent.StructureBeats[FromIndex].Guid;
        if (FromIndex == ToIndex || moved == Guid.Empty)
        {
            return;
        }

        var old = Parent.StructureBeats[ToIndex].Guid;
        Parent.StructureBeats[FromIndex].Guid = Guid.Empty;
        Parent.StructureBeats[ToIndex].Guid = moved;
        if (old != Guid.Empty && old != moved)
        {
            LeaveBeat(Parent, old);
        }
    }

    /// <summary>
    ///     The structure elements of a Problem that none of its beats has, in the sequence of the list.
    /// </summary>
    internal IReadOnlyList<Guid> GetElementsOnNoBeat(ProblemModel Parent)
    {
        var onBeats = new HashSet<Guid>(Parent.StructureBeats.Select(b => b.Guid));
        return Parent.StructureElements.Where(g => !onBeats.Contains(g)).ToList();
    }

    /// <summary>
    ///     Tells how the structure uses an element. A Problem in the trash does not count.
    /// </summary>
    internal StructureUse GetStructureUse(StoryModel Model, Guid Element)
    {
        var used = false;
        foreach (var problem in Model.StoryElements.OfType<ProblemModel>())
        {
            if (IsInTrash(problem))
            {
                continue;
            }

            if (problem.StructureBeats != null && problem.StructureBeats.Any(b => b.Guid == Element))
            {
                return StructureUse.OnBeat;
            }

            if (problem.StructureElements != null && problem.StructureElements.Contains(Element))
            {
                used = true;
            }
        }

        return used ? StructureUse.OnNoBeat : StructureUse.NotUsed;
    }

    /// <summary>
    ///     Makes the structure lists of an outline agree with its beats. OpenFile calls it.
    ///     A file from before issue #1546 has no lists: each Problem gets the elements that are on its beats.
    ///     It does not set Changed, and it does not change a beat or a beat sheet.
    /// </summary>
    internal void NormalizeStructure(StoryModel Model)
    {
        var problems = Model.StoryElements.OfType<ProblemModel>().ToList();
        foreach (var problem in problems)
        {
            problem.StructureElements ??= new List<Guid>();
            problem.StructureBeats ??= new ObservableCollection<StructureBeat>();

            var kept = new List<Guid>();
            foreach (var guid in problem.StructureElements)
            {
                if (!kept.Contains(guid) &&
                    Model.StoryElements.StoryElementGuids.TryGetValue(guid, out var element) &&
                    (element.ElementType == StoryItemType.Scene || element.ElementType == StoryItemType.Problem))
                {
                    kept.Add(guid);
                }
            }

            foreach (var beat in problem.StructureBeats)
            {
                if (beat.Guid != Guid.Empty && !kept.Contains(beat.Guid))
                {
                    kept.Add(beat.Guid);
                }
            }

            problem.StructureElements.Clear();
            problem.StructureElements.AddRange(kept);
        }

        foreach (var child in problems)
        {
            var holders = problems
                .Where(p => p.Uuid != child.Uuid && !IsInTrash(p) && p.StructureElements.Contains(child.Uuid))
                .ToList();
            if (holders.Count == 0)
            {
                child.BoundStructure = Guid.Empty;
            }
            else if (holders.All(p => p.Uuid != child.BoundStructure))
            {
                child.BoundStructure = holders[0].Uuid;
            }
        }
    }

    #endregion

    /// <summary>
    ///     Saves a beatsheet to a file
    /// </summary>
    /// <param name="Path">File path to save to</param>
    /// <param name="Description"> Beatsheet Description</param>
    /// <param name="Beats">Beats</param>
    internal void SaveBeatsheet(string Path, string Description, List<StructureBeat> Beats)
    {
        SavedBeatsheet Model = new();
        Model.Beats = Beats = Beats
            .Select(b =>
            {
                var copy = new StructureBeat(b.Title, b.Description);
                return copy;
            })
            .ToList();
        Model.Description = Description;
        var data = JsonSerializer.Serialize(Model, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path, data);
    }

    /// <summary>
    ///     Loads a beatsheet
    /// </summary>
    /// <param name="path">File path to load</param>
    /// <returns>Model</returns>
    internal SavedBeatsheet LoadBeatsheet(string path)
    {
        var data = File.ReadAllText(path);
        var model = JsonSerializer.Deserialize<SavedBeatsheet>(data);
        foreach (var Beat in model.Beats)
        {
            Beat.Guid = Guid.Empty;
        }

        return model;
    }

    /// <summary>
    ///     Sets the Changed status of a StoryModel with proper SerializationLock handling
    /// </summary>
    /// <param name="model">The StoryModel to update</param>
    /// <param name="changed">The desired Changed status</param>
    /// <exception cref="ArgumentNullException">Thrown when model is null</exception>
    internal void SetChanged(StoryModel model, bool changed)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }


        //using (var serializationLock = new SerializationLock(_log))
        //{
        //    model.Changed = changed;
        //    _log.Log(LogLevel.Info, $"Model Changed status set to {changed}");
        //}
        model.Changed = changed;  // lock not needed just to set Changed
    }


    /// <summary>
    ///     Gets a StoryElement by its GUID from the StoryModel
    /// </summary>
    /// <param name="model">The StoryModel to search in</param>
    /// <param name="guid">The GUID of the element to find</param>
    /// <returns>The StoryElement with the matching GUID</returns>
    /// <exception cref="ArgumentNullException">Thrown when model is null</exception>
    /// <exception cref="ArgumentException">Thrown when guid is empty</exception>
    /// <exception cref="InvalidOperationException">Thrown when element with guid is not found</exception>
    internal StoryElement GetStoryElementByGuid(StoryModel model, Guid guid)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (guid == Guid.Empty)
        {
            throw new ArgumentException("GUID cannot be empty", nameof(guid));
        }


        if (!model.StoryElements.StoryElementGuids.TryGetValue(guid, out var element))
        {
            throw new InvalidOperationException($"StoryElement with GUID {guid} not found");
        }

        _log.Log(LogLevel.Info, $"Retrieved StoryElement {element.Name} with GUID {guid}");
        return element;
    }

    /// <summary>
    ///     Updates a StoryElement in the StoryModel with proper SerializationLock handling
    /// </summary>
    /// <param name="model">The StoryModel containing the element</param>
    /// <param name="element">The StoryElement to update</param>
    /// <exception cref="ArgumentNullException">Thrown when model or element is null</exception>
    internal void UpdateStoryElement(StoryModel model, StoryElement element)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (element == null)
        {
            throw new ArgumentNullException(nameof(element));
        }


        using (var serializationLock = new SerializationLock(_log))
        {
            // Update the element in the dictionary
            model.StoryElements.StoryElementGuids[element.Uuid] = element;

            // Mark the model as changed directly (already within a lock)
            model.Changed = true;

            _log.Log(LogLevel.Info, $"Updated StoryElement {element.Name} with GUID {element.Uuid}");
        }
    }

    /// <summary>
    ///     Gets a list of all character elements from the story model.
    /// </summary>
    /// <param name="model">The story model to retrieve characters from</param>
    /// <returns>A list of CharacterModel elements</returns>
    internal List<CharacterModel> GetCharacterList(StoryModel model)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }


        using (var serializationLock = new SerializationLock(_log))
        {
            var characters = model.StoryElements
                .Where(e => e.ElementType == StoryItemType.Character)
                .Cast<CharacterModel>()
                .ToList();

            _log.Log(LogLevel.Info, $"Retrieved {characters.Count} characters from model");
            return characters;
        }
    }

    /// <summary>
    ///     Updates a story element by its GUID.
    /// </summary>
    /// <param name="model">The story model containing the element</param>
    /// <param name="guid">The GUID of the element to update</param>
    /// <param name="updatedElement">The updated element data</param>
    internal void UpdateStoryElementByGuid(StoryModel model, Guid guid, StoryElement updatedElement)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (guid == Guid.Empty)
        {
            throw new ArgumentException("GUID cannot be empty", nameof(guid));
        }

        if (updatedElement == null)
        {
            throw new ArgumentNullException(nameof(updatedElement));
        }

        // First verify the element exists
        var existingElement = GetStoryElementByGuid(model, guid);

        // Set the GUID to ensure consistency
        updatedElement.Uuid = guid;

        // Update using the existing UpdateStoryElement method
        UpdateStoryElement(model, updatedElement);
    }

    /// <summary>
    ///     Gets a list of all setting elements from the story model.
    /// </summary>
    /// <param name="model">The story model to retrieve settings from</param>
    /// <returns>A list of SettingModel elements</returns>
    internal List<SettingModel> GetSettingsList(StoryModel model)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }


        using (var serializationLock = new SerializationLock(_log))
        {
            var settings = model.StoryElements
                .Where(e => e.ElementType == StoryItemType.Setting)
                .Cast<SettingModel>()
                .ToList();

            _log.Log(LogLevel.Info, $"Retrieved {settings.Count} settings from model");
            return settings;
        }
    }

    /// <summary>
    ///     Gets all story elements from the model.
    /// </summary>
    /// <param name="model">The story model to retrieve elements from</param>
    /// <returns>A list of all story elements</returns>
    internal List<StoryElement> GetAllStoryElements(StoryModel model)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }


        using (var serializationLock = new SerializationLock(_log))
        {
            var elements = model.StoryElements.ToList();
            _log.Log(LogLevel.Info, $"Retrieved {elements.Count} story elements from model");
            return elements;
        }
    }

    /// <summary>
    ///     Searches for story elements containing the specified text.
    /// </summary>
    /// <param name="model">The story model to search in</param>
    /// <param name="searchText">The text to search for (case-insensitive)</param>
    /// <returns>A list of story elements that contain the search text</returns>
    internal List<StoryElement> SearchForText(StoryModel model, string searchText)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (string.IsNullOrWhiteSpace(searchText))
        {
            return new List<StoryElement>();
        }

        _log.Log(LogLevel.Info, $"Searching for text: {searchText}");

        var searchService = new SearchService(_log);
        var results = new List<StoryElement>();


        using (var serializationLock = new SerializationLock(_log))
        {
            foreach (var element in model.StoryElements)
            {
                if (searchService.SearchString(element.Node, searchText, model))
                {
                    results.Add(element);
                }
            }
        }

        _log.Log(LogLevel.Info, $"Found {results.Count} elements containing '{searchText}'");
        return results;
    }

    /// <summary>
    ///     Searches for story elements that reference the specified UUID.
    /// </summary>
    /// <param name="model">The story model to search in</param>
    /// <param name="targetUuid">The UUID to search for</param>
    /// <returns>A list of story elements that reference the specified UUID</returns>
    internal List<StoryElement> SearchForUuidReferences(StoryModel model, Guid targetUuid)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (targetUuid == Guid.Empty)
        {
            return new List<StoryElement>();
        }

        _log.Log(LogLevel.Info, $"Searching for UUID references: {targetUuid}");

        var searchService = new SearchService(_log);
        var results = new List<StoryElement>();


        using (var serializationLock = new SerializationLock(_log))
        {
            foreach (var element in model.StoryElements)
            {
                if (searchService.SearchUuid(element.Node, targetUuid, model))
                {
                    results.Add(element);
                }
            }
        }

        _log.Log(LogLevel.Info, $"Found {results.Count} elements referencing UUID {targetUuid}");
        return results;
    }

    /// <summary>
    ///     Removes all references to a specified UUID from the story model.
    /// </summary>
    /// <param name="model">The story model to clean</param>
    /// <param name="targetUuid">The UUID to remove references to</param>
    /// <returns>The number of elements that had references removed</returns>
    internal int RemoveUuidReferences(StoryModel model, Guid targetUuid)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (targetUuid == Guid.Empty)
        {
            return 0;
        }

        _log.Log(LogLevel.Info, $"Removing references to UUID: {targetUuid}");

        var searchService = new SearchService(_log);
        var affectedCount = 0;


        using (var serializationLock = new SerializationLock(_log))
        {
            foreach (var element in model.StoryElements)
            {
                if (searchService.SearchUuid(element.Node, targetUuid, model, true))
                {
                    affectedCount++;
                }
            }

            if (affectedCount > 0)
            {
                model.Changed = true;
            }
        }

        _log.Log(LogLevel.Info, $"Removed references from {affectedCount} elements");
        return affectedCount;
    }

    /// <summary>
    ///     Searches for story elements within a specific subtree.
    /// </summary>
    /// <param name="model">The story model to search in</param>
    /// <param name="rootNode">The root node of the subtree to search</param>
    /// <param name="searchText">The text to search for (case-insensitive)</param>
    /// <returns>A list of story elements in the subtree that contain the search text</returns>
    internal List<StoryElement> SearchInSubtree(StoryModel model, StoryNodeItem rootNode, string searchText)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        if (rootNode == null)
        {
            throw new ArgumentNullException(nameof(rootNode));
        }

        if (string.IsNullOrWhiteSpace(searchText))
        {
            return new List<StoryElement>();
        }

        _log.Log(LogLevel.Info, $"Searching in subtree rooted at {rootNode.Name} for text: {searchText}");

        var searchService = new SearchService(_log);
        var results = new List<StoryElement>();


        using (var serializationLock = new SerializationLock(_log))
        {
            // Search the root node
            if (searchService.SearchString(rootNode, searchText, model))
            {
                if (model.StoryElements.StoryElementGuids.TryGetValue(rootNode.Uuid, out var element))
                {
                    results.Add(element);
                }
            }

            // Recursively search children
            SearchChildrenRecursive(rootNode, searchText, model, searchService, results);
        }

        _log.Log(LogLevel.Info, $"Found {results.Count} elements in subtree containing '{searchText}'");
        return results;
    }

    /// <summary>
    ///     Helper method to recursively search children nodes.
    /// </summary>
    private void SearchChildrenRecursive(StoryNodeItem parentNode, string searchText,
        StoryModel model, SearchService searchService, List<StoryElement> results)
    {
        foreach (var childNode in parentNode.Children)
        {
            if (searchService.SearchString(childNode, searchText, model))
            {
                if (model.StoryElements.StoryElementGuids.TryGetValue(childNode.Uuid, out var element))
                {
                    results.Add(element);
                }
            }

            // Recursively search this child's children
            SearchChildrenRecursive(childNode, searchText, model, searchService, results);
        }
    }

    #region Trash Operations

    /// <summary>
    ///     Recursively collects all GUIDs for an element and its children.
    /// </summary>
    /// <param name="node">The node to start from</param>
    /// <param name="model">The story model</param>
    /// <returns>List of all GUIDs (parent and all descendants)</returns>
    internal List<Guid> CollectAllDescendantGuids(StoryNodeItem node, StoryModel model)
    {
        var guids = new List<Guid> { node.Uuid };

        foreach (var child in node.Children)
        {
            guids.AddRange(CollectAllDescendantGuids(child, model));
        }

        return guids;
    }

    /// <summary>
    ///     Recursively removes nodes from a tree view if their GUID is in the deletion list.
    ///     This cleans up orphaned references that might exist in other views (like NarratorView).
    /// </summary>
    /// <param name="view">The view collection to clean</param>
    /// <param name="guidsToRemove">List of GUIDs that should be removed</param>
    private void RemoveOrphanedNodesFromView(ObservableCollection<StoryNodeItem> view, List<Guid> guidsToRemove)
    {
        // First, recursively clean children of all root nodes
        foreach (var rootNode in view.ToList())
        {
            RemoveOrphanedNodesRecursive(rootNode, guidsToRemove, null);
        }

        // Then remove any root nodes that match
        foreach (var rootNode in view.ToList())
        {
            if (guidsToRemove.Contains(rootNode.Uuid))
            {
                view.Remove(rootNode);
                _log.Log(LogLevel.Trace, $"Removed orphaned root node {rootNode.Uuid} from view");
            }
        }
    }

    /// <summary>
    ///     Recursively removes nodes if their GUID matches the deletion list.
    /// </summary>
    private void RemoveOrphanedNodesRecursive(StoryNodeItem node, List<Guid> guidsToRemove, StoryNodeItem parent)
    {
        // Check children first (depth-first to avoid parent issues)
        foreach (var child in node.Children.ToList())
        {
            RemoveOrphanedNodesRecursive(child, guidsToRemove, node);
        }

        // If this node should be removed, remove it from its parent
        if (guidsToRemove.Contains(node.Uuid) && parent != null)
        {
            parent.Children.Remove(node);
            _log.Log(LogLevel.Trace, $"Removed orphaned node {node.Uuid} from view");
        }
    }

    /// <summary>
    ///     Moves a story element and its children to the trash.
    ///     Removes all references but keeps elements in collection for restore.
    /// </summary>
    /// <param name="element">The element to move to trash</param>
    /// <param name="model">The story model</param>
    /// <exception cref="ArgumentNullException">Thrown when element or model is null</exception>
    /// <exception cref="InvalidOperationException">Thrown when element cannot be moved to trash</exception>
    internal void MoveToTrash(StoryElement element, StoryModel model)
    {
        if (element == null)
        {
            throw new ArgumentNullException(nameof(element));
        }

        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        // Validate element can be moved to trash
        if (element.Node.IsRoot)
        {
            throw new InvalidOperationException("Cannot move root nodes to trash");
        }

        if (element.ElementType == StoryItemType.TrashCan)
        {
            throw new InvalidOperationException("Cannot move TrashCan to trash");
        }

        if (element.ElementType == StoryItemType.StoryOverview)
        {
            throw new InvalidOperationException("Cannot move StoryOverview to trash");
        }

        _log.Log(LogLevel.Info, $"Moving element {element.Uuid} to trash");


        using (var serializationLock = new SerializationLock(_log))
        {
            // Collect all GUIDs (element + all descendants)
            var allGuids = CollectAllDescendantGuids(element.Node, model);
            _log.Log(LogLevel.Info, $"Trashing {allGuids.Count} elements (including children)");

            // Remove references to all elements (parent and children) from other elements
            foreach (var guid in allGuids)
            {
                RemoveReferenceToElement(guid, model);
            }

            // A Problem in the trash belongs to no Problem, and has no Problems as structure elements.
            // It keeps its Scenes, which come back with it when it is restored (#1546).
            foreach (var guid in allGuids)
            {
                if (!model.StoryElements.StoryElementGuids.TryGetValue(guid, out var trashed) ||
                    trashed is not ProblemModel trashedProblem)
                {
                    continue;
                }

                trashedProblem.BoundStructure = Guid.Empty;
                foreach (var held in trashedProblem.StructureElements.ToList())
                {
                    if (model.StoryElements.StoryElementGuids.TryGetValue(held, out var heldElement) &&
                        heldElement is ProblemModel)
                    {
                        RemoveMember(model, trashedProblem, held);
                    }
                }
            }

            // NOTE: We do NOT remove elements from StoryElements collection
            // This keeps them accessible via GUID lookups and makes restore simple
            // Elements are just hidden by being in the trash tree structure

            // Get the trash node
            var trashNode = model.TrashView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
            if (trashNode == null)
            {
                _log.Log(LogLevel.Error, "TrashCan node not found");
                throw new InvalidOperationException("TrashCan node not found in model");
            }

            // Remove from current parent
            var parent = element.Node.Parent;
            if (parent != null)
            {
                parent.Children.Remove(element.Node);
            }

            // Add to trash
            element.Node.Parent = trashNode;
            trashNode.Children.Add(element.Node);

            // Mark model as changed
            model.Changed = true;

            _log.Log(LogLevel.Info, $"Successfully moved element {element.Uuid} and {allGuids.Count - 1} children to trash");
        }
    }

    /// <summary>
    ///     Restores an element from trash back to the explorer view.
    /// </summary>
    /// <param name="trashNode">The node in trash to restore</param>
    /// <param name="model">The story model</param>
    /// <exception cref="ArgumentNullException">Thrown when trashNode or model is null</exception>
    /// <exception cref="InvalidOperationException">Thrown when node cannot be restored</exception>
    internal void RestoreFromTrash(StoryNodeItem trashNode, StoryModel model)
    {
        if (trashNode == null)
        {
            throw new ArgumentNullException(nameof(trashNode));
        }

        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        // Validate node is in trash
        if (StoryNodeItem.RootNodeType(trashNode) != StoryItemType.TrashCan)
        {
            throw new InvalidOperationException("Can only restore items from trash");
        }

        // Only allow restoring top-level items from trash
        if (trashNode.Parent?.Type != StoryItemType.TrashCan)
        {
            throw new InvalidOperationException(
                "Can only restore top-level items from trash. Restore the parent item instead.");
        }

        _log.Log(LogLevel.Info, $"Restoring element {trashNode.Uuid} from trash");


        using (var serializationLock = new SerializationLock(_log))
        {
            // Get the overview node (root of explorer view)
            var overviewNode = model.ExplorerView.FirstOrDefault();
            if (overviewNode == null)
            {
                _log.Log(LogLevel.Error, "Explorer view root not found");
                throw new InvalidOperationException("Explorer view root not found in model");
            }

            // Remove from trash
            var trashCanNode = trashNode.Parent;
            trashCanNode.Children.Remove(trashNode);

            // Add to explorer view (at the end)
            trashNode.Parent = overviewNode;
            overviewNode.Children.Add(trashNode);

            // Mark model as changed
            model.Changed = true;

            var childCount = CollectAllDescendantGuids(trashNode, model).Count - 1;
            _log.Log(LogLevel.Info, $"Successfully restored element {trashNode.Uuid} and {childCount} children from trash");
        }
    }

    /// <summary>
    ///     Permanently deletes all trash items from the model.
    /// </summary>
    /// <param name="model">The story model</param>
    /// <exception cref="ArgumentNullException">Thrown when model is null</exception>
    /// <exception cref="InvalidOperationException">Thrown when TrashCan node is not found</exception>
    internal void EmptyTrash(StoryModel model)
    {
        if (model == null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        _log.Log(LogLevel.Info, "Emptying trash");


        using (var serializationLock = new SerializationLock(_log))
        {
            // Get the trash node
            var trashNode = model.TrashView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
            if (trashNode == null)
            {
                _log.Log(LogLevel.Error, "TrashCan node not found");
                throw new InvalidOperationException("TrashCan node not found");
            }

            // Collect all GUIDs to permanently delete (all elements in trash)
            var allGuids = new List<Guid>();
            foreach (var child in trashNode.Children.ToList()) // ToList to avoid modification during iteration
            {
                allGuids.AddRange(CollectAllDescendantGuids(child, model));
            }

            _log.Log(LogLevel.Info, $"Permanently deleting {allGuids.Count} elements from trash");

            // Remove all elements from StoryElements collection
            // This permanently deletes them from the model
            foreach (var guid in allGuids)
            {
                var elementToRemove = model.StoryElements.StoryElementGuids.GetValueOrDefault(guid);
                if (elementToRemove != null)
                {
                    model.StoryElements.Remove(elementToRemove);
                    _log.Log(LogLevel.Trace, $"Permanently deleted element {guid}");
                }
            }

            // Remove any orphaned nodes from NarratorView
            // Elements might exist in NarratorView if they were added there before deletion
            RemoveOrphanedNodesFromView(model.NarratorView, allGuids);

            // Clear all children from trash tree
            var itemCount = trashNode.Children.Count;
            trashNode.Children.Clear();

            // Mark model as changed if items were removed
            if (itemCount > 0)
            {
                model.Changed = true;
            }

            _log.Log(LogLevel.Info, $"Successfully emptied trash, permanently removed {itemCount} items");
        }
    }

    #endregion
}
