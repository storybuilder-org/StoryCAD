using System.Collections.ObjectModel;
using StoryCADLib.Services.API;

namespace StoryCADLib.Services.Collaborator.Contracts;

/// <summary>
///     Interface for existing StoryCADAPI methods that Collaborator uses
/// </summary>
public interface IStoryCADAPI
{
    /// <summary>
    ///     The current story model being worked on
    /// </summary>
    StoryModel CurrentModel { get; set; }

    /// <summary>
    ///     Creates a new empty outline
    /// </summary>
    /// <param name="name">Name of the story</param>
    /// <param name="author">Author of the story</param>
    /// <param name="templateIndex">Template index to use</param>
    /// <returns>Result with list of created element GUIDs</returns>
    Task<OperationResult<List<Guid>>> CreateEmptyOutline(string name, string author, string templateIndex);

    /// <summary>
    ///     Writes the outline to a file
    /// </summary>
    /// <param name="filePath">Path to write the file to</param>
    /// <returns>Result with the file path</returns>
    Task<OperationResult<string>> WriteOutline(string filePath);

    /// <summary>
    ///     Gets all story elements in the current model
    /// </summary>
    /// <returns>OperationResult containing the collection of all story elements</returns>
    OperationResult<ObservableCollection<StoryElement>> GetAllElements();

    /// <summary>
    ///     Gets all story elements of a specific type
    /// </summary>
    /// <param name="elementType">The type of elements to retrieve</param>
    /// <returns>OperationResult containing a list of matching story elements</returns>
    OperationResult<List<StoryElement>> GetElementsByType(StoryItemType elementType);

    /// <summary>
    ///     Updates a story element
    /// </summary>
    /// <param name="newElement">The updated element</param>
    /// <param name="guid">The GUID of the element to update</param>
    /// <returns>Result of the update operation</returns>
    OperationResult<bool> UpdateStoryElement(object newElement, Guid guid);

    /// <summary>
    ///     Updates multiple properties of an element
    /// </summary>
    /// <param name="elementGuid">The GUID of the element to update</param>
    /// <param name="properties">Dictionary of property names and values</param>
    /// <returns>Result of the update operation</returns>
    OperationResult<bool> UpdateElementProperties(Guid elementGuid, Dictionary<string, object> properties);

    /// <summary>
    ///     Updates a single property of an element
    /// </summary>
    /// <param name="elementGuid">The GUID of the element to update</param>
    /// <param name="propertyName">Name of the property to update</param>
    /// <param name="newValue">New value for the property</param>
    /// <returns>Result of the operation</returns>
    OperationResult<object> UpdateElementProperty(Guid elementGuid, string propertyName, object newValue);

    /// <summary>
    ///     Collaborator #267: records that Collaborator was the last to change a property, with the
    ///     value it has now. The outline keeps a code computed from the text, the workflow and the date.
    /// </summary>
    /// <param name="elementGuid">The GUID of the element</param>
    /// <param name="propertyName">Name of the property that Collaborator wrote</param>
    /// <param name="workflow">Title of the workflow that wrote it</param>
    /// <param name="items">For a property that holds items, the positions of the items it wrote; null for all</param>
    OperationResult<bool> RecordCollaboratorValue(Guid elementGuid, string propertyName, string workflow,
        IReadOnlyList<int> items = null);

    /// <summary>
    ///     Gets a story element by its GUID
    /// </summary>
    /// <param name="guid">The GUID of the element</param>
    /// <returns>OperationResult containing the story element if found, or error message if not</returns>
    OperationResult<StoryElement> GetStoryElement(Guid guid);

    /// <summary>
    ///     Selects a story element in the host StoryCAD tree and opens its page
    ///     (Collaborator gap workflow, issue #107 phase 6).
    /// </summary>
    OperationResult<bool> SelectStoryElement(Guid elementGuid);

    OperationResult<Guid> AddElement(StoryItemType typeToAdd, string parentGUID, string name, string GUIDOverride = "");

    OperationResult<Guid> AddElement(StoryItemType typeToAdd, string parentGUID, string name, Dictionary<string, object> properties, string GUIDOverride = "");

    OperationResult<StoryElement> GetStoryWorld();

    Task<OperationResult<bool>> OpenOutline(string path);

    Task<OperationResult<bool>> DeleteElement(Guid elementToDelete);

    OperationResult<bool> AddCastMember(Guid scene, Guid character);

    OperationResult<bool> AddImage(Guid element, StoryImage image);

    OperationResult<bool> RemoveImage(Guid element, Guid imageId);

    OperationResult<bool> UpdateImageCaption(Guid element, Guid imageId, string caption);

