using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI;
using StoryCADLib.DAL;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.Services.Backup;
using StoryCADLib.Services.Dialogs;
using StoryCADLib.Services.Dialogs.Tools;
using StoryCADLib.Services.Locking;
using StoryCADLib.Services.Messages;
using StoryCADLib.Services.Outline;
using StoryCADLib.Services.Reports;
using StoryCADLib.Services.Search;
using StoryCADLib.ViewModels.Tools;

namespace StoryCADLib.ViewModels.SubViewModels;

[Microsoft.UI.Xaml.Data.Bindable]
public class OutlineViewModel : ObservableRecipient
{
    private readonly AutoSaveService _autoSaveService;
    private readonly BackendService _backendService;
    private readonly BackupService _backupService;
    private readonly EditFlushService _editFlushService;
    private readonly ToolValidationService _toolValidationService;
    private readonly IUsageTrackingService _usageTracking;
    private readonly AppState appState;
    private readonly ILogService logger;
    private readonly OutlineService outlineService;
    private readonly PreferenceService preferences;
    private readonly SearchService searchService;
    private readonly Windowing window;
    // The reference to ShellViewModel is temporary
    // until the ShellViewModel is refactored to fully
    // use OutlineViewModel for outline methods.

    /// <summary>
    ///     Private backing store for ShellVM since we can't
    ///     access it immediately on the constructor of this class
    ///     so we have shellVm as a property to get it when needed but
    /// </summary>
    private ShellViewModel _shellVM;

    #region Constructor(s)

    public OutlineViewModel(ILogService logService, PreferenceService preferenceService,
        Windowing windowing, OutlineService outlineService, AppState appState,
        SearchService searchService, BackendService backendService, EditFlushService editFlushService,
        AutoSaveService autoSaveService, BackupService backupService, ToolValidationService toolValidationService,
        IUsageTrackingService usageTracking)
    {
        logger = logService;
        preferences = preferenceService;
        window = windowing;
        this.outlineService = outlineService;
        this.appState = appState;
        this.searchService = searchService;
        _backendService = backendService;
        _editFlushService = editFlushService;
        _autoSaveService = autoSaveService;
        _backupService = backupService;
        _toolValidationService = toolValidationService;
        _usageTracking = usageTracking;
    }

    #endregion

    private ShellViewModel shellVm
    {
        get
        {
            if (_shellVM == null)
            {
                _shellVM = Ioc.Default.GetRequiredService<ShellViewModel>();
            }

            return _shellVM;
        }
    }
    
    // StoryModel and StoryModelFile moved to AppState.CurrentDocument
    // Access via appState.CurrentDocument?.Model and appState.CurrentDocument?.FilePath

    private static SaveChangesService SaveChanges => Ioc.Default.GetRequiredService<SaveChangesService>();

    /// <summary>
    ///     Starts AutoSave again after the writer answers Cancel to "Save changes?" and stays
    ///     in the outline (issue #1636).
    /// </summary>
    private void RestartAutoSaveForOpenOutline()
    {
        if (preferences.Model.AutoSave && !string.IsNullOrEmpty(appState.CurrentDocument?.FilePath))
        {
            _autoSaveService.StartAutoSave();
        }
    }

    /// <summary>
    ///     Opens a file picker to let the user chose a .stbx file and loads said file
    ///     If fromPath is specified then the picker is skipped.
    /// </summary>
    /// <param name="fromPath">Path to open file from (Optional)</param>
    public async Task OpenFile(string fromPath = "")
    {
        // Stopped before the lock is taken, so that no AutoSave waits behind "Save changes?"
        // and then writes the changes the writer answered No to (issue #1636).
        await _autoSaveService.StopAutoSaveAndWaitAsync();

        using (new SerializationLock(logger))
        {
            // Ask before the open outline is replaced.
            if (!await SaveChanges.ConfirmLeaveAsync(FileOpenService.OpenCancelledMessage))
            {
                RestartAutoSaveForOpenOutline();
                return;
            }

            logger.Log(LogLevel.Info, "Executing OpenFile command");
        }

        try
        {
            using (new SerializationLock(logger))
            {
                // Reset the model and show the home page
                shellVm.ResetModel();
                shellVm.ShowHomePage();

                // Open file picker if `fromPath` is not provided or file doesn't exist at the path.
                if (fromPath == "" || !File.Exists(fromPath))
                {
                    logger.Log(LogLevel.Info, "Opening file picker as story wasn't able to be found");
                    var projectFile = await window.ShowFilePicker("Open Project File", ".stbx");
                    if (projectFile == null) //Picker was canceled.
                    {
                        logger.Log(LogLevel.Info, "Open file picker cancelled.");
                        return;
                    }

                    fromPath = projectFile.Path;
                }

                var filePath = fromPath;
                if (string.IsNullOrEmpty(filePath))
                {
                    logger.Log(LogLevel.Warn, "Open File command failed: StoryModel.ProjectFile is null.");
                    Messenger.Send(
                        new StatusChangedMessage(new StatusMessage("Open Story command cancelled", LogLevel.Info)));
                    return;
                }

                if (!File.Exists(filePath))
                {
                    Messenger.Send(new StatusChangedMessage(
                        new StatusMessage($"Cannot find file {filePath}", LogLevel.Warn, true)));
                    return;
                }

                //Check file is available.
                var rdr = Ioc.Default.GetRequiredService<StoryIO>();
                if (!await rdr.CheckFileAvailability(filePath))
                {
                    Messenger.Send(
                        new StatusChangedMessage(new StatusMessage("File Unavailable.", LogLevel.Warn, true)));
                    return;
                }

                //Read file
                var loadedModel = await outlineService.OpenFile(filePath);

                //Check the file we loaded actually has StoryCAD Data.
                if (loadedModel == null)
                {
                    Messenger.Send(new StatusChangedMessage(
                        new StatusMessage("Unable to open file (No Story Elements found)", LogLevel.Warn, true)));
                    return;
                }

                if (loadedModel.StoryElements.Count == 0)
                {
                    Messenger.Send(new StatusChangedMessage(
                        new StatusMessage("Unable to open file (No Story Elements found)", LogLevel.Warn, true)));
                    return;
                }

                // Successfully loaded - create StoryDocument
                appState.CurrentDocument = new StoryDocument(loadedModel, filePath);
            }

            // Take a backup of the project if the user has the 'backup on open' preference set.
            if (preferences.Model.BackupOnOpen)
            {
                await _backupService.BackupProject();
            }

            // Set the current view to the ExplorerView
            if (appState.CurrentDocument?.Model?.ExplorerView?.Count > 0)
            {
                outlineService.SetCurrentView(appState.CurrentDocument.Model, StoryViewType.ExplorerView);
                Messenger.Send(new StatusChangedMessage(new StatusMessage("Open Story completed", LogLevel.Info)));
            }

            window.UpdateWindowTitle();
            await Ioc.Default.GetRequiredService<FileOpenService>().UpdateRecents(appState.CurrentDocument?.FilePath);

            if (preferences.Model.TimedBackup)
            {
                _backupService.StartTimedBackup();
            }

            if (preferences.Model.AutoSave)
            {
                _autoSaveService.StartAutoSave();
            }

            // Navigate to Overview node after successful open
            if (appState.CurrentDocument?.Model?.ExplorerView?.Count > 0)
            {
                shellVm.TreeViewNodeClicked(appState.CurrentDocument.Model.ExplorerView[0]);
            }

            logger.Log(LogLevel.Info, $"Opened project {appState.CurrentDocument?.FilePath}");
        }
        catch (Exception ex)
        {
            // Report the error to the user
            logger.LogException(LogLevel.Error, ex, "Error in OpenFile command");
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Open Story command failed", LogLevel.Error)));
        }

        logger.Log(LogLevel.Info, "Open Story completed.");
    }

