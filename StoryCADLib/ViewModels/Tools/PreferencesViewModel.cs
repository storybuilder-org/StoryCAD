using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using StoryCADLib.DAL;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.Services.Ratings;
using StoryCADLib.Services.Email;

namespace StoryCADLib.ViewModels.Tools;

/// <summary>
///     This view model handles the Services.Dialogs.Tools.PreferencesDialog.
///     It'S based on ObservableValidator, a Community.Toolkit.Mvvm class
///     which adds validation support to the ObservableRecipient class:
///     https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/observablevalidator
///     See also:
///     https://xamlbrewer.wordpress.com/2021/06/07/data-validation-with-the-microsoft-mvvm-toolkit/
///     https://learn.microsoft.com/en-us/dotnet/api/system.componentmodel.dataannotations?view=net-7.0
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class PreferencesViewModel : ObservableValidator
{
    private readonly BackendService _backendService;
    private readonly PreferenceService _preferenceService;
    private readonly RatingService _ratingService;
    private readonly Windowing _windowing;
    private readonly EmailValidationService _emailValidationService;
    private string _originalEmail = string.Empty;
    private string _pendingValidationEmail;
    private string _pendingValidationConfirmation;
    private EmailValidationResult _pendingValidationResult;
    private string _validatedEmailForSave;
    private string _validatedConfirmationForSave;
    private string _confirmEmail = string.Empty;
    private string _emailValidationMessage = string.Empty;
    private bool _isEmailValidationRunning;
    private bool _isSaving;

    public PreferencesModel CurrentModel;

    #region Constructor

    public PreferencesViewModel(PreferenceService preferenceService, BackendService backendService,
        RatingService ratingService, Windowing windowing)
        : this(preferenceService, backendService, ratingService, windowing, new EmailValidationService())
    {
    }

    public PreferencesViewModel(PreferenceService preferenceService, BackendService backendService,
        RatingService ratingService, Windowing windowing, EmailValidationService emailValidationService)
    {
        _preferenceService = preferenceService;
        _backendService = backendService;
        _ratingService = ratingService;
        _windowing = windowing;
        _emailValidationService = emailValidationService;
        CurrentModel = _preferenceService.Model;
        ErrorsChanged += Preferences_ErrorsChanged;
    }

    #endregion

    public string Errors =>
        string.Join(Environment.NewLine, from ValidationResult e in GetErrors() select e.ErrorMessage);

    #region Fields

    private bool _changed { get; set; }

    #endregion

    #region Properties

    //User information tab

    private string _firstName;

    [Required(ErrorMessage = "First name is required.")]
    [MinLength(2, ErrorMessage = "First name should be longer than one character")]
    public string FirstName
    {
        get => _firstName;
        set => SetProperty(ref _firstName, value, false);
    }

    private string _lastName;

    [Required(ErrorMessage = "First name is required.")]
    [MinLength(2, ErrorMessage = "First name should be longer than one character")]
    public string LastName
    {
        get => _lastName;
        set => SetProperty(ref _lastName, value, false);
    }

    private string _email;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Must be a valid email address")]
    public string Email
    {
        get => _email;
        set
        {
            if (IsEmailValidationRunning || _isSaving || _validatedEmailForSave is not null)
                return;

            if (SetProperty(ref _email, value, true))
            {
                ClearEmailValidationState();
                EmailValidationMessage = string.Empty;
            }
        }
    }

    /// <summary>Transient confirmation field. It is not copied to PreferencesModel.</summary>
    public string ConfirmEmail
    {
        get => _confirmEmail;
        set
        {
            if (IsEmailValidationRunning || _isSaving || _validatedEmailForSave is not null)
                return;

            if (SetProperty(ref _confirmEmail, value))
            {
                EmailValidationMessage = string.Empty;
                ClearEmailValidationState();
            }
        }
    }

    public bool IsEmailValidationRunning
    {
        get => _isEmailValidationRunning;
        private set
        {
            if (SetProperty(ref _isEmailValidationRunning, value))
                OnPropertyChanged(nameof(AreEmailFieldsEnabled));
        }
    }

    public bool AreEmailFieldsEnabled => !IsEmailValidationRunning && !_isSaving && _validatedEmailForSave is null;

    public string EmailValidationMessage
    {
        get => _emailValidationMessage;
        private set => SetProperty(ref _emailValidationMessage, value);
    }

    private bool _errorCollectionConsent;

    public bool ErrorCollectionConsent
    {
        get => _errorCollectionConsent;
        set => SetProperty(ref _errorCollectionConsent, value);
    }

    private bool _newsletter;

    public bool Newsletter
    {
        get => _newsletter;
        set => SetProperty(ref _newsletter, value);
    }

    private bool _usageStatsConsent;

    public bool UsageStatsConsent
    {
        get => _usageStatsConsent;
        set => SetProperty(ref _usageStatsConsent, value);
    }

    /// <summary>
    ///     This switch tracks whether this is a new
    ///     installation and if Initialization should be shown.
    /// </summary>
    public bool PreferencesInitialized { get; set; }

    /// <summary>
    ///     This is the Last Template Selected by the user.
    /// </summary>
    private int _lastSelectedTemplate;

    public int LastSelectedTemplate
    {
        get => _lastSelectedTemplate;
        set => SetProperty(ref _lastSelectedTemplate, value);
    }

    public TextWrapping WrapNodeNames { get; set; }

    // Backup Information

    public bool _autoSave;

    public bool AutoSave
    {
        get => _autoSave;
        set => SetProperty(ref _autoSave, value);
    }


    private int _autoSaveInterval;

    /// <summary>
    ///     AutoSaveInterval in seconds
    /// </summary>
    [Range(15, 60, ErrorMessage = "Value for {0} must be between {1} and {2} seconds.")]
    public int AutoSaveInterval
    {
        get => _autoSaveInterval;
        set => SetProperty(ref _autoSaveInterval, value, false);
    }

    public bool BackupOnOpen { get; set; }
    public bool TimedBackup { get; set; }

    private int _timedBackupInterval;

    /// <summary>
    ///     TimedBackupInterval in minutes
    /// </summary>
    [Range(10, 60, ErrorMessage = "Value for {0} must be between {1} and {2} minutes.")]
    public int TimedBackupInterval
    {
        get => _timedBackupInterval;
        set => SetProperty(ref _timedBackupInterval, value, false);
    }

    //Directories

    private string _projectDirectory;

    [FilePath(ErrorMessage = "Project Directory must be a valid filepath")]
    public string ProjectDirectory
    {
        get => _projectDirectory;
        set => SetProperty(ref _projectDirectory, value, false);
    }


    private string _backupDirectory;

    [FilePath(ErrorMessage = "Backup Directory must be a valid filepath")]
    public string BackupDirectory
    {
        get => _backupDirectory;
        set => SetProperty(ref _backupDirectory, value, false);
    }

    // Recent files (set automatically)

    public List<string> RecentFiles { get; set; }

    //Version Tracking
    public string Version { get; set; }

    // Backend server log status
    public bool RecordPreferencesStatus { get; set; } // Last preferences change was logged successfully or not
    public bool RecordVersionStatus { get; set; } // Last version change was logged successfully or not
    public BrowserType PreferredSearchEngine { get; set; } // Last version change was logged successfully or not

    public int SearchEngineIndex
    {
        get => (int)PreferredSearchEngine;
        set => PreferredSearchEngine = (BrowserType)value;
    } // Last version change was logged successfully or not

    private ElementTheme PreferedTheme;

    public int PreferredThemeIndex
    {
        get => (int)PreferedTheme;
        set => PreferedTheme = (ElementTheme)value;
    }

    // Logging Information
    public bool _advancedLogging;

    public bool AdvancedLogging
    {
        get => _advancedLogging;
        set => SetProperty(ref _advancedLogging, value);
    }

    // Hide missing key file warning
    public bool _hideKeyFileWarning;

    public bool HideKeyFileWarning
    {
        get => _hideKeyFileWarning;
        set => SetProperty(ref _hideKeyFileWarning, value);
    }

    // Show Collaborator entry points (#1692).
    private bool _showCollaborator;

    public bool ShowCollaborator
    {
        get => _showCollaborator;
        set => SetProperty(ref _showCollaborator, value);
    }

    // Show startup page.
    private bool _ShowStartupPage;

    public bool ShowStartupPage
    {
        get => _ShowStartupPage;
        set => SetProperty(ref _ShowStartupPage, value);
    }

    // Show file picker on startup.
    private bool _ShowFilePickerOnStartup;

    public bool ShowFilePickerOnStartup
    {
        get => _ShowFilePickerOnStartup;
        set => SetProperty(ref _ShowFilePickerOnStartup, value);
    }

    // macOS only: hide the in-window Shell CommandBar (search + menus)
    // because the native Mac menu bar already provides the same commands.
    private bool _hideShellCommandBarOnMac;

    public bool HideShellCommandBarOnMac
    {
        get => _hideShellCommandBarOnMac;
        set => SetProperty(ref _hideShellCommandBarOnMac, value);
    }

    /// <summary>
    /// Controls visibility of the mac-only preferences row in the dialog.
    /// </summary>
    public Microsoft.UI.Xaml.Visibility MacOnlyVisibility =>
        OperatingSystem.IsMacOS()
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;

    // Use beta documentation (BetaManual) instead of production manual.
    private bool _useBetaDocumentation;

    public bool UseBetaDocumentation
    {
        get => _useBetaDocumentation;
        set
        {
            if (SetProperty(ref _useBetaDocumentation, value))
                OnPropertyChanged(nameof(UsageStatsHelpUrl));
        }
    }

    public Uri UsageStatsHelpUrl => new Uri(
        (UseBetaDocumentation ? "https://beta.manual.storybuilder.org/" : "https://manual.storybuilder.org/")
        + "docs/Preferences/Usage_Statistics.html");

    /// <summary>
    /// Tracks if theme preference changed during this save (requires restart)
    /// </summary>
    public bool ThemeChanged { get; private set; }

    #endregion

    #region Methods

    internal void LoadModel()
    {
        FirstName = CurrentModel.FirstName;
        LastName = CurrentModel.LastName;
        _originalEmail = CurrentModel.Email;
        ClearEmailValidationState();
        Email = CurrentModel.Email;
        ConfirmEmail = Email;
        EmailValidationMessage = string.Empty;
        ErrorCollectionConsent = CurrentModel.ErrorCollectionConsent;
        Newsletter = CurrentModel.Newsletter;
        UsageStatsConsent = CurrentModel.UsageStatsConsent;
        PreferencesInitialized = CurrentModel.PreferencesInitialized;
        LastSelectedTemplate = CurrentModel.LastSelectedTemplate;
        WrapNodeNames = CurrentModel.WrapNodeNames;

        RecentFiles = CurrentModel.RecentFiles;

        ProjectDirectory = CurrentModel.ProjectDirectory;
        BackupDirectory = CurrentModel.BackupDirectory;
        AutoSave = CurrentModel.AutoSave;
        AutoSaveInterval = CurrentModel.AutoSaveInterval;
        BackupOnOpen = CurrentModel.BackupOnOpen;
        TimedBackup = CurrentModel.TimedBackup;
        TimedBackupInterval = CurrentModel.TimedBackupInterval;

        Version = CurrentModel.Version;
        RecordPreferencesStatus = CurrentModel.RecordPreferencesStatus;
        RecordVersionStatus = CurrentModel.RecordVersionStatus;
        PreferredSearchEngine = CurrentModel.PreferredSearchEngine;
        PreferedTheme = CurrentModel.ThemePreference;
        AdvancedLogging = CurrentModel.AdvancedLogging;
        HideKeyFileWarning = CurrentModel.HideKeyFileWarning;
        ShowStartupPage = CurrentModel.ShowStartupDialog;
        ShowCollaborator = CurrentModel.ShowCollaborator;
        ShowFilePickerOnStartup = CurrentModel.ShowFilePickerOnStartup;
        UseBetaDocumentation = CurrentModel.UseBetaDocumentation;
        HideShellCommandBarOnMac = CurrentModel.HideShellCommandBarOnMac;
    }

    internal void SaveModel()
    {
        CurrentModel.FirstName = FirstName;
        CurrentModel.LastName = LastName;
        CurrentModel.Email = Email;
        CurrentModel.ErrorCollectionConsent = ErrorCollectionConsent;
        CurrentModel.Newsletter = Newsletter;
        CurrentModel.UsageStatsConsent = UsageStatsConsent;
        CurrentModel.PreferencesInitialized = PreferencesInitialized;
        CurrentModel.LastSelectedTemplate = LastSelectedTemplate;
        CurrentModel.WrapNodeNames = WrapNodeNames;

        CurrentModel.RecentFiles = RecentFiles;

        CurrentModel.ProjectDirectory = ProjectDirectory;
        CurrentModel.BackupDirectory = BackupDirectory;
        CurrentModel.AutoSave = AutoSave;
        CurrentModel.AutoSaveInterval = AutoSaveInterval;
        CurrentModel.BackupOnOpen = BackupOnOpen;
        CurrentModel.TimedBackup = TimedBackup;
        CurrentModel.TimedBackupInterval = TimedBackupInterval;
        CurrentModel.Version = Version;
        CurrentModel.RecordPreferencesStatus = RecordPreferencesStatus;
        CurrentModel.RecordVersionStatus = RecordVersionStatus;
        CurrentModel.PreferredSearchEngine = PreferredSearchEngine;
        CurrentModel.AdvancedLogging = AdvancedLogging;
        CurrentModel.HideKeyFileWarning = HideKeyFileWarning;

        // Track if theme changed (for restart notification)
        ThemeChanged = (CurrentModel.ThemePreference != PreferedTheme);

        // Update preference
        CurrentModel.ThemePreference = PreferedTheme;
        CurrentModel.ShowStartupDialog = ShowStartupPage;
        CurrentModel.ShowCollaborator = ShowCollaborator;
        CurrentModel.ShowFilePickerOnStartup = ShowFilePickerOnStartup;
        CurrentModel.UseBetaDocumentation = UseBetaDocumentation;
        CurrentModel.HideShellCommandBarOnMac = HideShellCommandBarOnMac;
    }

    /// <summary>
    ///     Saves the users preferences to disk.
    /// </summary>
    public async Task SaveAsync()
    {
        if (_isSaving)
            return;

        var emailChanged = !string.Equals(Email, _originalEmail, StringComparison.Ordinal);
        var hasMatchingPreflight = _validatedEmailForSave is not null
                                  && string.Equals(Email, _validatedEmailForSave, StringComparison.Ordinal)
                                  && string.Equals(ConfirmEmail, _validatedConfirmationForSave, StringComparison.Ordinal);
        if (!hasMatchingPreflight
            || (emailChanged && !new EmailAddressValidator().Validate(_validatedEmailForSave).IsValid))
            throw new InvalidOperationException("Validate and confirm the changed email address before saving preferences.");

        _isSaving = true;
        OnPropertyChanged(nameof(AreEmailFieldsEnabled));
        try
        {
            // Persist the exact string that completed preflight, rather than rereading a mutable UI property.
            CurrentModel.Email = _validatedEmailForSave;
            PreferencesIo _prfIo = new();
            await _prfIo.WritePreferences(CurrentModel);
            await _prfIo.ReadPreferences();
            _preferenceService.Model = CurrentModel;

            _preferenceService.Model.RecordPreferencesStatus = false; // indicate need to update
            await _backendService.PostPreferences(_preferenceService.Model);
        }
        finally
        {
            _isSaving = false;
            OnPropertyChanged(nameof(AreEmailFieldsEnabled));
        }
    }

    /// <summary>
    /// Validates before the Preferences ContentDialog closes. A DNS warning is shown on the first
    /// save attempt; a second click for the same address records the user's choice to continue.
    /// </summary>
    public async Task<bool> ValidateEmailForSaveAsync(CancellationToken cancellationToken = default)
    {
        if (IsEmailValidationRunning || _isSaving)
            return false;

        IsEmailValidationRunning = true;
        var emailSnapshot = Email;
        var confirmationSnapshot = ConfirmEmail;
        try
        {
            // Existing users can still change unrelated preferences even if their stored address
            // predates validation rules. A new or changed address always goes through validation.
            if (string.Equals(emailSnapshot, _originalEmail, StringComparison.Ordinal))
            {
                _validatedEmailForSave = emailSnapshot;
                _validatedConfirmationForSave = confirmationSnapshot;
                ClearPendingEmailValidation();
                EmailValidationMessage = string.Empty;
                OnPropertyChanged(nameof(AreEmailFieldsEnabled));
                return true;
            }

            var result = IsSamePendingValidation(emailSnapshot, confirmationSnapshot)
                ? _pendingValidationResult! with { IsValid = true, RequiresAcknowledgement = false }
                : await _emailValidationService.ValidateAsync(emailSnapshot, confirmationSnapshot, cancellationToken);

            if (!string.Equals(emailSnapshot, Email, StringComparison.Ordinal)
                || !string.Equals(confirmationSnapshot, ConfirmEmail, StringComparison.Ordinal))
            {
                ClearEmailValidationState();
                EmailValidationMessage = "The email address changed while it was being checked. Please save again.";
                return false;
            }

            EmailValidationMessage = result.Message;
            if (result.RequiresAcknowledgement)
            {
                _pendingValidationEmail = emailSnapshot;
                _pendingValidationConfirmation = confirmationSnapshot;
                _pendingValidationResult = result;
                EmailValidationMessage += " Click Save again to keep the address as entered.";
                return false;
            }

            ClearPendingEmailValidation();
            if (!result.IsValid)
                return false;

            _validatedEmailForSave = emailSnapshot;
            _validatedConfirmationForSave = confirmationSnapshot;
            OnPropertyChanged(nameof(AreEmailFieldsEnabled));
            return true;
        }
        finally
        {
            IsEmailValidationRunning = false;
        }
    }

    private bool IsSamePendingValidation(string email, string confirmation) =>
        _pendingValidationResult is not null
        && string.Equals(_pendingValidationEmail, email, StringComparison.Ordinal)
        && string.Equals(_pendingValidationConfirmation, confirmation, StringComparison.Ordinal);

    private void ClearPendingEmailValidation()
    {
        _pendingValidationEmail = null;
        _pendingValidationConfirmation = null;
        _pendingValidationResult = null;
    }

    private void ClearEmailValidationState()
    {
        ClearPendingEmailValidation();
        _validatedEmailForSave = null;
        _validatedConfirmationForSave = null;
        OnPropertyChanged(nameof(AreEmailFieldsEnabled));
    }

    /// <summary>
    ///     Deletes all user data from the backend database and clears
    ///     local preferences. Returns true if deletion succeeded and
    ///     local data was cleared. Returns false if the backend delete
    ///     failed — in that case local data is NOT cleared so the user
    ///     can retry.
    ///
    ///     If the backend is not configured and no UserId is stored, there is no
    ///     remote data to delete, so local data is cleared and the method returns true.
    ///     If the backend is not configured and a UserId is stored, remote data may
    ///     exist, so local data is kept and the method returns false.
    /// </summary>
    public async Task<bool> DeleteMyDataAsync()
    {
        // If backend is configured, attempt remote deletion first
        if (_backendService.IsConnectionConfigured)
        {
            bool backendDeleted = await _backendService.DeleteUserData();
            if (!backendDeleted)
                return false; // Don't clear local data — user can retry
        }
        else if (_preferenceService.Model.UserId > 0)
        {
            return false; // Remote data may exist — keep the UserId so the user can retry
        }

        // Clear local preferences
        CurrentModel.FirstName = string.Empty;
        CurrentModel.LastName = string.Empty;
        CurrentModel.Email = string.Empty;
        CurrentModel.UserId = 0;
        CurrentModel.ErrorCollectionConsent = false;
        CurrentModel.Newsletter = false;
        CurrentModel.UsageStatsConsent = false;
        CurrentModel.UsageId = string.Empty;
        CurrentModel.PreferencesInitialized = false;
        CurrentModel.RecordPreferencesStatus = false;
        CurrentModel.RecordVersionStatus = false;

        // Persist cleared state to disk
        PreferencesIo prfIo = new();
        await prfIo.WritePreferences(CurrentModel);
        _preferenceService.Model = CurrentModel;

        return true;
    }

    private void OnPropertyChanged(object sender, PropertyChangedEventArgs args)
    {
        _changed = true;
    }

    private void Preferences_ErrorsChanged(object sender, DataErrorsChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Errors)); // Update Errors on every Error change, so I can bind to it.
    }

    /// <summary>
    ///     Returns platform-specific text for the app store review button
    /// </summary>
    public string AppStoreReviewButtonText
    {
        get
        {
            if (OperatingSystem.IsMacOS())
            {
                return "Review StoryCAD on the Mac App Store";
            }
            else if (OperatingSystem.IsWindows())
            {
                return "Review StoryCAD on the Microsoft Store";
            }
            else
            {
                return "Review StoryCAD";
            }
        }
    }

    /// <summary>
    ///     Hides the review link where there is no store to review on (Linux).
    /// </summary>
    public Microsoft.UI.Xaml.Visibility AppStoreReviewVisibility =>
        RatingService.ReviewsSupported
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;

    /// <summary>
    ///     Shows the app store rating prompt (Windows Store on Windows, Mac App Store on macOS)
    /// </summary>
    public void ShowRatingPrompt(object sender, RoutedEventArgs e)
    {
        _ratingService.OpenRatingPrompt();
    }

    #endregion
}