    OperationResult<bool> AddRelationship(
        Guid source, Guid recipient, string desc, bool mirror = false,
        string trait = "", string attitude = "", string notes = "");

    OperationResult<bool> MoveElement(Guid elementGuid, Guid newParentGuid, int? index = null);

    OperationResult<List<Dictionary<string, object>>> SearchForText(string searchText);

    OperationResult<List<Dictionary<string, object>>> SearchForReferences(Guid targetUuid);

    OperationResult<int> RemoveReferences(Guid targetUuid);

    OperationResult<List<Dictionary<string, object>>> SearchInSubtree(Guid rootNodeGuid, string searchText);

    Task<OperationResult<bool>> RestoreFromTrash(Guid elementToRestore);

    Task<OperationResult<bool>> EmptyTrash();

    OperationResult<int> AddCollectionEntry(Guid elementGuid, string propertyName, object entry);

    OperationResult<bool> UpdateCollectionEntry(Guid elementGuid, string propertyName, int index, object entry);

    OperationResult<bool> RemoveCollectionEntry(Guid elementGuid, string propertyName, int index);

    #region Resource API (Issue #1223)

    /// <summary>
    /// Gets examples for a property from Lists.json
    /// </summary>
    /// <param name="propertyName">Property name matching a list key</param>
    /// <returns>Result containing the list values, or error if key not found</returns>
    OperationResult<IEnumerable<string>> GetExamples(string propertyName);

    /// <summary>
    /// Gets all conflict categories from Controls.json
    /// </summary>
    /// <returns>Result containing the list of conflict categories</returns>
    OperationResult<IEnumerable<string>> GetConflictCategories();

    /// <summary>
    /// Gets subcategories for a conflict category
    /// </summary>
    /// <param name="category">The conflict category name</param>
    /// <returns>Result containing the list of subcategories, or error if category not found</returns>
    OperationResult<IEnumerable<string>> GetConflictSubcategories(string category);

    /// <summary>
    /// Gets examples for a conflict category and subcategory
    /// </summary>
    /// <param name="category">The conflict category name</param>
    /// <param name="subcategory">The subcategory name within the category</param>
    /// <returns>Result containing the list of examples, or error if not found</returns>
    OperationResult<IEnumerable<string>> GetConflictExamples(string category, string subcategory);

    /// <summary>
    /// Applies a conflict description to a Problem's protagonist conflict field
    /// </summary>
    /// <param name="problemGuid">The GUID of the Problem element</param>
    /// <param name="conflictText">The conflict description text</param>
    /// <returns>Result indicating success or failure</returns>
    OperationResult<bool> ApplyConflictToProtagonist(Guid problemGuid, string conflictText);

    /// <summary>
    /// Applies a conflict description to a Problem's antagonist conflict field
    /// </summary>
    /// <param name="problemGuid">The GUID of the Problem element</param>
    /// <param name="conflictText">The conflict description text</param>
    /// <returns>Result indicating success or failure</returns>
    OperationResult<bool> ApplyConflictToAntagonist(Guid problemGuid, string conflictText);

    /// <summary>
    /// Gets all element types that have key questions available
    /// </summary>
    /// <returns>Result containing the list of element types</returns>
    OperationResult<IEnumerable<string>> GetKeyQuestionElements();

    /// <summary>
    /// Gets key questions for an element type
    /// </summary>
    /// <param name="elementType">The element type (e.g., Character, Problem, Scene)</param>
    /// <returns>Result containing tuples of (Topic, Question), or error if element type not found</returns>
    OperationResult<IEnumerable<(string Topic, string Question)>> GetKeyQuestions(string elementType);

    /// <summary>
    /// Gets all master plot names
    /// </summary>
    /// <returns>Result containing the list of master plot names</returns>
    OperationResult<IEnumerable<string>> GetMasterPlotNames();

    /// <summary>
    /// Gets notes for a master plot
    /// </summary>
    /// <param name="plotName">The master plot name</param>
    /// <returns>Result containing the plot notes, or error if plot not found</returns>
    OperationResult<string> GetMasterPlotNotes(string plotName);

    /// <summary>
    /// Gets the scene breakdown for a master plot
    /// </summary>
    /// <param name="plotName">The master plot name</param>
    /// <returns>Result containing tuples of (SceneTitle, Notes), or error if plot not found</returns>
    OperationResult<IEnumerable<(string SceneTitle, string Notes)>> GetMasterPlotScenes(string plotName);

    /// <summary>
    /// Gets all stock scene categories
    /// </summary>
    /// <returns>Result containing the list of category names</returns>
    OperationResult<IEnumerable<string>> GetStockSceneCategories();