    /// <summary>
    ///     Create a new file.
    /// </summary>
    /// <param name="dialogVm"></param>
    /// <returns></returns>
    public async Task CreateFile(FileOpenVM dialogVm)
    {
        logger.Log(LogLevel.Info, "FileOpenVM - New File starting");

        try
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("New project command executing", LogLevel.Info)),
                true);
            // Validate the requested file path before making any changes
            if (!Path.GetExtension(dialogVm.OutlineName)!.Equals(".stbx"))
            {
                dialogVm.OutlineName += ".stbx";
            }

            var newFilePath = Path.Combine(dialogVm.OutlineFolder, dialogVm.OutlineName);

            if (!StoryIO.IsValidPath(newFilePath))
            {
                logger.Log(LogLevel.Warn, $"Invalid file path {newFilePath}");
                Messenger.Send(new StatusChangedMessage(new StatusMessage("Invalid file path", LogLevel.Error)), true);
                return;
            }

            using (new SerializationLock(logger))
            {
                // If the current project needs saved, do so
                if (appState.CurrentDocument?.Model?.Changed == true && appState.CurrentDocument?.FilePath != null)
                {
                    await outlineService.WriteModel(appState.CurrentDocument.Model, appState.CurrentDocument.FilePath);
                }
            }

            // Start with a blank StoryModel
            shellVm.ResetModel();
            shellVm.ShowHomePage();

            using (new SerializationLock(logger))
            {
                // Create the new outline's file
                var folder = await StorageFolder.GetFolderFromPathAsync(dialogVm.OutlineFolder);
                var storyModelFile =
                    (await folder.CreateFileAsync(dialogVm.OutlineName, CreationCollisionOption.GenerateUniqueName))
                    .Path;

                // Create the StoryModel
                var name = Path.GetFileNameWithoutExtension(storyModelFile);
                var author = preferences.Model.FirstName + " " + preferences.Model.LastName;

                // Create the new project StorageFile; throw an exception if it already exists.
                var newModel = await outlineService.CreateModel(name, author,
                    (OutlineTemplate)dialogVm.SelectedTemplateIndex);
                appState.CurrentDocument = new StoryDocument(newModel, storyModelFile);
            }

            outlineService.SetCurrentView(appState.CurrentDocument.Model, StoryViewType.ExplorerView);

            await Ioc.Default.GetRequiredService<FileOpenService>().UpdateRecents(appState.CurrentDocument.FilePath);
            outlineService.SetChanged(appState.CurrentDocument.Model, true);
            await SaveFile();

            using (new SerializationLock(logger))
            {
                // BackupService sets the Backup indicator from the result; no backup, no green (#1422).
                if (preferences.Model.BackupOnOpen)
                {
                    await shellVm.MakeBackup();
                }

                shellVm.TreeViewNodeClicked(appState.CurrentDocument.Model.ExplorerView[0]);
                window.UpdateWindowTitle();
            }

            // Track outline open for usage statistics
            if (appState.CurrentDocument?.Model != null)
            {
                var model = appState.CurrentDocument.Model;
                var overview = model.StoryElements.OfType<OverviewModel>().FirstOrDefault();
                if (overview != null)
                    _usageTracking.OutlineOpened(overview.Uuid, overview.StoryGenre, overview.StoryType, model.StoryElements.Count);
            }

            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("New project command completed", LogLevel.Info, true)),
                true);
        }
        catch (Exception ex)
        {
            logger.LogException(LogLevel.Error, ex, "Error in CreateFile command");
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Error creating new project", LogLevel.Error)),
                true);
        }
    }

    /// <summary>
    ///     Opens the file open menu
    /// </summary>
    public async Task OpenFileOpenMenu()
    {
        logger.Log(LogLevel.Info, "Opening File Menu");

        try
        {
            var fileOpenVM = Ioc.Default.GetRequiredService<FileOpenVM>();
            var fileOpenMenuPage = new FileOpenMenuPage();
            shellVm._contentDialog = new ContentDialog
            {
                Content = fileOpenMenuPage,
                PrimaryButtonText = fileOpenVM.ConfirmButtonText,
                CloseButtonText = "Close",
                BorderThickness = new Thickness(0)
            };
            shellVm._contentDialog.PrimaryButtonClick += (_, _) => fileOpenVM.ConfirmClicked();
            fileOpenVM.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(FileOpenVM.ConfirmButtonText))
                    shellVm._contentDialog.PrimaryButtonText = fileOpenVM.ConfirmButtonText;
            };
            if (window.RequestedTheme == ElementTheme.Light)
            {
                shellVm._contentDialog.RequestedTheme = window.RequestedTheme;
                shellVm._contentDialog.Background = new SolidColorBrush(Colors.LightGray);
            }

            logger.Log(LogLevel.Info, "Showing File Menu");
            await window.ShowContentDialog(shellVm._contentDialog);
            fileOpenMenuPage.StopBindings();
            logger.Log(LogLevel.Info, "Closed File Menu");
        }
        catch (Exception ex)
        {
            logger.Log(LogLevel.Error, $"OpenFileOpenMenu failed: {ex}");
            await window.ShowContentDialog(new ContentDialog
            {
                Title = "Error",
                Content = $"Failed to open the file menu: {ex.Message}",
                PrimaryButtonText = "OK"
            }, true);
        }
    }

    /// <summary>
    ///     Save the currently active page from
    /// </summary>
    /// <param name="autoSave"></param>
    /// <returns></returns>
    public async Task SaveFile(bool autoSave = false)
    {
        using (new SerializationLock(logger))
        {
            var msg = autoSave ? "AutoSave" : "SaveFile command";
            if (autoSave && !(appState.CurrentDocument?.Model?.Changed ?? false))
            {
                logger.Log(LogLevel.Info, $"{msg} skipped, no changes");
                return;
            }

            if (appState.CurrentDocument?.Model == null || appState.CurrentDocument.Model.StoryElements.Count == 0)
            {
                Messenger.Send(
                    new StatusChangedMessage(new StatusMessage("You need to open a story first!", LogLevel.Info)));
                logger.Log(LogLevel.Info, $"{msg} cancelled (CurrentDocument or Model was null)");
                return;
            }

            try
            {
                Messenger.Send(new StatusChangedMessage(new StatusMessage($"{msg} executing", LogLevel.Info)));
                _editFlushService.FlushCurrentEdits();
                await outlineService.WriteModel(appState.CurrentDocument.Model, appState.CurrentDocument.FilePath);
                Ioc.Default.GetService<OverviewViewModel>()?.RefreshDateModified();
                Messenger.Send(new StatusChangedMessage(new StatusMessage($"{msg} completed", LogLevel.Info)));
                outlineService.SetChanged(appState.CurrentDocument.Model, false);
                shellVm.ChangeStatusColor = Colors.Green;
            }
            catch (Exception ex)
            {
                logger.LogException(LogLevel.Error, ex, $"Exception in {msg}");
                Messenger.Send(new StatusChangedMessage(new StatusMessage($"{msg} failed", LogLevel.Error)));
            }

            // Only with the AutoSave preference on: StartAutoSave turns the AutoSave indicator green (#1422).
            if (preferences.Model.AutoSave)
            {
                _autoSaveService.StartAutoSave();
            }
        }
    }

    public async Task SaveFileAs()
    {
        using (new SerializationLock(logger))
        {
            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("Save File As command executing", LogLevel.Info, true)));
            try
            {
                if (string.IsNullOrEmpty(appState.CurrentDocument?.FilePath))
                {
                    Messenger.Send(
                        new StatusChangedMessage(new StatusMessage("You need to load a story first!", LogLevel.Info)));
                    logger.Log(LogLevel.Warn, "User tried to use save as without a story loaded.");
                    return;
                }

                var saveAsVm = Ioc.Default.GetRequiredService<SaveAsViewModel>();

                // Create the content dialog
                ContentDialog saveAsDialog = null;
                if (!appState.Headless)
                {
                    // Set default values in the view model using the current story file info
                    saveAsVm.ProjectName = Path.GetFileName(appState.CurrentDocument.FilePath);
                    saveAsVm.ParentFolder = Path.GetDirectoryName(appState.CurrentDocument.FilePath);

                    saveAsDialog = new ContentDialog
                    {
                        Title = "Save as",
                        PrimaryButtonText = "Save",
                        SecondaryButtonText = "Cancel",
                        Content = new SaveAsDialog()
                    };
                }


                var result = await window.ShowContentDialog(saveAsDialog);

                if (result == ContentDialogResult.Primary)
                {
                    if (await VerifyReplaceOrCreate())
                    {
                        var newFilePath = Path.Combine(saveAsVm.ParentFolder, saveAsVm.ProjectName);

                        if (!StoryIO.IsValidPath(newFilePath))
                        {
                            logger.Log(LogLevel.Warn, $"File path {newFilePath} is not valid");
                            shellVm.ShowMessage(LogLevel.Warn, "File path contains invalid characters", false);
                            return;
                        }

                        // Save the model to disk at the current file location
                        _editFlushService.FlushCurrentEdits();
                        await outlineService.WriteModel(appState.CurrentDocument.Model,
                            appState.CurrentDocument.FilePath);

                        // If the new path is the same as the current one, exit early
                        if (newFilePath.Equals(appState.CurrentDocument.FilePath, StringComparison.OrdinalIgnoreCase))
                        {
                            Messenger.Send(new StatusChangedMessage(new StatusMessage("Save File As command completed",
                                LogLevel.Info)));
                            logger.Log(LogLevel.Info, "User tried to save file to same location as current file.");
                            return;
                        }

                        logger.Log(LogLevel.Info,
                            $"Testing filename validity for {saveAsVm.ParentFolder}{Path.DirectorySeparatorChar}{saveAsVm.ProjectName}");
                        // Copy the current file to the new location/name
                        var currentFile = await StorageFile.GetFileFromPathAsync(appState.CurrentDocument.FilePath);
                        var folder = await StorageFolder.GetFolderFromPathAsync(saveAsVm.ParentFolder);
                        await currentFile.CopyAsync(folder, saveAsVm.ProjectName, NameCollisionOption.ReplaceExisting);

                        // Update the story file path to the new location
                        appState.CurrentDocument.FilePath = newFilePath;

                        // Update window title and recent files
                        window.UpdateWindowTitle();
                        await Ioc.Default.GetRequiredService<FileOpenService>()
                            .UpdateRecents(appState.CurrentDocument.FilePath);

                        // Indicate the model is now saved and unchanged
                        Messenger.Send(new IsChangedMessage(true));
                        outlineService.SetChanged(appState.CurrentDocument.Model, false);
                        shellVm.ChangeStatusColor = Colors.Green;
                        Messenger.Send(new StatusChangedMessage(new StatusMessage("Save File As command completed",
                            LogLevel.Info, true)));
                    }
                }
                else
                {
                    Messenger.Send(
                        new StatusChangedMessage(new StatusMessage("SaveAs dialog cancelled", LogLevel.Info, true)));
                }
            }
            catch (Exception ex)
            {
                logger.LogException(LogLevel.Error, ex, "Exception in SaveFileAs");
                Messenger.Send(new StatusChangedMessage(new StatusMessage("Save File As failed", LogLevel.Info)));
            }
        }
    }

    private async Task<bool> VerifyReplaceOrCreate()
    {
        logger.Log(LogLevel.Trace, "VerifyReplaceOrCreated");

        var saveAsVm = Ioc.Default.GetRequiredService<SaveAsViewModel>();
        if (File.Exists(Path.Combine(saveAsVm.ParentFolder, saveAsVm.ProjectName))
            && !appState.Headless)
        {
            ContentDialog replaceDialog = new()
            {
                PrimaryButtonText = "Yes",
                SecondaryButtonText = "No",
                Title = "Replace file?",
                Content = $"File {Path.Combine(saveAsVm.ParentFolder,
                    saveAsVm.ProjectName)} already exists. \n\nDo you want to replace it?"
            };
            return await window.ShowContentDialog(replaceDialog) == ContentDialogResult.Primary;
        }

        return true;
    }

    public async Task CloseFile()
    {
        Messenger.Send(new StatusChangedMessage(new StatusMessage("Closing project", LogLevel.Info, true)));
        using (new SerializationLock(logger))
        {
            // Stop auto-save and wait for any in-progress save to complete
            await _autoSaveService.StopAutoSaveAndWaitAsync();

            // Cancel: the outline stays open (issue #1636).
            if (!await SaveChanges.ConfirmLeaveAsync("Close story command cancelled"))
            {
                RestartAutoSaveForOpenOutline();
                return;
            }

            // Fix for issue #1154: Navigate to home page BEFORE resetting model
            // This ensures navigation lifecycle (which triggers SaveModel) occurs while model still has valid data
            shellVm.ShowHomePage();

            // Clear the current saveable to prevent SaveModel from being called after model is reset
            appState.CurrentSaveable = null;

            shellVm.ResetModel();
            appState.RightTappedNode = null; //Null right tapped node to prevent possible issues.
            window.UpdateWindowTitle();
            _backupService.StopTimedBackup();
        }
        // Track outline close
        if (appState.CurrentDocument?.Model != null)
        {
            var model = appState.CurrentDocument.Model;
            var overview = model.StoryElements.OfType<OverviewModel>().FirstOrDefault();
            if (overview != null)
                _usageTracking.OutlineClosed(overview.Uuid, model.StoryElements.Count);
        }

        Messenger.Send(
            new StatusChangedMessage(new StatusMessage("Close story command completed", LogLevel.Info, true)));
    }

    /// <summary>
    ///     Asks "Save changes?" before the app exits (issue #1636). Returns false when the writer
    ///     answers Cancel: the app stays open.
    /// </summary>
    internal async Task<bool> ConfirmExitAsync()
    {
        // Stopped before the lock is taken: see OpenFile.
        await _autoSaveService.StopAutoSaveAndWaitAsync();

        using (new SerializationLock(logger))
        {
            if (!await SaveChanges.ConfirmLeaveAsync("Exit command cancelled"))
            {
                RestartAutoSaveForOpenOutline();
                return false;
            }

            // The writer answered No and the app exits. Clear the flag so that the shutdown
            // code (CloseFile) does not ask a second time.
            if (appState.CurrentDocument?.Model?.Changed == true)
            {
                outlineService.SetChanged(appState.CurrentDocument.Model, false);
            }

            return true;
        }
    }

    /// <summary>
    ///     Quits the app.
    /// </summary>
    public async Task ExitApp()
    {
        if (!await ConfirmExitAsync())
        {
            return;
        }

        using (new SerializationLock(logger))
        {
            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("Executing Exit project command", LogLevel.Info, true)));

            // Flush telemetry here for menu-Exit (on UNO/macOS, Application.Current.Exit
            // doesn't fire AppWindow.Closing, so OnApplicationClosing wouldn't run).
            // Window-X path runs EndSession via OnApplicationClosing; the guard in
            // EndSession makes a second call a no-op if both happen.
            if (appState.CurrentDocument?.Model != null)
            {
                var model = appState.CurrentDocument.Model;
                var overview = model.StoryElements.OfType<OverviewModel>().FirstOrDefault();
                if (overview != null)
                    _usageTracking.OutlineClosed(overview.Uuid, model.StoryElements.Count);
            }
            await _usageTracking.EndSession();

            await _backendService.DeleteWorkFile();
            try
            {
                logger.Flush();
            }
            catch (Exception ex)
            {
                logger.LogException(LogLevel.Error, ex, "Error flushing log during shutdown");
                Messenger.Send(new StatusChangedMessage(new StatusMessage("Error flushing log during shutdown", LogLevel.Warn)));
            }
        }

        Application.Current.Exit(); // Win32
    }

    /// <summary>
    ///     Write the current StoryModel to the backing project file
    /// </summary>
    public async Task WriteModel()
    {
        logger.Log(LogLevel.Info, $"In WriteModel, path={appState.CurrentDocument?.FilePath}");
        try
        {
            // OutlineService.WriteModel stamps the Overview's Last Changed date.
            // Use the file path if available, otherwise fallback to the old path
            await outlineService.WriteModel(appState.CurrentDocument.Model, appState.CurrentDocument.FilePath);
            Ioc.Default.GetService<OverviewViewModel>()?.RefreshDateModified();
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogException(LogLevel.Warn, ex.InnerException, "User doesn't have perms to access this path.");
            //Catch write permission exceptions
            await window.ShowContentDialog(
                new ContentDialog
                {
                    Title = "Access error",
                    Content = $"""
                               StoryCAD does not have permission to write to this location.
                               You outline will now be saved at:
                               {preferences.Model.ProjectDirectory}
                               """,
                    PrimaryButtonText = "Okay"
                },
                true
            );

            // Reset to default location
            appState.CurrentDocument.FilePath = Path.Combine(preferences.Model.ProjectDirectory,
                Path.GetFileName(appState.CurrentDocument.FilePath)!);

            // Last opened file with reference to this version
            preferences.Model.RecentFiles.Insert(0, appState.CurrentDocument.FilePath);
        }
        catch (Exception ex)
        {
            logger.LogException(LogLevel.Error, ex, $"Error writing file {ex.Message} {ex.Source}");
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Error writing file - see log", LogLevel.Error)));
            return;
        }

        logger.Log(LogLevel.Info, "WriteModel successful");
    }

    #region Reports and Tools

    public void SearchNodes()
    {
        _usageTracking.FeatureUsed("Search");
        using (new SerializationLock(logger))
        {
            logger.Log(LogLevel.Info, $"Search started, Searching for {shellVm.FilterText}");
            _editFlushService.FlushCurrentEdits();
            if (appState.CurrentDocument?.Model?.CurrentView == null ||
                appState.CurrentDocument.Model.CurrentView.Count == 0)
            {
                logger.Log(LogLevel.Info, "Data source is null or Empty.");
                Messenger.Send(
                    new StatusChangedMessage(new StatusMessage("You need to load a story first!", LogLevel.Warn)));
                return;
            }

            var searchTotal = 0;

            foreach (var node in appState.CurrentDocument.Model.CurrentView[0])
            {
                //checks if node name contains the thing we are looking for
                if (searchService.SearchString(node, shellVm.FilterText, appState.CurrentDocument.Model))
                {
                    searchTotal++;
                    if (window.RequestedTheme == ElementTheme.Light)
                    {
                        node.Background = new SolidColorBrush(Colors.LightGoldenrodYellow);
                    }
                    else
                    {
                        node.Background = new SolidColorBrush(Colors.DarkGoldenrod);
                    } //Light Goldenrod is hard to read in dark theme

                    node.IsExpanded = true;

                    var parent = node.Parent;
                    if (parent != null)
                    {
                        while (!parent.IsRoot)
                        {
                            parent.IsExpanded = true;
                            parent = parent.Parent;
                        }

                        if (parent.IsRoot)
                        {
                            parent.IsExpanded = true;
                        }
                    }
                }
                else
                {
                    node.Background = null;
                }
            }

            var result = searchTotal switch
            {
                0 => "Found no matches",
                1 => "Found 1 match",
                _ => $"Found {searchTotal} matches",
            };
            shellVm.LastSearchStatus = result; // clearing the search clears this message too
            Messenger.Send(new StatusChangedMessage(new StatusMessage(result, LogLevel.Info, true)));
        }
    }

    public async Task GenerateScrivenerReports()
    {
        _usageTracking.FeatureUsed("ScrivenerExport");
        if (appState.CurrentDocument?.Model?.CurrentView == null ||
            appState.CurrentDocument.Model.CurrentView.Count == 0)
        {
            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("You need to open a story first!", LogLevel.Info)));
            logger.Log(LogLevel.Info, "Scrivener Report cancelled (CurrentView was null or empty)");
            return;
        }

        using (new SerializationLock(logger))
        {
            _editFlushService.FlushCurrentEdits();

            // Select the Scrivener .scrivx file to add the report to
            var file = await window.ShowFilePicker("Open file", ".scrivx");
            if (file != null)
            {
                shellVm.Scrivener.ScrivenerFile = file;
                shellVm.Scrivener.ProjectPath = Path.GetDirectoryName(file.Path);
                if (!await shellVm.Scrivener.IsScrivenerRelease3())
                {
                    throw new ApplicationException("Project is not Scrivener Release 3");
                }

                // Load the Scrivener project file's model
                ScrivenerReports rpt = new(file, appState);
                await rpt.GenerateReports();

                Messenger.Send(new StatusChangedMessage(new StatusMessage("Generate Scrivener reports completed",
                    LogLevel.Info, true)));
            }
        }
    }

    public Task PrintCurrentNodeAsync()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        _usageTracking.FeatureUsed("Print");
        using (new SerializationLock(logger))
        {
            if (target == null)
            {
                Messenger.Send(new StatusChangedMessage(new StatusMessage("Select a node to print", LogLevel.Warn)));
                logger.Log(LogLevel.Info, "Print node failed as no node is selected");
                return Task.CompletedTask;
            }

            Ioc.Default.GetRequiredService<PrintReportDialogVM>().PrintSingleNode(target);
        }

        return Task.CompletedTask;
    }

    public async Task KeyQuestionsTool()
    {
        _usageTracking.FeatureUsed("KeyQuestions");
        logger.Log(LogLevel.Info, "Displaying KeyQuestions tool dialog");
        using (new SerializationLock(logger))
        {
            //Creates and shows dialog
            ContentDialog keyQuestionsDialog = new()
            {
                Title = "Key questions",
                CloseButtonText = "Close",
                Content = new KeyQuestionsDialog()
            };
            await window.ShowContentDialog(keyQuestionsDialog);

            Ioc.Default.GetRequiredService<KeyQuestionsViewModel>().NextQuestion();

            logger.Log(LogLevel.Info, "KeyQuestions finished");
        }
    }

    public async Task TopicsTool()
    {
        _usageTracking.FeatureUsed("Topics");
        logger.Log(LogLevel.Info, "Displaying Topics tool dialog");
        using (new SerializationLock(logger))
        {
            ContentDialog dialog = new()
            {
                Title = "Topic Information",
                CloseButtonText = "Done",
                Content = new TopicsDialog()
            };
            await window.ShowContentDialog(dialog);
        }

        logger.Log(LogLevel.Info, "Topics finished");
    }

    /// <summary>
    ///     This shows the master plot dialog
    /// </summary>
    public async Task MasterPlotTool()
    {
        // A tool from the Tools menu or its shortcut acts on the selected node, never on an earlier right-click (#1422).
        var target = appState.CurrentNode;
        _usageTracking.FeatureUsed("MasterPlots");
        using (new SerializationLock(logger))
        {
            logger.Log(LogLevel.Info, "Displaying MasterPlot tool dialog");
            if (_toolValidationService.VerifyToolUse(true, true))
            {
                ContentDialog dialog = null;
                if (!appState.Headless)
                {
                    //Creates and shows content dialog
                    dialog = new ContentDialog
                    {
                        Title = "Master plots",
                        PrimaryButtonText = "Copy",
                        SecondaryButtonText = "Cancel",
                        Content = new MasterPlotsDialog()
                    };
                }

                var result = await window.ShowContentDialog(dialog);

                if (result == ContentDialogResult.Primary) // Copy command
                {
                    if (StoryNodeItem.RootNodeType(target) == StoryItemType.TrashCan)
                    {
                        Messenger.Send(new StatusChangedMessage(new StatusMessage("Cannot add to Deleted Items",
                            LogLevel.Warn, true)));
                        return;
                    }

                    if (target.IsInNarratorView(appState.CurrentDocument.Model))
                    {
                        Messenger.Send(new StatusChangedMessage(new StatusMessage(
                            "Tools can only insert into the Story Explorer view",
                            LogLevel.Warn, true)));
                        return;
                    }

                    var masterPlotsVm = Ioc.Default.GetRequiredService<MasterPlotsViewModel>();
                    var masterPlotName = masterPlotsVm.PlotPatternName;
                    var model = masterPlotsVm.MasterPlots[masterPlotName];
                    IList<PlotPatternScene> scenes = model.PlotPatternScenes;
                    var problem = new ProblemModel(masterPlotName, appState.CurrentDocument.Model,
                        target);
                    // add the new ProblemModel & node to the end of the target node children
                    target.IsExpanded = true;
                    problem.Node.IsSelected = true;
                    problem.Node.IsExpanded = true;
                    if (scenes.Count == 1)
                    {
                        problem.Description = "See Notes.";
                        problem.Notes = scenes[0].Notes;
                    }
                    else
                    {
                        foreach (var scene in scenes)
                        {
                            // The plot's scenes belong under its new Problem, not beside it.
                            SceneModel child = new(appState.CurrentDocument.Model, problem.Node)
                                { Name = scene.SceneTitle, Description = "See Notes.", Notes = scene.Notes };

                            child.Node.IsSelected = true;
                        }
                    }

                    Messenger.Send(new StatusChangedMessage(new StatusMessage(
                        $"MasterPlot {masterPlotName} inserted", LogLevel.Info, true)));
                    Messenger.Send(new IsChangedMessage(true));
                    logger.Log(LogLevel.Info, "MasterPlot complete");
                }
            }
        }
    }

    public async Task DramaticSituationsTool()
    {
        // A tool from the Tools menu or its shortcut acts on the selected node, never on an earlier right-click (#1422).
        var target = appState.CurrentNode;
        _usageTracking.FeatureUsed("DramaticSituations");
        logger.Log(LogLevel.Info, "Displaying Dramatic Situations tool dialog");
        using (new SerializationLock(logger))
        {
            if (_toolValidationService.VerifyToolUse(true, true))
            {
                ContentDialog dialog = null;
                if (!appState.Headless)
                {
                    //Creates and shows dialog
                    dialog = new ContentDialog
                    {
                        Title = "Dramatic situations",
                        PrimaryButtonText = "Copy as problem",
                        SecondaryButtonText = "Copy as scene",
                        CloseButtonText = "Cancel",
                        Content = new DramaticSituationsDialog()
                    };
                }

                var result = await window.ShowContentDialog(dialog);

                var situationModel =
                    Ioc.Default.GetRequiredService<DramaticSituationsViewModel>().Situation;

                // If no situation was selected (null or user cancelled), return early
                if (situationModel == null || result == ContentDialogResult.None)
                {
                    logger.Log(LogLevel.Info, "Dramatic situations tool cancelled or no situation selected");
                    return;
                }

                if (StoryNodeItem.RootNodeType(target) == StoryItemType.TrashCan)
                {
                    Messenger.Send(new StatusChangedMessage(new StatusMessage("Cannot add to Deleted Items",
                        LogLevel.Warn, true)));
                    return;
                }

                if (target.IsInNarratorView(appState.CurrentDocument.Model))
                {
                    Messenger.Send(new StatusChangedMessage(new StatusMessage(
                        "Tools can only insert into the Story Explorer view",
                        LogLevel.Warn, true)));
                    return;
                }

                string msg;

                if (result == ContentDialogResult.Primary)
                {
                    // Create and insert the new Problem as the target's child
                    ProblemModel problem = new(situationModel.SituationName, appState.CurrentDocument.Model, target)
                    {
                        Notes = situationModel.Notes
                    };
                    msg = $"Problem {situationModel.SituationName} inserted";
                    Messenger.Send(new IsChangedMessage(true));
                }
                else if (result == ContentDialogResult.Secondary)
                {
                    // Create and insert the new Scene as the target's child
                    SceneModel sceneVar = new(situationModel.SituationName, appState.CurrentDocument.Model, target)
                    {
                        Notes = situationModel.Notes
                    };
                    msg = $"Scene {situationModel.SituationName} inserted";
                    Messenger.Send(new IsChangedMessage(true));
                }
                else
                {
                    msg = "Dramatic Situation tool cancelled";
                }

                logger.Log(LogLevel.Info, msg);
                Messenger.Send(new StatusChangedMessage(new StatusMessage(msg, LogLevel.Info, true)));
            }
        }

        logger.Log(LogLevel.Info, "Dramatic Situations finished");
    }

    /// <summary>
    ///     This loads the stock scenes dialog in the Plotting Aids submenu
    /// </summary>
    public async Task StockScenesTool()
    {
        // A tool from the Tools menu or its shortcut acts on the selected node, never on an earlier right-click (#1422).
        var target = appState.CurrentNode;
        _usageTracking.FeatureUsed("StockScenes");
        logger.Log(LogLevel.Info, "Displaying Stock Scenes tool dialog");
        if (_toolValidationService.VerifyToolUse(true, true))
        {
            using (new SerializationLock(logger))
            {
                try
                {
                    //Creates and shows dialog
                    ContentDialog dialog = null;

                    if (!appState.Headless)
                    {
                        dialog = new ContentDialog
                        {
                            Title = "Stock scenes",
                            Content = new StockScenesDialog(),
                            PrimaryButtonText = "Add Scene",
                            CloseButtonText = "Cancel"
                        };
                    }

                    var result = await window.ShowContentDialog(dialog);

                    if (result == ContentDialogResult.Primary) // Copy command
                    {
                        if (StoryNodeItem.RootNodeType(target) == StoryItemType.TrashCan)
                        {
                            Messenger.Send(new StatusChangedMessage(new StatusMessage("Cannot add to Deleted Items",
                                LogLevel.Warn, true)));
                            return;
                        }

                        if (target.IsInNarratorView(appState.CurrentDocument.Model))
                        {
                            Messenger.Send(new StatusChangedMessage(new StatusMessage(
                                "Tools can only insert into the Story Explorer view",
                                LogLevel.Warn, true)));
                            return;
                        }

                        if (string.IsNullOrWhiteSpace(Ioc.Default.GetRequiredService<StockScenesViewModel>().SceneName))
                        {
                            Messenger.Send(new StatusChangedMessage(new StatusMessage(
                                "You need to select a stock scene",
                                LogLevel.Warn)));
                            return;
                        }

                        SceneModel sceneVar = new(Ioc.Default.GetRequiredService<StockScenesViewModel>().SceneName,
                            appState.CurrentDocument.Model, target);

                        shellVm._sourceChildren = target.Children;
                        shellVm.TreeViewNodeClicked(sceneVar.Node);
                        target.IsExpanded = true;
                        sceneVar.Node.IsSelected = true;
                        Messenger.Send(new IsChangedMessage(true));
                        Messenger.Send(
                            new StatusChangedMessage(new StatusMessage("Stock Scenes inserted", LogLevel.Info)));
                    }
                    else
                    {
                        Messenger.Send(
                            new StatusChangedMessage(new StatusMessage("Stock Scenes canceled", LogLevel.Warn)));
                    }
                }
                catch (Exception e)
                {
                    logger.LogException(LogLevel.Error, e, e.Message);
                }
            }
        }
    }

    #endregion

    #region Add and Remove Story Element Commands

    /// <summary>
    ///     Adds a new StoryElement to the open StoryModel
    /// </summary>
    /// <param name="typeToAdd">Element type that you want to add</param>
    public void AddStoryElement(StoryItemType typeToAdd)
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        using (new SerializationLock(logger))
        {
            logger.Log(LogLevel.Info, $"Adding StoryElement {typeToAdd}");
            if (target == null)
            {
                Messenger.Send(
                    new StatusChangedMessage(new StatusMessage("Select a node to add to", LogLevel.Warn)));
                logger.Log(LogLevel.Info, "Add StoryElement failed- node not selected");
                return;
            }

            if (StoryNodeItem.RootNodeType(target) == StoryItemType.TrashCan)
            {
                Messenger.Send(new StatusChangedMessage(new StatusMessage("Cannot add add to Deleted Items",
                    LogLevel.Warn, true)));
                return;
            }

            //Create new element via outline service
            var newNode =
                outlineService.AddStoryElement(appState.CurrentDocument.Model, typeToAdd, target);

            // UI operations - skip in headless/test mode
            if (!appState.Headless)
            {
                newNode.Node.Parent.IsExpanded = true;
                newNode.IsSelected = false;
                newNode.Node.Background = window.ContrastColor;
                shellVm.NewNodeHighlightCache.Add(newNode.Node);
            }
            logger.Log(LogLevel.Info, $"Added Story Element {newNode.Uuid}");
            _usageTracking.ElementAdded();

            Messenger.Send(new IsChangedMessage(true));
            Messenger.Send(new StatusChangedMessage(new StatusMessage($"Added new {typeToAdd}", LogLevel.Info, true)));

            shellVm.TreeViewNodeClicked(newNode, false);
        }
    }

    public async Task RemoveStoryElement()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        try
        {
            if (target == null)
            {
                Messenger.Send(
                    new StatusChangedMessage(new StatusMessage("Select a node to delete", LogLevel.Warn)));
                return;
            }

            var _delete = true;
            var elementToDelete = target.Uuid;

            // Collect all GUIDs (element + all children)
            var allGuids = outlineService.CollectAllDescendantGuids(target, appState.CurrentDocument.Model);

            // Find references to ANY of these GUIDs
            var _foundElements = new List<StoryElement>();
            foreach (var guid in allGuids)
            {
                var refs = outlineService.FindElementReferences(appState.CurrentDocument.Model, guid);
                foreach (var refElement in refs)
                {
                    if (!_foundElements.Contains(refElement))
                    {
                        _foundElements.Add(refElement);
                    }
                }
            }

            var state = appState;
            //Only warns if it finds a node its referenced in
            if (_foundElements.Count > 0 && !state.Headless)
            {
                //Creates UI
                StackPanel _content = new();
                _content.Children.Add(new TextBlock
                    { Text = "The following nodes will be updated to remove references to this node:" });
                _content.Children.Add(new ListView
                {
                    ItemsSource = _foundElements, DisplayMemberPath = "Name",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Height = 300, Width = 480
                });

                //Creates dialog and then shows it
                ContentDialog _Dialog = new()
                {
                    Content = _content,
                    Title = "Are you sure you want to delete this node?",
                    Width = 500,
                    PrimaryButtonText = "Confirm",
                    SecondaryButtonText = "Cancel"
                };

                //Handle content dialog result
                if (await window.ShowContentDialog(_Dialog) !=
                    ContentDialogResult.Primary)
                {
                    _delete = false;
                }
            }
            else
            {
                _delete = true;
            }

            // Go through with delete
            if (_delete)
            {
                using (new SerializationLock(logger))
                {
                    try
                    {
                        // Get the element to move to trash
                        var element =
                            outlineService.GetStoryElementByGuid(appState.CurrentDocument.Model, elementToDelete);
                        if (element != null)
                        {
                            // Use the new OutlineService method to move to trash
                            outlineService.MoveToTrash(element, appState.CurrentDocument.Model);

                            // Clear the selected nodes to prevent issues (fix for #1056)
                            if (appState.CurrentNode?.Uuid == elementToDelete)
                            {
                                appState.CurrentNode = null;
                            }

                            if (appState.RightTappedNode?.Uuid == elementToDelete)
                            {
                                appState.RightTappedNode = null;
                            }

                            // Mark the model as changed
                            _usageTracking.ElementRemoved();
                            Messenger.Send(new IsChangedMessage(true));
                            Messenger.Send(
                                new StatusChangedMessage(new StatusMessage("Element moved to trash", LogLevel.Info)));
                        }
                        else
                        {
                            Messenger.Send(
                                new StatusChangedMessage(new StatusMessage("Element not found", LogLevel.Error)));
                        }
                    }
                    catch (Exception ex)
                    {
                        Messenger.Send(new StatusChangedMessage(
                            new StatusMessage($"Failed to move element to trash: {ex.Message}", LogLevel.Error)));
                    }
                }
            }
        }
        catch (InvalidOperationException)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("You cannot delete this node", LogLevel.Warn)));
        }
        catch (Exception e)
        {
            logger.LogException(LogLevel.Error, e, "Error deleting node");
        }
    }

    public void RestoreStoryElement()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        logger.Log(LogLevel.Trace, "RestoreStoryElement");
        if (target == null)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Select a node to restore", LogLevel.Warn)));
            return;
        }

        try
        {
            using (new SerializationLock(logger))
            {
                // Use the new OutlineService method to restore from trash
                outlineService.RestoreFromTrash(target, appState.CurrentDocument.Model);
                _usageTracking.ElementRestored();

                // Mark the model as changed
                Messenger.Send(new IsChangedMessage(true));

                Messenger.Send(new StatusChangedMessage(new StatusMessage(
                    $"Restored node {target.Name} and all its contents", LogLevel.Info, true)));
            }
        }
        catch (InvalidOperationException ex)
        {
            // Handle validation errors from the service
            Messenger.Send(new StatusChangedMessage(new StatusMessage(ex.Message, LogLevel.Warn)));
        }
        catch (Exception e)
        {
            logger.LogException(LogLevel.Error, e, "Error restoring node");
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Error restoring element", LogLevel.Error)));
        }
    }

    /// <summary>
    ///     Add a Scene StoryNodeItem to the end of the Narrative view
    ///     by copying from the Scene's StoryNodeItem in the ExplorerView view.
    ///     Uses StoryNodeItem business logic for copy operation.
    /// </summary>
    public void CopyToNarrative()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        logger.Log(LogLevel.Trace, "CopyToNarrative");
        if (target == null)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Select a node to copy", LogLevel.Info)));
            return;
        }

        if (target.Type != StoryItemType.Scene)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("You can only copy a scene", LogLevel.Warn)));
            return;
        }

        if (target.CopyToNarratorView(appState.CurrentDocument.Model))
        {
            Messenger.Send(new IsChangedMessage(true));
            Messenger.Send(new StatusChangedMessage(new StatusMessage(
                $"Copied node {target.Name} to Narrative View", LogLevel.Info, true)));
        }
        else
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage(
                "Scene already exists in narrative view", LogLevel.Info, true)));
        }
    }

    /// <summary>
    ///     Clears trash
    /// </summary>
    public void EmptyTrash()
    {
        if (appState.CurrentDocument?.Model == null)
        {
            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("You need to load a story first!", LogLevel.Warn)));
            logger.Log(LogLevel.Info, "Failed to empty trash - no story loaded.");
            return;
        }

        try
        {
            using (new SerializationLock(logger))
            {
                // Check if trash has items before attempting to empty
                var trashCanNode =
                    appState.CurrentDocument.Model.TrashView?.FirstOrDefault(n => n.Type == StoryItemType.TrashCan);
                if (trashCanNode == null || trashCanNode.Children.Count == 0)
                {
                    logger.Log(LogLevel.Info, "Trash is already empty.");
                    Messenger.Send(new StatusChangedMessage(new StatusMessage("No Deleted StoryElements to empty",
                        LogLevel.Info)));

                    // Fix error #1056 - clear selected nodes even when trash is empty
                    appState.RightTappedNode = null;
                    appState.CurrentNode = null;
                    return;
                }

                try
                {
                    // Use the new OutlineService method to empty trash
                    outlineService.EmptyTrash(appState.CurrentDocument.Model);

                    Messenger.Send(new StatusChangedMessage(new StatusMessage("Trash emptied", LogLevel.Info)));
                    logger.Log(LogLevel.Info, "Emptied Trash.");

                    // Fix error #1056 - clear selected nodes
                    appState.RightTappedNode = null;
                    appState.CurrentNode = null;

                    // Navigate to Overview to avoid showing deleted element
                    if (appState.CurrentDocument.Model.ExplorerView?.Count > 0)
                    {
                        shellVm.TreeViewNodeClicked(appState.CurrentDocument.Model.ExplorerView[0]);
                    }

                    // Mark the model as changed
                    Messenger.Send(new IsChangedMessage(true));
                }
                catch (Exception ex)
                {
                    Messenger.Send(new StatusChangedMessage(new StatusMessage($"Failed to empty trash: {ex.Message}",
                        LogLevel.Error)));
                }
            }
        }
        catch (Exception e)
        {
            logger.LogException(LogLevel.Error, e, "Error emptying trash");
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Error emptying trash", LogLevel.Error)));
        }
    }

    /// <summary>
    ///     Remove a TreeViewItem from the Narrative view for a copied Scene.
    ///     Uses StoryNodeItem.Delete(NarratorView) business logic.
    /// </summary>
    public void RemoveFromNarrative()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        logger.Log(LogLevel.Trace, "RemoveFromNarrative");

        if (target == null)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Select a node to remove", LogLevel.Info)));
            return;
        }

        if (target.Type != StoryItemType.Scene)
        {
            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("You can only remove a Scene copy", LogLevel.Info)));
            return;
        }

        // Find the node in narrator view by UUID and delete it
        var nodeInNarrator = appState.CurrentDocument.Model.NarratorView[0].Children
            .FirstOrDefault(item => item.Uuid == target.Uuid);

        if (nodeInNarrator != null)
        {
            nodeInNarrator.Delete(StoryViewType.NarratorView);
            Messenger.Send(new IsChangedMessage(true));
            Messenger.Send(new StatusChangedMessage(new StatusMessage(
                $"Removed node {target.Name} from Narrative View", LogLevel.Info, true)));
        }
        else
        {
            Messenger.Send(new StatusChangedMessage(
                new StatusMessage($"Node {target.Name} not in Narrative View", LogLevel.Info, true)));
        }
    }

    /// <summary>
    ///     Convert the currently selected Problem to a Scene.
    /// </summary>
    public void ConvertProblemToScene()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        if (target == null)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Select a node to convert", LogLevel.Info)));
            return;
        }

        if (target.Type != StoryItemType.Problem)
        {
            Messenger.Send(
                new StatusChangedMessage(new StatusMessage("You can only convert a Problem", LogLevel.Warn)));
            return;
        }

        // #1813: text typed on the open page is not in the model until it is saved.
        _editFlushService.FlushCurrentEdits();
        var problem =
            (ProblemModel)outlineService.GetStoryElementByGuid(appState.CurrentDocument.Model,
                target.Uuid);
        var scene = outlineService.ConvertProblemToScene(appState.CurrentDocument.Model, problem);
        shellVm.TreeViewNodeClicked(scene.Node, false);
        Messenger.Send(new IsChangedMessage(true));
        Messenger.Send(new StatusChangedMessage(new StatusMessage("Converted Problem to Scene", LogLevel.Info, true)));
    }

    /// <summary>
    ///     Convert the currently selected Scene to a Problem.
    /// </summary>
    public void ConvertSceneToProblem()
    {
        // The right-clicked node while its menu is in use, else the selected node (#1422).
        var target = appState.CommandTargetNode;
        if (target == null)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("Select a node to convert", LogLevel.Info)));
            return;
        }

        if (target.Type != StoryItemType.Scene)
        {
            Messenger.Send(new StatusChangedMessage(new StatusMessage("You can only convert a Scene", LogLevel.Warn)));
            return;
        }

        // #1813: text typed on the open page is not in the model until it is saved.
        _editFlushService.FlushCurrentEdits();
        var scene = (SceneModel)outlineService.GetStoryElementByGuid(appState.CurrentDocument.Model,
            target.Uuid);
        var problem = outlineService.ConvertSceneToProblem(appState.CurrentDocument.Model, scene);
        shellVm.TreeViewNodeClicked(problem.Node, false);
        Messenger.Send(new IsChangedMessage(true));
        Messenger.Send(new StatusChangedMessage(new StatusMessage("Converted Scene to Problem", LogLevel.Info, true)));
    }

    #endregion
}
