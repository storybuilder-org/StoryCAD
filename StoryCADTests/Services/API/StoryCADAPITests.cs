using System.Text.Json;
using CommunityToolkit.Mvvm.DependencyInjection;
using StoryCADLib.Models;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services.API;
using StoryCADLib.Services.Outline;
using StoryCADLib.ViewModels;
using StoryCADLib.Services;
using StoryCADTests.Services.Outline;
using static StoryCADTests.Services.Outline.StoryRoleRuleTests;

#nullable disable

namespace StoryCADTests.Services.API;

[TestClass]
public class StoryCADApiTests
{
    private readonly StoryCADApi _api = new(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

    [TestMethod]
    public async Task CreateOutlineWithInvalidTemplate()
    {
        // Arrange
        var name = "Test Outline";
        var author = "Test Author";
        var invalidTemplateIndex = "abc";

        // Act
        var result = await _api.CreateEmptyOutline(name, author, invalidTemplateIndex);

        // Assert
        Assert.IsFalse(result.IsSuccess, "Result should be a failure for an invalid template.");
        Assert.IsTrue(result.ErrorMessage.Contains("is not a valid template"),
            "Error message should indicate the template is invalid.");
    }

    [TestMethod]
    public async Task CreateEmptyOutline_WithOutOfRangeIndex_ReturnsFailure()
    {
        // "99" parses as an int but is not a defined OutlineTemplate.
        var result = await _api.CreateEmptyOutline("Test Outline", "Test Author", "99");

        Assert.IsFalse(result.IsSuccess, "An out-of-range numeric index should fail.");
        Assert.IsTrue(result.ErrorMessage.Contains("is not a valid template"));
    }

    [TestMethod]
    public async Task CreateEmptyOutline_WithTemplateName_Succeeds()
    {
        // The API should accept an OutlineTemplate member name, not just a numeric index.
        var result = await _api.CreateEmptyOutline("Test Outline", "Test Author",
            nameof(OutlineTemplate.Folders));

        Assert.IsTrue(result.IsSuccess, "A valid template name should succeed.");
        Assert.IsNotNull(result.Payload);
        Assert.IsTrue(result.Payload.Count > 0);
    }

    [TestMethod]
    public async Task CreateEmptyOutline_TemplateNameMatchesLegacyIndex()
    {
        // "Folders" and its legacy index "2" must produce the same outline structure.
        var byName = await _api.CreateEmptyOutline("By Name", "Test Author",
            nameof(OutlineTemplate.Folders));
        var byIndex = await _api.CreateEmptyOutline("By Index", "Test Author",
            ((int)OutlineTemplate.Folders).ToString());
        var blank = await _api.CreateEmptyOutline("Blank", "Test Author",
            nameof(OutlineTemplate.BlankOutline));

        Assert.IsTrue(byName.IsSuccess && byIndex.IsSuccess && blank.IsSuccess);
        Assert.AreEqual(byIndex.Payload.Count, byName.Payload.Count,
            "Creating by name and by legacy index should yield identical element counts.");
        Assert.AreNotEqual(blank.Payload.Count, byName.Payload.Count,
            "The Folders template should differ from a blank outline.");
    }

    [TestMethod]
    public async Task CreateEmptyOutline_TemplateName_IsCaseInsensitive()
    {
        var result = await _api.CreateEmptyOutline("Test Outline", "Test Author", "folders");

        Assert.IsTrue(result.IsSuccess, "Template name matching should be case-insensitive.");
    }

    [TestMethod]
    public async Task CreateEmptyOutlineWithValidTemplate()
    {
        // Arrange
        var name = "Test Outline";
        var author = "Test Author";
        var validTemplateIndex = "0";

        // Act
        var result = await _api.CreateEmptyOutline(name, author, validTemplateIndex);

        // Assert
        Assert.IsTrue(result.IsSuccess, "Result should succeed for a valid template index.");
        Assert.IsNotNull(result.Payload, "Payload should not be null.");
        Assert.IsTrue(result.Payload.Count > 0, "Payload should contain one or more GUIDs.");
        foreach (var guid in result.Payload)
        {
            Assert.AreNotEqual(Guid.Empty, guid, "Each GUID in the payload should be non-empty.");
        }
    }

    [TestMethod]
    public async Task WriteOutline_WithoutModel_ReturnsFailure()
    {
        // Arrange
        // Do not create a model before writing.
        var filePath = Path.Combine(App.InputDir, "NoModel.stbx");

        // Act
        var result = await _api.WriteOutline(filePath);

        // Assert
        Assert.IsFalse(result.IsSuccess, "WriteOutline should fail if no model is available.");
        Assert.IsTrue(result.ErrorMessage.Contains("Deserialized StoryModel is null"),
            "Error message should indicate a missing model.");
    }

    [TestMethod]
    public async Task WriteOutline_WithModel_WritesFileSuccessfully()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var filePath = Path.Combine(App.InputDir, "Outline.stbx");

        // Act
        var writeResult = await _api.WriteOutline(filePath);

        // Assert
        Assert.IsTrue(writeResult.IsSuccess, "WriteOutline should succeed when a model is available.");
        Assert.IsTrue(File.Exists(filePath), "The outline file should exist after writing.");
        var fileContent = File.ReadAllText(filePath);
        Assert.IsTrue(fileContent.Contains(outlineName), "The file content should include the outline name.");
    }

    [TestMethod]
    public void GetAllElements_WithoutModel_ReturnsFailure()
    {
        // Act
        var result = _api.GetAllElements();

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetAllElements should fail without a model");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No StoryModel available. Create a model first.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task GetAllElements_WithModel_ReturnsElementsCollection()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");

