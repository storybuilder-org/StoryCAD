using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using StoryCADLib.Services.Collaborator.Contracts;

namespace StoryCADLib.Models.Tools;

/// <summary>
///     PreferencesModel contains StoryCAD User preferences.
///     The model is maintained from a Shell Preferences() method
///     which is launched from a Command tied to a View button, and by
///     PreferencesViewModel using a ContentDialog as the view.
///     The StoryCAD user preferences are stored as Preferences.json within AppState.RootDirectory.
///     If Preferences.json doesn't exist, it will be created once the user hits done within
///     the preferences initialisation screen.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class PreferencesModel : ObservableObject
{
    #region Constructor

    public PreferencesModel()
    {
        FirstName = string.Empty;
        LastName = string.Empty;
        Email = string.Empty;
        ErrorCollectionConsent = false;
        Newsletter = false;
        PreferencesInitialized = false;
        LastSelectedTemplate = 0;
        WrapNodeNames = TextWrapping.Wrap;
        RecentFiles = new List<string>();
        SecurityBookmarks = new Dictionary<string, string>();

        AutoSave = true;
        AutoSaveInterval = 15;
        BackupOnOpen = false;
        TimedBackup = false;
        TimedBackupInterval = 5;


        Version = string.Empty;
        RecordPreferencesStatus = false;
        RecordVersionStatus = false; // Last version change was logged successfully or not
        PreferredSearchEngine = BrowserType.DuckDuckGo;
        ThemePreference = ElementTheme.Default; // Use system theme
        HideRatingPrompt = false;
        CumulativeTimeUsed = 0;
        AdvancedLogging = false;
        HideKeyFileWarning = false;
        LastReviewDate = DateTime.MinValue;
        ShowStartupDialog = true;
        ShowCollaborator = true;
        ShowFilePickerOnStartup = true;
        UseBetaDocumentation = AppState.IsBetaDistribution;
        HideShellCommandBarOnMac = false;
        StoreActivationJwt = string.Empty;
        StoreActivationJwtExpiry = DateTime.MinValue;
        StoreUserGuid = string.Empty;
        StoreActivationPath = string.Empty;
        StarredCollaboratorWorkflows = new List<string>();
        StarredBeatSheets = new List<string>();
        CollaboratorStarDefaultsApplied = false;
        CollaboratorTerseness = TersenessLevel.Balanced;
        CollaboratorFillEveryBeat = true;
        CollaboratorCreateProblems = true;
    }

    #endregion

    #region Properties

    /// <summary>
    ///     The user's backend database ID, returned by spAddUser.
    ///     Stored locally so subsequent operations (preferences, versions,
    ///     deletion) can identify the user without re-querying.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("UserId")]
    internal int UserId { get; set; }

    /// <summary>
    ///     This is the user's first name
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("FirstName")]
    public string FirstName { get; set; }

    /// <summary>
    ///     This is the user's surname
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("LastName")]
    public string LastName { get; set; }

    /// <summary>
    ///     This is the user's email
    ///     (Used to get in contact for errors and newsletter if enabled)
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("Email")]
    public string Email { get; set; }

    /// <summary>
    ///     Disables Elmah.io integration if false
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("ElmahConsent")]
    public bool ErrorCollectionConsent { get; set; }

    /// <summary>
    ///     If set to true user email will be added to the newsletter list
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("NewsletterConsent")]
    public bool Newsletter { get; set; }

    /// <summary>
    ///     Controls whether anonymous usage statistics are collected.
    ///     When true, session/outline/feature data is sent to the backend.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("UsageStatsConsent")]
    public bool UsageStatsConsent { get; set; }

    /// <summary>
    ///     Random GUID generated on opt-in, used as the unlinkable
    ///     identifier for usage data. No FK to the users table.
    ///     Regenerated if user opts out and back in.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("UsageId")]
    public string UsageId { get; set; } = string.Empty;

    /// <summary>
    ///     This switch tracks whether this is the first time StoryCAD is opened
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("Initialized")]
    public bool PreferencesInitialized { get; set; }

    /// <summary>
    ///     Tracks the last used template, for new outline creation
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("LastTemplate")]
    public int LastSelectedTemplate { get; set; }

    /// <summary>
    ///     This is the user's theme preference
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("Theme")]
    public ElementTheme ThemePreference { get; set; }

    /// <summary>
    ///     If set to wrap, node names will wrap in the tree.
    ///     If set to disabled, node names will cut off.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("NodeWrap")]
    public TextWrapping WrapNodeNames { get; set; }

    /// <summary>
    ///     StoryCAD will automatically save the outline if true
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("Autosave")]
    public bool AutoSave { get; set; }

    /// <summary>
    ///     Controls how often autosave is run
    ///     (Ignored if AutoSave is off)
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("AutosaveInterval")]
    public int AutoSaveInterval { get; set; }

    /// <summary>
    ///     StoryCAD will create a backup of the outline when opened if true
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("BackupOnOpen")]
    public bool BackupOnOpen { get; set; }

    /// <summary>
    ///     StoryCAD will create a backup of the currently opened outline if true.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("TimedBackup")]
    public bool TimedBackup { get; set; }

    /// <summary>
    ///     Controls timed backup frequency.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("TimedBackupInterval")]
    public int TimedBackupInterval { get; set; }

    /// <summary>
    ///     Default location where outlines are stored.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("OutlineDirectory")]
    public string ProjectDirectory { get; set; }

    /// <summary>
    ///     Location where backups are stored if enabled
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("BackupDirectory")]
    public string BackupDirectory { get; set; }


    /// <summary>
    ///     Recently opened files
    ///     (Capped at 25)
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("RecentFiles")]
    public List<string> RecentFiles { get; set; }

    /// <summary>
    ///     macOS security-scoped bookmarks (path -> base64 bookmark data).
    ///     Persists sandbox folder/file access across app launches.
    ///     Capped at 50 entries; ignored on non-macOS platforms.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("SecurityBookmarks")]
    public Dictionary<string, string> SecurityBookmarks { get; set; }

    /// <summary>
    ///     Tracks last version of StoryCAD that was opened
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("Version")]
    public string Version { get; set; }

    // Backend server log status
    [JsonInclude]
    [JsonPropertyName("RecordPreferencesStatus")]
    public bool RecordPreferencesStatus { get; set; } // Last preferences change was logged successfully or not

    [JsonInclude]
    [JsonPropertyName("RecordVersionStatus")]
    public bool RecordVersionStatus { get; set; } // Last version change was logged successfully or not

    [JsonInclude]
    [JsonPropertyName("PreferredSearchEngine")]
    public BrowserType PreferredSearchEngine { get; set; } // Preferred search engine

    /// <summary>
    ///     Search engine to use.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("SearchEngineIndex")]
    public int SearchEngineIndex { get; set; }

    /// <summary>
    ///     Hides the rating prompt until the next update
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("ShowRatings")]
    public bool HideRatingPrompt { get; set; }

    /// <summary>
    ///     Shows the per-run cost line on the Collaborator shell's status bar.
    ///     Off by default: accounting is noise while drafting, and the figure is only
    ///     meaningful to someone watching their credit spend.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("ShowCollaboratorCost")]
    public bool ShowCollaboratorCost { get; set; }

    /// <summary>
    ///     The response length the writer last chose in Collaborator's settings dialog
    ///     (Collaborator #49). Balanced by default. Seeded into
    ///     <see cref="CollaboratorSettings.Terseness" /> when Collaborator opens and written
    ///     back when the dialog changes it, the same way as <see cref="ShowCollaboratorCost" />.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("CollaboratorTerseness")]
    public TersenessLevel CollaboratorTerseness { get; set; }

    /// <summary>
    ///     Collaborator #327: the switch "Fill every beat" of Collaborator's settings dialog.
    ///     On by default; a file from before the change has no key and keeps it on.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("CollaboratorFillEveryBeat")]
    public bool CollaboratorFillEveryBeat { get; set; }

    /// <summary>
    ///     Collaborator #327: the switch "Create Problems" of Collaborator's settings dialog.
    ///     On by default; a file from before the change has no key and keeps it on.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("CollaboratorCreateProblems")]
    public bool CollaboratorCreateProblems { get; set; }

    /// <summary>
    ///     Total amount of time StoryCAD has been used/open on the system
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("TimeUsed")]
    public long CumulativeTimeUsed { get; set; }

    /// <summary>
    ///     DateTime of last review
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("LastReview")]
    public DateTime LastReviewDate { get; set; }

    /// <summary>
    ///     Cached Worker-issued JWT that gates Collaborator (issue #30). Short-lived; treated
    ///     as a cache, not a secret. Empty when not activated.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("StoreActivationJwt")]
    public string StoreActivationJwt { get; set; }

    /// <summary>
    ///     UTC expiry of <see cref="StoreActivationJwt" />. Past/MinValue forces re-activation.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("StoreActivationJwtExpiry")]
    public DateTime StoreActivationJwtExpiry { get; set; }

    /// <summary>
    ///     Stable per-user GUID embedded in the store's signed purchase proof (Apple
    ///     appAccountToken / Microsoft publisherUserId). Generated on this machine at first
    ///     launch if empty (issue #90 D8); no server mints or stores it, and it never appears in
    ///     the UI or in a log.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("StoreUserGuid")]
    public string StoreUserGuid { get; set; }

    /// <summary>
    ///     How the current JWT was obtained: <c>allowlist</c>, <c>store</c>, or empty.
    ///     Used at startup to refresh allowlist testers without sending enroll.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("StoreActivationPath")]
    public string StoreActivationPath { get; set; }

    /// <summary>
    ///     Should the startup dialog (HelpPage) be shown
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("ShowStartupDialog")]
    public bool ShowStartupDialog { get; set; }

    /// <summary>
    ///     Should StoryCAD show the Collaborator entry points (the Collaborator and Buy Credits
    ///     buttons, and the Collaborator item in the macOS Tools menu). True by default.
    ///     Clearing it hides them for writers who do not want AI in their tools (#1692).
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("ShowCollaborator")]
    public bool ShowCollaborator { get; set; }

    /// <summary>
    ///     Do we want to log more in depth
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("AdvancedLogging")]
    public bool AdvancedLogging { get; set; }

    /// <summary>
    ///     Hide the key file missing warning dialog.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("HideKeyFileWarning")]
    public bool HideKeyFileWarning { get; set; }

    /// <summary>
    ///     Should the file picker be shown on startup
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("ShowFilePickerOnStartup")]
    public bool ShowFilePickerOnStartup { get; set; }

    /// <summary>
    ///     When true, help links point to the beta manual (BetaManual repo).
    ///     Defaults to IsBetaDistribution at construction; user can override in Preferences.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("UseBetaDocumentation")]
    public bool UseBetaDocumentation { get; set; }

    /// <summary>
    ///     macOS only. When true, hides the in-window Shell CommandBar (search +
    ///     menu buttons) since those are redundant with the native Mac menu bar.
    ///     Takes effect on next launch.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("HideShellCommandBarOnMac")]
    public bool HideShellCommandBarOnMac { get; set; }

    /// <summary>
    ///     Names of the beat sheets the user has starred (#1730). Starred sheets show first in each
    ///     Beat Sheet box, and Collaborator prefers them. Names, not indexes, as for the workflow
    ///     stars. No beat sheet is starred at first; a name that no longer matches a sheet is ignored.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("StarredBeatSheets")]
    public List<string> StarredBeatSheets { get; set; }

    /// <summary>
    ///     Labels of the Collaborator workflows the user has starred. Starred workflows are
    ///     listed in a short band at the top of the Collaborator navigation pane, ahead of the
    ///     collapsed element-type groups holding the rest of the registry.
    ///     Labels, not indexes, so reordering the registry cannot scramble a user's stars.
    ///     A label that no longer resolves to a workflow is ignored when the menu is built and
    ///     left in the file, so a workflow withdrawn for one release keeps its star in the next.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("StarredCollaboratorWorkflows")]
    public List<string> StarredCollaboratorWorkflows { get; set; }

    /// <summary>
    ///     Whether the default starred set has been seeded into
    ///     <see cref="StarredCollaboratorWorkflows" />. Gates the seed so it happens exactly once
    ///     per user, for new installs and for users upgrading from a build without stars alike.
    ///     Once true the stored list wins even when empty — a user who unstars everything gets an
    ///     empty band, not the defaults again.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("CollaboratorStarDefaultsApplied")]
    public bool CollaboratorStarDefaultsApplied { get; set; }

    #endregion
}
