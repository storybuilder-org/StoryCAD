using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Collaborator.Contracts;
using StoryCADLib.Services.Outline;
using StoryCADLib.ViewModels;
using StoryCADLib.ViewModels.Tools;

namespace StoryCADLib.Services.API;

/// <summary>
///     This class is designed for integration with Semantic Kernel, if you are writing
///     something that's not AI, you probably want to use OutlineService directly.
///
///     For detailed documentation on using the StoryCAD API, please refer to:
///     https://manual.storybuilder.org/docs/For%20Developers/Using_the_API.html
///
///     Usage:
///     - State Handling: The API operates on a CurrentModel property which holds the active StoryModel instance.
///     This model must be set before most operations can be performed, either via SetCurrentModel() or by
///     creating a new outline with CreateEmptyOutline().
///     - Calling Standard: All public API methods return OperationResult&lt;T&gt; to ensure safe external consumption.
///         No exceptions are thrown to external callers; all errors are communicated through the OperationResult
///         pattern with IsSuccess flags and descriptive ErrorMessage strings.
/// </summary>
public class StoryCADApi(OutlineService outlineService, ListData listData, ControlData controlData, ToolsData toolsData) : IStoryCADAPI
{
    public StoryModel CurrentModel { get; set; }

    /// <summary>
    ///     Creates a new empty story outline based on a template.
    /// </summary>
    /// <param name="name">The name to use for the outline's Overview element.</param>
    /// <param name="author">The author name for the overview.</param>
    /// <param name="templateIndex">
    ///     The template to use, given as either a template name (case-insensitive, e.g. "Folders")
    ///     or a legacy numeric index ("0"-"5").
    /// </param>
    /// <returns>An OperationResult containing a list of the StoryElement Guids.</returns>
    [KernelFunction]
    [Description("Creates a new empty story outline from a template. The template may be given as a " +
                 "template name (BlankOutline, OverviewAndStoryProblem, Folders, ExternalAndInternalProblems, " +
                 "ProtagonistAndAntagonist, ProblemsAndCharacters) or a numeric index (0-5).")]
    public async Task<OperationResult<List<Guid>>> CreateEmptyOutline(string name, string author, string templateIndex)
    {
        var response = new OperationResult<List<Guid>>();
        if (!TryParseTemplate(templateIndex, out var template))
        {
            response.IsSuccess = false;
            response.ErrorMessage =
                $"'{templateIndex}' is not a valid template. Use a template name " +
                $"({string.Join(", ", Enum.GetNames<OutlineTemplate>())}) or a numeric index " +
                $"(0-{(int)OutlineTemplate.ProblemsAndCharacters}).";
            return response;
        }

        try
        {
            // Create a new StoryModel using the OutlineService.
            var result =
                await OperationResult<StoryModel>.SafeExecuteAsync(outlineService.CreateModel(name, author, template));
            //var result = 
            if (!result.IsSuccess || result.Payload == null)
            {
                response.IsSuccess = false;
                response.ErrorMessage = result.ErrorMessage;
                return response;
            }

            // Set model.
            CurrentModel = result.Payload;
            var elementGuids = CurrentModel.StoryElements.Select(e => e.Uuid).ToList();

            response.IsSuccess = true;
            response.Payload = elementGuids;
        }
        catch (Exception ex)
        {
            response.IsSuccess = false;
            response.ErrorMessage = $"Error in CreateEmptyOutline: {ex.Message}";
        }

        return response;
    }

    /// <summary>
    ///     Resolves a template specifier to an <see cref="OutlineTemplate"/>.
    ///     Accepts either a member name (case-insensitive, e.g. "Folders") or a
    ///     legacy numeric index ("0"-"5"). Unknown names and out-of-range indexes fail.
    /// </summary>
    private static bool TryParseTemplate(string value, out OutlineTemplate template)
    {
        template = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        // Legacy numeric index ("0".."5").
        if (int.TryParse(value, out var idx))
        {
            template = (OutlineTemplate)idx;
            return Enum.IsDefined(template);
        }

        // Template name (case-insensitive).
        return Enum.TryParse(value, true, out template) && Enum.IsDefined(template);
    }

    /// <summary>
    ///     Writes an updated story outline to disk.
    ///     Parameters:
    ///     jsonModel - a JSON string representing the StoryModel to be saved
    ///     filePath - full path to the file where the model should be saved
    ///     Returns an OperationResult indicating IsSuccess or error.
    /// </summary>
    [KernelFunction]
    [Description("Writes the story outline to the backing store, outline files must have the .stbx extension.")]
    public async Task<OperationResult<string>> WriteOutline(string filePath)
    {
        var response = new OperationResult<string>();

        try
        {
            // Deserialize the JSON into a StoryModel object.
            if (CurrentModel == null)
            {
                response.IsSuccess = false;
                response.ErrorMessage = "Deserialized StoryModel is null.";
                return response;
            }

            // Write the model to disk using the OutlineService.
            await outlineService.WriteModel(CurrentModel, filePath);

            response.IsSuccess = true;
            response.Payload = "Outline written IsSuccessfully.";
        }
        catch (Exception ex)
        {
            response.IsSuccess = false;
            response.ErrorMessage = $"Error in WriteOutline: {ex.Message}";
        }

        return response;
    }


