using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Locking;
using Application = Microsoft.UI.Xaml.Application;

namespace StoryCADLib.DAL;

/// <summary>
///     Object that reads/writes StoryCAD Preference Files
/// </summary>
public class PreferencesIo
{
    // Masks StoreUserGuid's value in the two debug lines below that log the whole preferences
    // JSON (issue #90 D8): the GUID must never appear in a log at any level, and these lines are
    // the only place the full-JSON dump exposes it.
    private static readonly Regex UserGuidLogPattern = new(
        "(\"StoreUserGuid\"\\s*:\\s*\")[^\"]*(\")", RegexOptions.Compiled);

    private static string MaskUserGuidForLog(string preferencesJson) =>
        UserGuidLogPattern.Replace(preferencesJson, "$1***$2");

    private readonly AppState _appState;
    private readonly ILogService _log;
    private readonly PreferenceService _preferenceService;
    private readonly Windowing _windowing;
    private string PreferencesFilePath => Path.Combine(_appState.RootDirectory, "Preferences.json");

    /// <summary>The folder that holds the save copy of Preferences.json during a save (#1684).</summary>
    private string CopyFolder => Path.Combine(_appState.RootDirectory, SaveCopy.FolderName);

    private PreferencesIo(ILogService log, AppState appState, PreferenceService preferenceService, Windowing windowing)
    {
        _log = log;
        _appState = appState;
        _preferenceService = preferenceService;
        _windowing = windowing;
    }

    //TODO: Constructor for backward compatibility - will be removed later
    public PreferencesIo() : this(
        Ioc.Default.GetService<ILogService>(),
        Ioc.Default.GetService<AppState>(),
        Ioc.Default.GetRequiredService<PreferenceService>(),
        Ioc.Default.GetRequiredService<Windowing>())
    {
    }

    public async Task<PreferencesModel> ReadPreferences()
    {
        try
        {
            PreferencesModel _model = null;
            await SerializationLock.RunExclusiveAsync(async _ =>
            {
                //Check if we have a preferences.json
                if (File.Exists(PreferencesFilePath))
                {
                    //Read file into memory
                    _log.Log(LogLevel.Info, "Preferences.json found, reading it.");
                    StorageFile _preferencesFile = await StorageFile.GetFileFromPathAsync(PreferencesFilePath);
                    var _preferencesJson = await FileIO.ReadTextAsync(_preferencesFile);

                    // A save that stopped partway leaves a damaged file and its save copy (#1684).
                    var copyText = await SaveCopy.ReadCopyAsync(PreferencesFilePath, CopyFolder);
                    if (copyText != null && SaveCopy.IsDamaged(_preferencesJson) && !SaveCopy.IsDamaged(copyText))
                    {
                        _log.Log(LogLevel.Warn, $"{PreferencesFilePath} is damaged; reading the save copy of the last save.");
                        _preferencesJson = copyText;
                    }
                    _log.Log(LogLevel.Debug, $"Preferences Contents: {MaskUserGuidForLog(_preferencesJson)}");

                    //Update _model, with new values.
                    _model = JsonSerializer.Deserialize<PreferencesModel>(_preferencesJson);

                    // TODO: Remove this migration in May 2026
                    // Migrate WrapWholeWords to Wrap (WrapWholeWords doesn't break long words)
                    if (_model.WrapNodeNames == TextWrapping.WrapWholeWords)
                    {
                        _model.WrapNodeNames = TextWrapping.Wrap;
                    }

                    // iPadOS: the container path can change between installs (no-op elsewhere).
                    IosContainerPaths.RebasePreferences(_model);

                    _preferenceService.Model = _model;
                    _log.Log(LogLevel.Info, "Preferences deserialized.");
                }
                else
                {
                    _model = new();
                    _log.Log(LogLevel.Info, "Preferences.json not found; default created.");
                }

                if (!_appState.Headless)
                {
                    //Handle UI Theme stuff
                    var window = _windowing;
                    if (_model.ThemePreference == ElementTheme.Default)
                    {
                        window.RequestedTheme = Application.Current.RequestedTheme == ApplicationTheme.Dark
                            ? ElementTheme.Dark
                            : ElementTheme.Light;
                    }
                    else
                    {
                        window.RequestedTheme = _model.ThemePreference;
                    }

                    if (window.RequestedTheme == ElementTheme.Light)
                    {
                        window.PrimaryColor = new SolidColorBrush(Colors.LightGray);
                        window.SecondaryColor = new SolidColorBrush(Colors.Black);
                    }
                    else
                    {
                        window.PrimaryColor = new SolidColorBrush(Colors.DarkSlateGray);
                        window.SecondaryColor = new SolidColorBrush(Colors.White);
                    }
                }
            }, CancellationToken.None, _log);

            return _model;
        }
        catch (Exception e)
        {
            _log.LogException(LogLevel.Error, e, $"Preferences read error {e.Data} {e.StackTrace} {e.Message}");
            return new PreferencesModel();
        }
    }

    /// <summary>
    ///     This writes the file to disk using given preferences model.
    /// </summary>
    public async Task WritePreferences(PreferencesModel _model)
    {
        try
        {
            // Invariants (design §2.7):
            //   consent=true  → populate usage_id if empty
            //   consent=false → clear usage_id so a later opt-in gets a fresh one
            if (_model.UsageStatsConsent)
            {
                if (string.IsNullOrEmpty(_model.UsageId))
                    _model.UsageId = Guid.NewGuid().ToString();
            }
            else
            {
                _model.UsageId = string.Empty;
            }

            await SerializationLock.RunExclusiveAsync(async _ =>
            {
                //Write file
                _log.Log(LogLevel.Info, $"Saving Preferences to file {PreferencesFilePath}");
                var _newPreferences = JsonSerializer.Serialize(_model, new JsonSerializerOptions { WriteIndented = true });

                StorageFolder _localFolder = await StorageFolder.GetFolderFromPathAsync(_appState.RootDirectory);
                StorageFile _preferencesFile = await _localFolder.CreateFileAsync("Preferences.json",
                    CreationCollisionOption.OpenIfExists);

                //Log and write.
                _log.Log(LogLevel.Debug, $"Serialised preferences as {MaskUserGuidForLog(_newPreferences)}");
                // System.IO: WinRT FileIO.WriteTextAsync fails when another process holds the file (#1422).
                // Copy the file as it is now, then write into the same file (#1684).
                await SaveCopy.KeepAsync(_preferencesFile.Path, CopyFolder);
                await SaveCopy.WriteInPlaceAsync(_preferencesFile.Path, _newPreferences);
                try
                {
                    SaveCopy.Remove(_preferencesFile.Path, CopyFolder);
                }
                catch (IOException ex)
                {
                    _log.Log(LogLevel.Warn, $"Could not remove the save copy of Preferences.json: {ex.Message}");
                }
                _log.Log(LogLevel.Info, "Preferences write complete.");
            }, CancellationToken.None, _log);
        }
        catch (Exception ex)
        {
            _log.LogException(LogLevel.Error, ex, $"Error writing preferences: {ex.Message}");
        }
    }
}
