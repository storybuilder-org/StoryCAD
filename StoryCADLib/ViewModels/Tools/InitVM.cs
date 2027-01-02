using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StoryCADLib.DAL;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.Services.Email;

namespace StoryCADLib.ViewModels.Tools;

/// <summary>
///     This is the PreferencesInitialization ViewModel, this data
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class InitVM : ObservableRecipient
{
    private readonly BackendService _backendService;
    private readonly PreferenceService preference;
    private readonly EmailValidationService _emailValidationService;
    private string _pendingValidationEmail;
    private string _pendingValidationConfirmation;
    private EmailValidationResult _pendingValidationResult;
    private string _validatedEmailForContinue;
    private string _validatedConfirmationForContinue;
    private string _confirmEmail = string.Empty;
    private string _emailValidationMessage = string.Empty;
    private bool _isEmailValidationRunning;
    private bool _isSaving;

    private string _backupDir;

    private string _errorMessage;

    private string _ProjectDir;

    public PreferencesModel Preferences = new();

    /// <summary>
    ///     This is the constructor for InitVM.
    ///     It sets the paths for Path and Backup Path to
    ///     \UserFolder\Documents\StoryCAD\ and then Projects or backups respectively.
    ///     For example this would give the following path for me
    ///     C:\Users\Jake\Documents\StoryCAD\Projects
    /// </summary>
    public InitVM(PreferenceService preferenceService, BackendService backendService)
        : this(preferenceService, backendService, new EmailValidationService())
    {
    }

    public InitVM(PreferenceService preferenceService, BackendService backendService,
        EmailValidationService emailValidationService)
    {
        preference = preferenceService;
        _backendService = backendService;
        _emailValidationService = emailValidationService;

        if (OperatingSystem.IsMacOS())
        {
            // On macOS, paths must be selected via the folder picker
            // to grant the sandboxed app permission to write there.
            ProjectDir = string.Empty;
            BackupDir = string.Empty;
        }
        else
        {
            ProjectDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "StoryCAD",
                "Projects");
            BackupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "StoryCAD",
                "Backups");
        }

        PropertyChanged += OnPropertyChanged;
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    /// <summary>Email entry surfaced separately from the persisted PreferencesModel.</summary>
    public string Email
    {
        get => Preferences.Email;
        set
        {
            if (IsEmailValidationRunning || _isSaving)
                return;

            if (string.Equals(Preferences.Email, value, StringComparison.Ordinal))
                return;

            Preferences.Email = value;
            ClearEmailValidationState();
            EmailValidationMessage = string.Empty;
            ErrorMessage = string.Empty;
            OnPropertyChanged();
        }
    }

    /// <summary>Transient second entry; it is never copied to PreferencesModel or saved.</summary>
    public string ConfirmEmail
    {
        get => _confirmEmail;
        set
        {
            if (IsEmailValidationRunning || _isSaving)
                return;

            if (SetProperty(ref _confirmEmail, value))
            {
                ClearEmailValidationState();
                EmailValidationMessage = string.Empty;
                ErrorMessage = string.Empty;
            }
        }
    }

    public string EmailValidationMessage
    {
        get => _emailValidationMessage;
        private set => SetProperty(ref _emailValidationMessage, value);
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

    public bool AreEmailFieldsEnabled => !IsEmailValidationRunning && !_isSaving;

    /// <summary>
    /// Validates the email fields and checks the domain's DNS mail route. Warnings are shown and
    /// require a second explicit Continue click. DNS failures never block offline setup.
    /// </summary>
    public async Task<bool> ValidateEmailForContinueAsync(CancellationToken cancellationToken = default)
    {
        if (IsEmailValidationRunning || _isSaving)
            return false;

        IsEmailValidationRunning = true;
        var emailSnapshot = Email;
        var confirmationSnapshot = ConfirmEmail;
        try
        {
            var result = IsSamePendingValidation(emailSnapshot, confirmationSnapshot)
                ? _pendingValidationResult! with { IsValid = true, RequiresAcknowledgement = false }
                : await _emailValidationService.ValidateAsync(emailSnapshot, confirmationSnapshot, cancellationToken);

            if (!string.Equals(emailSnapshot, Email, StringComparison.Ordinal)
                || !string.Equals(confirmationSnapshot, ConfirmEmail, StringComparison.Ordinal))
            {
                ClearEmailValidationState();
                EmailValidationMessage = "The email address changed while it was being checked. Please continue again.";
                ErrorMessage = EmailValidationMessage;
                return false;
            }

            EmailValidationMessage = result.Message;
            if (result.RequiresAcknowledgement)
            {
                _pendingValidationEmail = emailSnapshot;
                _pendingValidationConfirmation = confirmationSnapshot;
                _pendingValidationResult = result;
                EmailValidationMessage += " Click Continue again to keep the address as entered.";
                ErrorMessage = EmailValidationMessage;
                return false;
            }

            ClearPendingEmailValidation();
            if (!result.IsValid)
            {
                ErrorMessage = EmailValidationMessage;
                return false;
            }

            _validatedEmailForContinue = emailSnapshot;
            _validatedConfirmationForContinue = confirmationSnapshot;
            OnPropertyChanged(nameof(AreEmailFieldsEnabled));
            ErrorMessage = EmailValidationMessage;
            return true;
        }
        finally
        {
            IsEmailValidationRunning = false;
        }
    }

    public string ProjectDir
    {
        get => _ProjectDir;
        set => SetProperty(ref _ProjectDir, value);
    }

    public string BackupDir
    {
        get => _backupDir;
        set => SetProperty(ref _backupDir, value);
    }

    private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
    }

    /// <summary>
    ///     This saves and checks the input of the user.
    ///     It creates a new preferences model and stores the
    ///     inputs of the user such as path, name, email ect.
    ///     This will then be saved and the backup path and project
    ///     path folders will be created.
    /// </summary>
    public async Task Save()
    {
        if (_isSaving)
            return;

        if (_validatedEmailForContinue is null
            || !string.Equals(Email, _validatedEmailForContinue, StringComparison.Ordinal)
            || !string.Equals(ConfirmEmail, _validatedConfirmationForContinue, StringComparison.Ordinal))
            throw new InvalidOperationException("Validate and confirm the email address before saving setup preferences.");

        _isSaving = true;
        OnPropertyChanged(nameof(AreEmailFieldsEnabled));
        try
        {
            //Create paths
            Directory.CreateDirectory(ProjectDir);
            Directory.CreateDirectory(BackupDir);

            //Save paths
            Preferences.ProjectDirectory = ProjectDir;
            Preferences.BackupDirectory = BackupDir;

            // Preserve any security bookmarks saved during folder picker usage
            Preferences.SecurityBookmarks = preference.Model.SecurityBookmarks;

            // Startup provisioned this GUID before the setup page; losing it makes activation send an
            // empty userGuid, which the Worker rejects with 400 (issue #1596).
            Preferences.StoreUserGuid = preference.Model.StoreUserGuid;

            //Make sure prefs init page isn't shown again
            Preferences.PreferencesInitialized = true;

            //Updates the file, then rereads into memory.
            PreferencesIo _prfIo = new();
            await _prfIo.WritePreferences(Preferences);
            await _prfIo.ReadPreferences();
            await _backendService.PostPreferences(preference.Model);
            await _backendService.PostVersion();
        }
        finally
        {
            _isSaving = false;
            OnPropertyChanged(nameof(AreEmailFieldsEnabled));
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
        _validatedEmailForContinue = null;
        _validatedConfirmationForContinue = null;
        OnPropertyChanged(nameof(AreEmailFieldsEnabled));
    }
}