    [KernelFunction]
    [Description("Returns basic information about all elements in the story model.")]
    public OperationResult<ObservableCollection<StoryElement>> GetAllElements()
    {
        if (CurrentModel == null)
        {
            return OperationResult<ObservableCollection<StoryElement>>.Failure(
                "No StoryModel available. Create a model first.");
        }

        try
        {
            return OperationResult<ObservableCollection<StoryElement>>.Success(CurrentModel.StoryElements);
        }
        catch (Exception ex)
        {
            return OperationResult<ObservableCollection<StoryElement>>.Failure(
                $"Error retrieving elements: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("""
                 Gets all story elements of a specific type from the current model.
                 Use this to find all Characters, Scenes, Settings, Problems, etc.
                 Valid types: Problem, Character, Setting, Scene, Folder, Section, Web, Notes, StoryWorld.
                 Note: StoryOverview, TrashCan, and StoryWorld types exist but are singleton elements.
                 For StoryWorld specifically, consider using GetStoryWorld() for convenience.
                 Returns a list of matching elements with their GUIDs and properties.
                 """)]
    public OperationResult<List<StoryElement>> GetElementsByType(StoryItemType elementType)
    {
        if (CurrentModel == null)
        {
            return OperationResult<List<StoryElement>>.Failure(
                "No StoryModel available. Create a model first.");
        }

        try
        {
            // Handle singleton types that aren't in StoryElements collection
            if (elementType == StoryItemType.StoryOverview)
            {
                // StoryOverview is the first node in ExplorerView
                if (CurrentModel.ExplorerView.Count > 0)
                {
                    var overviewNode = CurrentModel.ExplorerView[0];
                    var overview = CurrentModel.StoryElements.StoryElementGuids.GetValueOrDefault(overviewNode.Uuid);
                    if (overview != null)
                    {
                        return OperationResult<List<StoryElement>>.Success(new List<StoryElement> { overview });
                    }
                }
                return OperationResult<List<StoryElement>>.Success(new List<StoryElement>());
            }

            var filtered = CurrentModel.StoryElements
                .Where(e => e.ElementType == elementType)
                .ToList();

            return OperationResult<List<StoryElement>>.Success(filtered);
        }
        catch (Exception ex)
        {
            return OperationResult<List<StoryElement>>.Failure(
                $"Error retrieving elements by type: {ex.Message}");
        }
    }

    /// <summary>
    ///     Gets the StoryWorld element from the current model.
    ///     StoryWorld is a singleton element (at most one per story) used for worldbuilding content.
    /// </summary>
    /// <returns>
    ///     OperationResult with the StoryWorld element as payload if it exists,
    ///     or success with null payload if no StoryWorld exists in the story.
    /// </returns>
    [KernelFunction]
    [Description("""
                 Gets the StoryWorld element from the current model.
                 StoryWorld is a singleton element (at most one per story) containing worldbuilding information:
                 world type classification, physical worlds, species, cultures, governments, religions,
                 history, economy, and magic/technology systems.
                 Returns the StoryWorld element if it exists, or null if the story has no StoryWorld.
                 """)]
    public OperationResult<StoryElement> GetStoryWorld()
    {
        if (CurrentModel == null)
        {
            return OperationResult<StoryElement>.Failure(
                "No StoryModel available. Create a model first.");
        }

        try
        {
            var storyWorld = CurrentModel.StoryElements
                .FirstOrDefault(e => e.ElementType == StoryItemType.StoryWorld);

            return OperationResult<StoryElement>.Success(storyWorld);
        }
        catch (Exception ex)
        {
            return OperationResult<StoryElement>.Failure(
                $"Error retrieving StoryWorld: {ex.Message}");
        }
    }

    /// <summary>
    ///     Updates a story model element.
    /// </summary>
    /// <param name="newElement">Element source</param>
    /// <param name="guid">UUID of element that will be updated.</param>
    [KernelFunction]
    [Description(
        """
        Updates a given story element within the outline, call get element first
        Guidelines:
        - Dont modify the fields, just thier content.
        - The type you are replacing must be the same type.
        - You cannot modify the trashcan with this element.
        - You cannot modify the parent or children of this element using this method.
        - You cannot move the element position in the tree using this method.
        - You must provide the GUID in payload and separately as a parameter and should be the same value.
        - You cannot create elements using this method.
        - You must return all fields previously given to you for that element previously
        """)]
    public OperationResult<bool> UpdateStoryElement(object newElement, Guid guid)
    {
        if (CurrentModel == null)
        {
            return OperationResult<bool>.Failure("No StoryModel available. Create a model first.");
        }

        if (guid == Guid.Empty)
        {
            return OperationResult<bool>.Failure("GUID cannot be empty");
        }

        try
        {
            //Deserialize and update.
            var updated = StoryElement.Deserialize(newElement.ToString());
            updated.Uuid = guid;
            outlineService.UpdateStoryElement(CurrentModel, updated);

            return OperationResult<bool>.Success(true);
        }
        catch (InvalidOperationException)
        {
            return OperationResult<bool>.Failure("StoryElement does not exist");
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error updating element: {ex.Message}");
        }
    }

    /// <summary>
    ///     Updates specified properties for a story element identified by its GUID.
    ///     A dictionary is used to specify the properties to update, where keys are
    ///     property names and values are the new values.
    ///     Iterates over each property in the dictionary and calls UpdateElementProperty.
    /// </summary>
    /// <param name="elementGuid">The GUID of the story element to update.</param>
    /// <param name="properties">A Dictionary where keys are property names and values are the new values.</param>
    /// <returns>void if all properties are updated successfully, exception otherwise.</returns>
    [KernelFunction]
    [Description(
        """
        Updates multiple properties for a given story element within the outline.
        This function is a wrapper for UpdateElementProperty and iterates over each 
        property in a dictionary of properties to update.
        Guidelines:
        - You must provide the StoryElement GUID as a parameter. 
        - All properties will be updated for the same StoryElement.
        - UpdateElementProperty edits each properties of the StoryElement.
        """)]
    public OperationResult<bool> UpdateElementProperties(Guid elementGuid, Dictionary<string, object> properties)
    {
        if (CurrentModel == null)
        {
            return OperationResult<bool>.Failure("No StoryModel available. Create a model first.");
        }

        if (elementGuid == Guid.Empty)
        {
            return OperationResult<bool>.Failure("GUID cannot be empty");
        }

        if (properties == null || properties.Count == 0)
        {
            return OperationResult<bool>.Failure("No properties to update");
        }

        try
        {
            foreach (var kvp in properties)
            {
                var result = UpdateElementProperty(elementGuid, kvp.Key, kvp.Value);
                if (!result.IsSuccess)
                {
                    return OperationResult<bool>.Failure(
                        $"Failed to update property '{kvp.Key}': {result.ErrorMessage}");
                }
            }

            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error updating properties: {ex.Message}");
        }
    }

    /// <summary>
    ///     Implementation of IStoryCADAPI.GetStoryElement.
    ///     This is an alias for GetStoryElementByGuid.
    /// </summary>
    public OperationResult<StoryElement> GetStoryElement(Guid guid)
    {
        if (CurrentModel == null)
        {
            return OperationResult<StoryElement>.Failure("No StoryModel available. Create a model first.");
        }

        if (guid == Guid.Empty)
        {
            return OperationResult<StoryElement>.Failure("GUID cannot be empty");
        }

        try
        {
            var element = outlineService.GetStoryElementByGuid(CurrentModel, guid);
            return OperationResult<StoryElement>.Success(element);
        }
        catch (InvalidOperationException)
        {
            return OperationResult<StoryElement>.Failure("Element not found");
        }
        catch (Exception ex)
        {
            return OperationResult<StoryElement>.Failure($"Error retrieving element: {ex.Message}");
        }
    }

    /// <summary>
    ///     Updates the specified property of a StoryElement identified by its UUID.
    ///     Only properties decorated with [JsonInclude] are allowed to be updated.
    ///     The function uses reflection to locate the property, verify its [JsonInclude] attribute,
    ///     and update its value (performing a type conversion if necessary).
    ///     If the property is not found, is read-only, or is missing the attribute, an error is returned.
    /// </summary>
    [KernelFunction]
    [Description(
        """
        Updates the specified property on a StoryElement (identified by its UUID).
        Only properties decorated with [JsonInclude] are updatable. If the property is missing the attribute
        or if any error occurs (such as a type conversion issue), the operation will fails.
        You should use AddCastMember and AddRelationship for updating those fields when updating those fields.
        """)]
    OperationResult<object> IStoryCADAPI.UpdateElementProperty(Guid elementUuid, string propertyName, object value)
    {
        var result = UpdateElementProperty(elementUuid, propertyName, value);
        return new OperationResult<object>
        {
            IsSuccess = result.IsSuccess,
            Payload = result.Payload,
            ErrorMessage = result.ErrorMessage
        };
    }

    /// <summary>
    ///     Sets the current StoryModel to work with (for Collaborator integration)
    ///     An open outline in StoryCAD is represented by a StoryModel and ShellViewModel
    ///     contains the active StoryModel as CurrentModel, which is passed to Collaborator when opening
    ///     a session. This method allows Collaborator to set the API's current StoryModel.
    /// </summary>
    /// <param name="model">The active StoryModel from ShellViewModel</param>
    public void SetCurrentModel(StoryModel model)
    {
        CurrentModel = model;
    }

    /// <summary>
    ///     Deletes a story element from the current StoryModel.
    /// </summary>
    /// <remarks>Element is just moved to trashcan</remarks>
    /// <param name="uuid"></param>
    public OperationResult<bool> DeleteStoryElement(string uuid)
    {
        if (CurrentModel == null)
        {
            return OperationResult<bool>.Failure("No StoryModel available. Create a model first.");
        }

        if (!Guid.TryParse(uuid, out var guid))
        {
            return OperationResult<bool>.Failure($"Invalid UUID: {uuid}");
        }

        try
        {
            var element = outlineService.GetStoryElementByGuid(CurrentModel, guid);
            outlineService.MoveToTrash(element, CurrentModel);
            return OperationResult<bool>.Success(true);
        }
        catch (InvalidOperationException ex)
        {
            return OperationResult<bool>.Failure($"Element not found: {ex.Message}");
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error deleting element: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("Returns a single element and all its fields.")]
    public OperationResult<object> GetElement(Guid guid)
    {
        if (CurrentModel == null)
        {
            return OperationResult<object>.Failure("No StoryModel available. Create a model first.");
        }

        if (guid == Guid.Empty)
        {
            return OperationResult<object>.Failure("GUID cannot be empty");
        }

        try
        {
            var element = outlineService.GetStoryElementByGuid(CurrentModel, guid);
            return OperationResult<object>.Success(element.Serialize());
        }
        catch (InvalidOperationException)
        {
            return OperationResult<object>.Failure("Element not found");
        }
        catch (Exception ex)
        {
            return OperationResult<object>.Failure($"Error retrieving element: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("""
                 Adds a new StoryElement to the current StoryModel. 
                 This function returns the Guid of the story element that was added. 
                 Some included fields are GUIDs. These are the GUIDs of other StoryElements, and are how one story element links to another.
                 Examples include 'Protagonist' and 'Antagonist' in a ProblemModel, which link to CharacterModels, and 'Setting' and 'Cast' in a Scene,
                 which link to a SettingModel and CharacterModel elements, respectively.
                 You may specify the GUID of the element should you wish, but it must be unique.

                 Dont ADD NEW FIELDS TO THE PAYLOAD.
                 Dont add GUIDs that are not within the current storymodel.
                 The following Types are supported: Problem, Character, Setting, Scene, Folder, Section, Web, Notes.
                 Dont add Folders to the the Narrator View or children of it, add Sections instead or vice versa.
                 Dont add any elements to the TrashCan or any type beside Section to the narrator view.
                 Dont add sections to the narrator view unless explictly asked to, always add to the Overview element 
                 unless told otherwise.
                 """)]
    public OperationResult<Guid> AddElement(StoryItemType typeToAdd, string parentGUID, string name,
        string GUIDOverride = "")
    {
        if (CurrentModel == null)
        {
            return OperationResult<Guid>.Failure("No StoryModel available. Create a model first.");
        }

        if (!Guid.TryParse(parentGUID, out var parentGuid))
        {
            return OperationResult<Guid>.Failure($"Invalid parent GUID: {parentGUID}");
        }

        var DesiredGuid = Guid.Empty;
        if (!string.IsNullOrEmpty(GUIDOverride))
        {
            if (!Guid.TryParse(GUIDOverride, out DesiredGuid))
            {
                return OperationResult<Guid>.Failure($"Invalid guid GUID: {parentGUID}");
            }

            try
            {
                outlineService.GetStoryElementByGuid(CurrentModel, DesiredGuid);
                return OperationResult<Guid>.Failure("GUID Override already exists.");
            }
            catch (InvalidOperationException)
            {
                // GUID doesn't exist, which is what we want
            }
        }

        // Attempt to locate the parent element using the provided GUID.
        var parent = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == parentGuid);
        if (parent == null)
        {
            return OperationResult<Guid>.Failure("Parent not found.");
        }

        try
        {
            // Create the new element using the OutlineService.
            var newElement = outlineService.AddStoryElement(CurrentModel, typeToAdd, parent.Node);
            if (newElement == null)
                return OperationResult<Guid>.Failure("Only one StoryWorld element is allowed per story.");

            if (DesiredGuid != Guid.Empty)
            {
                newElement.UpdateGuid(CurrentModel, DesiredGuid);
            }

            newElement.Name = name;

            return OperationResult<Guid>.Success(newElement.Uuid);
        }
        catch (Exception ex)
        {
            return OperationResult<Guid>.Failure($"Error in AddElement: {ex.Message}");
        }
    }


    [KernelFunction("AddElementWithProperties")]
    [Description("""
                 Adds a new StoryElement to the current StoryModel and sets some properties.
                 This function returns a objectthe Guid of the element that was added.
                 Some parameters in the properties Dictionary may be GUIDs. These are the GUIDs of other StoryElements, 
                 and are how one story element links to another.
                 Examples include 'Protagonist' and 'Antagonist' in a ProblemModel, which link to CharacterModels, and 'Setting' and 'Cast' in a Scene,
                 which link to a SettingModel and CharacterModel elements, respectively.
                 You may specify the GUID of the element should you wish, but it must be unique.

                 Dont ADD NEW FIELDS TO THE PAYLOAD. 
                 Dont add GUIDs that are not within the current storymodel.
                 The following Types are supported: Problem, Character, Setting, Scene, Folder, Section, Web, Notes.
                 Dont add Folders to the the Narrator View or children of it, add Sections instead or vice versa.
                 Dont add any elements to the TrashCan or any type beside Section to the narrator view.
                 Dont add sections to the narrator view unless explictly asked to, always add to the Overview element 
                 unless told otherwise.
                 """)]
    public OperationResult<Guid> AddElement(StoryItemType typeToAdd, string parentGUID, string name,
        Dictionary<string, object> properties, string GUIDOverride = "")
    {
        if (CurrentModel == null)
        {
            return OperationResult<Guid>.Failure("No StoryModel available. Create a model first.");
        }

        if (!Guid.TryParse(parentGUID, out var parentGuid))
        {
            return OperationResult<Guid>.Failure($"Invalid parent GUID: {parentGUID}");
        }

        var DesiredGuid = Guid.Empty;
        if (!string.IsNullOrEmpty(GUIDOverride))
        {
            if (!Guid.TryParse(GUIDOverride, out DesiredGuid))
            {
                return OperationResult<Guid>.Failure($"Invalid guid GUID: {parentGUID}");
            }

            try
            {
                outlineService.GetStoryElementByGuid(CurrentModel, DesiredGuid);
                return OperationResult<Guid>.Failure("GUID Override already exists.");
            }
            catch (InvalidOperationException)
            {
                // GUID doesn't exist, which is what we want
            }
        }

        // Attempt to locate the parent element using the provided GUID.
        var parent = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == parentGuid);
        if (parent == null)
        {
            return OperationResult<Guid>.Failure("Parent not found.");
        }

        try
        {
            // Create the new element using the OutlineService.
            var newElement = outlineService.AddStoryElement(CurrentModel, typeToAdd, parent.Node);
            if (newElement == null)
                return OperationResult<Guid>.Failure("Only one StoryWorld element is allowed per story.");

            if (DesiredGuid != Guid.Empty)
            {
                newElement.UpdateGuid(CurrentModel, DesiredGuid);
            }

            newElement.Name = name;

            // Surface any property-application failure instead of swallowing it (issue #1409).
            var propertyResult = UpdateElementProperties(newElement.Uuid, properties);
            if (!propertyResult.IsSuccess)
            {
                // Roll back the just-created element so a failed AddElement leaves no orphan.
                // Reverse AddStoryElement: detach the node from its parent and remove the
                // element from the model (StoryElementGuids is updated via CollectionChanged).
                newElement.Node.Parent?.Children.Remove(newElement.Node);
                CurrentModel.StoryElements.Remove(newElement);
                return OperationResult<Guid>.Failure(propertyResult.ErrorMessage);
            }

            return OperationResult<Guid>.Success(newElement.Uuid);
        }
        catch (Exception ex)
        {
            return OperationResult<Guid>.Failure($"Error in AddElement: {ex.Message}");
        }
    }

    /// <summary>
    /// Collaborator #261: after a seat or the Overview's Story Problem is written, the seated
    /// Characters get their Story Role. A failure is logged; the property write still succeeds.
    /// </summary>
    private void ApplyStoryRoleRule(StoryElement element, string propertyName)
    {
        try
        {
            if (element is ProblemModel problem
                && propertyName is nameof(ProblemModel.Protagonist) or nameof(ProblemModel.Antagonist))
            {
                StoryRoleRule.ApplySeats(CurrentModel, problem);
            }
            else if (element is OverviewModel overview
                     && propertyName == nameof(OverviewModel.StoryProblem)
                     && CurrentModel.StoryElements.StoryElementGuids.TryGetValue(overview.StoryProblem, out var spine)
                     && spine is ProblemModel storyProblem)
            {
                StoryRoleRule.ApplySeats(CurrentModel, storyProblem);
            }
        }
        catch (Exception ex)
        {
            Ioc.Default.GetService<ILogService>()?.LogException(LogLevel.Error, ex,
                $"Story Role rule failed after writing {propertyName}");
        }
    }

    public OperationResult<StoryElement> UpdateElementProperty(Guid elementUuid, string propertyName, object value)
    {
        // Ensure we have a current StoryModel.
        if (CurrentModel == null)
            return OperationResult<StoryElement>.Failure("No StoryModel available. Create a model first.");

        // Find the StoryElement in the current model.
        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == elementUuid);
        if (element == null)
            return OperationResult<StoryElement>.Failure("StoryElement not found.");

        try
        {
            // Get the property info by name.
            var property = element.GetType().GetProperty(propertyName);

            if (property == null)
            {
                throw new ArgumentException(
                    $"Property '{propertyName}' not found on type {element.GetType().FullName}.");
            }

            // Ensure the property has the [JsonInclude] attribute.
            if (!Attribute.IsDefined(property, typeof(JsonIncludeAttribute)))
            {
                throw new InvalidOperationException(
                    $"Property '{propertyName}' does not have the JsonInclude attribute.");
            }

            // Ensure the property is writable.
            if (!property.CanWrite)
            {
                throw new InvalidOperationException($"Property '{propertyName}' is read-only.");
            }

            if (property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(List<>))
            {
                return OperationResult<StoryElement>.Failure(
                    $"Property '{propertyName}' is a collection. Use AddCollectionEntry, UpdateCollectionEntry, or RemoveCollectionEntry.");
            }

            if (property.PropertyType == typeof(Guid) && typeof(string) == value.GetType())
            {
                value = Guid.Parse(value.ToString());
            }
            else
            {
                // Convert the value to the property's type if needed.
                if (value != null && !property.PropertyType.IsAssignableFrom(value.GetType()))
                {
                    value = Convert.ChangeType(value, property.PropertyType);
                }
            }

            // Update the property value.
            property.SetValue(element, value);
            CurrentModel.Changed = true;
            ApplyStoryRoleRule(element, propertyName);

            return OperationResult<StoryElement>.Success(element);
        }
        catch (Exception ex)
        {
            return OperationResult<StoryElement>.Failure($"Error updating property: {ex.Message}");
        }
    }

    public OperationResult<int> AddCollectionEntry(Guid elementGuid, string propertyName, object entry)
    {
        if (entry == null)
            return OperationResult<int>.Failure("Entry cannot be null.");

        var target = ResolveListTarget(elementGuid, propertyName, out var error);
        if (target == null)
            return OperationResult<int>.Failure(error);

        var converted = DeserializeEntry(entry, target.EntryType, out var convertError);
        if (converted == null)
            return OperationResult<int>.Failure($"Entry type does not match collection element type {target.EntryType.Name}: {convertError}");

        var list = (IList)target.Property.GetValue(target.Element);
        if (list == null)
        {
            list = (IList)Activator.CreateInstance(target.Property.PropertyType);
            target.Property.SetValue(target.Element, list);
        }

        list.Add(converted);
        CurrentModel.Changed = true;
        return OperationResult<int>.Success(list.Count - 1);
    }

    public OperationResult<bool> UpdateCollectionEntry(Guid elementGuid, string propertyName, int index, object entry)
    {
        if (entry == null)
            return OperationResult<bool>.Failure("Entry cannot be null.");

        var target = ResolveListTarget(elementGuid, propertyName, out var error);
        if (target == null)
            return OperationResult<bool>.Failure(error);

        var converted = DeserializeEntry(entry, target.EntryType, out var convertError);
        if (converted == null)
            return OperationResult<bool>.Failure($"Entry type does not match collection element type {target.EntryType.Name}: {convertError}");

        var list = (IList)target.Property.GetValue(target.Element);
        if (list == null || index < 0 || index >= list.Count)
            return OperationResult<bool>.Failure("Index out of range.");

        list[index] = converted;
        CurrentModel.Changed = true;
        return OperationResult<bool>.Success(true);
    }

    public OperationResult<bool> RecordCollaboratorValue(Guid elementGuid, string propertyName, string workflow,
        IReadOnlyList<int> items = null)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available. Create a model first.");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == elementGuid);
        if (element == null)
            return OperationResult<bool>.Failure("StoryElement not found.");
        if (element.GetType().GetProperty(propertyName ?? string.Empty) == null)
            return OperationResult<bool>.Failure($"Property '{propertyName}' not found on type {element.GetType().Name}.");

        var count = CollaboratorText.Fingerprints(CollaboratorText.Read(element, propertyName)).Count;
        if (items?.Any(i => i < 0 || i >= count) == true)
            return OperationResult<bool>.Failure("Index out of range.");

        CollaboratorText.Record(element, propertyName, workflow, items);
        CurrentModel.Changed = true;
        return OperationResult<bool>.Success(true);
    }

    public OperationResult<bool> RemoveCollectionEntry(Guid elementGuid, string propertyName, int index)
    {
        var target = ResolveListTarget(elementGuid, propertyName, out var error);
        if (target == null)
            return OperationResult<bool>.Failure(error);

        var list = (IList)target.Property.GetValue(target.Element);
        if (list == null || index < 0 || index >= list.Count)
            return OperationResult<bool>.Failure("Index out of range.");

        list.RemoveAt(index);
        CurrentModel.Changed = true;
        return OperationResult<bool>.Success(true);
    }

    private sealed record ListTarget(StoryElement Element, System.Reflection.PropertyInfo Property, Type EntryType);

    private ListTarget ResolveListTarget(Guid elementGuid, string propertyName, out string error)
    {
        error = null;

        if (CurrentModel == null)
        {
            error = "No StoryModel available. Create a model first.";
            return null;
        }

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == elementGuid);
        if (element == null)
        {
            error = "StoryElement not found.";
            return null;
        }

        var property = element.GetType().GetProperty(propertyName);
        if (property == null)
        {
            error = $"Property '{propertyName}' not found on type {element.GetType().Name}.";
            return null;
        }

        if (!Attribute.IsDefined(property, typeof(JsonIncludeAttribute)) || !property.CanWrite)
        {
            error = $"Property '{propertyName}' is not editable.";
            return null;
        }

        if (!property.PropertyType.IsGenericType
            || property.PropertyType.GetGenericTypeDefinition() != typeof(List<>))
        {
            error = $"Property '{propertyName}' is not a collection.";
            return null;
        }

        return new ListTarget(element, property, property.PropertyType.GetGenericArguments()[0]);
    }

    private static readonly JsonSerializerOptions CollectionEntryJsonOptions = new()
    {
        // LLM TypedList JSON often uses camelCase; CultureEntry uses Pascal [JsonPropertyName].
        PropertyNameCaseInsensitive = true
    };

    private static object DeserializeEntry(object entry, Type targetType, out string error)
    {
        error = null;

        if (targetType.IsInstanceOfType(entry))
            return entry;

        try
        {
            var json = entry is JsonElement je ? je : JsonSerializer.SerializeToElement(entry);
            var result = json.Deserialize(targetType, CollectionEntryJsonOptions);
            if (result == null)
            {
                error = $"Conversion of '{entry.GetType().Name}' to '{targetType.Name}' produced null.";
                return null;
            }
            return result;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    /// <summary>
    ///     Opens new outline from file.
    /// </summary>
    /// <param name="path">Outline to open</param>
    [KernelFunction]
    [Description("Opens an outline from a file.")]
    public async Task<OperationResult<bool>> OpenOutline(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) | !Path.Exists(path))
            {
                throw new ArgumentException("Invalid path");
            }

            CurrentModel = await outlineService.OpenFile(path);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in OpenOutline: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("""
                 Move Element to the trashcan, this is a destructive action.
                 Do not call this unless the user wants you to delete the element.
                 You cannot delete the overview, narrator view, or trashcan elements.
                 Elements that are deleted will appear under the trashcan element.
                 Type is a enum that specifies if you are deleting from explorer or narrator
                 view.
                 """)]
    public Task<OperationResult<bool>> DeleteElement(Guid elementToDelete)
    {
        try
        {
            // Ensure we have a current StoryModel.
            if (CurrentModel == null)
            {
                return Task.FromResult(OperationResult<bool>.Failure("No outline is opened"));
            }

            // Get the element and move it to trash using OutlineService
            var element = outlineService.GetStoryElementByGuid(CurrentModel, elementToDelete);
            outlineService.MoveToTrash(element, CurrentModel);

            return Task.FromResult(OperationResult<bool>.Success(true));
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult<bool>.Failure($"Error in DeleteElement: {ex.Message}"));
        }
    }

    [KernelFunction]
    [Description("""
                 Adds a new cast member to a scene.
                 Scene MUST be a GUID of element that is a scene
                 Character MUST be a GUID of an element that is a character.
                 """)]
    public OperationResult<bool> AddCastMember(Guid scene, Guid character)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<bool>.Failure("No outline is opened");
            }

            var element = outlineService.GetStoryElementByGuid(CurrentModel, scene);
            outlineService.AddCastMember(CurrentModel, element, character);

            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in AddCastMember: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("""
                 Attaches an image to a story element.
                 element MUST be the GUID of a Character, Setting, Scene, or Notes element.
                 image is a StoryImage whose ImageData is the Base64 of the picture bytes;
                 it must have a non-empty Id used to remove or re-caption it later.
                 """)]
    public OperationResult<bool> AddImage(Guid element, StoryImage image)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<bool>.Failure("No outline is opened");
            }

            var storyElement = outlineService.GetStoryElementByGuid(CurrentModel, element);
            outlineService.AddImage(CurrentModel, storyElement, image);

            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in AddImage: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("""
                 Removes an attached image from a story element.
                 element MUST be the GUID of a Character, Setting, Scene, or Notes element.
                 imageId MUST be the Id of an image currently attached to that element.
                 """)]
    public OperationResult<bool> RemoveImage(Guid element, Guid imageId)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<bool>.Failure("No outline is opened");
            }

            var storyElement = outlineService.GetStoryElementByGuid(CurrentModel, element);
            if (!outlineService.RemoveImage(CurrentModel, storyElement, imageId))
            {
                return OperationResult<bool>.Failure($"No image with Id {imageId} is attached to that element.");
            }

            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in RemoveImage: {ex.Message}");
        }
    }

    [KernelFunction]
    [Description("""
                 Updates the caption of an image attached to a story element.
                 element MUST be the GUID of a Character, Setting, Scene, or Notes element.
                 imageId MUST be the Id of an image currently attached to that element.
                 caption is the new caption text.
                 """)]
    public OperationResult<bool> UpdateImageCaption(Guid element, Guid imageId, string caption)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<bool>.Failure("No outline is opened");
            }

            var storyElement = outlineService.GetStoryElementByGuid(CurrentModel, element);
            if (!outlineService.UpdateImageCaption(CurrentModel, storyElement, imageId, caption))
            {
                return OperationResult<bool>.Failure($"No image with Id {imageId} is attached to that element.");
            }

            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in UpdateImageCaption: {ex.Message}");
        }
    }


    [KernelFunction]
    [Description("""
                 Adds a relationship between characters.
                 Both Source and Recipient must be GUIDs of elements that are characters.
                 Description is the short RelationType (the "is a ___ to" slot).
                 Trait, Attitude, and Notes fill the relationship row.
                 mirror creates the same row on the partner.
                 """)]
    public OperationResult<bool> AddRelationship(
        Guid source, Guid recipient, string desc, bool mirror = false,
        string trait = "", string attitude = "", string notes = "")
    {
        if (CurrentModel == null)
        {
            return OperationResult<bool>.Failure("No StoryModel available. Create a model first.");
        }

        if (source == Guid.Empty)
        {
            return OperationResult<bool>.Failure("Source GUID cannot be empty");
        }

        if (recipient == Guid.Empty)
        {
            return OperationResult<bool>.Failure("Recipient GUID cannot be empty");
        }

        try
        {
            outlineService.AddRelationship(CurrentModel, source, recipient, desc, mirror, trait, attitude, notes);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error adding relationship: {ex.Message}");
        }
    }

    /// <summary>
    ///     Searches for story elements containing the specified text.
    /// </summary>
    /// <param name="searchText">The text to search for (case-insensitive)</param>
    /// <returns>A list of element GUIDs and names that contain the search text</returns>
    [KernelFunction]
    [Description("""
                 Searches for story elements containing the specified text.
                 The search is case-insensitive and searches through all text fields
                 of story elements including names, descriptions, and other properties.
                 Returns a list of matching elements with their GUIDs and names.
                 """)]
    public OperationResult<List<Dictionary<string, object>>> SearchForText(string searchText)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("No outline is opened");
            }

            if (string.IsNullOrWhiteSpace(searchText))
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("Search text cannot be empty");
            }

            var results = outlineService.SearchForText(CurrentModel, searchText);

            var formattedResults = results.Select(element => new Dictionary<string, object>
            {
                { "Guid", element.Uuid },
                { "Name", element.Name },
                { "Type", element.ElementType.ToString() }
            }).ToList();

            return OperationResult<List<Dictionary<string, object>>>.Success(formattedResults);
        }
        catch (Exception ex)
        {
            return OperationResult<List<Dictionary<string, object>>>.Failure($"Error in SearchForText: {ex.Message}");
        }
    }

    /// <summary>
    ///     Searches for story elements that reference a specific UUID.
    /// </summary>
    /// <param name="targetUuid">The UUID to search for references to</param>
    /// <returns>A list of elements that reference the specified UUID</returns>
    [KernelFunction]
    [Description("""
                 Searches for story elements that reference a specific UUID.
                 This is useful for finding all elements that link to a particular
                 character, setting, or other story element.
                 Returns a list of elements that contain references to the UUID.
                 """)]
    public OperationResult<List<Dictionary<string, object>>> SearchForReferences(Guid targetUuid)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("No outline is opened");
            }

            if (targetUuid == Guid.Empty)
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("Target UUID cannot be empty");
            }

            var results = outlineService.SearchForUuidReferences(CurrentModel, targetUuid);

            var formattedResults = results.Select(element => new Dictionary<string, object>
            {
                { "Guid", element.Uuid },
                { "Name", element.Name },
                { "Type", element.ElementType.ToString() }
            }).ToList();

            return OperationResult<List<Dictionary<string, object>>>.Success(formattedResults);
        }
        catch (Exception ex)
        {
            return OperationResult<List<Dictionary<string, object>>>.Failure(
                $"Error in SearchForReferences: {ex.Message}");
        }
    }

    /// <summary>
    ///     Removes all references to a specified UUID from the story model.
    /// </summary>
    /// <param name="targetUuid">The UUID to remove references to</param>
    /// <returns>The number of elements that had references removed</returns>
    [KernelFunction]
    [Description("""
                 Removes all references to a specified UUID from the story model.
                 This is useful when deleting an element and cleaning up all references
                 to it from other elements. Use with caution as this modifies multiple
                 elements in the story model.
                 Returns the count of elements that were modified.
                 """)]
    public OperationResult<int> RemoveReferences(Guid targetUuid)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<int>.Failure("No outline is opened");
            }

            if (targetUuid == Guid.Empty)
            {
                return OperationResult<int>.Failure("Target UUID cannot be empty");
            }

            var affectedCount = outlineService.RemoveUuidReferences(CurrentModel, targetUuid);

            return OperationResult<int>.Success(affectedCount);
        }
        catch (Exception ex)
        {
            return OperationResult<int>.Failure($"Error in RemoveReferences: {ex.Message}");
        }
    }

    /// <summary>
    ///     Searches for story elements within a specific subtree.
    /// </summary>
    /// <param name="rootNodeGuid">The GUID of the root node to search from</param>
    /// <param name="searchText">The text to search for (case-insensitive)</param>
    /// <returns>A list of elements in the subtree that contain the search text</returns>
    [KernelFunction]
    [Description("""
                 Searches for story elements within a specific subtree.
                 This allows searching within a specific folder or section
                 rather than the entire story model.
                 Provide the GUID of the root node and the search text.
                 Returns matching elements within that subtree only.
                 """)]
    public OperationResult<List<Dictionary<string, object>>> SearchInSubtree(Guid rootNodeGuid, string searchText)
    {
        try
        {
            if (CurrentModel == null)
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("No outline is opened");
            }

            if (rootNodeGuid == Guid.Empty)
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("Root node GUID cannot be empty");
            }

            if (string.IsNullOrWhiteSpace(searchText))
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("Search text cannot be empty");
            }

            // Find the root node
            var rootElement = outlineService.GetStoryElementByGuid(CurrentModel, rootNodeGuid);
            if (rootElement == null)
            {
                return OperationResult<List<Dictionary<string, object>>>.Failure("Root node not found");
            }

            var results = outlineService.SearchInSubtree(CurrentModel, rootElement.Node, searchText);

            var formattedResults = results.Select(element => new Dictionary<string, object>
            {
                { "Guid", element.Uuid },
                { "Name", element.Name },
                { "Type", element.ElementType.ToString() }
            }).ToList();

            return OperationResult<List<Dictionary<string, object>>>.Success(formattedResults);
        }
        catch (Exception ex)
        {
            return OperationResult<List<Dictionary<string, object>>>.Failure($"Error in SearchInSubtree: {ex.Message}");
        }
    }

    /// <summary>
    ///     Restores a story element from the trash back to its original location.
    /// </summary>
    /// <param name="elementToRestore">The GUID of the element to restore from trash</param>
    /// <returns>An OperationResult indicating success or failure</returns>
    [KernelFunction]
    [Description("""
                 Restores an element from the trashcan back to the explorer view.
                 The element must be a direct child of the trashcan (not nested).
                 All children of the element will be restored with it.
                 """)]
    public Task<OperationResult<bool>> RestoreFromTrash(Guid elementToRestore)
    {
        try
        {
            // Ensure we have a current StoryModel.
            if (CurrentModel == null)
            {
                return Task.FromResult(OperationResult<bool>.Failure("No outline is opened"));
            }

            // Get the trash node
            var trashNode = CurrentModel.TrashView.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
            if (trashNode == null)
            {
                return Task.FromResult(OperationResult<bool>.Failure("TrashCan node not found"));
            }

            // Find the node to restore
            var nodeToRestore = trashNode.Children.FirstOrDefault(n => n.Uuid == elementToRestore);
            if (nodeToRestore == null)
            {
                return Task.FromResult(OperationResult<bool>.Failure("Element not found in trash"));
            }

            // Use OutlineService to restore the element
            outlineService.RestoreFromTrash(nodeToRestore, CurrentModel);

            return Task.FromResult(OperationResult<bool>.Success(true));
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult<bool>.Failure($"Error in RestoreFromTrash: {ex.Message}"));
        }
    }

    /// <summary>
    ///     Empties the trash, permanently removing all items.
    /// </summary>
    /// <returns>An OperationResult indicating success or failure</returns>
    [KernelFunction]
    [Description("""
                 Empties the trashcan, permanently deleting all items within it.
                 This is a destructive action that cannot be undone.
                 All elements and their children will be permanently removed.
                 """)]
    public Task<OperationResult<bool>> EmptyTrash()
    {
        try
        {
            // Ensure we have a current StoryModel.
            if (CurrentModel == null)
            {
                return Task.FromResult(OperationResult<bool>.Failure("No outline is opened"));
            }

            // Use OutlineService to empty the trash
            outlineService.EmptyTrash(CurrentModel);

            return Task.FromResult(OperationResult<bool>.Success(true));
        }
        catch (Exception ex)
        {
            return Task.FromResult(OperationResult<bool>.Failure($"Error in EmptyTrash: {ex.Message}"));
        }
    }

    #region Resource API (Issue #1223)

    /// <summary>
    /// Gets examples for a property from Lists.json
    /// </summary>
    /// <param name="propertyName">Property name matching a list key</param>
    /// <returns>Result containing the list values, or error if key not found</returns>
    [KernelFunction]
    [Description("""
                 Gets valid example values for a story element property.
                 Use this to discover dropdown values for element properties.
                 Valid property names include: Tone, Role, Archetype, Sex, Age, Build, Complexion,
                 EyeColor, HairColor, HairStyle, Demeanor, Enneagram, Intelligence, Values,
                 Abnormality, Focus, Adventuresome, Aggression, Confidence, Conscientiousness,
                 Creativity, Dominance, Enthusiasm, Assurance, Sensitivity, Shrewdness, Sociability,
                 Stability, ScenePurpose, SceneType, SceneValueExchange, SettingCountry, Locale, Season.
                 Returns an error if property name is not found.
                 """)]
    public OperationResult<IEnumerable<string>> GetExamples(string propertyName)
    {
        if (listData.ListControlSource.TryGetValue(propertyName, out var list))
            return OperationResult<IEnumerable<string>>.Success(list);

        return OperationResult<IEnumerable<string>>.Failure($"No list found for property '{propertyName}'");
    }

    /// <summary>
    /// Gets all conflict categories from Controls.json
    /// </summary>
    /// <returns>Result containing the list of conflict categories</returns>
    [KernelFunction]
    [Description("""
                 Gets all conflict categories for the Conflict Builder tool.
                 This is step 1 of 4 in the conflict workflow.
                 Next: Call GetConflictSubcategories with one of these categories.
                 Categories include: Relationship, Situational, Inner Conflict, Paranormal,
                 Criminal activities, Mystery and suspense, Social drama, Romantic.
                 """)]
    public OperationResult<IEnumerable<string>> GetConflictCategories()
    {
        return OperationResult<IEnumerable<string>>.Success(controlData.ConflictTypes.Keys);
    }

    /// <summary>
    /// Gets subcategories for a conflict category
    /// </summary>
    /// <param name="category">The conflict category name</param>
    /// <returns>Result containing the list of subcategories, or error if category not found</returns>
    [KernelFunction]
    [Description("""
                 Gets subcategories for a conflict category.
                 This is step 2 of 4 in the conflict workflow.
                 Call GetConflictCategories first to get valid category values.
                 Next: Call GetConflictExamples with category and subcategory.
                 """)]
    public OperationResult<IEnumerable<string>> GetConflictSubcategories(string category)
    {
        if (controlData.ConflictTypes.TryGetValue(category, out var model))
            return OperationResult<IEnumerable<string>>.Success(model.SubCategories);

        return OperationResult<IEnumerable<string>>.Failure($"No conflict category '{category}' found");
    }

    /// <summary>
    /// Gets examples for a conflict category and subcategory
    /// </summary>
    /// <param name="category">The conflict category name</param>
    /// <param name="subcategory">The subcategory name within the category</param>
    /// <returns>Result containing the list of examples, or error if not found</returns>
    [KernelFunction]
    [Description("""
                 Gets example conflict descriptions for a category and subcategory.
                 This is step 3 of 4 in the conflict workflow.
                 Call GetConflictSubcategories first to get valid subcategory values.
                 Next: Call ApplyConflictToProtagonist or ApplyConflictToAntagonist
                 with a Problem GUID and one of these example strings (or your own text).
                 """)]
    public OperationResult<IEnumerable<string>> GetConflictExamples(string category, string subcategory)
    {
        if (!controlData.ConflictTypes.TryGetValue(category, out var model))
            return OperationResult<IEnumerable<string>>.Failure($"No conflict category '{category}' found");

        if (!model.Examples.TryGetValue(subcategory, out var examples))
            return OperationResult<IEnumerable<string>>.Failure($"No subcategory '{subcategory}' in category '{category}'");

        return OperationResult<IEnumerable<string>>.Success(examples);
    }

    /// <summary>
    /// Applies a conflict description to a Problem's protagonist conflict field
    /// </summary>
    /// <param name="problemGuid">The GUID of the Problem element</param>
    /// <param name="conflictText">The conflict description text</param>
    /// <returns>Result indicating success or failure</returns>
    [KernelFunction]
    [Description("""
                 Applies a conflict description to a Problem's protagonist conflict field.
                 This is step 4 of 4 in the conflict workflow.
                 problemGuid MUST be the GUID of a Problem element.
                 conflictText can be from GetConflictExamples or custom text.
                 Use ApplyConflictToAntagonist for the antagonist's conflict.
                 """)]
    public OperationResult<bool> ApplyConflictToProtagonist(Guid problemGuid, string conflictText)
    {
        var elementResult = GetStoryElement(problemGuid);
        if (!elementResult.IsSuccess)
            return OperationResult<bool>.Failure(elementResult.ErrorMessage);

        if (elementResult.Payload is not ProblemModel problem)
            return OperationResult<bool>.Failure($"Element {problemGuid} is not a Problem");

        problem.ProtConflict = conflictText;
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Applies a conflict description to a Problem's antagonist conflict field
    /// </summary>
    /// <param name="problemGuid">The GUID of the Problem element</param>
    /// <param name="conflictText">The conflict description text</param>
    /// <returns>Result indicating success or failure</returns>
    [KernelFunction]
    [Description("""
                 Applies a conflict description to a Problem's antagonist conflict field.
                 This is step 4 of 4 in the conflict workflow (alternate to ApplyConflictToProtagonist).
                 problemGuid MUST be the GUID of a Problem element.
                 conflictText can be from GetConflictExamples or custom text.
                 Use ApplyConflictToProtagonist for the protagonist's conflict.
                 """)]
    public OperationResult<bool> ApplyConflictToAntagonist(Guid problemGuid, string conflictText)
    {
        var elementResult = GetStoryElement(problemGuid);
        if (!elementResult.IsSuccess)
            return OperationResult<bool>.Failure(elementResult.ErrorMessage);

        if (elementResult.Payload is not ProblemModel problem)
            return OperationResult<bool>.Failure($"Element {problemGuid} is not a Problem");

        problem.AntagConflict = conflictText;
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Gets all element types that have key questions available
    /// </summary>
    /// <returns>Result containing the list of element types</returns>
    [KernelFunction]
    [Description("""
                 Gets element types that have key questions available.
                 This is step 1 of 2 in the key questions workflow.
                 Next: Call GetKeyQuestions with one of these element type names.
                 Common types: Character, Problem, Scene, Setting, Overview.
                 """)]
    public OperationResult<IEnumerable<string>> GetKeyQuestionElements()
    {
        return OperationResult<IEnumerable<string>>.Success(toolsData.KeyQuestionsSource.Keys);
    }

    /// <summary>
    /// Gets key questions for an element type
    /// </summary>
    /// <param name="elementType">The element type (e.g., Character, Problem, Scene)</param>
    /// <returns>Result containing tuples of (Topic, Question), or error if element type not found</returns>
    [KernelFunction]
    [Description("""
                 Gets key questions to help develop a story element.
                 This is step 2 of 2 in the key questions workflow.
                 Call GetKeyQuestionElements first to get valid element type names.
                 Returns tuples of (Topic, Question):
                 - Topic: The aspect being developed (e.g., "Motivation", "Backstory")
                 - Question: A prompt to help the author think about this aspect
                 Use these questions to guide element development or prompt the user.
                 """)]
    public OperationResult<IEnumerable<(string Topic, string Question)>> GetKeyQuestions(string elementType)
    {
        if (!toolsData.KeyQuestionsSource.TryGetValue(elementType, out var questions))
            return OperationResult<IEnumerable<(string Topic, string Question)>>.Failure($"No key questions for element type '{elementType}'");

        return OperationResult<IEnumerable<(string Topic, string Question)>>.Success(
            questions.Select(q => (q.Topic, q.Question)));
    }

    /// <summary>
    /// Gets all master plot names
    /// </summary>
    /// <returns>Result containing the list of master plot names</returns>
    [KernelFunction]
    [Description("""
                 Gets all master plot template names (Tobias's 20 Master Plots).
                 This is step 1 of 3 in the master plots workflow.
                 Next: Call GetMasterPlotNotes to understand a plot pattern.
                 Then: Call GetMasterPlotScenes to get the scene breakdown.
                 Plots include: Quest, Adventure, Pursuit, Rescue, Escape, Revenge,
                 The Riddle, Rivalry, Underdog, Temptation, Metamorphosis, Transformation,
                 Maturation, Love, Forbidden Love, Sacrifice, Discovery, Wretched Excess,
                 Ascension, Descension.
                 """)]
    public OperationResult<IEnumerable<string>> GetMasterPlotNames()
    {
        return OperationResult<IEnumerable<string>>.Success(
            toolsData.MasterPlotsSource.Select(p => p.PlotPatternName));
    }

    /// <summary>
    /// Gets notes for a master plot
    /// </summary>
    /// <param name="plotName">The master plot name</param>
    /// <returns>Result containing the plot notes, or error if plot not found</returns>
    [KernelFunction]
    [Description("""
                 Gets the descriptive notes explaining a master plot pattern.
                 This is step 2 of 3 in the master plots workflow.
                 Call GetMasterPlotNames first to get valid plot names.
                 Next: Call GetMasterPlotScenes to get the scene breakdown.
                 The notes explain the plot pattern's key characteristics and themes.
                 """)]
    public OperationResult<string> GetMasterPlotNotes(string plotName)
    {
        var plot = toolsData.MasterPlotsSource.FirstOrDefault(p => p.PlotPatternName == plotName);
        if (plot == null)
            return OperationResult<string>.Failure($"No master plot '{plotName}' found");

        return OperationResult<string>.Success(plot.PlotPatternNotes);
    }

    /// <summary>
    /// Gets the scene breakdown for a master plot
    /// </summary>
    /// <param name="plotName">The master plot name</param>
    /// <returns>Result containing tuples of (SceneTitle, Notes), or error if plot not found</returns>
    [KernelFunction]
    [Description("""
                 Gets the scene breakdown for a master plot pattern.
                 This is step 3 of 3 in the master plots workflow.
                 Call GetMasterPlotNames first to get valid plot names.
                 Returns tuples of (SceneTitle, Notes):
                 - SceneTitle: Name of this story beat (e.g., "Call to Adventure")
                 - Notes: Description of what happens in this beat
                 Use these to structure a story or create Scene elements with AddElement.
                 """)]
    public OperationResult<IEnumerable<(string SceneTitle, string Notes)>> GetMasterPlotScenes(string plotName)
    {
        var plot = toolsData.MasterPlotsSource.FirstOrDefault(p => p.PlotPatternName == plotName);
        if (plot == null)
            return OperationResult<IEnumerable<(string SceneTitle, string Notes)>>.Failure($"No master plot '{plotName}' found");

        return OperationResult<IEnumerable<(string SceneTitle, string Notes)>>.Success(
            plot.PlotPatternScenes.Select(s => (s.SceneTitle, s.Notes)));
    }

    /// <summary>
    /// Gets all stock scene categories
    /// </summary>
    /// <returns>Result containing the list of category names</returns>
    [KernelFunction]
    [Description("""
                 Gets all stock scene categories for scene inspiration.
                 This is step 1 of 2 in the stock scenes workflow.
                 Next: Call GetStockScenes with one of these category names.
                 Categories organize common scene types by genre or purpose.
                 """)]
    public OperationResult<IEnumerable<string>> GetStockSceneCategories()
    {
        return OperationResult<IEnumerable<string>>.Success(toolsData.StockScenesSource.Keys);
    }

    /// <summary>
    /// Gets stock scenes for a category
    /// </summary>
    /// <param name="category">The stock scene category name</param>
    /// <returns>Result containing the list of scenes, or error if category not found</returns>
    [KernelFunction]
    [Description("""
                 Gets stock scene descriptions for a category.
                 This is step 2 of 2 in the stock scenes workflow.
                 Call GetStockSceneCategories first to get valid category names.
                 Returns scene descriptions that can inspire Scene elements.
                 Use AddElement to create a Scene, then set its Description property
                 using UpdateElementProperty with the stock scene text.
                 """)]
    public OperationResult<IEnumerable<string>> GetStockScenes(string category)
    {
        if (toolsData.StockScenesSource.TryGetValue(category, out var scenes))
            return OperationResult<IEnumerable<string>>.Success(scenes);

        return OperationResult<IEnumerable<string>>.Failure($"No stock scene category '{category}' found");
    }

    // ===== Beat Sheets API =====
    // Note: To find Scenes/Problems for beat assignment, use GetAllElements() or SearchForText()
    // and filter by ElementType (Scene or Problem). A convenience method may be added in the future.

    /// <summary>
    /// Gets all beat sheet template names
    /// </summary>
    [KernelFunction]
    [Description("""
                 Gets all beat sheet template names for story structure.
                 This is step 1 in the beat sheets workflow.
                 Next: Call GetBeatSheet to preview a template's beats.
                 Then: Call ApplyBeatSheetToProblem to apply it to a Problem element.
                 Templates include various storytelling frameworks like Three Act Structure,
                 Hero's Journey, Save the Cat, etc.
                 """)]
    public OperationResult<IEnumerable<string>> GetBeatSheetNames()
    {
        return OperationResult<IEnumerable<string>>.Success(
            toolsData.BeatSheetSource.Select(b => b.PlotPatternName));
    }

    /// <summary>
    /// Gets a beat sheet template by name
    /// </summary>
    [KernelFunction]
    [Description("""
                 Gets a beat sheet template by name for preview.
                 This is step 2 in the beat sheets workflow.
                 Call GetBeatSheetNames first to get valid template names.
                 Next: Call ApplyBeatSheetToProblem to apply it to a Problem.
                 Returns (Description, Beats):
                 - Description: Overview of this storytelling framework
                 - Beats: List of (BeatName, BeatNotes) tuples defining story structure
                 """)]
    public OperationResult<(string Description, IEnumerable<(string BeatName, string BeatNotes)> Beats)> GetBeatSheet(string beatSheetName)
    {
        var beatSheet = toolsData.BeatSheetSource.FirstOrDefault(b => b.PlotPatternName == beatSheetName);
        if (beatSheet == null)
            return OperationResult<(string, IEnumerable<(string, string)>)>.Failure($"No beat sheet '{beatSheetName}' found");

        var beats = beatSheet.PlotPatternScenes.Select(s => (s.SceneTitle, s.Notes));
        return OperationResult<(string, IEnumerable<(string, string)>)>.Success((beatSheet.PlotPatternNotes, beats));
    }

    /// <summary>
    /// Gets the writing-craft link and the facts of a beat sheet (issue #1730)
    /// </summary>
    [KernelFunction]
    [Description("""
                 Gets the writing-craft link and the facts of a beat sheet template.
                 beatSheetName MUST be a name from GetBeatSheetNames.
                 Returns (Link, Genres, Focus, Size):
                 - Link: URL of a page about the structure
                 - Genres: entries of the Genre list the sheet fits; empty means any genre
                 - Focus: Plot, Character or Both
                 - Size: Full (for the Story Problem) or Mini (for a smaller Problem)
                 Fails for "Custom Beat Sheet" and "Load Custom Beat Sheet from file...".
                 """)]
    public OperationResult<(string Link, IEnumerable<string> Genres, string Focus, string Size)> GetBeatSheetFacts(string beatSheetName)
    {
        var beatSheet = toolsData.BeatSheetSource.FirstOrDefault(b => b.PlotPatternName == beatSheetName);
        if (beatSheet == null || string.IsNullOrEmpty(beatSheet.Link))
            return OperationResult<(string, IEnumerable<string>, string, string)>.Failure($"No beat sheet '{beatSheetName}' found");

        return OperationResult<(string, IEnumerable<string>, string, string)>.Success(
            (beatSheet.Link, beatSheet.Genres.ToList(), beatSheet.Focus, beatSheet.Size));
    }

    /// <summary>
    /// Gets the names of the starred beat sheets (issue #1730)
    /// </summary>
    [KernelFunction]
    [Description("""
                 Gets the names of the beat sheet templates the user has starred, sorted.
                 Starred sheets show first in StoryCAD's beat sheet lists, and are the user's preferred sheets.
                 """)]
    public OperationResult<IEnumerable<string>> GetStarredBeatSheets()
    {
        var preferences = Ioc.Default.GetService<PreferenceService>();
        var starred = preferences?.Model.StarredBeatSheets ?? new List<string>();
        var names = toolsData.BeatSheetSource
            .Where(b => !string.IsNullOrEmpty(b.Link) && starred.Contains(b.PlotPatternName))
            .Select(b => b.PlotPatternName)
            .ToList();
        names.Sort();
        return OperationResult<IEnumerable<string>>.Success(names);
    }

    /// <summary>
    /// Applies a beat sheet template to a Problem's structure
    /// </summary>
    [KernelFunction]
    [Description("""
                 Applies a beat sheet template to a Problem element's structure.
                 This is step 3 in the beat sheets workflow.
                 problemGuid MUST be the GUID of a Problem element.
                 beatSheetName MUST be a name from GetBeatSheetNames.
                 This replaces the beats of the Problem.
                 The elements that were on the old beats still belong to the Problem, on no beat,
                 in the order of the old beats. Call GetElementsOnNoBeat to list them.
                 After applying:
                 - Call GetProblemStructure to see the beats
                 - Call AssignElementToBeat to link Scenes/Problems to beats
                 - Call CreateBeat, UpdateBeat, DeleteBeat, MoveBeat to customize
                 """)]
    public OperationResult<bool> ApplyBeatSheetToProblem(Guid problemGuid, string beatSheetName)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var beatSheet = toolsData.BeatSheetSource.FirstOrDefault(b => b.PlotPatternName == beatSheetName);
        if (beatSheet == null)
            return OperationResult<bool>.Failure($"No beat sheet '{beatSheetName}' found");

        var beats = new ObservableCollection<StructureBeat>(
            beatSheet.PlotPatternScenes.Select(scene => new StructureBeat(scene.SceneTitle, scene.Notes)));
        outlineService.SetBeatSheet(CurrentModel, (ProblemModel)element, beatSheet.PlotPatternNotes,
            beatSheetName, beats);

        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Gets the current structure of a Problem
    /// </summary>
    [KernelFunction]
    [Description("""
                 Gets the current structure of a Problem element.
                 problemGuid MUST be the GUID of a Problem element.
                 Returns (Title, Description, Beats):
                 - Title: Name of the applied beat sheet template
                 - Description: Overview of the structure
                 - Beats: List of (BeatTitle, BeatDescription, LinkedElement) tuples
                   LinkedElement is the GUID of an assigned Scene/Problem, or null if unassigned.
                 Use this to view structure after ApplyBeatSheetToProblem or to check assignments.
                 """)]
    public OperationResult<(string Title, string Description, IEnumerable<(string BeatTitle, string BeatDescription, Guid? LinkedElement)> Beats)> GetProblemStructure(Guid problemGuid)
    {
        if (CurrentModel == null)
            return OperationResult<(string, string, IEnumerable<(string, string, Guid?)>)>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<(string, string, IEnumerable<(string, string, Guid?)>)>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        var beats = problem.StructureBeats.Select(b => (
            b.Title,
            b.Description,
            // TODO: API should use Guid.Empty instead of null? StoryCAD uses Guid.Empty
            // everywhere else for "unassigned". Returning null here means API consumers
            // see a different convention than the rest of the codebase.
            b.Guid == Guid.Empty ? (Guid?)null : b.Guid
        ));

        return OperationResult<(string, string, IEnumerable<(string, string, Guid?)>)>.Success(
            (problem.StructureTitle ?? "", problem.StructureDescription ?? "", beats));
    }

    /// <summary>
    /// Assigns a Scene or Problem element to a beat
    /// </summary>
    [KernelFunction]
    [Description("""
                 Assigns a Scene or Problem element to a beat in the structure.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 beatIndex is 0-based (first beat is index 0).
                 elementGuid MUST be the GUID of a Scene or Problem element.
                 To find Scenes/Problems: Call GetAllElements and filter by ElementType,
                 or call SearchForText to find elements by name.
                 The element then belongs to the Problem. A Scene can be on more than one beat
                 and in more than one Problem. A Problem belongs to one Problem and is on one beat:
                 assigning it moves it from where it was.
                 If the beat already has an element, that element stays in the Problem, on no beat.
                 Use ClearBeatAssignment to take an element off a beat.
                 """)]
    public OperationResult<bool> AssignElementToBeat(Guid problemGuid, int beatIndex, Guid elementGuid)
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<bool>.Failure("No StoryModel available");

            var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
            if (element == null || element.ElementType != StoryItemType.Problem)
                return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

            var problem = (ProblemModel)element;
            if (beatIndex < 0 || beatIndex >= problem.StructureBeats.Count)
                return OperationResult<bool>.Failure($"Beat index {beatIndex} is out of range");

            // Verify the element to assign exists and is a Scene or Problem
            var targetElement = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == elementGuid);
            if (targetElement == null)
                return OperationResult<bool>.Failure($"Element with GUID '{elementGuid}' not found");
            if (targetElement.ElementType != StoryItemType.Scene && targetElement.ElementType != StoryItemType.Problem)
                return OperationResult<bool>.Failure("Only Scene or Problem elements can be assigned to beats");

            outlineService.AssignElementToBeat(CurrentModel, problem, beatIndex, elementGuid);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in AssignElementToBeat: {ex.Message}");
        }
    }

    /// <summary>
    /// Clears the element assignment from a beat
    /// </summary>
    [KernelFunction]
    [Description("""
                 Clears the element assignment from a beat.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 beatIndex is 0-based (first beat is index 0).
                 After clearing, the beat remains but has no linked Scene/Problem.
                 The element still belongs to the Problem, on no beat.
                 Use AssignElementToBeat to assign a new element.
                 """)]
    public OperationResult<bool> ClearBeatAssignment(Guid problemGuid, int beatIndex)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        if (beatIndex < 0 || beatIndex >= problem.StructureBeats.Count)
            return OperationResult<bool>.Failure($"Beat index {beatIndex} is out of range");

        outlineService.UnasignBeat(CurrentModel, problem, beatIndex);
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Creates a new beat in a Problem's structure
    /// </summary>
    [KernelFunction]
    [Description("""
                 Creates a new beat at the end of a Problem's structure.
                 problemGuid MUST be the GUID of a Problem element.
                 title is the beat name (e.g., "Climax", "Resolution").
                 description explains what happens in this story beat.
                 New beats are added at the end; use MoveBeat to reorder.
                 Use AssignElementToBeat to link a Scene/Problem to the new beat.
                 """)]
    public OperationResult<bool> CreateBeat(Guid problemGuid, string title, string description)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        problem.StructureBeats.Add(new StructureBeat(title, description));
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Updates a beat's title and description
    /// </summary>
    [KernelFunction]
    [Description("""
                 Updates a beat's title and description.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 beatIndex is 0-based (first beat is index 0).
                 title is the new beat name.
                 description is the new beat explanation.
                 This preserves any existing element assignment on the beat.
                 """)]
    public OperationResult<bool> UpdateBeat(Guid problemGuid, int beatIndex, string title, string description)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        if (beatIndex < 0 || beatIndex >= problem.StructureBeats.Count)
            return OperationResult<bool>.Failure($"Beat index {beatIndex} is out of range");

        problem.StructureBeats[beatIndex].Title = title;
        problem.StructureBeats[beatIndex].Description = description;
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Deletes a beat from a Problem's structure
    /// </summary>
    [KernelFunction]
    [Description("""
                 Deletes a beat from the Problem's structure.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 beatIndex is 0-based (first beat is index 0).
                 This is a destructive action - the beat is removed.
                 An element that was on the beat still belongs to the Problem, on no beat.
                 Remaining beats shift down to fill the gap.
                 """)]
    public OperationResult<bool> DeleteBeat(Guid problemGuid, int beatIndex)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        if (beatIndex < 0 || beatIndex >= problem.StructureBeats.Count)
            return OperationResult<bool>.Failure($"Beat index {beatIndex} is out of range");

        outlineService.DeleteBeat(CurrentModel, problem, beatIndex);
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Moves a beat from one position to another
    /// </summary>
    [KernelFunction]
    [Description("""
                 Moves a beat from one position to another.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 fromIndex is the current 0-based position of the beat.
                 toIndex is the new 0-based position for the beat.
                 The beat's title, description, and element assignment move together.
                 Other beats shift to accommodate the move.
                 """)]
    public OperationResult<bool> MoveBeat(Guid problemGuid, int fromIndex, int toIndex)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        if (fromIndex < 0 || fromIndex >= problem.StructureBeats.Count)
            return OperationResult<bool>.Failure($"From index {fromIndex} is out of range");
        if (toIndex < 0 || toIndex >= problem.StructureBeats.Count)
            return OperationResult<bool>.Failure($"To index {toIndex} is out of range");

        problem.StructureBeats.Move(fromIndex, toIndex);
        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Gives a Scene or a Problem to a Problem, on no beat
    /// </summary>
    [KernelFunction]
    [Description("""
                 Gives a Scene or Problem element to a Problem, on no beat.
                 problemGuid MUST be the GUID of a Problem element. It needs no beat sheet.
                 elementGuid MUST be the GUID of a Scene or Problem element.
                 Use this when the element belongs to the Problem and its beat is not decided.
                 A Scene can be in more than one Problem. A Problem belongs to one Problem:
                 adding it moves it from where it was.
                 Use AssignElementToBeat to put the element on a beat later.
                 Use GetElementsOnNoBeat to list the elements that are on no beat.
                 """)]
    public OperationResult<bool> AddElementToProblem(Guid problemGuid, Guid elementGuid)
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<bool>.Failure("No StoryModel available");

            var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
            if (element == null || element.ElementType != StoryItemType.Problem)
                return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

            outlineService.AddStructureElement(CurrentModel, (ProblemModel)element, elementGuid);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in AddElementToProblem: {ex.Message}");
        }
    }

    /// <summary>
    /// Takes a Scene or a Problem out of a Problem, and off each beat of that Problem
    /// </summary>
    [KernelFunction]
    [Description("""
                 Removes a Scene or Problem element from a Problem.
                 problemGuid MUST be the GUID of a Problem element.
                 elementGuid MUST be the GUID of an element that belongs to that Problem.
                 The element comes off every beat of the Problem and no longer belongs to it.
                 The element itself is not deleted.
                 To take an element off one beat and keep it in the Problem, use ClearBeatAssignment.
                 """)]
    public OperationResult<bool> RemoveElementFromProblem(Guid problemGuid, Guid elementGuid)
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<bool>.Failure("No StoryModel available");

            var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
            if (element == null || element.ElementType != StoryItemType.Problem)
                return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

            outlineService.RemoveStructureElement(CurrentModel, (ProblemModel)element, elementGuid);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in RemoveElementFromProblem: {ex.Message}");
        }
    }

    /// <summary>
    /// Gets the elements that belong to a Problem and are on none of its beats
    /// </summary>
    [KernelFunction]
    [Description("""
                 Lists the Scene and Problem elements that belong to a Problem and are on none of its beats.
                 problemGuid MUST be the GUID of a Problem element.
                 Returns the GUID, Name and Type (Scene or Problem) of each element.
                 Elements in the trash are not listed.
                 Use AssignElementToBeat to put one of them on a beat.
                 Use GetProblemStructure to see the elements that are on beats.
                 """)]
    public OperationResult<IEnumerable<(Guid Guid, string Name, string Type)>> GetElementsOnNoBeat(Guid problemGuid)
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<IEnumerable<(Guid, string, string)>>.Failure("No StoryModel available");

            var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
            if (element == null || element.ElementType != StoryItemType.Problem)
                return OperationResult<IEnumerable<(Guid, string, string)>>.Failure($"Problem with GUID '{problemGuid}' not found");

            var elements = new List<(Guid, string, string)>();
            foreach (var guid in outlineService.GetElementsOnNoBeat((ProblemModel)element))
            {
                var member = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == guid);
                if (member != null && !outlineService.IsInTrash(member))
                    elements.Add((member.Uuid, member.Name, member.ElementType.ToString()));
            }

            return OperationResult<IEnumerable<(Guid, string, string)>>.Success(elements);
        }
        catch (Exception ex)
        {
            return OperationResult<IEnumerable<(Guid, string, string)>>.Failure($"Error in GetElementsOnNoBeat: {ex.Message}");
        }
    }

    /// <summary>
    /// Gets the beat tree of the outline: the Story Problem and every Problem under it, with their beats
    /// </summary>
    [KernelFunction]
    [Description("""
                 Reads the whole beat tree in one call: the Story Problem and every Problem under it.
                 Returns one column for each Problem, in the order of the Beat Tree window.
                 Column 1 is the Story Problem. Each Problem appears once.
                 Each column has its Number, Level, ProblemGuid, ProblemName, BeatSheetName,
                 Beats (Index from 0, Title, Description, Element) and ElementsOnNoBeat.
                 An element has its Guid, Name and Type (Scene or Problem). Element is null on an empty beat.
                 To change a column, pass its ProblemGuid to ApplyBeatSheetToProblem, AssignElementToBeat
                 or another beat call. Do not use Number to find a column again: a change to the beats
                 can change the order. Read the tree again when you need the new order, or after beats are
                 added, moved, deleted or replaced by a beat sheet. Putting an element on a beat changes no GUID and no beat Index.
                 Level is the depth at which the tree first reaches the Problem.
                 In an old outline, a beat can still name an element that is in the trash. It is
                 returned on the beat, and a Problem in the trash has no column.
                 Fails when the outline has no Story Problem.
                 """)]
    public OperationResult<IReadOnlyList<BeatTreeColumn>> GetBeatTree()
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<IReadOnlyList<BeatTreeColumn>>.Failure("No StoryModel available");

            var nodes = BeatTreeOrder.Walk(CurrentModel);
            if (nodes.Count == 0)
                return OperationResult<IReadOnlyList<BeatTreeColumn>>.Failure(
                    "This outline has no beat tree, because it has no Story Problem. " +
                    "Set the Story Problem on the Story Overview.");

            var elements = CurrentModel.StoryElements.StoryElementGuids;
            BeatTreeElement ElementOf(Guid guid) => elements.TryGetValue(guid, out var element)
                ? new BeatTreeElement(element.Uuid, element.Name ?? string.Empty, element.ElementType.ToString())
                : null;

            var columns = nodes.Select((node, i) => new BeatTreeColumn(
                i + 1,
                node.Level,
                node.Problem.Uuid,
                node.Problem.Name ?? string.Empty,
                node.Problem.StructureTitle ?? string.Empty,
                (node.Problem.StructureBeats ?? new())
                    .Select((beat, index) => new BeatTreeBeat(
                        index, beat.Title ?? string.Empty, beat.Description ?? string.Empty, ElementOf(beat.Guid)))
                    .ToList(),
                outlineService.GetElementsOnNoBeat(node.Problem)
                    .Where(guid => elements.TryGetValue(guid, out var element) && !outlineService.IsInTrash(element))
                    .Select(ElementOf)
                    .ToList())).ToList();

            return OperationResult<IReadOnlyList<BeatTreeColumn>>.Success(columns);
        }
        catch (Exception ex)
        {
            return OperationResult<IReadOnlyList<BeatTreeColumn>>.Failure($"Error in GetBeatTree: {ex.Message}");
        }
    }

    /// <summary>
    /// Moves the element of one beat to another beat of the same Problem
    /// </summary>
    [KernelFunction]
    [Description("""
                 Moves the element on one beat to another beat of the same Problem.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 fromBeatIndex is the 0-based index of the beat that has the element.
                 toBeatIndex is the 0-based index of the beat that gets the element.
                 The beats stay where they are; only the element moves.
                 If the target beat already has an element, that element stays in the Problem, on no beat.
                 To move a beat itself, use MoveBeat.
                 """)]
    public OperationResult<bool> MoveBeatElement(Guid problemGuid, int fromBeatIndex, int toBeatIndex)
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<bool>.Failure("No StoryModel available");

            var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
            if (element == null || element.ElementType != StoryItemType.Problem)
                return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

            var problem = (ProblemModel)element;
            if (fromBeatIndex < 0 || fromBeatIndex >= problem.StructureBeats.Count)
                return OperationResult<bool>.Failure($"Beat index {fromBeatIndex} is out of range");
            if (toBeatIndex < 0 || toBeatIndex >= problem.StructureBeats.Count)
                return OperationResult<bool>.Failure($"Beat index {toBeatIndex} is out of range");

            outlineService.MoveBeatElement(CurrentModel, problem, fromBeatIndex, toBeatIndex);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error in MoveBeatElement: {ex.Message}");
        }
    }

    /// <summary>
    /// Moves a story element from its current parent to a new parent node.
    /// </summary>
    [KernelFunction]
    [Description("""
                 Moves a story element to a new parent in the outline tree.
                 elementGuid is the GUID of the element to move.
                 newParentGuid is the GUID of the element that will become the new parent.
                 index is an optional 0-based position within the new parent's children;
                 omit or pass null to append. Valid range is 0..Children.Count (post-detach).
                 Cannot move root elements, TrashCan elements, or create circular references.
                 Call save_outline after to persist.
                 """)]
    public OperationResult<bool> MoveElement(Guid elementGuid, Guid newParentGuid, int? index = null)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        if (CurrentModel.ExplorerView == null || CurrentModel.ExplorerView.Count == 0)
            return OperationResult<bool>.Failure("ExplorerView is not available");

        if (elementGuid == newParentGuid)
            return OperationResult<bool>.Failure("Cannot move an element to itself");

        // Find nodes in the ExplorerView tree (not element.Node, which may point to NarratorView)
        var elementNode = FindNodeInTree(CurrentModel.ExplorerView[0], elementGuid);
        if (elementNode == null)
            return OperationResult<bool>.Failure($"Element with GUID '{elementGuid}' not found in ExplorerView");

        var newParentNode = FindNodeInTree(CurrentModel.ExplorerView[0], newParentGuid);
        if (newParentNode == null)
            return OperationResult<bool>.Failure($"New parent with GUID '{newParentGuid}' not found in ExplorerView");

        if (elementNode.IsRoot)
            return OperationResult<bool>.Failure("Cannot move the root element");

        if (elementNode.Type == StoryItemType.TrashCan)
            return OperationResult<bool>.Failure("Cannot move the TrashCan");

        // Check for circular reference: walk up from newParent to ensure element is not an ancestor
        var current = newParentNode;
        while (current != null)
        {
            if (current.Uuid == elementGuid)
                return OperationResult<bool>.Failure("Cannot move an element to one of its own descendants");
            current = current.Parent;
        }

        // Perform the move in the ExplorerView tree
        var oldParent = elementNode.Parent;
        if (oldParent == null)
            return OperationResult<bool>.Failure("Element has no parent to detach from");

        // Validate index against the post-removal child count of the target parent
        // BEFORE mutating tree state, so a bad index leaves the tree unchanged.
        int targetCount = (oldParent == newParentNode)
            ? newParentNode.Children.Count - 1
            : newParentNode.Children.Count;
        if (index.HasValue && (index.Value < 0 || index.Value > targetCount))
            return OperationResult<bool>.Failure($"Index {index} is out of range");

        oldParent.Children.Remove(elementNode);
        elementNode.Parent = newParentNode;

        if (!index.HasValue || index.Value == newParentNode.Children.Count)
            newParentNode.Children.Add(elementNode);
        else
            newParentNode.Children.Insert(index.Value, elementNode);

        return OperationResult<bool>.Success(true);
    }

    /// <summary>
    /// Finds a StoryNodeItem by GUID in a tree by recursive depth-first search.
    /// </summary>
    private static StoryNodeItem FindNodeInTree(StoryNodeItem root, Guid guid)
    {
        if (root.Uuid == guid)
            return root;

        foreach (var child in root.Children)
        {
            var found = FindNodeInTree(child, guid);
            if (found != null)
                return found;
        }

        return null;
    }

    /// <inheritdoc />
    public OperationResult<bool> SelectStoryElement(Guid elementGuid)
    {
        try
        {
            if (CurrentModel == null)
                return OperationResult<bool>.Failure("No current model");

            if (CurrentModel.ExplorerView == null || CurrentModel.ExplorerView.Count == 0)
                return OperationResult<bool>.Failure("Explorer view is empty");

            StoryNodeItem node = null;
            foreach (var root in CurrentModel.ExplorerView)
            {
                node = FindNodeInTree(root, elementGuid);
                if (node != null)
                    break;
            }

            if (node == null)
                return OperationResult<bool>.Failure($"No tree node for element {elementGuid}");

            var shell = Ioc.Default.GetService<ShellViewModel>();
            if (shell == null)
                return OperationResult<bool>.Failure("ShellViewModel not available");

            shell.TreeViewNodeClicked(node);
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Saves a Problem's beat sheet structure to a .stbeat file
    /// </summary>
    [KernelFunction]
    [Description("""
                 Saves a Problem's beat sheet to a .stbeat file.
                 problemGuid MUST be the GUID of a Problem element with beats.
                 filePath is the full path where the file will be saved.
                 The Problem must have beats applied (via ApplyBeatSheetToProblem or CreateBeat).
                 The saved file can be loaded into another Problem using LoadBeatSheet.
                 """)]
    public OperationResult<bool> SaveBeatSheet(Guid problemGuid, string filePath)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        var problem = (ProblemModel)element;
        if (problem.StructureBeats == null || problem.StructureBeats.Count == 0)
            return OperationResult<bool>.Failure("Problem has no beats to save");

        try
        {
            outlineService.SaveBeatsheet(filePath, problem.StructureDescription, problem.StructureBeats.ToList());
            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error saving beat sheet: {ex.Message}");
        }
    }

    /// <summary>
    /// Loads a beat sheet from a .stbeat file into a Problem's structure
    /// </summary>
    [KernelFunction]
    [Description("""
                 Loads a beat sheet from a .stbeat file into a Problem.
                 problemGuid MUST be the GUID of a Problem element.
                 filePath is the full path to the .stbeat file to load.
                 This replaces any existing beats on the Problem.
                 The elements that were on the old beats still belong to the Problem, on no beat,
                 in the order of the old beats. Call GetElementsOnNoBeat to list them.
                 Use SaveBeatSheet to create .stbeat files from existing Problems.
                 """)]
    public OperationResult<bool> LoadBeatSheet(Guid problemGuid, string filePath)
    {
        if (CurrentModel == null)
            return OperationResult<bool>.Failure("No StoryModel available");

        var element = CurrentModel.StoryElements.FirstOrDefault(e => e.Uuid == problemGuid);
        if (element == null || element.ElementType != StoryItemType.Problem)
            return OperationResult<bool>.Failure($"Problem with GUID '{problemGuid}' not found");

        if (!File.Exists(filePath))
            return OperationResult<bool>.Failure($"File not found: {filePath}");

        try
        {
            var savedBeatSheet = outlineService.LoadBeatsheet(filePath);
            var beats = new ObservableCollection<StructureBeat>(
                savedBeatSheet.Beats.Select(beat => new StructureBeat(beat.Title, beat.Description)));
            outlineService.SetBeatSheet(CurrentModel, (ProblemModel)element, savedBeatSheet.Description,
                Path.GetFileNameWithoutExtension(filePath), beats);

            return OperationResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return OperationResult<bool>.Failure($"Error loading beat sheet: {ex.Message}");
        }
    }

    #endregion
}
