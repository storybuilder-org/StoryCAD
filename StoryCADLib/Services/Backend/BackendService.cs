using System.Net.Sockets;
using MySql.Data.MySqlClient;
using StoryCADLib.DAL;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services.Json;
using StoryCADLib.Services.Email;

namespace StoryCADLib.Services.Backend;

/// <summary>
///     BackendService is StoryCAD's interface to our backend server
///     hosted on ScaleGrid. It handles business logic for posting
///     user preferences, version tracking, and account deletion.
///
///     Database operations are delegated to IMySqlIo, which owns
///     connection management. BackendService never creates or opens
///     database connections directly — it calls IMySqlIo methods
///     with business parameters only.
///
///     Tables:
///       users        — user_id (auto), name, email (UNIQUE)
///       preferences  — elmah consent, newsletter consent, version
///       versions     — current/previous version per deployment
///
///     BackendService responsibilities:
///       - Doppler key retrieval and SSL certificate handling
///       - Business logic: when to post, what data to send
///       - Storing the returned UserId on PreferencesModel
///       - Exception handling and logging
///
///     IMySqlIo responsibilities:
///       - Connection lifecycle (open/close per operation)
///       - Stored procedure calls (spAddUser, spAddOrUpdatePreferences,
///         spAddOrUpdateVersion, spDeleteUser)
/// </summary>
public class BackendService
{
    private readonly AppState _appState;
    private readonly ILogService _logService;
    private readonly PreferenceService _preferenceService;
    private readonly IMySqlIo _sqlIo;

    /// <summary>The user_groups group that holds Collaborator beta testers (#1628).</summary>
    public const string BetaGroupName = "collab_beta";
    private string _sslCaPath = string.Empty;

    public BackendService(ILogService logService, AppState appState,
        PreferenceService preferenceService, IMySqlIo sqlIo)
    {
        _logService = logService;
        _appState = appState;
        _preferenceService = preferenceService;
        _sqlIo = sqlIo;
    }

    /// <summary>
    ///     Whether the backend connection has been configured.
    ///     Delegates to IMySqlIo.IsConnectionConfigured.
    /// </summary>
    public bool IsConnectionConfigured => _sqlIo.IsConnectionConfigured;

    /// <summary>
    ///     Unread admin-to-user messages fetched during StartupRecording.
    ///     Populated by FetchUnreadMessages; consumed by Shell after navigation
    ///     is configured. Empty list when fetch fails or no messages are pending.
    /// </summary>
    public IReadOnlyList<UserMessage> UnreadMessages { get; private set; } = Array.Empty<UserMessage>();

    /// <summary>
    ///     Completes when BeginStartupRecording's work has finished. Consumers of its side
    ///     effects — UnreadMessages, AppState.LoadedWithVersionChange — await this rather
    ///     than the window waiting on the network. Already complete until started.
    /// </summary>
    public Task StartupRecordingTask { get; private set; } = Task.CompletedTask;

    /// <summary>
    ///     Starts StartupRecording off the launch path, publishing it as
    ///     StartupRecordingTask. StartupRecording handles its own exceptions,
    ///     so the task does not fault.
    /// </summary>
    public void BeginStartupRecording()
    {
        StartupRecordingTask = StartupRecording();
    }

    /// <summary>
    ///     True when a MySqlException means "the backend is unreachable" rather than
    ///     "the backend rejected us": 1042 the server name did not resolve (the driver
    ///     wraps an ArgumentException, "The host name or IP address is invalid"),
    ///     2003 the connection was refused, 2013 it was dropped mid-flight.
    ///     Also true when the innermost exception is a SocketException or a
    ///     TimeoutException: the driver reports a broken or stalled connection as
    ///     error number 0 with one of those inside (#1669). Number 0 alone is not
    ///     enough, because a server-side fault such as a missing stored procedure
    ///     (#1372) is also number 0.
    ///
    ///     These are logged at Warn and retried on the next startup, never at Error.
    ///     Only Error reaches elmah.io, and an unreachable host recurs on every launch
    ///     of every affected client — so classifying it as Error turns one dead server
    ///     into a permanent stream of error reports.
    /// </summary>
    internal static bool IsBackendUnreachable(MySqlException ex) =>
        ex.Number is 1042 or 2003 or 2013
        || ex.GetBaseException() is SocketException or TimeoutException;