        // Act
        var result = _api.GetAllElements();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetAllElements should succeed");
        Assert.IsNotNull(result.Payload, "The returned collection should not be null.");
        Assert.IsTrue(result.Payload.Count > 0, "There should be at least one StoryElement in the collection.");
    }

    // This test has been removed because DeleteStoryElement is now implemented

    [TestMethod]
    public async Task UpdateStoryElement_UpdatesElementNameSuccessfully()
    {
        // Arrange
        var originalName = "Original Outline";
        var updatedName = "Updated Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(originalName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var elementGuid = createResult.Payload.First();

        // Retrieve current element JSON.
        var getResult = _api.GetElement(elementGuid);
        Assert.IsTrue(getResult.IsSuccess, "GetElement should succeed");
        var elementJson = (string)getResult.Payload;
        // Deserialize to get element type information.
        var element = JsonSerializer.Deserialize<StoryElement>(elementJson);
        // Create updated JSON with the same GUID and type but a new Name.
        var updatedJson = JsonSerializer.Serialize(new
        {
            GUID = element.Uuid,
            Name = updatedName,
            Type = element.ElementType.ToString()
        });

        // Act
        var updateResult = _api.UpdateStoryElement(updatedJson, elementGuid);
        Assert.IsTrue(updateResult.IsSuccess, "UpdateStoryElement should succeed");

        // Assert: Retrieve element again and verify its name.
        var getUpdatedResult = _api.GetElement(elementGuid);
        Assert.IsTrue(getUpdatedResult.IsSuccess, "GetElement should succeed");
        var updatedElementJson = (string)getUpdatedResult.Payload;
        var updatedElement = JsonSerializer.Deserialize<StoryElement>(updatedElementJson);
        Assert.AreEqual(updatedName, updatedElement.Name, "The element's name should have been updated.");
    }

    [TestMethod]
    public async Task UpdateElementProperties_UpdatesElementNameSuccessfully()
    {
        // Arrange
        var originalName = "Original Outline";
        var updatedName = "Updated via Properties";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(originalName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var elementGuid = createResult.Payload.First();

        // Act: Update the "Name" property using the dictionary wrapper.
        var propertiesToUpdate = new Dictionary<string, object>
        {
            { "Name", updatedName }
        };
        var updateResult = _api.UpdateElementProperties(elementGuid, propertiesToUpdate);
        Assert.IsTrue(updateResult.IsSuccess, "UpdateElementProperties should succeed");

        // Assert: Verify that the element's name is updated.
        var getResult = _api.GetElement(elementGuid);
        Assert.IsTrue(getResult.IsSuccess, "GetElement should succeed");
        var updatedElementJson = (string)getResult.Payload;
        var updatedElement = JsonSerializer.Deserialize<StoryElement>(updatedElementJson);
        Assert.AreEqual(updatedName, updatedElement.Name,
            "The element's name should be updated via UpdateElementProperties.");
    }

    [TestMethod]
    public async Task GetElement_ReturnsSerializedElement()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var elementGuid = createResult.Payload.First();

        // Act
        var getResult = _api.GetElement(elementGuid);

        // Assert
        Assert.IsTrue(getResult.IsSuccess, "GetElement should succeed");
        Assert.IsNotNull(getResult.Payload, "GetElement should return a non-null payload");
        var elementJson = getResult.Payload as string;
        Assert.IsNotNull(elementJson, "GetElement should return a JSON string.");
        Assert.IsTrue(elementJson.Contains(outlineName), "The returned JSON should include the element's name.");
        Assert.IsTrue(elementJson.Contains(elementGuid.ToString()),
            "The returned JSON should include the element's GUID.");
    }

    [TestMethod]
    public async Task AddInvalidParent()
    {
        // Arrange
        // Provide an invalid GUID string as parent.
        var invalidParentGuid = "not-a-guid";

        //open file first
        var file = Path.Combine(App.InputDir, "AddElement.stbx");
        Assert.IsTrue(File.Exists(file));
        await _api.OpenOutline(file);

        // Act
        var addResult = _api.AddElement(StoryItemType.Section, invalidParentGuid, "Added Section");

        // Assert
        Assert.IsFalse(addResult.IsSuccess, "AddElement should fail with an invalid parent GUID.");
        Assert.IsTrue(addResult.ErrorMessage.Contains("Invalid parent GUID"),
            "Error message should indicate invalid parent GUID.");
    }

    [TestMethod]
    public async Task AddElementWithValidParent()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        // Use one of the existing element GUIDs as the parent.
        var parentGuid = createResult.Payload.First();

        // Act
        var addResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Added Section");

        // Assert
        Assert.IsTrue(addResult.IsSuccess, "AddElement should succeed with a valid parent.");
        Assert.AreNotEqual(Guid.Empty, addResult.Payload, "The payload should not be empty for a successfully added element.");

        // Optionally verify that the added element's type is Section.
        var newElement = _api.CurrentModel.StoryElements.StoryElementGuids[addResult.Payload];
        Assert.AreEqual(StoryItemType.Folder, newElement.ElementType, "The new element should be of type Section.");

        var elementGuid = createResult.Payload.First();

        // Act: Update the "Name" property using the dictionary wrapper.
        var propertiesToUpdate = new Dictionary<string, object>
        {
            { "Name", "Renamed Section" }
        };
        var updateResult = _api.UpdateElementProperties(elementGuid, propertiesToUpdate);
        Assert.IsTrue(updateResult.IsSuccess, "UpdateElementProperties should succeed");

        // Assert: Verify that the element's name is updated.
        var getResult = _api.GetElement(elementGuid);
        Assert.IsTrue(getResult.IsSuccess, "GetElement should succeed");
        var updatedElementJson = (string)getResult.Payload;
        var updatedElement = JsonSerializer.Deserialize<StoryElement>(updatedElementJson);
        Assert.AreEqual("Renamed Section", updatedElement.Name,
            "The element's name should be updated via UpdateElementProperties.");
    }

    [TestMethod]
    public async Task AddElement_PropertiesContainUnknownKey_ReturnsFailure()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();
        var elementCountBefore = _api.CurrentModel.StoryElements.Count;
        var guidMapCountBefore = _api.CurrentModel.StoryElements.StoryElementGuids.Count;
        var parentChildCountBefore = _api.CurrentModel.StoryElements
            .First(e => e.Uuid == parentGuid).Node.Children.Count;

        // Act: add an element with a property dictionary containing a property that does not exist.
        var properties = new Dictionary<string, object>
        {
            { "ThisPropertyDoesNotExist", "x" }
        };
        var addResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Bad", properties);

        // Assert: the failure to apply the property must be surfaced (issue #1409).
        Assert.IsFalse(addResult.IsSuccess,
            "AddElement should fail when a property cannot be applied.");
        Assert.IsFalse(string.IsNullOrEmpty(addResult.ErrorMessage),
            "A non-empty error message should describe the property failure.");
        Assert.IsTrue(addResult.ErrorMessage.Contains("ThisPropertyDoesNotExist"),
            "The error message should reference the offending property key.");

        // Assert: the partially-created element was rolled back (issue #1409) - no orphan left
        // in the model's element collection, the GUID lookup map, or under the parent node.
        Assert.AreEqual(elementCountBefore, _api.CurrentModel.StoryElements.Count,
            "A failed AddElement should leave no orphan element in the model.");
        Assert.AreEqual(guidMapCountBefore, _api.CurrentModel.StoryElements.StoryElementGuids.Count,
            "A failed AddElement should leave no orphan entry in the GUID lookup map.");
        Assert.AreEqual(parentChildCountBefore, _api.CurrentModel.StoryElements
                .First(e => e.Uuid == parentGuid).Node.Children.Count,
            "A failed AddElement should leave no orphan node under the parent.");
        Assert.IsFalse(_api.CurrentModel.StoryElements.Any(e => e.Name == "Bad"),
            "The rolled-back element must not be reachable by name.");
    }

    [TestMethod]
    public async Task AddElement_PropertiesAllValid_ReturnsSuccessAndApplies()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();

        // Act: add an element with a valid property dictionary.
        var properties = new Dictionary<string, object>
        {
            { "Name", "Renamed" }
        };
        var addResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Initial", properties);

        // Assert: success path is unchanged and the property was applied.
        Assert.IsTrue(addResult.IsSuccess, "AddElement should succeed when all properties are valid.");
        Assert.AreNotEqual(Guid.Empty, addResult.Payload,
            "The payload should not be empty for a successfully added element.");
        var newElement = _api.CurrentModel.StoryElements.StoryElementGuids[addResult.Payload];
        Assert.AreEqual("Renamed", newElement.Name, "The element's Name property should be applied.");
    }

    // ---------------------------------------------------------------------
    // Issue #1409 hardening: AddElement is the most critical write path in
    // StoryCAD, and UpdateElementProperty has several distinct failure modes
    // (unknown name, missing [JsonInclude], collection property, bad value
    // type/GUID). Every one must surface a failure AND fully roll back the
    // partially-created element. These tests exercise each failure path plus
    // the partial-application and GUID-override-release rollback properties.
    // ---------------------------------------------------------------------

    [TestMethod]
    public async Task AddElement_MixedValidThenInvalidKey_RollsBackFully()
    {
        // This is the exact #1409 corruption scenario: valid keys are applied
        // before a bad key aborts the batch. The whole element must be discarded
        // - not left behind with the good property applied.
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Outline", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();
        var elementCountBefore = _api.CurrentModel.StoryElements.Count;
        var guidMapCountBefore = _api.CurrentModel.StoryElements.StoryElementGuids.Count;

        // Act: a good key first, then a bad one (dictionaries preserve insertion order).
        var properties = new Dictionary<string, object>
        {
            { "Name", "GoodName" },
            { "ThisPropertyDoesNotExist", "x" }
        };
        var addResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Initial", properties);

        // Assert: failure surfaced and the partially-mutated element is gone entirely.
        Assert.IsFalse(addResult.IsSuccess, "A bad key after a good one must still fail.");
        Assert.AreEqual(elementCountBefore, _api.CurrentModel.StoryElements.Count,
            "The partially-applied element must be removed from the model.");
        Assert.AreEqual(guidMapCountBefore, _api.CurrentModel.StoryElements.StoryElementGuids.Count,
            "The partially-applied element must be removed from the GUID lookup map.");
        Assert.IsFalse(_api.CurrentModel.StoryElements.Any(e => e.Name == "GoodName"),
            "No element with the applied-then-rolled-back value may survive.");
    }

    [TestMethod]
    public async Task AddElement_CollectionProperty_ReturnsFailureAndRollsBack()
    {
        // Collection properties return Failure WITHOUT throwing - a different
        // path into the rollback than the exception-based failures.
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Outline", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();
        var elementCountBefore = _api.CurrentModel.StoryElements.Count;

        // Act: ScenePurpose is a List<string>; it must be edited via the collection API.
        var properties = new Dictionary<string, object>
        {
            { "ScenePurpose", "not a list" }
        };
        var addResult = _api.AddElement(StoryItemType.Scene, parentGuid.ToString(), "Bad", properties);

        // Assert
        Assert.IsFalse(addResult.IsSuccess, "Setting a collection property via AddElement must fail.");
        Assert.IsTrue(addResult.ErrorMessage.Contains("ScenePurpose"),
            "The error should reference the offending collection property.");
        Assert.AreEqual(elementCountBefore, _api.CurrentModel.StoryElements.Count,
            "A failed collection-property AddElement must roll back.");
    }

    [TestMethod]
    public async Task AddElement_InvalidGuidValueForValidProperty_ReturnsFailureAndRollsBack()
    {
        // A valid property name with a value that can't be converted (here an
        // unparseable GUID) is the "Specified cast is not valid" family from #1409.
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Outline", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();
        var elementCountBefore = _api.CurrentModel.StoryElements.Count;

        // Act: Protagonist is a Guid property; a non-GUID string cannot be applied.
        var properties = new Dictionary<string, object>
        {
            { "Protagonist", "not-a-guid" }
        };
        var addResult = _api.AddElement(StoryItemType.Problem, parentGuid.ToString(), "Bad", properties);

        // Assert
        Assert.IsFalse(addResult.IsSuccess, "An invalid value for a valid property must fail.");
        Assert.IsTrue(addResult.ErrorMessage.Contains("Protagonist"),
            "The error should reference the offending property.");
        Assert.AreEqual(elementCountBefore, _api.CurrentModel.StoryElements.Count,
            "A failed value-conversion AddElement must roll back.");
    }

    [TestMethod]
    public async Task AddElement_PropertyMissingJsonInclude_ReturnsFailureAndRollsBack()
    {
        // Only [JsonInclude] properties are updatable. IsSelected is public and
        // writable but [JsonIgnore], so it must be rejected.
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Outline", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();
        var elementCountBefore = _api.CurrentModel.StoryElements.Count;

        // Act
        var properties = new Dictionary<string, object>
        {
            { "IsSelected", "true" }
        };
        var addResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Bad", properties);

        // Assert
        Assert.IsFalse(addResult.IsSuccess, "Setting a non-[JsonInclude] property must fail.");
        Assert.IsTrue(addResult.ErrorMessage.Contains("IsSelected"),
            "The error should reference the offending property.");
        Assert.AreEqual(elementCountBefore, _api.CurrentModel.StoryElements.Count,
            "A failed AddElement on a non-updatable property must roll back.");
    }

    [TestMethod]
    public async Task AddElement_GuidOverrideWithBadProperty_RollsBackAndFreesGuid()
    {
        // When a GUID override is supplied and the property batch fails, rollback
        // must also release that GUID so a corrected retry with the same GUID works.
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Outline", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();
        var overrideGuid = Guid.NewGuid();

        // Act 1: fail with a bad property while claiming the override GUID.
        var badProperties = new Dictionary<string, object>
        {
            { "ThisPropertyDoesNotExist", "x" }
        };
        var failResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Bad",
            badProperties, overrideGuid.ToString());

        // Assert: failed and the GUID was released (not left registered).
        Assert.IsFalse(failResult.IsSuccess, "AddElement with a bad property must fail.");
        Assert.IsFalse(_api.CurrentModel.StoryElements.StoryElementGuids.ContainsKey(overrideGuid),
            "A rolled-back override GUID must be released from the lookup map.");

        // Act 2: retry the SAME GUID via the property-less overload - it must now succeed.
        var retryResult = _api.AddElement(StoryItemType.Folder, parentGuid.ToString(), "Retry",
            overrideGuid.ToString());

        // Assert: the GUID was genuinely free for reuse.
        Assert.IsTrue(retryResult.IsSuccess,
            "Retrying with the released GUID should succeed; got: " + retryResult.ErrorMessage);
        Assert.AreEqual(overrideGuid, retryResult.Payload,
            "The retried element should own the previously-failed GUID.");
        Assert.IsTrue(_api.CurrentModel.StoryElements.StoryElementGuids.ContainsKey(overrideGuid),
            "The successfully-added element should be registered under the override GUID.");
    }

    [TestMethod]
    public async Task UpdateElementProperty()
    {
        // Arrange
        var originalName = "Original Outline";
        var updatedName = "Updated via Property Method";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(originalName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var elementGuid = createResult.Payload.First();

        // Act
        var updateResult = _api.UpdateElementProperty(elementGuid, "Name", updatedName);

        // Assert
        Assert.IsTrue(updateResult.IsSuccess, "UpdateElementProperty should succeed.");
        Assert.AreEqual(updatedName, updateResult.Payload.Name, "The element's name should be updated.");
    }

    [TestMethod]
    public async Task OpenOutlineWithInvalidPath()
    {
        // Arrange
        var invalidPath = ""; // empty path

        // Act
        var result = await _api.OpenOutline(invalidPath);

        // Assert
        Assert.IsFalse(result.IsSuccess, "OpenOutline should fail with an invalid path.");
        Assert.IsTrue(result.ErrorMessage.Contains("Invalid path"), "Error message should indicate an invalid path.");
    }

    [TestMethod]
    public async Task OpenOutline_ValidFile_OpensModelSuccessfully()
    {
        // Arrange: Create and write a model file using WriteOutline.
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var filePath = Path.Combine(App.InputDir, "OpenedOutline.stbx");
        var writeResult = await _api.WriteOutline(filePath);
        Assert.IsTrue(writeResult.IsSuccess, "WriteOutline should succeed.");

        // Act: Create a new API instance and open the written file.
        var newApi = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());
        var openResult = await newApi.OpenOutline(filePath);

        // Assert
        Assert.IsTrue(openResult.IsSuccess, "OpenOutline should succeed with a valid file.");
        Assert.IsTrue(openResult.Payload, "The payload should indicate a successful open operation.");
    }

    [TestMethod]
    public async Task DeleteElementTest()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");

        // Add a deletable element (character)
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Test Character");
        Assert.IsTrue(addResult.IsSuccess, "Adding character should succeed.");
        var elementGuid = addResult.Payload;

        // Act
        // Assume deletion from ExplorerView.
        var deleteResult = await _api.DeleteElement(elementGuid);

        // Assert
        Assert.IsTrue(deleteResult.IsSuccess, "DeleteElement should succeed.");
        Assert.IsTrue(deleteResult.Payload, "The payload should indicate that the deletion was successful.");
    }

    [TestMethod]
    public async Task AddCastMember()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();

        // Add a Scene element.
        var sceneResult = _api.AddElement(StoryItemType.Scene, parentGuid.ToString(), "Added Scene");
        Assert.IsTrue(sceneResult.IsSuccess, "Scene element should be added successfully.");
        var sceneElement = _api.CurrentModel.StoryElements.StoryElementGuids[sceneResult.Payload];

        // Add a Character element.
        var characterGuid = _api.AddElement(StoryItemType.Character, parentGuid.ToString(), "Added Character").Payload;
        var characterResult = _api.CurrentModel.StoryElements.StoryElementGuids[characterGuid];
        Assert.IsTrue(characterResult.ElementType == StoryItemType.Character,
            "Character element should be added successfully.");

        // Act: Add the character as a cast member to the scene.
        var castResult = _api.AddCastMember(sceneElement.Uuid, characterResult.Uuid);

        // Assert
        Assert.IsTrue(castResult.IsSuccess, "AddCastMember should succeed.");
        Assert.IsTrue(castResult.Payload, "The payload should indicate success.");
    }

    [TestMethod]
    public async Task AddRelationship()
    {
        // Arrange
        var outlineName = "Test Outline";
        var author = "Test Author";
        var createResult = await _api.CreateEmptyOutline(outlineName, author, "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed.");
        var parentGuid = createResult.Payload.First();

        // Add two Character elements.
        var charResult1 = _api.AddElement(StoryItemType.Character, parentGuid.ToString(), "Character 1");
        var charResult2 = _api.AddElement(StoryItemType.Character, parentGuid.ToString(), "Character 2");
        Assert.IsTrue(charResult1.IsSuccess && charResult2.IsSuccess,
            "Both character elements should be added successfully.");

        var charElement1 = _api.CurrentModel.StoryElements.StoryElementGuids[charResult1.Payload];
        var charElement2 = _api.CurrentModel.StoryElements.StoryElementGuids[charResult2.Payload];

        // Act: Add a relationship between the two characters.
        var relationshipResult = _api.AddRelationship(charElement1.Uuid,
            charElement2.Uuid, "Friendship");

        // Assert
        Assert.IsTrue(relationshipResult.IsSuccess, "AddRelationship should succeed");

        // Also verify that calling with Guid.Empty returns failure.
        var failureResult = _api.AddRelationship(Guid.Empty, charElement2.Uuid, "Invalid");
        Assert.IsFalse(failureResult.IsSuccess, "AddRelationship should fail with empty GUID");
        Assert.AreEqual("Source GUID cannot be empty", failureResult.ErrorMessage);
    }

    /// <summary>
    ///     Tests that SetCurrentModel correctly sets the CurrentModel property
    /// </summary>
    [TestMethod]
    public async Task SetCurrentModel_WithValidModel_SetsCurrentModel()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Create a test model
        var createResult = await api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess, "Model creation should succeed");

        // Get the created model
        var originalModel = api.CurrentModel;
        Assert.IsNotNull(originalModel, "Model should be created");

        // Create a second model to switch to
        var secondResult = await api.CreateEmptyOutline("Second Story", "Another Author", "1");
        Assert.IsTrue(secondResult.IsSuccess, "Second model creation should succeed");
        var secondModel = api.CurrentModel;

        // Act - Set back to the first model
        api.SetCurrentModel(originalModel);

        // Assert
        Assert.AreSame(originalModel, api.CurrentModel, "CurrentModel should be set to the original model");
        Assert.AreNotSame(secondModel, api.CurrentModel, "CurrentModel should not be the second model");
        var overview = api.CurrentModel.StoryElements.FirstOrDefault(e => e.ElementType == StoryItemType.StoryOverview);
        Assert.AreEqual("Test Story", overview?.Name);
    }

    /// <summary>
    ///     Tests that SetCurrentModel handles null model gracefully
    /// </summary>
    [TestMethod]
    public void SetCurrentModel_WithNullModel_SetsCurrentModelToNull()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        api.SetCurrentModel(null);

        // Assert
        Assert.IsNull(api.CurrentModel, "CurrentModel should be null");
    }

    /// <summary>
    ///     Tests that API operations work correctly after SetCurrentModel
    /// </summary>
    [TestMethod]
    public async Task SetCurrentModel_AllowsOperationsOnNewModel()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Create first model
        var firstResult = await api.CreateEmptyOutline("First Story", "Author 1", "0");
        Assert.IsTrue(firstResult.IsSuccess);
        var firstModel = api.CurrentModel;
        var firstOverviewGuid = firstResult.Payload.First();

        // Add an element to the first model
        var firstElementResult =
            api.AddElement(StoryItemType.Character, firstOverviewGuid.ToString(), "First Character");
        Assert.IsTrue(firstElementResult.IsSuccess);

        // Create second model
        var secondResult = await api.CreateEmptyOutline("Second Story", "Author 2", "0");
        Assert.IsTrue(secondResult.IsSuccess);
        var secondModel = api.CurrentModel;
        var secondOverviewGuid = secondResult.Payload.First();

        // Add an element to the second model
        var secondElementResult = api.AddElement(StoryItemType.Scene, secondOverviewGuid.ToString(), "Second Scene");
        Assert.IsTrue(secondElementResult.IsSuccess);

        // Act - Switch back to first model
        api.SetCurrentModel(firstModel);

        // Add another element to verify we're working with the first model
        var thirdElementResult = api.AddElement(StoryItemType.Problem, firstOverviewGuid.ToString(), "First Problem");

        // Assert
        Assert.IsTrue(thirdElementResult.IsSuccess, "Should be able to add element after SetCurrentModel");
        Assert.AreEqual(5, firstModel.StoryElements.Count,
            "First model should have 5 elements (overview, trash, narrative folder, character, problem)");
        Assert.AreEqual(4, secondModel.StoryElements.Count,
            "Second model should still have 4 elements (overview, trash, narrative folder, scene)");

        // Verify the new element is in the first model
        var problemElement = firstModel.StoryElements.StoryElementGuids[thirdElementResult.Payload];
        Assert.IsNotNull(problemElement);
        Assert.AreEqual("First Problem", problemElement.Name);
        Assert.AreEqual(StoryItemType.Problem, problemElement.ElementType);
    }

    /// <summary>
    ///     Tests that DeleteStoryElement moves an element to trash
    /// </summary>
    [TestMethod]
    public async Task DeleteStoryElement_WithValidElement_MovesToTrash()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Test Character");
        Assert.IsTrue(addResult.IsSuccess);
        var characterGuid = addResult.Payload;

        // Act
        var deleteResult = _api.DeleteStoryElement(characterGuid.ToString());

        // Assert
        Assert.IsTrue(deleteResult.IsSuccess, "DeleteStoryElement should succeed");
        var trashNode = _api.CurrentModel.TrashView.First();
        Assert.IsTrue(trashNode.Children.Any(n => n.Uuid == characterGuid), "Character should be in trash");
        var overviewNode = _api.CurrentModel.ExplorerView.First();
        Assert.IsFalse(overviewNode.Children.Any(n => n.Uuid == characterGuid), "Character should not be in explorer");
    }

    /// <summary>
    ///     Tests that DeleteStoryElement throws exception for invalid UUID
    /// </summary>
    [TestMethod]
    public async Task DeleteStoryElement_WithInvalidUuid_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.DeleteStoryElement("invalid-uuid");

        // Assert
        Assert.IsFalse(result.IsSuccess, "DeleteStoryElement should fail with invalid UUID");
        Assert.IsTrue(result.ErrorMessage.Contains("Invalid UUID"), "Error message should indicate invalid UUID");
    }

    /// <summary>
    ///     Tests that DeleteStoryElement throws exception when no model is loaded
    /// </summary>
    [TestMethod]
    public void DeleteStoryElement_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.DeleteStoryElement(Guid.NewGuid().ToString());

        // Assert
        Assert.IsFalse(result.IsSuccess, "DeleteStoryElement should fail with no model");
        Assert.AreEqual("No StoryModel available. Create a model first.", result.ErrorMessage);
    }

    /// <summary>
    ///     Tests that DeleteElement moves an element to trash using OperationResult
    /// </summary>
    [TestMethod]
    public async Task DeleteElement_WithValidElement_ReturnsSuccess()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Test Scene");
        Assert.IsTrue(addResult.IsSuccess);
        var sceneGuid = addResult.Payload;

        // Act
        var deleteResult = await _api.DeleteElement(sceneGuid);

        // Assert
        Assert.IsTrue(deleteResult.IsSuccess, "DeleteElement should succeed");
        var trashNode = _api.CurrentModel.TrashView.First();
        Assert.IsTrue(trashNode.Children.Any(n => n.Uuid == sceneGuid), "Scene should be in trash");
    }

    /// <summary>
    ///     Tests that DeleteElement returns failure when no model is loaded
    /// </summary>
    [TestMethod]
    public async Task DeleteElement_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = await api.DeleteElement(Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess, "DeleteElement should fail");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    /// <summary>
    ///     Tests that RestoreFromTrash restores an element from trash
    /// </summary>
    [TestMethod]
    public async Task RestoreFromTrash_WithValidElement_ReturnsSuccess()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addResult.IsSuccess);
        var problemGuid = addResult.Payload;

        // Move to trash first
        await _api.DeleteElement(problemGuid);

        // Act
        var restoreResult = await _api.RestoreFromTrash(problemGuid);

        // Assert
        Assert.IsTrue(restoreResult.IsSuccess, "RestoreFromTrash should succeed");
        var overviewNode = _api.CurrentModel.ExplorerView.First();
        Assert.IsTrue(overviewNode.Children.Any(n => n.Uuid == problemGuid), "Problem should be back in explorer");
        var trashNode = _api.CurrentModel.TrashView.First();
        Assert.IsFalse(trashNode.Children.Any(n => n.Uuid == problemGuid), "Problem should not be in trash");
    }

    /// <summary>
    ///     Tests that RestoreFromTrash returns failure for element not in trash
    /// </summary>
    [TestMethod]
    public async Task RestoreFromTrash_WithElementNotInTrash_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = await _api.RestoreFromTrash(Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess, "RestoreFromTrash should fail");
        Assert.AreEqual("Element not found in trash", result.ErrorMessage);
    }

    /// <summary>
    ///     Tests that RestoreFromTrash returns failure when no model is loaded
    /// </summary>
    [TestMethod]
    public async Task RestoreFromTrash_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = await api.RestoreFromTrash(Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess, "RestoreFromTrash should fail");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    /// <summary>
    ///     Tests that EmptyTrash removes all items from trash
    /// </summary>
    [TestMethod]
    public async Task EmptyTrash_WithItemsInTrash_ReturnsSuccess()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult1 = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Character 1");
        var addResult2 = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Scene 1");
        Assert.IsTrue(addResult1.IsSuccess);
        Assert.IsTrue(addResult2.IsSuccess);

        // Move both to trash
        await _api.DeleteElement(addResult1.Payload);
        await _api.DeleteElement(addResult2.Payload);

        var trashNode = _api.CurrentModel.TrashView.First();
        Assert.AreEqual(2, trashNode.Children.Count, "Should have 2 items in trash");

        // Act
        var emptyResult = await _api.EmptyTrash();

        // Assert
        Assert.IsTrue(emptyResult.IsSuccess, "EmptyTrash should succeed");
        Assert.AreEqual(0, trashNode.Children.Count, "Trash should be empty");
    }

    /// <summary>
    ///     Tests that EmptyTrash succeeds even when trash is already empty
    /// </summary>
    [TestMethod]
    public async Task EmptyTrash_WithNoItemsInTrash_ReturnsSuccess()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = await _api.EmptyTrash();

        // Assert
        Assert.IsTrue(result.IsSuccess, "EmptyTrash should succeed even when empty");
        var trashNode = _api.CurrentModel.TrashView.First();
        Assert.AreEqual(0, trashNode.Children.Count, "Trash should remain empty");
    }

    /// <summary>
    ///     Tests that EmptyTrash returns failure when no model is loaded
    /// </summary>
    [TestMethod]
    public async Task EmptyTrash_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = await api.EmptyTrash();

        // Assert
        Assert.IsFalse(result.IsSuccess, "EmptyTrash should fail");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    #region GetStoryElement Tests

    /// <summary>
    ///     Tests that GetStoryElement returns success with the correct element for a valid GUID
    /// </summary>
    [TestMethod]
    public async Task GetStoryElement_WithValidGuid_ReturnsSuccess()
    {
        // Arrange
        var createResult =
            await _api.CreateEmptyOutline("Test Story", "Test Author", "1"); // Use template 1 to get a character
        Assert.IsTrue(createResult.IsSuccess);

        // Get a character element from the model
        var character = _api.CurrentModel.StoryElements.FirstOrDefault(e => e.ElementType == StoryItemType.Character);
        Assert.IsNotNull(character, "Should have at least one character in the model");

        // Act
        var result = _api.GetStoryElement(character.Uuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "Should return success");
        Assert.IsNotNull(result.Payload, "Should return a story element");
        Assert.AreEqual(character.Uuid, result.Payload.Uuid, "Should return the element with matching GUID");
        Assert.AreEqual(character.ElementType, result.Payload.ElementType, "Should return element with correct type");
        Assert.AreEqual(character.Name, result.Payload.Name, "Should return element with correct name");
    }

    /// <summary>
    ///     Tests that GetStoryElement returns failure when no model is loaded
    /// </summary>
    [TestMethod]
    public void GetStoryElement_WithNoCurrentModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());
        var someGuid = Guid.NewGuid();

        // Act
        var result = api.GetStoryElement(someGuid);

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should return failure");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No StoryModel available. Create a model first.", result.ErrorMessage);
    }

    /// <summary>
    ///     Tests that GetStoryElement returns failure for empty GUID
    /// </summary>
    [TestMethod]
    public async Task GetStoryElement_WithEmptyGuid_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.GetStoryElement(Guid.Empty);

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should return failure");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("GUID cannot be empty", result.ErrorMessage);
    }

    /// <summary>
    ///     Tests that GetStoryElement returns failure for non-existent GUID
    /// </summary>
    [TestMethod]
    public async Task GetStoryElement_WithNonExistentGuid_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);
        var nonExistentGuid = Guid.NewGuid();

        // Act
        var result = _api.GetStoryElement(nonExistentGuid);

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should return failure");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("Element not found", result.ErrorMessage);
    }

    #endregion

    #region Search Methods Tests

    [TestMethod]
    public void SearchForText_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.SearchForText("test");

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchForText should fail with no model");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchForText_WithEmptyText_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.SearchForText("");

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchForText should fail with empty text");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("Search text cannot be empty", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchForText_WithNullText_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.SearchForText(null);

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchForText should fail with null text");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("Search text cannot be empty", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchForText_WithValidText_ReturnsFormattedResults()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addCharResult = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Hero Character");
        Assert.IsTrue(addCharResult.IsSuccess);

        var addSceneResult = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Hero's Journey");
        Assert.IsTrue(addSceneResult.IsSuccess);

        // Act
        var result = _api.SearchForText("Hero");

        // Assert
        Assert.IsTrue(result.IsSuccess, "SearchForText should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(2, result.Payload.Count, "Should find 2 elements containing 'Hero'");

        // Verify the format of returned data
        foreach (var item in result.Payload)
        {
            Assert.IsTrue(item.ContainsKey("Guid"), "Each result should have a Guid");
            Assert.IsTrue(item.ContainsKey("Name"), "Each result should have a Name");
            Assert.IsTrue(item.ContainsKey("Type"), "Each result should have a Type");

            var name = item["Name"].ToString();
            Assert.IsTrue(name.Contains("Hero"), $"Name '{name}' should contain 'Hero'");
        }
    }

    [TestMethod]
    public async Task SearchForText_CaseInsensitive_ReturnsMatches()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "HERO CHARACTER");
        Assert.IsTrue(addResult.IsSuccess);

        // Act
        var result = _api.SearchForText("hero");

        // Assert
        Assert.IsTrue(result.IsSuccess, "SearchForText should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(1, result.Payload.Count, "Should find 1 element (case-insensitive)");
        Assert.AreEqual("HERO CHARACTER", result.Payload[0]["Name"].ToString());
    }

    [TestMethod]
    public void SearchForReferences_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.SearchForReferences(Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchForReferences should fail with no model");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchForReferences_WithEmptyGuid_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.SearchForReferences(Guid.Empty);

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchForReferences should fail with empty GUID");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("Target UUID cannot be empty", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchForReferences_WithNoReferences_ReturnsEmptyList()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);
        var randomUuid = Guid.NewGuid();

        // Act
        var result = _api.SearchForReferences(randomUuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "SearchForReferences should succeed even with no matches");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(0, result.Payload.Count, "Should return empty list for UUID with no references");
    }

    [TestMethod]
    public async Task SearchForReferences_WithValidReferences_ReturnsFormattedResults()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;

        // Add a character
        var addCharResult = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Hero");
        Assert.IsTrue(addCharResult.IsSuccess);
        var characterGuid = addCharResult.Payload;

        // Add a scene that references the character
        var addSceneResult = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Battle Scene");
        Assert.IsTrue(addSceneResult.IsSuccess);
        var sceneGuid = addSceneResult.Payload;

        // Add the character to the scene's cast
        var sceneElement = _api.CurrentModel.StoryElements.First(e => e.Uuid == sceneGuid);
        ((SceneModel)sceneElement).CastMembers.Add(characterGuid);

        // Act
        var result = _api.SearchForReferences(characterGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "SearchForReferences should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(1, result.Payload.Count, "Should find 1 element referencing the character");

        var reference = result.Payload[0];
        Assert.IsTrue(reference.ContainsKey("Guid"), "Result should have a Guid");
        Assert.IsTrue(reference.ContainsKey("Name"), "Result should have a Name");
        Assert.IsTrue(reference.ContainsKey("Type"), "Result should have a Type");
        Assert.AreEqual("Battle Scene", reference["Name"].ToString());
        Assert.AreEqual("Scene", reference["Type"].ToString());
    }

    [TestMethod]
    public void RemoveReferences_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.RemoveReferences(Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess, "RemoveReferences should fail with no model");
        Assert.AreEqual(0, result.Payload, "Payload should be 0");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    [TestMethod]
    public async Task RemoveReferences_WithEmptyGuid_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.RemoveReferences(Guid.Empty);

        // Assert
        Assert.IsFalse(result.IsSuccess, "RemoveReferences should fail with empty GUID");
        Assert.AreEqual(0, result.Payload, "Payload should be 0");
        Assert.AreEqual("Target UUID cannot be empty", result.ErrorMessage);
    }

    [TestMethod]
    public async Task RemoveReferences_WithNoReferences_ReturnsZero()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);
        var randomUuid = Guid.NewGuid();

        // Act
        var result = _api.RemoveReferences(randomUuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "RemoveReferences should succeed even with no matches");
        Assert.AreEqual(0, result.Payload, "Should return 0 for UUID with no references");
    }

    [TestMethod]
    public async Task RemoveReferences_WithValidReferences_ReturnsAffectedCount()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;

        // Add a character
        var addCharResult = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Hero");
        Assert.IsTrue(addCharResult.IsSuccess);
        var characterGuid = addCharResult.Payload;

        // Add two scenes that reference the character
        var addScene1Result = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Scene 1");
        Assert.IsTrue(addScene1Result.IsSuccess);
        var scene1Guid = addScene1Result.Payload;

        var addScene2Result = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Scene 2");
        Assert.IsTrue(addScene2Result.IsSuccess);
        var scene2Guid = addScene2Result.Payload;

        // Add the character to both scenes' cast
        var scene1Element = _api.CurrentModel.StoryElements.First(e => e.Uuid == scene1Guid);
        ((SceneModel)scene1Element).CastMembers.Add(characterGuid);

        var scene2Element = _api.CurrentModel.StoryElements.First(e => e.Uuid == scene2Guid);
        ((SceneModel)scene2Element).CastMembers.Add(characterGuid);

        // Act
        var result = _api.RemoveReferences(characterGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "RemoveReferences should succeed");
        Assert.AreEqual(2, result.Payload, "Should return 2 affected elements");

        // Verify references were actually removed
        Assert.IsFalse(((SceneModel)scene1Element).CastMembers.Contains(characterGuid),
            "Character should be removed from scene 1 cast");
        Assert.IsFalse(((SceneModel)scene2Element).CastMembers.Contains(characterGuid),
            "Character should be removed from scene 2 cast");
    }

    [TestMethod]
    public void SearchInSubtree_WithNoModel_ReturnsFailure()
    {
        // Arrange
        var api = new StoryCADApi(Ioc.Default.GetRequiredService<OutlineService>(), Ioc.Default.GetRequiredService<ListData>(), Ioc.Default.GetRequiredService<ControlData>(), Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.SearchInSubtree(Guid.NewGuid(), "test");

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchInSubtree should fail with no model");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No outline is opened", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchInSubtree_WithEmptyRootGuid_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        // Act
        var result = _api.SearchInSubtree(Guid.Empty, "test");

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchInSubtree should fail with empty root GUID");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("Root node GUID cannot be empty", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchInSubtree_WithEmptySearchText_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;

        // Act
        var result = _api.SearchInSubtree(overviewGuid, "");

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchInSubtree should fail with empty search text");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("Search text cannot be empty", result.ErrorMessage);
    }

    [TestMethod]
    public async Task SearchInSubtree_WithNonExistentRoot_ReturnsFailure()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var randomGuid = Guid.NewGuid();

        // Act
        var result = _api.SearchInSubtree(randomGuid, "test");

        // Assert
        Assert.IsFalse(result.IsSuccess, "SearchInSubtree should fail with non-existent root");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.IsTrue(result.ErrorMessage.Contains("not found"),
            $"Error message should indicate element not found, but was: {result.ErrorMessage}");
    }

    [TestMethod]
    public async Task SearchInSubtree_WithValidRoot_ReturnsSubtreeMatchesOnly()
    {
        // Arrange
        var createResult = await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        Assert.IsTrue(createResult.IsSuccess);

        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;

        // Add a folder as subtree root
        var addFolderResult = _api.AddElement(StoryItemType.Folder, overviewGuid.ToString(), "Hero Folder");
        Assert.IsTrue(addFolderResult.IsSuccess);
        var folderGuid = addFolderResult.Payload;

        // Add items inside the folder (should be found)
        var addChar1Result = _api.AddElement(StoryItemType.Character, folderGuid.ToString(), "Hero Character");
        Assert.IsTrue(addChar1Result.IsSuccess);

        var addChar2Result = _api.AddElement(StoryItemType.Character, folderGuid.ToString(), "Sidekick");
        Assert.IsTrue(addChar2Result.IsSuccess);
        var sidekickGuid = addChar2Result.Payload;

        // Add notes to sidekick that contain "hero"
        var sidekickElement = _api.CurrentModel.StoryElements.First(e => e.Uuid == sidekickGuid);
        ((CharacterModel)sidekickElement).Notes = "Helps the hero";

        // Add item outside the folder (should NOT be found)
        var addChar3Result = _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Another Hero");
        Assert.IsTrue(addChar3Result.IsSuccess);

        // Act
        var result = _api.SearchInSubtree(folderGuid, "hero");

        // Assert
        Assert.IsTrue(result.IsSuccess, "SearchInSubtree should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(3, result.Payload.Count, "Should find 3 elements (folder itself + 2 characters inside)");

        // Verify results are formatted correctly
        foreach (var item in result.Payload)
        {
            Assert.IsTrue(item.ContainsKey("Guid"), "Each result should have a Guid");
            Assert.IsTrue(item.ContainsKey("Name"), "Each result should have a Name");
            Assert.IsTrue(item.ContainsKey("Type"), "Each result should have a Type");
        }

        // Verify the correct items were found
        var names = result.Payload.Select(r => r["Name"].ToString()).ToList();
        Assert.IsTrue(names.Contains("Hero Folder"), "Should find the folder itself");
        Assert.IsTrue(names.Contains("Hero Character"), "Should find Hero Character inside folder");
        Assert.IsTrue(names.Contains("Sidekick"), "Should find Sidekick (has 'hero' in notes)");
        Assert.IsFalse(names.Contains("Another Hero"), "Should NOT find Another Hero (outside folder)");
    }

    #endregion

    #region GetExamples Tests (Lists API - Issue #1223)

    /// <summary>
    /// Tests that GetExamples returns list values for a valid property name
    /// </summary>
    [TestMethod]
    public void GetExamples_ValidProperty_ReturnsListValues()
    {
        // Arrange
        var propertyName = "Tone"; // Known list key from Lists.json

        // Act
        var result = _api.GetExamples(propertyName);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetExamples should succeed for valid property");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.IsTrue(result.Payload.Any(), "Should return at least one value");
        // Verify some known tone values exist
        var values = result.Payload.ToList();
        Assert.IsTrue(values.Contains("Angry") || values.Contains("Calm") || values.Contains("Cheerful"),
            "Should contain expected tone values");
    }

    /// <summary>
    /// Tests that GetExamples returns failure for an invalid property name
    /// </summary>
    [TestMethod]
    public void GetExamples_InvalidProperty_ReturnsFailure()
    {
        // Arrange
        var propertyName = "NonExistentProperty";

        // Act
        var result = _api.GetExamples(propertyName);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetExamples should fail for invalid property");
        Assert.IsNull(result.Payload, "Payload should be null on failure");
        Assert.AreEqual($"No list found for property '{propertyName}'", result.ErrorMessage);
    }

    #endregion

    #region Conflicts API Tests (Issue #1223)

    /// <summary>
    /// Tests that GetConflictCategories returns all categories
    /// </summary>
    [TestMethod]
    public void GetConflictCategories_WhenCalled_ReturnsAllCategories()
    {
        // Act
        var result = _api.GetConflictCategories();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetConflictCategories should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        var categories = result.Payload.ToList();
        Assert.IsTrue(categories.Count >= 8, "Should have at least 8 conflict categories");
        // Verify some known categories exist
        Assert.IsTrue(categories.Contains("Relationship"), "Should contain Relationship category");
        Assert.IsTrue(categories.Contains("Criminal activities"), "Should contain Criminal activities category");
    }

    /// <summary>
    /// Tests that GetConflictSubcategories returns subcategories for a valid category
    /// </summary>
    [TestMethod]
    public void GetConflictSubcategories_ValidCategory_ReturnsSubcategories()
    {
        // Arrange
        var category = "Relationship";

        // Act
        var result = _api.GetConflictSubcategories(category);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetConflictSubcategories should succeed for valid category");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.IsTrue(result.Payload.Any(), "Should return at least one subcategory");
    }

    /// <summary>
    /// Tests that GetConflictSubcategories returns failure for invalid category
    /// </summary>
    [TestMethod]
    public void GetConflictSubcategories_InvalidCategory_ReturnsFailure()
    {
        // Arrange
        var category = "NonExistentCategory";

        // Act
        var result = _api.GetConflictSubcategories(category);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetConflictSubcategories should fail for invalid category");
        Assert.IsNull(result.Payload, "Payload should be null on failure");
        Assert.AreEqual($"No conflict category '{category}' found", result.ErrorMessage);
    }

    /// <summary>
    /// Tests that GetConflictExamples returns examples for valid inputs
    /// </summary>
    [TestMethod]
    public void GetConflictExamples_ValidInputs_ReturnsExamples()
    {
        // Arrange - first get a valid subcategory
        var category = "Relationship";
        var subcatResult = _api.GetConflictSubcategories(category);
        Assert.IsTrue(subcatResult.IsSuccess, "Need valid subcategory for test");
        var subcategory = subcatResult.Payload.First();

        // Act
        var result = _api.GetConflictExamples(category, subcategory);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetConflictExamples should succeed for valid inputs");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.IsTrue(result.Payload.Any(), "Should return at least one example");
    }

    /// <summary>
    /// Tests that GetConflictExamples returns failure for invalid category
    /// </summary>
    [TestMethod]
    public void GetConflictExamples_InvalidCategory_ReturnsFailure()
    {
        // Arrange
        var category = "NonExistentCategory";
        var subcategory = "SomeSubcategory";

        // Act
        var result = _api.GetConflictExamples(category, subcategory);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetConflictExamples should fail for invalid category");
        Assert.AreEqual($"No conflict category '{category}' found", result.ErrorMessage);
    }

    /// <summary>
    /// Tests that GetConflictExamples returns failure for invalid subcategory
    /// </summary>
    [TestMethod]
    public void GetConflictExamples_InvalidSubcategory_ReturnsFailure()
    {
        // Arrange
        var category = "Relationship";
        var subcategory = "NonExistentSubcategory";

        // Act
        var result = _api.GetConflictExamples(category, subcategory);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetConflictExamples should fail for invalid subcategory");
        Assert.AreEqual($"No subcategory '{subcategory}' in category '{category}'", result.ErrorMessage);
    }

    #endregion

    #region Key Questions API Tests (Issue #1223)

    /// <summary>
    /// Tests that GetKeyQuestionElements returns all element types with key questions
    /// </summary>
    [TestMethod]
    public void GetKeyQuestionElements_WhenCalled_ReturnsElementTypes()
    {
        // Act
        var result = _api.GetKeyQuestionElements();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetKeyQuestionElements should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        var elements = result.Payload.ToList();
        Assert.IsTrue(elements.Count >= 1, "Should have at least one element type with key questions");
        // Verify some known element types exist
        Assert.IsTrue(elements.Contains("Character") || elements.Contains("Problem") || elements.Contains("Scene"),
            "Should contain common element types");
    }

    /// <summary>
    /// Tests that GetKeyQuestions returns questions for a valid element type
    /// </summary>
    [TestMethod]
    public void GetKeyQuestions_ValidElementType_ReturnsQuestions()
    {
        // Arrange - get a valid element type first
        var elementsResult = _api.GetKeyQuestionElements();
        Assert.IsTrue(elementsResult.IsSuccess, "Need valid element type for test");
        var elementType = elementsResult.Payload.First();

        // Act
        var result = _api.GetKeyQuestions(elementType);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetKeyQuestions should succeed for valid element type");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        var questions = result.Payload.ToList();
        Assert.IsTrue(questions.Count >= 1, "Should have at least one question");
        // Verify tuple structure
        var firstQuestion = questions.First();
        Assert.IsFalse(string.IsNullOrEmpty(firstQuestion.Topic), "Topic should not be empty");
        Assert.IsFalse(string.IsNullOrEmpty(firstQuestion.Question), "Question should not be empty");
    }

    /// <summary>
    /// Tests that GetKeyQuestions returns failure for invalid element type
    /// </summary>
    [TestMethod]
    public void GetKeyQuestions_InvalidElementType_ReturnsFailure()
    {
        // Arrange
        var elementType = "NonExistentElement";

        // Act
        var result = _api.GetKeyQuestions(elementType);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetKeyQuestions should fail for invalid element type");
        Assert.IsNull(result.Payload, "Payload should be null on failure");
        Assert.AreEqual($"No key questions for element type '{elementType}'", result.ErrorMessage);
    }

    #endregion

    #region Master Plots API Tests (Issue #1223)

    /// <summary>
    /// Tests that GetMasterPlotNames returns all master plot names
    /// </summary>
    [TestMethod]
    public void GetMasterPlotNames_WhenCalled_ReturnsPlotNames()
    {
        // Act
        var result = _api.GetMasterPlotNames();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetMasterPlotNames should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        var names = result.Payload.ToList();
        Assert.IsTrue(names.Count >= 1, "Should have at least one master plot");
        // Verify some known master plots exist (from Tobias's 20 Master Plots)
        Assert.IsTrue(names.Contains("Quest") || names.Contains("Adventure") || names.Contains("Pursuit"),
            "Should contain known master plot names");
    }

    /// <summary>
    /// Tests that GetMasterPlotNotes returns notes for a valid plot name
    /// </summary>
    [TestMethod]
    public void GetMasterPlotNotes_ValidName_ReturnsNotes()
    {
        // Arrange - get a valid plot name first
        var namesResult = _api.GetMasterPlotNames();
        Assert.IsTrue(namesResult.IsSuccess, "Need valid plot name for test");
        var plotName = namesResult.Payload.First();

        // Act
        var result = _api.GetMasterPlotNotes(plotName);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetMasterPlotNotes should succeed for valid name");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
    }

    /// <summary>
    /// Tests that GetMasterPlotNotes returns failure for invalid plot name
    /// </summary>
    [TestMethod]
    public void GetMasterPlotNotes_InvalidName_ReturnsFailure()
    {
        // Arrange
        var plotName = "NonExistentPlot";

        // Act
        var result = _api.GetMasterPlotNotes(plotName);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetMasterPlotNotes should fail for invalid name");
        Assert.IsNull(result.Payload, "Payload should be null on failure");
        Assert.AreEqual($"No master plot '{plotName}' found", result.ErrorMessage);
    }

    #endregion

    #region Stock Scenes API Tests (Issue #1223)

    /// <summary>
    /// Tests that GetStockSceneCategories returns all categories
    /// </summary>
    [TestMethod]
    public void GetStockSceneCategories_WhenCalled_ReturnsCategories()
    {
        // Act
        var result = _api.GetStockSceneCategories();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetStockSceneCategories should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        var categories = result.Payload.ToList();
        Assert.IsTrue(categories.Count >= 1, "Should have at least one category");
    }

    /// <summary>
    /// Tests that GetStockScenes returns scenes for a valid category
    /// </summary>
    [TestMethod]
    public void GetStockScenes_ValidCategory_ReturnsScenes()
    {
        // Arrange - get a valid category first
        var categoriesResult = _api.GetStockSceneCategories();
        Assert.IsTrue(categoriesResult.IsSuccess, "Need valid category for test");
        var category = categoriesResult.Payload.First();

        // Act
        var result = _api.GetStockScenes(category);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetStockScenes should succeed for valid category");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
    }

    /// <summary>
    /// Tests that GetStockScenes returns failure for invalid category
    /// </summary>
    [TestMethod]
    public void GetStockScenes_InvalidCategory_ReturnsFailure()
    {
        // Arrange
        var category = "NonExistentCategory";

        // Act
        var result = _api.GetStockScenes(category);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetStockScenes should fail for invalid category");
        Assert.IsNull(result.Payload, "Payload should be null on failure");
        Assert.AreEqual($"No stock scene category '{category}' found", result.ErrorMessage);
    }

    #endregion

    #region Beat Sheets API Tests (Issue #1223)

    // ===== Read Operations - Templates =====

    /// <summary>
    /// Tests that GetBeatSheetNames returns all beat sheet template names
    /// </summary>
    [TestMethod]
    public void GetBeatSheetNames_WhenCalled_ReturnsNames()
    {
        // Act
        var result = _api.GetBeatSheetNames();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetBeatSheetNames should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        var names = result.Payload.ToList();
        Assert.IsTrue(names.Count >= 1, "Should have at least one beat sheet");
    }

    /// <summary>
    /// Tests that GetBeatSheet returns description and beats for a valid template
    /// </summary>
    [TestMethod]
    public void GetBeatSheet_ValidName_ReturnsDescriptionAndBeats()
    {
        // Arrange
        var namesResult = _api.GetBeatSheetNames();
        Assert.IsTrue(namesResult.IsSuccess, "Need valid beat sheet name for test");
        var beatSheetName = namesResult.Payload.First();

        // Act
        var result = _api.GetBeatSheet(beatSheetName);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetBeatSheet should succeed for valid name");
        Assert.IsNotNull(result.Payload.Description, "Description should not be null");
        Assert.IsNotNull(result.Payload.Beats, "Beats should not be null");
        var beats = result.Payload.Beats.ToList();
        Assert.IsTrue(beats.Count >= 1, "Should have at least one beat");
    }

    /// <summary>
    /// Tests that GetBeatSheet returns failure for invalid template name
    /// </summary>
    [TestMethod]
    public void GetBeatSheet_InvalidName_ReturnsFailure()
    {
        // Act
        var result = _api.GetBeatSheet("NonExistentBeatSheet");

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetBeatSheet should fail for invalid name");
        Assert.AreEqual("No beat sheet 'NonExistentBeatSheet' found", result.ErrorMessage);
    }

    // ===== Issue #1730: beat sheet facts and stars =====

    [TestMethod]
    public void GetBeatSheetFacts_KnownName_ReturnsFacts()
    {
        var result = _api.GetBeatSheetFacts("Romantic Subplot Beat Sheet (Mini)");

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("https://mythicscribes.com/plot/romantic-thread/", result.Payload.Link);
        CollectionAssert.AreEqual(new[] { "Romance", "Historical Romance" }, result.Payload.Genres.ToList());
        Assert.AreEqual("Both", result.Payload.Focus);
        Assert.AreEqual("Mini", result.Payload.Size);
    }

    [TestMethod]
    public void GetBeatSheetFacts_UnknownName_Fails()
    {
        var result = _api.GetBeatSheetFacts("No Such Sheet");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual("No beat sheet 'No Such Sheet' found", result.ErrorMessage);
    }

    [TestMethod]
    public void GetBeatSheetFacts_CustomItem_Fails()
    {
        Assert.IsFalse(_api.GetBeatSheetFacts("Custom Beat Sheet").IsSuccess);
        Assert.IsFalse(_api.GetBeatSheetFacts("Load Custom Beat Sheet from file...").IsSuccess);
    }

    [TestMethod]
    public void GetStarredBeatSheets_TwoStars_ReturnsBoth()
    {
        var starred = Ioc.Default.GetRequiredService<PreferenceService>().Model.StarredBeatSheets;
        starred.Clear();
        starred.AddRange(["Story Circle", "Save The Cat", "No Such Sheet"]);
        try
        {
            var result = _api.GetStarredBeatSheets();

            Assert.IsTrue(result.IsSuccess);
            CollectionAssert.AreEqual(new[] { "Save The Cat", "Story Circle" }, result.Payload.ToList());
        }
        finally
        {
            starred.Clear();
        }
    }

    [TestMethod]
    public void GetStarredBeatSheets_NoStars_ReturnsEmpty()
    {
        Ioc.Default.GetRequiredService<PreferenceService>().Model.StarredBeatSheets.Clear();

        var result = _api.GetStarredBeatSheets();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.Payload.Count());
    }

    [TestMethod]
    public void GetBeatSheet_SaveTheCat_SameAsBefore()
    {
        var result = _api.GetBeatSheet("Save The Cat");

        Assert.IsTrue(result.IsSuccess);
        StringAssert.StartsWith(result.Payload.Description,
            "Save the Cat is a popular story structure template created by screenwriter Blake Snyder.");
        var names = result.Payload.Beats.Select(b => b.BeatName).ToList();
        CollectionAssert.AreEqual(new[]
        {
            "Opening Image (0-1%)", "Theme Stated: 5%", "Setup: 1-10%", "Catalyst: 10%", "Debate: 10-20%",
            "Break into Two: 20%", "B Story: 22%", "Fun and Games: 20-50%", "Midpoint: 50%",
            "Bad Guys Close In: 50-75%", "All Is Lost: 75%", "Dark Night of the Soul: 75-80%",
            "Break into Three: 80%", "Finale: 80-99%", "Final Image: 99-100%"
        }, names);
    }

    [TestMethod]
    [DataRow("Story Circle")]
    [DataRow("Freytag's Pyramid")]
    [DataRow("Fichtean Curve")]
    [DataRow("Romancing the Beat")]
    [DataRow("Mystery Beat Sheet")]
    public async Task ApplyBeatSheetToProblem_NewSheet_PutsItsBeats(string beatSheetName)
    {
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problemGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem").Payload;
        var expected = _api.GetBeatSheet(beatSheetName).Payload.Beats.Select(b => b.BeatName).ToList();

        var result = _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var structure = _api.GetProblemStructure(problemGuid).Payload;
        Assert.AreEqual(beatSheetName, structure.Title);
        CollectionAssert.AreEqual(expected, structure.Beats.Select(b => b.BeatTitle).ToList());
        Assert.IsTrue(expected.Count > 0);
    }

    // ===== Apply Template to Problem =====

    /// <summary>
    /// Tests that ApplyBeatSheetToProblem applies a template to a Problem
    /// </summary>
    [TestMethod]
    public async Task ApplyBeatSheetToProblem_ValidInputs_AppliesTemplate()
    {
        // Arrange - create model with Problem
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addProblemResult.IsSuccess, "Problem creation should succeed");
        var problemGuid = addProblemResult.Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();

        // Act
        var result = _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        // Assert
        Assert.IsTrue(result.IsSuccess, "ApplyBeatSheetToProblem should succeed");

        // Verify structure was applied
        var structureResult = _api.GetProblemStructure(problemGuid);
        Assert.IsTrue(structureResult.IsSuccess, "Should be able to get structure after applying");
        Assert.AreEqual(beatSheetName, structureResult.Payload.Title, "Structure title should match beat sheet name");
    }

    /// <summary>
    /// Tests that ApplyBeatSheetToProblem fails for invalid Problem GUID
    /// </summary>
    [TestMethod]
    public async Task ApplyBeatSheetToProblem_InvalidProblem_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var invalidGuid = Guid.NewGuid();
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();

        // Act
        var result = _api.ApplyBeatSheetToProblem(invalidGuid, beatSheetName);

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should fail for invalid Problem GUID");
    }

    /// <summary>
    /// Tests that ApplyBeatSheetToProblem fails for invalid beat sheet name
    /// </summary>
    [TestMethod]
    public async Task ApplyBeatSheetToProblem_InvalidBeatSheet_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        // Act
        var result = _api.ApplyBeatSheetToProblem(problemGuid, "NonExistentBeatSheet");

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should fail for invalid beat sheet name");
    }

    // ===== Assign/Clear Element =====

    /// <summary>
    /// Tests that AssignElementToBeat assigns a Scene to a beat
    /// </summary>
    [TestMethod]
    public async Task AssignElementToBeat_ValidInputs_AssignsElement()
    {
        // Arrange - create model with Problem and Scene
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;
        var addSceneResult = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Test Scene");
        var sceneGuid = addSceneResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        // Act
        var result = _api.AssignElementToBeat(problemGuid, 0, sceneGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "AssignElementToBeat should succeed");

        // Verify assignment
        var structureResult = _api.GetProblemStructure(problemGuid);
        var firstBeat = structureResult.Payload.Beats.First();
        Assert.AreEqual(sceneGuid, firstBeat.LinkedElement, "Beat should have assigned element");
    }

    /// <summary>
    /// Tests that ClearBeatAssignment clears an element assignment
    /// </summary>
    [TestMethod]
    public async Task ClearBeatAssignment_ValidInputs_ClearsAssignment()
    {
        // Arrange - create model, apply beat sheet, and assign element
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;
        var addSceneResult = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Test Scene");
        var sceneGuid = addSceneResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);
        _api.AssignElementToBeat(problemGuid, 0, sceneGuid);

        // Act
        var result = _api.ClearBeatAssignment(problemGuid, 0);

        // Assert
        Assert.IsTrue(result.IsSuccess, "ClearBeatAssignment should succeed");

        // Verify cleared
        var structureResult = _api.GetProblemStructure(problemGuid);
        var firstBeat = structureResult.Payload.Beats.First();
        Assert.IsNull(firstBeat.LinkedElement, "Beat should have no assigned element");
    }

    // ===== CRUD Operations =====

    /// <summary>
    /// Tests that CreateBeat adds a new beat to a Problem's structure
    /// </summary>
    [TestMethod]
    public async Task CreateBeat_ValidInputs_AddsBeat()
    {
        // Arrange - create model and apply beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        var initialCount = _api.GetProblemStructure(problemGuid).Payload.Beats.Count();

        // Act
        var result = _api.CreateBeat(problemGuid, "New Beat", "Beat description");

        // Assert
        Assert.IsTrue(result.IsSuccess, "CreateBeat should succeed");

        var newCount = _api.GetProblemStructure(problemGuid).Payload.Beats.Count();
        Assert.AreEqual(initialCount + 1, newCount, "Should have one more beat");
    }

    /// <summary>
    /// Tests that UpdateBeat modifies a beat's title and description
    /// </summary>
    [TestMethod]
    public async Task UpdateBeat_ValidInputs_UpdatesBeat()
    {
        // Arrange - create model and apply beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        // Act
        var result = _api.UpdateBeat(problemGuid, 0, "Updated Title", "Updated Description");

        // Assert
        Assert.IsTrue(result.IsSuccess, "UpdateBeat should succeed");

        var structureResult = _api.GetProblemStructure(problemGuid);
        var firstBeat = structureResult.Payload.Beats.First();
        Assert.AreEqual("Updated Title", firstBeat.BeatTitle, "Title should be updated");
        Assert.AreEqual("Updated Description", firstBeat.BeatDescription, "Description should be updated");
    }

    /// <summary>
    /// Tests that DeleteBeat removes a beat from a Problem's structure
    /// </summary>
    [TestMethod]
    public async Task DeleteBeat_ValidInputs_RemovesBeat()
    {
        // Arrange - create model and apply beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        var initialCount = _api.GetProblemStructure(problemGuid).Payload.Beats.Count();

        // Act
        var result = _api.DeleteBeat(problemGuid, 0);

        // Assert
        Assert.IsTrue(result.IsSuccess, "DeleteBeat should succeed");

        var newCount = _api.GetProblemStructure(problemGuid).Payload.Beats.Count();
        Assert.AreEqual(initialCount - 1, newCount, "Should have one fewer beat");
    }

    /// <summary>
    /// Tests that MoveBeat reorders beats in a Problem's structure
    /// </summary>
    [TestMethod]
    public async Task MoveBeat_ValidInputs_ReordersBeat()
    {
        // Arrange - create model and apply beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        var beats = _api.GetProblemStructure(problemGuid).Payload.Beats.ToList();
        if (beats.Count < 2)
        {
            Assert.Inconclusive("Need at least 2 beats to test move");
            return;
        }
        var firstBeatTitle = beats[0].BeatTitle;
        var secondBeatTitle = beats[1].BeatTitle;

        // Act - move first beat to second position
        var result = _api.MoveBeat(problemGuid, 0, 1);

        // Assert
        Assert.IsTrue(result.IsSuccess, "MoveBeat should succeed");

        var newBeats = _api.GetProblemStructure(problemGuid).Payload.Beats.ToList();
        Assert.AreEqual(secondBeatTitle, newBeats[0].BeatTitle, "Second beat should now be first");
        Assert.AreEqual(firstBeatTitle, newBeats[1].BeatTitle, "First beat should now be second");
    }

    // ===== Get Problem Structure =====

    /// <summary>
    /// Tests that GetProblemStructure returns the current structure of a Problem
    /// </summary>
    [TestMethod]
    public async Task GetProblemStructure_ValidProblem_ReturnsStructure()
    {
        // Arrange - create model and apply beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        // Act
        var result = _api.GetProblemStructure(problemGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetProblemStructure should succeed");
        Assert.IsNotNull(result.Payload.Title, "Title should not be null");
        Assert.IsNotNull(result.Payload.Description, "Description should not be null");
        Assert.IsNotNull(result.Payload.Beats, "Beats should not be null");
    }

    /// <summary>
    /// Tests that GetProblemStructure fails for invalid Problem GUID
    /// </summary>
    [TestMethod]
    public async Task GetProblemStructure_InvalidProblem_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");

        // Act
        var result = _api.GetProblemStructure(Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetProblemStructure should fail for invalid GUID");
    }

    /// <summary>
    /// Tests that GetProblemStructure returns empty structure for Problem without beat sheet
    /// </summary>
    [TestMethod]
    public async Task GetProblemStructure_NoBeatSheet_ReturnsEmptyStructure()
    {
        // Arrange - create model with Problem but no beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        // Act
        var result = _api.GetProblemStructure(problemGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetProblemStructure should succeed even without beat sheet");
        // Structure may be empty but should not fail
    }

    #endregion

    #region Conflict Apply API Tests (Issue #1223)

    /// <summary>
    /// Tests that ApplyConflictToProtagonist sets the ProtConflict property
    /// </summary>
    [TestMethod]
    public async Task ApplyConflictToProtagonist_ValidInputs_SetsProtConflict()
    {
        // Arrange - create model with Problem
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addProblemResult.IsSuccess, "Problem creation should succeed");
        var problemGuid = addProblemResult.Payload;
        var conflictText = "Hero must overcome fear of heights";

        // Act
        var result = _api.ApplyConflictToProtagonist(problemGuid, conflictText);

        // Assert
        Assert.IsTrue(result.IsSuccess, "ApplyConflictToProtagonist should succeed");
        var problem = _api.CurrentModel.StoryElements.First(e => e.Uuid == problemGuid) as ProblemModel;
        Assert.AreEqual(conflictText, problem.ProtConflict, "ProtConflict should be set");
    }

    /// <summary>
    /// Tests that ApplyConflictToProtagonist returns failure for invalid problem
    /// </summary>
    [TestMethod]
    public async Task ApplyConflictToProtagonist_InvalidProblem_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var invalidGuid = Guid.NewGuid();

        // Act
        var result = _api.ApplyConflictToProtagonist(invalidGuid, "Some conflict");

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should fail for invalid problem GUID");
    }

    /// <summary>
    /// Tests that ApplyConflictToAntagonist sets the AntagConflict property
    /// </summary>
    [TestMethod]
    public async Task ApplyConflictToAntagonist_ValidInputs_SetsAntagConflict()
    {
        // Arrange - create model with Problem
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addProblemResult.IsSuccess, "Problem creation should succeed");
        var problemGuid = addProblemResult.Payload;
        var conflictText = "Villain seeks world domination";

        // Act
        var result = _api.ApplyConflictToAntagonist(problemGuid, conflictText);

        // Assert
        Assert.IsTrue(result.IsSuccess, "ApplyConflictToAntagonist should succeed");
        var problem = _api.CurrentModel.StoryElements.First(e => e.Uuid == problemGuid) as ProblemModel;
        Assert.AreEqual(conflictText, problem.AntagConflict, "AntagConflict should be set");
    }

    /// <summary>
    /// Tests that ApplyConflictToAntagonist returns failure for invalid problem
    /// </summary>
    [TestMethod]
    public async Task ApplyConflictToAntagonist_InvalidProblem_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var invalidGuid = Guid.NewGuid();

        // Act
        var result = _api.ApplyConflictToAntagonist(invalidGuid, "Some conflict");

        // Assert
        Assert.IsFalse(result.IsSuccess, "Should fail for invalid problem GUID");
    }

    #endregion

    #region Master Plot Scenes API Tests (Issue #1223)

    /// <summary>
    /// Tests that GetMasterPlotScenes returns scenes for a valid plot
    /// </summary>
    [TestMethod]
    public void GetMasterPlotScenes_ValidName_ReturnsScenes()
    {
        // Arrange - get a valid plot name first
        var namesResult = _api.GetMasterPlotNames();
        Assert.IsTrue(namesResult.IsSuccess, "Need valid plot name for test");
        var plotName = namesResult.Payload.First();

        // Act
        var result = _api.GetMasterPlotScenes(plotName);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetMasterPlotScenes should succeed for valid name");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        // Note: Some plots may have zero scenes, so we just check it doesn't fail
    }

    /// <summary>
    /// Tests that GetMasterPlotScenes returns failure for invalid plot name
    /// </summary>
    [TestMethod]
    public void GetMasterPlotScenes_InvalidName_ReturnsFailure()
    {
        // Arrange
        var plotName = "NonExistentPlot";

        // Act
        var result = _api.GetMasterPlotScenes(plotName);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetMasterPlotScenes should fail for invalid name");
        Assert.IsNull(result.Payload, "Payload should be null on failure");
        Assert.AreEqual($"No master plot '{plotName}' found", result.ErrorMessage);
    }

    #endregion

    #region Beat Sheet File API Tests (Issue #1223)

    /// <summary>
    /// Tests that SaveBeatSheet saves a Problem's beats to a file
    /// </summary>
    [TestMethod]
    public async Task SaveBeatSheet_ValidInputs_SavesFile()
    {
        // Arrange - create model with Problem and apply a beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addProblemResult.IsSuccess, "Problem creation should succeed");
        var problemGuid = addProblemResult.Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        var filePath = Path.Combine(App.InputDir, "test_beatsheet.stbeat");

        // Act
        var result = _api.SaveBeatSheet(problemGuid, filePath);

        // Assert
        Assert.IsTrue(result.IsSuccess, "SaveBeatSheet should succeed");
        Assert.IsTrue(File.Exists(filePath), "File should be created");

        // Cleanup
        if (File.Exists(filePath))
            File.Delete(filePath);
    }

    /// <summary>
    /// Tests that SaveBeatSheet fails for invalid Problem GUID
    /// </summary>
    [TestMethod]
    public async Task SaveBeatSheet_InvalidProblem_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var invalidGuid = Guid.NewGuid();
        var filePath = Path.Combine(App.InputDir, "test_beatsheet.stbeat");

        // Act
        var result = _api.SaveBeatSheet(invalidGuid, filePath);

        // Assert
        Assert.IsFalse(result.IsSuccess, "SaveBeatSheet should fail for invalid problem GUID");
    }

    /// <summary>
    /// Tests that SaveBeatSheet fails when Problem has no beats
    /// </summary>
    [TestMethod]
    public async Task SaveBeatSheet_NoBeats_ReturnsFailure()
    {
        // Arrange - create model with Problem but don't apply a beat sheet
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addProblemResult.IsSuccess, "Problem creation should succeed");
        var problemGuid = addProblemResult.Payload;

        var filePath = Path.Combine(App.InputDir, "test_beatsheet.stbeat");

        // Act
        var result = _api.SaveBeatSheet(problemGuid, filePath);

        // Assert
        Assert.IsFalse(result.IsSuccess, "SaveBeatSheet should fail when Problem has no beats");
    }

    /// <summary>
    /// Tests that LoadBeatSheet loads beats from a file into a Problem
    /// </summary>
    [TestMethod]
    public async Task LoadBeatSheet_ValidFile_LoadsBeats()
    {
        // Arrange - create model with Problem, apply beat sheet, save it
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        Assert.IsTrue(addProblemResult.IsSuccess, "Problem creation should succeed");
        var problemGuid = addProblemResult.Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        var filePath = Path.Combine(App.InputDir, "test_beatsheet_load.stbeat");
        _api.SaveBeatSheet(problemGuid, filePath);

        // Get beat count before clearing
        var structureBefore = _api.GetProblemStructure(problemGuid);
        var beatCountBefore = structureBefore.Payload.Beats.Count();

        // Create a second Problem to load beats into
        var addProblem2Result = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem 2");
        var problem2Guid = addProblem2Result.Payload;

        // Act
        var result = _api.LoadBeatSheet(problem2Guid, filePath);

        // Assert
        Assert.IsTrue(result.IsSuccess, "LoadBeatSheet should succeed");
        var structureAfter = _api.GetProblemStructure(problem2Guid);
        Assert.IsTrue(structureAfter.IsSuccess, "Should be able to get structure after loading");
        Assert.AreEqual(beatCountBefore, structureAfter.Payload.Beats.Count(), "Beat count should match saved file");

        // Cleanup
        if (File.Exists(filePath))
            File.Delete(filePath);
    }

    /// <summary>
    /// Tests that LoadBeatSheet fails for invalid Problem GUID
    /// </summary>
    [TestMethod]
    public async Task LoadBeatSheet_InvalidProblem_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var invalidGuid = Guid.NewGuid();
        var filePath = Path.Combine(App.InputDir, "nonexistent.stbeat");

        // Act
        var result = _api.LoadBeatSheet(invalidGuid, filePath);

        // Assert
        Assert.IsFalse(result.IsSuccess, "LoadBeatSheet should fail for invalid problem GUID");
    }

    /// <summary>
    /// Tests that LoadBeatSheet fails for invalid file path
    /// </summary>
    [TestMethod]
    public async Task LoadBeatSheet_InvalidFile_ReturnsFailure()
    {
        // Arrange - create model with Problem
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addProblemResult = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem");
        var problemGuid = addProblemResult.Payload;

        var filePath = Path.Combine(App.InputDir, "nonexistent_file.stbeat");

        // Act
        var result = _api.LoadBeatSheet(problemGuid, filePath);

        // Assert
        Assert.IsFalse(result.IsSuccess, "LoadBeatSheet should fail for nonexistent file");
    }

    #endregion

    #region Phase 0 Characterization Tests - BoundStructure Gaps (Issue #1339)

    /// <summary>
    /// Verifies that AssignElementToBeat sets BoundStructure on the assigned Problem.
    /// Fixed in issue #1339 — OutlineService now manages BoundStructure.
    /// </summary>
    [TestMethod]
    public async Task AssignElementToBeat_Problem_SetsBoundStructure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problem1Guid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Parent Problem").Payload;
        var problem2Guid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Child Problem").Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problem1Guid, beatSheetName);

        // Act
        _api.AssignElementToBeat(problem1Guid, 0, problem2Guid);

        // Assert - BoundStructure IS set (fixed behavior)
        var problem2 = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problem2Guid];
        Assert.AreEqual(problem1Guid, problem2.BoundStructure,
            "BoundStructure should be set to parent Problem's GUID");
    }

    /// <summary>
    /// Verifies that ClearBeatAssignment clears BoundStructure on the Problem.
    /// Fixed in issue #1339 — OutlineService now manages BoundStructure.
    /// </summary>
    [TestMethod]
    public async Task ClearBeatAssignment_Problem_StaysInParentOnNoBeat()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problem1Guid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Parent Problem").Payload;
        var problem2Guid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Child Problem").Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problem1Guid, beatSheetName);
        _api.AssignElementToBeat(problem1Guid, 0, problem2Guid);

        // Verify BoundStructure was set by assign
        var problem2 = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problem2Guid];
        Assert.AreEqual(problem1Guid, problem2.BoundStructure,
            "BoundStructure should be set after assignment");

        // Act
        _api.ClearBeatAssignment(problem1Guid, 0);

        // Assert - since issue #1546 the child stays in its parent, on no beat
        problem2 = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problem2Guid];
        var problem1 = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problem1Guid];
        Assert.AreEqual(Guid.Empty, problem1.StructureBeats[0].Guid, "The beat should be empty");
        Assert.AreEqual(problem1Guid, problem2.BoundStructure,
            "The child keeps its parent after it is taken off the beat");
        CollectionAssert.Contains(problem1.StructureElements, problem2Guid);
    }

    /// <summary>
    /// Characterization: documents correct behavior — scenes can appear in multiple beats.
    /// </summary>
    [TestMethod]
    public async Task AssignElementToBeat_SceneToMultipleBeats_Succeeds()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problemGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem").Payload;
        var sceneGuid = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Test Scene").Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        var structure = _api.GetProblemStructure(problemGuid).Payload;
        if (structure.Beats.Count() < 2)
        {
            _api.CreateBeat(problemGuid, "Extra Beat", "Extra");
        }

        // Act
        var result1 = _api.AssignElementToBeat(problemGuid, 0, sceneGuid);
        var result2 = _api.AssignElementToBeat(problemGuid, 1, sceneGuid);

        // Assert
        Assert.IsTrue(result1.IsSuccess, "First assignment should succeed");
        Assert.IsTrue(result2.IsSuccess, "Second assignment of same scene should succeed");

        var beats = _api.GetProblemStructure(problemGuid).Payload.Beats.ToList();
        Assert.AreEqual(sceneGuid, beats[0].LinkedElement);
        Assert.AreEqual(sceneGuid, beats[1].LinkedElement);
    }

    /// <summary>
    /// Characterization: scenes should NOT get BoundStructure (only Problems do).
    /// </summary>
    [TestMethod]
    public async Task AssignElementToBeat_Scene_NoBoundStructureSet()
    {
        // Arrange
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problemGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem").Payload;
        var sceneGuid = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Test Scene").Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(problemGuid, beatSheetName);

        // Act
        _api.AssignElementToBeat(problemGuid, 0, sceneGuid);

        // Assert - assignment works, and SceneModel has no BoundStructure to corrupt
        var structure = _api.GetProblemStructure(problemGuid).Payload;
        var firstBeat = structure.Beats.First();
        Assert.AreEqual(sceneGuid, firstBeat.LinkedElement);
    }

    [TestMethod]
    public async Task AssignElementToBeat_ProblemAlreadyBound_ClearsOldParentBeat()
    {
        // Arrange - two problems with beat sheets, and a third problem to reassign
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problemAGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Problem A").Payload;
        var problemBGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Problem B").Payload;
        var problemCGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Problem C").Payload;

        _api.CreateBeat(problemAGuid, "Beat on A", "Desc");
        _api.CreateBeat(problemCGuid, "Beat on C", "Desc");

        // Assign problem B as a beat on problem A
        _api.AssignElementToBeat(problemAGuid, 0, problemBGuid);

        // Act - reassign problem B to problem C
        var result = _api.AssignElementToBeat(problemCGuid, 0, problemBGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, "Reassignment should succeed");

        var structA = _api.GetProblemStructure(problemAGuid).Payload;
        Assert.IsNull(structA.Beats.First().LinkedElement, "Old parent's beat should be cleared");

        var structC = _api.GetProblemStructure(problemCGuid).Payload;
        Assert.AreEqual(problemBGuid, structC.Beats.First().LinkedElement, "New parent's beat should point to B");

        var problemB = (ProblemModel)_api.CurrentModel.StoryElements.First(e => e.Uuid == problemBGuid);
        Assert.AreEqual(problemCGuid, problemB.BoundStructure, "BoundStructure should point to new parent");
    }

    #endregion

    #region Structure Elements API Tests (Issue #1546)

    /// <summary>
    /// A Problem with one Scene, for the structure element tests. The Problem has a beat sheet
    /// when <paramref name="withBeatSheet" /> is true.
    /// </summary>
    private async Task<(Guid Problem, Guid Scene)> CreateProblemAndScene(bool withBeatSheet)
    {
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var problemGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Test Problem").Payload;
        var sceneGuid = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Test Scene").Payload;
        if (withBeatSheet)
        {
            _api.ApplyBeatSheetToProblem(problemGuid, _api.GetBeatSheetNames().Payload.First());
        }

        return (problemGuid, sceneGuid);
    }

    [TestMethod]
    public async Task AddElementToProblem_NoBeatSheet_ElementIsOnNoBeat()
    {
        // Arrange
        var (problemGuid, sceneGuid) = await CreateProblemAndScene(withBeatSheet: false);

        // Act
        var result = _api.AddElementToProblem(problemGuid, sceneGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var problem = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problemGuid];
        CollectionAssert.Contains(problem.StructureElements, sceneGuid);
        Assert.AreEqual(0, problem.StructureBeats.Count, "The Problem has no beat sheet");
    }

    [TestMethod]
    public async Task AddElementToProblem_UnknownProblem_ReturnsFailure()
    {
        // Arrange
        var (_, sceneGuid) = await CreateProblemAndScene(withBeatSheet: false);

        // Act
        var result = _api.AddElementToProblem(Guid.NewGuid(), sceneGuid);

        // Assert
        Assert.IsFalse(result.IsSuccess);
    }

    [TestMethod]
    public async Task RemoveElementFromProblem_ElementOnBeat_LeavesProblemAndBeat()
    {
        // Arrange
        var (problemGuid, sceneGuid) = await CreateProblemAndScene(withBeatSheet: true);
        _api.AssignElementToBeat(problemGuid, 0, sceneGuid);

        // Act
        var result = _api.RemoveElementFromProblem(problemGuid, sceneGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var problem = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problemGuid];
        CollectionAssert.DoesNotContain(problem.StructureElements, sceneGuid);
        Assert.AreEqual(Guid.Empty, problem.StructureBeats[0].Guid, "The beat should be empty");
    }

    [TestMethod]
    public async Task GetElementsOnNoBeat_ListsOnlyElementsOnNoBeat()
    {
        // Arrange - one Scene on a beat, one on no beat, one on no beat and then in the trash
        var (problemGuid, onBeatGuid) = await CreateProblemAndScene(withBeatSheet: true);
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var noBeatGuid = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Scene On No Beat").Payload;
        var trashedGuid = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Trashed Scene").Payload;
        _api.AssignElementToBeat(problemGuid, 0, onBeatGuid);
        _api.AddElementToProblem(problemGuid, noBeatGuid);
        _api.AddElementToProblem(problemGuid, trashedGuid);
        await _api.DeleteElement(trashedGuid);

        // Act
        var result = _api.GetElementsOnNoBeat(problemGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var elements = result.Payload.ToList();
        Assert.AreEqual(1, elements.Count, "Only the Scene on no beat, and not the one in the trash");
        Assert.AreEqual(noBeatGuid, elements[0].Guid);
        Assert.AreEqual("Scene On No Beat", elements[0].Name);
        Assert.AreEqual("Scene", elements[0].Type);
    }

    [TestMethod]
    public async Task MoveBeatElement_OccupiedTarget_MovesElementAndKeepsTheOther()
    {
        // Arrange - a Scene on each of the first two beats
        var (problemGuid, movedGuid) = await CreateProblemAndScene(withBeatSheet: true);
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var otherGuid = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Other Scene").Payload;
        _api.AssignElementToBeat(problemGuid, 0, movedGuid);
        _api.AssignElementToBeat(problemGuid, 1, otherGuid);

        // Act
        var result = _api.MoveBeatElement(problemGuid, 0, 1);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var problem = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[problemGuid];
        Assert.AreEqual(Guid.Empty, problem.StructureBeats[0].Guid, "The first beat should be empty");
        Assert.AreEqual(movedGuid, problem.StructureBeats[1].Guid, "The second beat should have the moved Scene");
        CollectionAssert.Contains(problem.StructureElements, otherGuid, "The other Scene stays in the Problem");
        Assert.AreEqual(otherGuid, _api.GetElementsOnNoBeat(problemGuid).Payload.Single().Guid);
    }

    [TestMethod]
    public async Task MoveBeatElement_IndexOutOfRange_ReturnsFailure()
    {
        // Arrange
        var (problemGuid, sceneGuid) = await CreateProblemAndScene(withBeatSheet: true);
        _api.AssignElementToBeat(problemGuid, 0, sceneGuid);

        // Act
        var result = _api.MoveBeatElement(problemGuid, 0, 999);

        // Assert
        Assert.IsFalse(result.IsSuccess);
    }

    [TestMethod]
    public async Task DeleteBeat_KeepsElementOnNoBeat()
    {
        // Arrange
        var (problemGuid, sceneGuid) = await CreateProblemAndScene(withBeatSheet: true);
        _api.AssignElementToBeat(problemGuid, 0, sceneGuid);

        // Act
        var result = _api.DeleteBeat(problemGuid, 0);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(sceneGuid, _api.GetElementsOnNoBeat(problemGuid).Payload.Single().Guid);
    }

    [TestMethod]
    public async Task GetElement_Problem_HasStructureElements()
    {
        // Arrange
        var (problemGuid, sceneGuid) = await CreateProblemAndScene(withBeatSheet: false);
        _api.AddElementToProblem(problemGuid, sceneGuid);

        // Act
        var result = _api.GetElement(problemGuid);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        using var json = JsonDocument.Parse((string)result.Payload);
        var elements = json.RootElement.GetProperty("StructureElements").EnumerateArray()
            .Select(e => e.GetGuid()).ToList();
        CollectionAssert.Contains(elements, sceneGuid);
    }

    #endregion

    #region Structure protection API Tests (Issue #1546, pull request 3)

    /// <summary>
    /// A Problem with a beat sheet and three Scenes: one on no beat, then one on the third beat,
    /// then one on the first beat. The beat sequence is not the sequence in which they went in.
    /// </summary>
    private async Task<(Guid Problem, Guid OnNoBeat, Guid OnThirdBeat, Guid OnFirstBeat)> CreateProblemWithThreeScenes()
    {
        var (problemGuid, onNoBeat) = await CreateProblemAndScene(withBeatSheet: true);
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var onThirdBeat = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "On The Third Beat").Payload;
        var onFirstBeat = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "On The First Beat").Payload;
        _api.AddElementToProblem(problemGuid, onNoBeat);
        _api.AssignElementToBeat(problemGuid, 2, onThirdBeat);
        _api.AssignElementToBeat(problemGuid, 0, onFirstBeat);
        return (problemGuid, onNoBeat, onThirdBeat, onFirstBeat);
    }

    [TestMethod]
    public async Task AssignElementToBeat_Loop_ReturnsFailure()
    {
        // Arrange - the child is on a beat of the parent
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var parentGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Parent Problem").Payload;
        var childGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Child Problem").Payload;
        var beatSheetName = _api.GetBeatSheetNames().Payload.First();
        _api.ApplyBeatSheetToProblem(parentGuid, beatSheetName);
        _api.ApplyBeatSheetToProblem(childGuid, beatSheetName);
        _api.AssignElementToBeat(parentGuid, 0, childGuid);

        // Act - the parent on a beat of its own child
        var result = _api.AssignElementToBeat(childGuid, 0, parentGuid);

        // Assert
        Assert.IsFalse(result.IsSuccess, "A loop must be refused");
        StringAssert.Contains(result.ErrorMessage, "Cannot put a Problem in its own descendant.");
        var parent = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[parentGuid];
        Assert.AreEqual(Guid.Empty, parent.BoundStructure);
    }

    [TestMethod]
    public async Task ApplyBeatSheetToProblem_KeepsMembersInBeatSequence()
    {
        // Arrange
        var (problemGuid, onNoBeat, onThirdBeat, onFirstBeat) = await CreateProblemWithThreeScenes();
        var otherSheet = _api.GetBeatSheetNames().Payload.Skip(1).First();

        // Act
        var result = _api.ApplyBeatSheetToProblem(problemGuid, otherSheet);

        // Assert - the one on no beat first, then the others in the sequence of the old beats
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var structure = _api.GetProblemStructure(problemGuid).Payload;
        Assert.AreEqual(otherSheet, structure.Title);
        Assert.IsTrue(structure.Beats.Any(), "The new beat sheet has beats");
        Assert.IsTrue(structure.Beats.All(b => b.LinkedElement == null || b.LinkedElement == Guid.Empty),
            "Each new beat is empty");
        CollectionAssert.AreEqual(
            new[] { onNoBeat, onFirstBeat, onThirdBeat },
            _api.GetElementsOnNoBeat(problemGuid).Payload.Select(e => e.Guid).ToList());
    }

    [TestMethod]
    public async Task LoadBeatSheet_KeepsMembersInBeatSequence()
    {
        // Arrange
        var (problemGuid, onNoBeat, onThirdBeat, onFirstBeat) = await CreateProblemWithThreeScenes();
        var filePath = Path.Combine(App.InputDir, "test_beatsheet_keeps_members.stbeat");
        _api.SaveBeatSheet(problemGuid, filePath);

        // Act
        var result = _api.LoadBeatSheet(problemGuid, filePath);

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var structure = _api.GetProblemStructure(problemGuid).Payload;
        Assert.AreEqual("test_beatsheet_keeps_members", structure.Title);
        Assert.IsTrue(structure.Beats.Any(), "The file has beats");
        Assert.IsTrue(structure.Beats.All(b => b.LinkedElement == null || b.LinkedElement == Guid.Empty),
            "Each loaded beat is empty");
        CollectionAssert.AreEqual(
            new[] { onNoBeat, onFirstBeat, onThirdBeat },
            _api.GetElementsOnNoBeat(problemGuid).Payload.Select(e => e.Guid).ToList());
    }

    [TestMethod]
    public async Task ApplyBeatSheetToProblem_ChildProblemKeepsParent()
    {
        // Arrange - a child Problem on a beat
        var (parentGuid, _) = await CreateProblemAndScene(withBeatSheet: true);
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var childGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Child Problem").Payload;
        _api.AssignElementToBeat(parentGuid, 0, childGuid);

        // Act
        _api.ApplyBeatSheetToProblem(parentGuid, _api.GetBeatSheetNames().Payload.Skip(1).First());

        // Assert
        var parent = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[parentGuid];
        var child = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[childGuid];
        Assert.AreEqual(parentGuid, child.BoundStructure);
        CollectionAssert.Contains(parent.StructureElements, childGuid);
    }

    [TestMethod]
    public async Task LoadBeatSheet_ChildProblemKeepsParent()
    {
        // Arrange - a child Problem on a beat
        var (parentGuid, _) = await CreateProblemAndScene(withBeatSheet: true);
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var childGuid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), "Child Problem").Payload;
        _api.AssignElementToBeat(parentGuid, 0, childGuid);
        var filePath = Path.Combine(App.InputDir, "test_beatsheet_child_keeps_parent.stbeat");
        _api.SaveBeatSheet(parentGuid, filePath);

        // Act
        _api.LoadBeatSheet(parentGuid, filePath);

        // Assert
        var parent = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[parentGuid];
        var child = (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[childGuid];
        Assert.AreEqual(parentGuid, child.BoundStructure);
        CollectionAssert.Contains(parent.StructureElements, childGuid);
    }

    #endregion

    #region GetElementsByType Tests (Issue #1249)

    /// <summary>
    /// Tests that GetElementsByType returns failure when no model is loaded
    /// </summary>
    [TestMethod]
    public void GetElementsByType_WithNoModel_ReturnsFailure()
    {
        // Arrange - create fresh API instance with no model
        var api = new StoryCADApi(
            Ioc.Default.GetRequiredService<OutlineService>(),
            Ioc.Default.GetRequiredService<ListData>(),
            Ioc.Default.GetRequiredService<ControlData>(),
            Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.GetElementsByType(StoryItemType.Character);

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetElementsByType should fail without a model");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No StoryModel available. Create a model first.", result.ErrorMessage);
    }

    /// <summary>
    /// Tests that GetElementsByType returns only elements of the specified type
    /// </summary>
    [TestMethod]
    public async Task GetElementsByType_WithValidType_ReturnsFilteredElements()
    {
        // Arrange - create model with elements of different types
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;

        // Add elements of different types
        _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Hero");
        _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Villain");
        _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Opening Scene");
        _api.AddElement(StoryItemType.Setting, overviewGuid.ToString(), "Castle");

        // Act
        var result = _api.GetElementsByType(StoryItemType.Character);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetElementsByType should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(2, result.Payload.Count, "Should return exactly 2 characters");
        Assert.IsTrue(result.Payload.All(e => e.ElementType == StoryItemType.Character),
            "All returned elements should be Characters");
    }

    /// <summary>
    /// Tests that GetElementsByType returns empty list when no elements of type exist
    /// </summary>
    [TestMethod]
    public async Task GetElementsByType_WithNoMatchingElements_ReturnsEmptyList()
    {
        // Arrange - create model without any Web elements
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;

        // Add elements of other types (not Web)
        _api.AddElement(StoryItemType.Character, overviewGuid.ToString(), "Hero");
        _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Opening Scene");

        // Act
        var result = _api.GetElementsByType(StoryItemType.Web);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetElementsByType should succeed even with no matches");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(0, result.Payload.Count, "Should return empty list when no elements match");
    }

    #endregion

    #region StoryWorld API Tests (Issue #782)

    /// <summary>
    /// Tests that GetStoryWorld returns failure when no model is loaded
    /// </summary>
    [TestMethod]
    public void GetStoryWorld_WithNoModel_ReturnsFailure()
    {
        // Arrange - create fresh API instance with no model
        var api = new StoryCADApi(
            Ioc.Default.GetRequiredService<OutlineService>(),
            Ioc.Default.GetRequiredService<ListData>(),
            Ioc.Default.GetRequiredService<ControlData>(),
            Ioc.Default.GetRequiredService<ToolsData>());

        // Act
        var result = api.GetStoryWorld();

        // Assert
        Assert.IsFalse(result.IsSuccess, "GetStoryWorld should fail without a model");
        Assert.IsNull(result.Payload, "Payload should be null");
        Assert.AreEqual("No StoryModel available. Create a model first.", result.ErrorMessage);
    }

    /// <summary>
    /// Tests that GetStoryWorld returns null payload when no StoryWorld exists
    /// </summary>
    [TestMethod]
    public async Task GetStoryWorld_WithNoStoryWorld_ReturnsSuccessWithNullPayload()
    {
        // Arrange - create model without StoryWorld
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");

        // Act
        var result = _api.GetStoryWorld();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetStoryWorld should succeed even when no StoryWorld exists");
        Assert.IsNull(result.Payload, "Payload should be null when no StoryWorld exists");
    }

    /// <summary>
    /// Tests that GetStoryWorld returns the StoryWorld element when it exists
    /// </summary>
    [TestMethod]
    public async Task GetStoryWorld_WithStoryWorld_ReturnsStoryWorld()
    {
        // Arrange - create model and add StoryWorld
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var addResult = _api.AddElement(StoryItemType.StoryWorld, overviewGuid.ToString(), "My World");
        Assert.IsTrue(addResult.IsSuccess, "Adding StoryWorld should succeed");

        // Act
        var result = _api.GetStoryWorld();

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetStoryWorld should succeed");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(StoryItemType.StoryWorld, result.Payload.ElementType, "Element should be StoryWorld type");
        Assert.AreEqual("My World", result.Payload.Name, "StoryWorld name should match");
    }

    /// <summary>
    /// Tests that GetElementsByType returns StoryWorld when requested (singleton handling)
    /// </summary>
    [TestMethod]
    public async Task GetElementsByType_WithStoryWorld_ReturnsStoryWorldAsList()
    {
        // Arrange - create model and add StoryWorld
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        _api.AddElement(StoryItemType.StoryWorld, overviewGuid.ToString(), "Test World");

        // Act
        var result = _api.GetElementsByType(StoryItemType.StoryWorld);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetElementsByType should succeed for StoryWorld");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(1, result.Payload.Count, "Should return exactly 1 StoryWorld (singleton)");
        Assert.AreEqual(StoryItemType.StoryWorld, result.Payload[0].ElementType, "Element should be StoryWorld type");
    }

    /// <summary>
    /// Tests that GetElementsByType returns empty list when no StoryWorld exists
    /// </summary>
    [TestMethod]
    public async Task GetElementsByType_WithNoStoryWorld_ReturnsEmptyList()
    {
        // Arrange - create model without StoryWorld
        await _api.CreateEmptyOutline("Test Story", "Test Author", "0");

        // Act
        var result = _api.GetElementsByType(StoryItemType.StoryWorld);

        // Assert
        Assert.IsTrue(result.IsSuccess, "GetElementsByType should succeed even with no StoryWorld");
        Assert.IsNotNull(result.Payload, "Payload should not be null");
        Assert.AreEqual(0, result.Payload.Count, "Should return empty list when no StoryWorld exists");
    }

    #endregion

    #region MoveElement Tests

    [TestMethod]
    public async Task MoveElement_WithValidGuids_Succeeds()
    {
        // Arrange
        await _api.CreateEmptyOutline("Move Test", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.StoryElements
            .First(e => e.ElementType == StoryItemType.StoryOverview).Uuid;

        var folder1Result = _api.AddElement(StoryItemType.Folder, overviewGuid.ToString(), "Folder1");
        Assert.IsTrue(folder1Result.IsSuccess);
        var folder2Result = _api.AddElement(StoryItemType.Folder, overviewGuid.ToString(), "Folder2");
        Assert.IsTrue(folder2Result.IsSuccess);

        var sceneResult = _api.AddElement(StoryItemType.Scene, folder1Result.Payload.ToString(), "Test Scene");
        Assert.IsTrue(sceneResult.IsSuccess);

        // Act — move scene from Folder1 to Folder2
        var result = _api.MoveElement(sceneResult.Payload, folder2Result.Payload);

        // Assert
        Assert.IsTrue(result.IsSuccess, $"MoveElement should succeed: {result.ErrorMessage}");

        var scene = _api.CurrentModel.StoryElements.First(e => e.Uuid == sceneResult.Payload);
        Assert.AreEqual(folder2Result.Payload, scene.Node.Parent.Uuid, "Scene's parent should be Folder2");

        var folder1 = _api.CurrentModel.StoryElements.First(e => e.Uuid == folder1Result.Payload);
        Assert.IsFalse(folder1.Node.Children.Any(c => c.Uuid == sceneResult.Payload), "Folder1 should no longer contain the scene");

        var folder2 = _api.CurrentModel.StoryElements.First(e => e.Uuid == folder2Result.Payload);
        Assert.IsTrue(folder2.Node.Children.Any(c => c.Uuid == sceneResult.Payload), "Folder2 should contain the scene");
    }

    [TestMethod]
    public async Task MoveElement_WithNoModel_ReturnsFailure()
    {
        // Arrange — ensure no model
        _api.SetCurrentModel(null!);

        // Act
        var result = _api.MoveElement(Guid.NewGuid(), Guid.NewGuid());

        // Assert
        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.ErrorMessage.Contains("No StoryModel"));
    }

    [TestMethod]
    public async Task MoveElement_ToSelf_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Move Self Test", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.StoryElements
            .First(e => e.ElementType == StoryItemType.StoryOverview).Uuid;
        var folderResult = _api.AddElement(StoryItemType.Folder, overviewGuid.ToString(), "Folder");
        Assert.IsTrue(folderResult.IsSuccess);

        // Act
        var result = _api.MoveElement(folderResult.Payload, folderResult.Payload);

        // Assert
        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.ErrorMessage.Contains("itself"));
    }

    [TestMethod]
    public async Task MoveElement_ToOwnDescendant_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Move Circular Test", "Test Author", "0");
        var overviewGuid = _api.CurrentModel.StoryElements
            .First(e => e.ElementType == StoryItemType.StoryOverview).Uuid;

        var parentResult = _api.AddElement(StoryItemType.Folder, overviewGuid.ToString(), "Parent");
        Assert.IsTrue(parentResult.IsSuccess);
        var childResult = _api.AddElement(StoryItemType.Folder, parentResult.Payload.ToString(), "Child");
        Assert.IsTrue(childResult.IsSuccess);
        var grandchildResult = _api.AddElement(StoryItemType.Folder, childResult.Payload.ToString(), "Grandchild");
        Assert.IsTrue(grandchildResult.IsSuccess);

        // Act — try to move Parent under Grandchild (circular)
        var result = _api.MoveElement(parentResult.Payload, grandchildResult.Payload);

        // Assert
        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.ErrorMessage.Contains("descendants"));
    }

    [TestMethod]
    public async Task MoveElement_Root_ReturnsFailure()
    {
        // Arrange
        await _api.CreateEmptyOutline("Move Root Test", "Test Author", "0");
        var overview = _api.CurrentModel.StoryElements
            .First(e => e.ElementType == StoryItemType.StoryOverview);
        var folderResult = _api.AddElement(StoryItemType.Folder, overview.Uuid.ToString(), "Folder");
        Assert.IsTrue(folderResult.IsSuccess);

        // Act — try to move the root
        var result = _api.MoveElement(overview.Uuid, folderResult.Payload);

        // Assert
        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.ErrorMessage.Contains("root"));
    }

    #endregion


    [TestMethod]
    public async Task UpdateElementProperty_Protagonist_SetsMajorRole()
    {
        var (api, _) = await OutlineWithStoryProblem();
        var subplot = AddProblem(api, "Banquo's line");
        var character = AddCharacter(api, "Fleance");

        var result = api.UpdateElementProperty(subplot.Uuid, nameof(ProblemModel.Protagonist), character.Uuid);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("Major Role", character.StoryRole);
    }

    [TestMethod]
    public async Task UpdateElementProperty_StoryProblem_SetsSeatRoles()
    {
        var api = CreateApi();
        Assert.IsTrue((await api.CreateEmptyOutline("Roles", "Author", "0")).IsSuccess);
        var problem = AddProblem(api, "Crown");
        var protagonist = AddCharacter(api, "Macbeth");
        var antagonist = AddCharacter(api, "Macduff");
        problem.Protagonist = protagonist.Uuid;
        problem.Antagonist = antagonist.Uuid;

        var result = api.UpdateElementProperty(Overview(api).Uuid, nameof(OverviewModel.StoryProblem), problem.Uuid);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual("Protagonist", protagonist.StoryRole);
        Assert.AreEqual("Antagonist", antagonist.StoryRole);
    }

    #region GetBeatTree (#1732)

    /// <summary>A Problem under the Overview, with empty beats.</summary>
    private ProblemModel AddTreeProblem(string name, int beats = 0)
    {
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var guid = _api.AddElement(StoryItemType.Problem, overviewGuid.ToString(), name).Payload;
        for (var i = 0; i < beats; i++)
        {
            Assert.IsTrue(_api.CreateBeat(guid, $"Beat {i}", $"Notes {i}").IsSuccess);
        }

        return (ProblemModel)_api.CurrentModel.StoryElements.StoryElementGuids[guid];
    }

    /// <summary>A new outline whose Story Problem has three empty beats.</summary>
    private async Task<ProblemModel> CreateStoryProblem()
    {
        await _api.CreateEmptyOutline("Beat Tree", "Author", "0");
        var story = AddTreeProblem("Story Problem", 3);
        _api.CurrentModel.StoryElements.OfType<OverviewModel>().First().StoryProblem = story.Uuid;
        return story;
    }

    [TestMethod]
    public async Task GetBeatTree_SampleOutline_MatchesBeatTreeWindow()
    {
        // Arrange
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "StoryCADLib", "StoryCADLib.csproj")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "The StoryCAD repo was not found");
        var open = await _api.OpenOutline(Path.Combine(dir.FullName, "StoryCADLib", "Assets", "Install", "samples",
            "The Old Man and the Sea.stbx"));
        Assert.IsTrue(open.IsSuccess, open.ErrorMessage);
        Ioc.Default.GetRequiredService<AppState>().CurrentDocument = new StoryDocument(_api.CurrentModel);
        var window = new BeatTreeViewModel();
        window.Load(_api.CurrentModel);

        // Act
        var result = _api.GetBeatTree();

        // Assert
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        var columns = result.Payload;
        Assert.AreEqual(5, columns.Count);
        CollectionAssert.AreEqual(window.Columns.Select(c => c.ProblemGuid).ToList(),
            columns.Select(c => c.ProblemGuid).ToList());
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, columns.Select(c => c.Number).ToList());
        CollectionAssert.AreEqual(new[] { 1, 2, 2, 2, 2 }, columns.Select(c => c.Level).ToList());
        for (var i = 0; i < columns.Count; i++)
        {
            var shown = window.Columns[i];
            Assert.AreEqual(shown.ProblemName, columns[i].ProblemName);
            Assert.AreEqual(shown.StructureModelTitle, columns[i].BeatSheetName);
            CollectionAssert.AreEqual(shown.StructureBeats.Select(b => b.Title).ToList(),
                columns[i].Beats.Select(b => b.Title).ToList());
            CollectionAssert.AreEqual(shown.StructureBeats.Select(b => b.Guid).ToList(),
                columns[i].Beats.Select(b => b.Element?.Guid ?? Guid.Empty).ToList());
            CollectionAssert.AreEqual(shown.ElementsOnNoBeat.Select(e => e.Uuid).ToList(),
                columns[i].ElementsOnNoBeat.Select(e => e.Guid).ToList());
        }
    }

    [TestMethod]
    public async Task GetBeatTree_ElementsOnNoBeat_AreListed()
    {
        // Arrange - a Scene and a Problem on no beat, and a Scene that is then in the trash
        var story = await CreateStoryProblem();
        var overviewGuid = _api.CurrentModel.ExplorerView.First().Uuid;
        var scene = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Waiting Scene").Payload;
        var trashed = _api.AddElement(StoryItemType.Scene, overviewGuid.ToString(), "Trashed Scene").Payload;
        var child = AddTreeProblem("Waiting Problem");
        _api.AddElementToProblem(story.Uuid, scene);
        _api.AddElementToProblem(story.Uuid, trashed);
        _api.AddElementToProblem(story.Uuid, child.Uuid);
        await _api.DeleteElement(trashed);
        story.StructureElements.Add(trashed); // an old file can still name it

        // Act
        var columns = _api.GetBeatTree().Payload;

        // Assert
        CollectionAssert.AreEqual(new[]
        {
            new BeatTreeElement(scene, "Waiting Scene", "Scene"),
            new BeatTreeElement(child.Uuid, "Waiting Problem", "Problem")
        }, columns[0].ElementsOnNoBeat.ToList());
        Assert.AreEqual(child.Uuid, columns[1].ProblemGuid);
        Assert.AreEqual(string.Empty, columns[1].BeatSheetName);
    }

    [TestMethod]
    public async Task GetBeatTree_ApplyBeatSheetToColumn_NextReadShowsIt()
    {
        // Arrange
        var story = await CreateStoryProblem();
        var child = AddTreeProblem("Child");
        _api.AssignElementToBeat(story.Uuid, 1, child.Uuid);
        var first = _api.GetBeatTree().Payload;
        Assert.AreEqual(new BeatTreeElement(child.Uuid, "Child", "Problem"), first[0].Beats[1].Element);
        Assert.AreEqual(1, first[0].Beats[1].Index);

        // Act
        var apply = _api.ApplyBeatSheetToProblem(first[1].ProblemGuid, "Save The Cat");
        var second = _api.GetBeatTree().Payload;

        // Assert
        Assert.IsTrue(apply.IsSuccess, apply.ErrorMessage);
        Assert.AreEqual(first[1].ProblemGuid, second[1].ProblemGuid);
        Assert.AreEqual("Save The Cat", second[1].BeatSheetName);
        Assert.IsTrue(second[1].Beats.Count > 0);
    }

    [TestMethod]
    public async Task GetBeatTree_Loop_GivesEachProblemOnce()
    {
        var story = await CreateStoryProblem();
        var a = AddTreeProblem("A", 1);
        _api.AssignElementToBeat(story.Uuid, 0, a.Uuid);
        a.StructureBeats[0].Guid = story.Uuid; // a loop, as an old file can hold it

        var columns = _api.GetBeatTree().Payload;

        CollectionAssert.AreEqual(new[] { story.Uuid, a.Uuid }, columns.Select(c => c.ProblemGuid).ToList());
    }

    [TestMethod]
    public async Task GetBeatTree_NoStoryProblem_FailsWithMessage()
    {
        await _api.CreateEmptyOutline("Beat Tree", "Author", "0");

        var result = _api.GetBeatTree();

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual("This outline has no beat tree, because it has no Story Problem. " +
                        "Set the Story Problem on the Story Overview.", result.ErrorMessage);
    }

    [TestMethod]
    public void GetBeatTree_NoModel_Fails()
    {
        var result = _api.GetBeatTree();

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual("No StoryModel available", result.ErrorMessage);
    }

    [TestMethod]
    public async Task GetBeatTree_MissingElementOnBeat_GivesNoElement()
    {
        var story = await CreateStoryProblem();
        story.StructureBeats[0].Guid = Guid.NewGuid(); // names nothing in the outline

        var beat = _api.GetBeatTree().Payload[0].Beats[0];

        Assert.AreEqual(new BeatTreeBeat(0, "Beat 0", "Notes 0", null), beat);
    }

    [TestMethod]
    public async Task GetBeatTree_BeatWithNoText_GivesEmptyStrings()
    {
        var story = await CreateStoryProblem();
        story.StructureBeats[0].Title = null; // a file can leave them out
        story.StructureBeats[0].Description = null;

        var beat = _api.GetBeatTree().Payload[0].Beats[0];

        Assert.AreEqual(new BeatTreeBeat(0, string.Empty, string.Empty, null), beat);
    }

    [TestMethod]
    public async Task GetBeatTree_ElementWithNoName_GivesEmptyString()
    {
        var story = await CreateStoryProblem();
        var child = AddTreeProblem("Child");
        _api.AssignElementToBeat(story.Uuid, 0, child.Uuid);
        child.Name = null; // a file can leave it out

        var columns = _api.GetBeatTree().Payload;

        Assert.AreEqual(string.Empty, columns[0].Beats[0].Element.Name);
        Assert.AreEqual(string.Empty, columns[1].ProblemName);
    }

    [TestMethod]
    public async Task GetBeatTree_ApplyBeatSheetToStoryProblem_KeepsGuidAndChildren()
    {
        // Arrange - a Problem on a beat, and one on no beat that is first in the list
        var story = await CreateStoryProblem();
        var waiting = AddTreeProblem("Waiting");
        var onBeat = AddTreeProblem("On a beat");
        _api.AddElementToProblem(story.Uuid, waiting.Uuid);
        _api.AssignElementToBeat(story.Uuid, 0, onBeat.Uuid);
        CollectionAssert.AreEqual(new[] { story.Uuid, onBeat.Uuid, waiting.Uuid },
            _api.GetBeatTree().Payload.Select(c => c.ProblemGuid).ToList());

        // Act - a new sheet takes the Problem off its beat, and the order of the columns changes
        var apply = _api.ApplyBeatSheetToProblem(story.Uuid, "Save The Cat");
        var columns = _api.GetBeatTree().Payload;

        // Assert
        Assert.IsTrue(apply.IsSuccess, apply.ErrorMessage);
        Assert.AreEqual("Save The Cat", columns[0].BeatSheetName);
        CollectionAssert.AreEqual(new[] { story.Uuid, waiting.Uuid, onBeat.Uuid },
            columns.Select(c => c.ProblemGuid).ToList());
        Assert.IsTrue(columns[0].Beats.All(b => b.Element == null));
    }

    #endregion
}