    /// <summary>
    /// Gets stock scenes for a category
    /// </summary>
    /// <param name="category">The stock scene category name</param>
    /// <returns>Result containing the list of scenes, or error if category not found</returns>
    OperationResult<IEnumerable<string>> GetStockScenes(string category);

    // ===== Beat Sheets API =====

    /// <summary>
    /// Gets all beat sheet template names
    /// </summary>
    OperationResult<IEnumerable<string>> GetBeatSheetNames();

    /// <summary>
    /// Gets a beat sheet template by name
    /// </summary>
    OperationResult<(string Description, IEnumerable<(string BeatName, string BeatNotes)> Beats)> GetBeatSheet(string beatSheetName);

    /// <summary>
    /// Gets the writing-craft link and the facts of a beat sheet: its genres, its focus
    /// (Plot, Character or Both) and its size (Full or Mini). Issue #1730.
    /// </summary>
    OperationResult<(string Link, IEnumerable<string> Genres, string Focus, string Size)> GetBeatSheetFacts(string beatSheetName);

    /// <summary>
    /// Gets the names of the beat sheets the user has starred, sorted. Issue #1730.
    /// </summary>
    OperationResult<IEnumerable<string>> GetStarredBeatSheets();

    /// <summary>
    /// Applies a beat sheet template to a Problem's structure
    /// </summary>
    OperationResult<bool> ApplyBeatSheetToProblem(Guid problemGuid, string beatSheetName);

    /// <summary>
    /// Gets the current structure of a Problem
    /// </summary>
    OperationResult<(string Title, string Description, IEnumerable<(string BeatTitle, string BeatDescription, Guid? LinkedElement)> Beats)> GetProblemStructure(Guid problemGuid);

    /// <summary>
    /// Assigns a Scene or Problem element to a beat
    /// </summary>
    OperationResult<bool> AssignElementToBeat(Guid problemGuid, int beatIndex, Guid elementGuid);

    /// <summary>
    /// Clears the element assignment from a beat
    /// </summary>
    OperationResult<bool> ClearBeatAssignment(Guid problemGuid, int beatIndex);

    /// <summary>
    /// Creates a new beat in a Problem's structure
    /// </summary>
    OperationResult<bool> CreateBeat(Guid problemGuid, string title, string description);

    /// <summary>
    /// Updates a beat's title and description
    /// </summary>
    OperationResult<bool> UpdateBeat(Guid problemGuid, int beatIndex, string title, string description);

    /// <summary>
    /// Deletes a beat from a Problem's structure
    /// </summary>
    OperationResult<bool> DeleteBeat(Guid problemGuid, int beatIndex);

    /// <summary>
    /// Moves a beat from one position to another
    /// </summary>
    OperationResult<bool> MoveBeat(Guid problemGuid, int fromIndex, int toIndex);

    /// <summary>
    /// Gives a Scene or a Problem to a Problem, on no beat
    /// </summary>
    OperationResult<bool> AddElementToProblem(Guid problemGuid, Guid elementGuid);

    /// <summary>
    /// Takes a Scene or a Problem out of a Problem, and off each beat of that Problem
    /// </summary>
    OperationResult<bool> RemoveElementFromProblem(Guid problemGuid, Guid elementGuid);

    /// <summary>
    /// Gets the elements that belong to a Problem and are on none of its beats
    /// </summary>
    OperationResult<IEnumerable<(Guid Guid, string Name, string Type)>> GetElementsOnNoBeat(Guid problemGuid);

    /// <summary>
    /// Moves the element of one beat to another beat of the same Problem
    /// </summary>
    OperationResult<bool> MoveBeatElement(Guid problemGuid, int fromBeatIndex, int toBeatIndex);

    /// <summary>
    /// Saves a Problem's beat sheet structure to a .stbeat file
    /// </summary>
    /// <param name="problemGuid">The GUID of the Problem element with beats to save</param>
    /// <param name="filePath">The file path to save to (should end in .stbeat)</param>
    /// <returns>Result indicating success or failure</returns>
    OperationResult<bool> SaveBeatSheet(Guid problemGuid, string filePath);

    /// <summary>
    /// Loads a beat sheet from a .stbeat file into a Problem's structure
    /// </summary>
    /// <param name="problemGuid">The GUID of the Problem element to load beats into</param>
    /// <param name="filePath">The file path to load from</param>
    /// <returns>Result indicating success or failure</returns>
    OperationResult<bool> LoadBeatSheet(Guid problemGuid, string filePath);

    #endregion
}