    /// <summary>
    ///     Do any necessary posting to the backend MySQL server on app
    ///     startup. This will include either preferences or versions
    ///     posting that weren't successful during the last run.
    ///     Also, if the app version has changed because of an update,
    ///     post the new version.
    /// </summary>
    public async Task StartupRecording()
    {
        // Exception handling: This method runs during app startup and posts telemetry/version data
        // to the backend MySQL database. Since this is an optional feature, the app must continue
        // functioning even if backend communication fails. PostPreferences and PostVersion have
        // their own exception handling; this catch block handles exceptions from PreferencesIo
        // and serves as a safety net for any unexpected errors.
        try
        {
            // If the previous attempt to communicate to the back-end server
            // or database failed, retry
            if (!_preferenceService.Model.RecordPreferencesStatus)
            {
                await PostPreferences(_preferenceService.Model);
            }

            // If the StoryCAD version has changed, post the version change
            // Skip this check if preferences haven't been initialized yet (fresh install)
            if (_preferenceService.Model.PreferencesInitialized &&
                !_appState.Version.Equals(_preferenceService.Model.Version))
            {
                // Process a version change (usually a new release)
                _logService.Log(LogLevel.Info,
                    "Version mismatch: " + _appState.Version + " != " + _preferenceService.Model.Version);
                _appState.LoadedWithVersionChange = true;
                var preferences = _preferenceService.Model;

                // Update Preferences
                preferences.Version = _appState.Version;
                PreferencesIo prefIO = new();
                await prefIO.WritePreferences(preferences);

                // Post deployment to backend server
                await PostVersion();
            }
            else if (_preferenceService.Model.PreferencesInitialized &&
                     !_preferenceService.Model.RecordVersionStatus)
            {
                await PostVersion();
            }

            // Beta testers who joined before #1628 are added here; a repeat add does nothing.
            if (_preferenceService.Model.StoreActivationPath == "allowlist")
            {
                await AddToBetaGroup();
            }
        }
        catch (TaskCanceledException ex)
        {
            _logService.Log(LogLevel.Warn, $"Backend operation timed out during startup: {ex.Message}");
            _logService.Log(LogLevel.Info, "Backend telemetry will retry on next startup");
        }
        catch (OperationCanceledException ex)
        {
            _logService.Log(LogLevel.Warn, $"Backend operation cancelled during startup: {ex.Message}");
        }
        catch (MySqlException ex) when (IsBackendUnreachable(ex))
        {
            _logService.Log(LogLevel.Warn, $"Backend server temporarily unavailable (Code {ex.Number}): {ex.Message}");
            _logService.Log(LogLevel.Info, "Backend telemetry will retry on next startup");
        }
        catch (MySqlException ex) when (ex.Number == 1045)
        {
            _logService.LogException(LogLevel.Error, ex, $"Backend authentication failed (Code {ex.Number}): Check credentials");
        }
        catch (MySqlException ex)
        {
            _logService.LogException(LogLevel.Error, ex, $"Backend MySQL error during startup (Code {ex.Number}): {ex.Message}");
        }
        catch (IOException ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Failed to write preferences file during startup recording");
        }
        catch (UnauthorizedAccessException ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Permission denied writing preferences file during startup recording");
        }
        catch (Exception ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Unexpected error in StartupRecording method");
        }

        await FetchUnreadMessages();
    }

    private async Task FetchUnreadMessages()
    {
        if (!IsConnectionConfigured)
        {
            return;
        }

        var userId = _preferenceService.Model.UserId;
        if (userId <= 0)
        {
            // First-launch user with no UserId yet — nothing to fetch.
            return;
        }

        try
        {
            UnreadMessages = await _sqlIo.GetUnreadMessages(userId);
            _logService.Log(LogLevel.Info, $"Fetched {UnreadMessages.Count} unread admin messages");
        }
        catch (Exception ex)
        {
            _logService.Log(LogLevel.Warn, $"Failed to fetch unread messages: {ex.Message}");
            UnreadMessages = Array.Empty<UserMessage>();
        }
    }

    /// <summary>
    ///     Marks an admin-to-user message as read for the current user.
    ///     Called by the Shell after the user acknowledges the popup.
    ///     Silent on failure — eventual consistency is acceptable per the
    ///     design (the message will simply re-appear on next launch).
    /// </summary>
    public async Task MarkMessageRead(int messageId)
    {
        if (!IsConnectionConfigured)
        {
            return;
        }

        var userId = _preferenceService.Model.UserId;
        if (userId <= 0)
        {
            return;
        }

        try
        {
            await _sqlIo.MarkMessageRead(userId, messageId);
        }
        catch (Exception ex)
        {
            _logService.Log(LogLevel.Warn, $"Failed to mark message {messageId} as read: {ex.Message}");
        }
    }

    /// <summary>
    ///     Adds this user to the collab_beta group, so the admin message tool can reach
    ///     Collaborator beta testers (#1628). Called after Join and at startup for beta testers.
    ///     Failures log Warn only: the next startup tries again.
    /// </summary>
    public async Task AddToBetaGroup()
    {
        if (!IsConnectionConfigured)
        {
            _logService.Log(LogLevel.Warn, "Skipping beta group - backend connection not configured");
            return;
        }

        var userId = _preferenceService.Model.UserId;
        if (userId <= 0)
        {
            _logService.Log(LogLevel.Warn, "Skipping beta group - no UserId stored");
            return;
        }

        try
        {
            await _sqlIo.AddUserToGroup(userId, BetaGroupName);
            _logService.Log(LogLevel.Info, "Added user to the beta group");
        }
        catch (Exception ex)
        {
            _logService.Log(LogLevel.Warn, $"Failed to add user to the beta group: {ex.Message}");
        }
    }

    public async Task PostPreferences(PreferencesModel preferences)
    {
        if (!IsConnectionConfigured)
        {
            _logService.Log(LogLevel.Warn, "Skipping PostPreferences - backend connection not configured");
            return;
        }

        var emailFormatIsValid = IsEmailValidForBackend(preferences.Email, "PostPreferences");
        if (!emailFormatIsValid && preferences.UserId <= 0)
        {
            _logService.Log(LogLevel.Warn,
                "Skipping remote preference update - malformed email and no stored user ID is available");
            return;
        }

        _logService.Log(LogLevel.Info, "Posting user preferences to back-end database");

        try
        {
            var name = preferences.FirstName + " " + preferences.LastName;
            int id;
            if (emailFormatIsValid)
            {
                id = await _sqlIo.AddOrUpdateUser(name, preferences.Email);
                preferences.UserId = id;
                _logService.Log(LogLevel.Info, "User registered, userId: " + id);
            }
            else
            {
                // Keep independent preference updates working for existing users. Do not rewrite
                // their stored email until they enter a syntactically valid replacement.
                id = preferences.UserId;
            }

            var elmah = preferences.ErrorCollectionConsent;
            var newsletter = preferences.Newsletter;
            var version = preferences.Version;
            // Workaround for an issue with the PreferencesModel Version property.
            // It has a built-in title. We need to remove the title before logging.
            if (version.StartsWith("Version: "))
            {
                version = version.Substring(9);
            }

            var usageStats = preferences.UsageStatsConsent;
            await _sqlIo.AddOrUpdatePreferences(id, elmah, newsletter, version, usageStats);
            _preferenceService.Model.RecordPreferencesStatus = true;
            PreferencesIo loader = new();
            await loader.WritePreferences(_preferenceService.Model);
            _logService.Log(LogLevel.Info, "Preferences posted: elmah=" + elmah + " newsletter=" + newsletter + " usageStats=" + usageStats);
        }
        catch (TaskCanceledException ex)
        {
            _logService.Log(LogLevel.Warn, $"MySQL handshake timed out during preferences posting: {ex.Message}");
        }
        catch (OperationCanceledException ex)
        {
            _logService.Log(LogLevel.Warn, $"Operation cancelled during preferences posting: {ex.Message}");
        }
        catch (MySqlException ex) when (IsBackendUnreachable(ex))
        {
            _logService.Log(LogLevel.Warn, $"Transient MySQL error during preferences posting (Code {ex.Number}): {ex.Message}");
        }
        catch (MySqlException ex) when (ex.Number == 1045)
        {
            _logService.LogException(LogLevel.Error, ex, $"MySQL authentication failed (Code {ex.Number}): {ex.Message}");
        }
        catch (MySqlException ex)
        {
            _logService.LogException(LogLevel.Error, ex, $"MySQL error during preferences posting (Code {ex.Number}): {ex.Message}");
        }
        catch (IOException ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Failed to write preferences file during preferences posting");
        }
        catch (UnauthorizedAccessException ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Permission denied writing preferences file during preferences posting");
        }
        catch (TimeoutException ex)
        {
            _logService.Log(LogLevel.Warn, $"Timeout during preferences posting: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logService.LogException(LogLevel.Error, ex, $"Unexpected error during preferences posting: {ex.Message}");
        }
    }

    public async Task PostVersion()
    {
        if (!IsConnectionConfigured)
        {
            _logService.Log(LogLevel.Warn, "Skipping PostVersion - backend connection not configured");
            return;
        }

        var preferences = _preferenceService.Model;
        var emailFormatIsValid = IsEmailValidForBackend(preferences.Email, "PostVersion");
        if (!emailFormatIsValid && preferences.UserId <= 0)
        {
            _logService.Log(LogLevel.Warn,
                "Skipping version update - malformed email and no stored user ID is available");
            return;
        }

        _logService.Log(LogLevel.Info, "Posting version data to back-end database");

        try
        {
            var name = preferences.FirstName + " " + preferences.LastName;
            int id;
            if (emailFormatIsValid)
            {
                id = await _sqlIo.AddOrUpdateUser(name, preferences.Email);
                preferences.UserId = id;
                _logService.Log(LogLevel.Info, "User registered, userId: " + id);
            }
            else
            {
                // A legacy address does not prevent version tracking against the known user ID.
                id = preferences.UserId;
            }

            // Tag both versions with the platform so the versions table can be
            // broken down per OS (#1428). The previous run was on this same
            // install, so it carries the same platform code.
            var current = _appState.VersionWithPlatform;
            var previous = _appState.WithPlatform(preferences.Version);
            await _sqlIo.AddVersion(id, current, previous);
            _preferenceService.Model.RecordVersionStatus = true;
            PreferencesIo loader = new();
            await loader.WritePreferences(_preferenceService.Model);
            _logService.Log(LogLevel.Info, "Version posted: Current=" + current + " Previous=" + previous);
        }
        catch (TaskCanceledException ex)
        {
            _logService.Log(LogLevel.Warn, $"MySQL handshake timed out during version posting: {ex.Message}");
        }
        catch (OperationCanceledException ex)
        {
            _logService.Log(LogLevel.Warn, $"Operation cancelled during version posting: {ex.Message}");
        }
        catch (MySqlException ex) when (IsBackendUnreachable(ex))
        {
            _logService.Log(LogLevel.Warn, $"Transient MySQL error during version posting (Code {ex.Number}): {ex.Message}");
        }
        catch (MySqlException ex) when (ex.Number == 1045)
        {
            _logService.LogException(LogLevel.Error, ex, $"MySQL authentication failed (Code {ex.Number}): {ex.Message}");
        }
        catch (MySqlException ex)
        {
            _logService.LogException(LogLevel.Error, ex, $"MySQL error during version posting (Code {ex.Number}): {ex.Message}");
        }
        catch (IOException ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Failed to write preferences file during version posting");
        }
        catch (UnauthorizedAccessException ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Permission denied writing preferences file during version posting");
        }
        catch (TimeoutException ex)
        {
            _logService.Log(LogLevel.Warn, $"Timeout during version posting: {ex.Message}");
        }
        catch (Exception ex)
        {
            _logService.LogException(LogLevel.Error, ex, $"Unexpected error during version posting: {ex.Message}");
        }
    }

    /// <summary>
    /// The MySQL user upsert used by both preference and version posting includes the email field.
    /// Keep this boundary guarded as well as the UI so startup retries or other callers cannot
    /// write a malformed legacy preference into the users table.
    /// </summary>
    private bool IsEmailValidForBackend(string email, string operation)
    {
        if (new EmailAddressValidator().Validate(email).IsValid)
            return true;

        // Do not include the address or a typo suggestion in logs; email addresses are personal data.
        _logService.Log(LogLevel.Warn, $"Skipping user upsert in {operation} - email address failed format validation");
        return false;
    }

    /// <summary>
    ///     Deletes all backend data for the current user.
    ///     Uses the stored UserId from PreferencesModel.
    ///     Returns true only if the stored procedure confirmed deletion.
    ///     Local data cleanup is the caller's responsibility and should
    ///     only happen if this method returns true (or if the backend
    ///     is not configured and no UserId is stored).
    /// </summary>
    public async Task<bool> DeleteUserData()
    {
        if (!IsConnectionConfigured)
        {
            _logService.Log(LogLevel.Warn, "Skipping DeleteUserData - backend connection not configured");
            return false;
        }

        var userId = _preferenceService.Model.UserId;
        if (userId <= 0)
        {
            _logService.Log(LogLevel.Warn, "Skipping DeleteUserData - no UserId stored");
            return false;
        }

        _logService.Log(LogLevel.Info, "Deleting user data from backend database for userId: " + userId);

        try
        {
            var deleted = await _sqlIo.DeleteUser(userId);
            if (deleted)
            {
                _logService.Log(LogLevel.Info, "User data deleted successfully");
                return true;
            }

            _logService.Log(LogLevel.Warn, "DeleteUser returned false - user may not exist in database");
            return false;
        }
        catch (Exception ex)
        {
            _logService.LogException(LogLevel.Error, ex, "Failed to delete user data");
            return false;
        }
    }

    /// <summary>
    ///     Configures the backend connection directly from a connection string.
    ///     Used for local test database (no Doppler, no SSL cert needed).
    ///     Set STORYCAD_TEST_CONNECTION environment variable to use this path.
    /// </summary>
    public void SetConnectionString(string connectionString)
    {
        _sqlIo.SetConnectionString(connectionString);
        _logService.Log(LogLevel.Info, "Backend connection configured from direct connection string");
    }

    /// <summary>
    ///     Configures the backend connection from Doppler secrets.
    ///     Writes the SSL CA certificate to a temp file and builds
    ///     the connection string, then passes it to IMySqlIo.
    /// </summary>
    public async Task SetConnectionString(Doppler keys)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(keys?.CONNECTION))
            {
                _logService.Log(LogLevel.Warn, "Backend not configured - no Doppler CONNECTION value");
                return;
            }

            _logService.Log(LogLevel.Info, "SetConnectionString");
            var tempFolder = await StorageFolder.GetFolderFromPathAsync(Path.GetTempPath());
            var tempFile =
                await tempFolder.CreateFileAsync("StoryCAD.pem", CreationCollisionOption.ReplaceExisting);
            var caFile = keys.CAFILE;
            await File.WriteAllTextAsync(tempFile.Path, caFile); // System.IO: see PreferencesIo (#1422)
            _sslCaPath = tempFile.Path;
            var sslCa = $"SslCa={_sslCaPath};";

            // Build connection string and pass to DAL
            var connectionString = keys.CONNECTION + sslCa;

            // MySql.Data defaults to 15s per connect and opens one per operation, stalling
            // both startup and the EndSession flush on shutdown. The secret wins if it sets one.
            if (!connectionString.Contains("connect timeout", StringComparison.OrdinalIgnoreCase)
                && !connectionString.Contains("connectiontimeout", StringComparison.OrdinalIgnoreCase)
                && !connectionString.Contains("connection timeout", StringComparison.OrdinalIgnoreCase))
            {
                connectionString += "Connection Timeout=5;";
            }

            _sqlIo.SetConnectionString(connectionString);

            _logService.Log(LogLevel.Info, "Backend connection configured successfully");
        }
        catch (Exception ex)
        {
            _logService.LogException(LogLevel.Error, ex, $"Failed to configure backend connection: {ex.Message}");
        }
    }

    /// <summary>
    ///     Cleans up the temporary SSL certificate file created by SetConnectionString.
    /// </summary>
    public async Task DeleteWorkFile()
    {
        if (string.IsNullOrEmpty(_sslCaPath))
            return;

        try
        {
            _logService.Log(LogLevel.Info, "DeleteWorkFile");
            var file = await StorageFile.GetFileFromPathAsync(_sslCaPath);
            await file.DeleteAsync();
        }
        catch (Exception ex)
        {
            _logService.LogException(LogLevel.Error, ex, ex.Message);
        }
    }
}
