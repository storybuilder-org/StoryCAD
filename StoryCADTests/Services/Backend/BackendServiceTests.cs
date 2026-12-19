using CommunityToolkit.Mvvm.DependencyInjection;
using System.Net.Sockets;
using MySql.Data.MySqlClient;
using StoryCADLib.DAL;
using StoryCADLib.Models;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.Services.Json;
using StoryCADLib.Services.Logging;

#nullable disable

namespace StoryCADTests.Services.Backend;

[TestClass]
public class BackendTests
{
    #region PostVersion / PostPreferences Skip Tests

    /// <summary>
    ///     Verifies that PostVersion skips gracefully
    ///     when the backend connection is not configured.
    /// </summary>
    [TestMethod]
    public async Task PostVersion_WhenConnectionNotConfigured_SkipsGracefully()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo(); // IsConnectionConfigured defaults to false
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.PostVersion();

        // Assert — should skip without error
        Assert.IsFalse(preferenceService.Model.RecordVersionStatus);
        Assert.IsTrue(testLogger.HasWarning("Skipping PostVersion"));
    }

    /// <summary>
    ///     Verifies that PostPreferences skips gracefully
    ///     when the backend connection is not configured.
    /// </summary>
    [TestMethod]
    public async Task PostPreferences_WhenConnectionNotConfigured_SkipsGracefully()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";

        // Act
        await backendService.PostPreferences(preferenceService.Model);

        // Assert — should skip without error
        Assert.IsTrue(testLogger.HasWarning("Skipping PostPreferences"));
    }

    /// <summary>
    ///     Verifies that PostPreferences forwards UsageStatsConsent to
    ///     IMySqlIo.AddOrUpdatePreferences as the usageStats argument.
    ///     Regression guard for the claim that usage_consent stays 0 after Save.
    /// </summary>
    [TestMethod]
    public async Task PostPreferences_WhenUsageStatsConsentTrue_PassesTrueToSqlIo()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";
        preferenceService.Model.UsageStatsConsent = true;

        await backendService.PostPreferences(preferenceService.Model);

        Assert.AreEqual(1, testSqlIo.AddOrUpdatePreferencesCalls.Count);
        Assert.IsTrue(testSqlIo.AddOrUpdatePreferencesCalls[0].usageStats,
            "PostPreferences should forward UsageStatsConsent=true as usageStats=true");
    }

    /// <summary>
    ///     Mirror of the true case — verifies false is not coerced to true.
    /// </summary>
    [TestMethod]
    public async Task PostPreferences_WhenUsageStatsConsentFalse_PassesFalseToSqlIo()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";
        preferenceService.Model.UsageStatsConsent = false;

        await backendService.PostPreferences(preferenceService.Model);

        Assert.AreEqual(1, testSqlIo.AddOrUpdatePreferencesCalls.Count);
        Assert.IsFalse(testSqlIo.AddOrUpdatePreferencesCalls[0].usageStats,
            "PostPreferences should forward UsageStatsConsent=false as usageStats=false");
    }

    [TestMethod]
    public async Task PostPreferences_InvalidEmail_SkipsUserUpsertButUpdatesExistingUsersPreferences()
    {
        var testLogger = new TestLogService();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, testSqlIo);
        preferenceService.Model.Email = "test123";
        preferenceService.Model.UserId = 42;

        await backendService.PostPreferences(preferenceService.Model);

        Assert.AreEqual(0, testSqlIo.AddOrUpdateUserCalls.Count);
        Assert.AreEqual(1, testSqlIo.AddOrUpdatePreferencesCalls.Count);
        Assert.AreEqual(42, testSqlIo.AddOrUpdatePreferencesCalls[0].id);
        Assert.IsTrue(testLogger.HasWarning("Skipping user upsert in PostPreferences - email address failed format validation"));
    }

    [TestMethod]
    public async Task PostVersion_InvalidEmail_SkipsUserUpsertButStillWritesVersionRecord()
    {
        var testLogger = new TestLogService();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, testSqlIo);
        preferenceService.Model.Email = "test123";
        preferenceService.Model.UserId = 43;

        await backendService.PostVersion();

        Assert.AreEqual(0, testSqlIo.AddOrUpdateUserCalls.Count);
        Assert.AreEqual(1, testSqlIo.AddVersionCalls.Count);
        Assert.AreEqual(43, testSqlIo.AddVersionCalls[0].id);
        Assert.IsTrue(testLogger.HasWarning("Skipping user upsert in PostVersion - email address failed format validation"));
    }

    [TestMethod]
    public async Task PostPreferences_TypoDictionaryDomain_IsStillAcceptedByFormatGuard()
    {
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backendService = new BackendService(new TestLogService(), Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, testSqlIo);
        preferenceService.Model.Email = "writer@gmai.com";

        await backendService.PostPreferences(preferenceService.Model);

        Assert.AreEqual(1, testSqlIo.AddOrUpdateUserCalls.Count);
        Assert.AreEqual("writer@gmai.com", testSqlIo.AddOrUpdateUserCalls[0].email);
    }

    #endregion

    #region PostVersion Platform Suffix Tests (Issue #1428)

    /// <summary>
    ///     Verifies PostVersion writes the platform-suffixed version to the
    ///     versions table, so the backend can break usage down per OS (#1428).
    /// </summary>
    [TestMethod]
    public async Task PostVersion_PassesPlatformSuffixedCurrentVersionToSqlIo()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";

        await backendService.PostVersion();

        Assert.AreEqual(1, testSqlIo.AddVersionCalls.Count);
        Assert.AreEqual(appState.VersionWithPlatform, testSqlIo.AddVersionCalls[0].current,
            "PostVersion should send the platform-suffixed version as current_ver");
    }

    /// <summary>
    ///     The previous version is suffixed with the same platform code, since a
    ///     prior run on the same install was necessarily the same OS.
    /// </summary>
    [TestMethod]
    public async Task PostVersion_WhenPreviousVersionStored_SuffixesPreviousVersion()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";
        preferenceService.Model.Version = "4.1.0.0";

        await backendService.PostVersion();

        Assert.AreEqual(1, testSqlIo.AddVersionCalls.Count);
        Assert.AreEqual($"4.1.0.0-{appState.Platform}", testSqlIo.AddVersionCalls[0].previous,
            "PostVersion should send the platform-suffixed previous version as previous_ver");
    }

    /// <summary>
    ///     A first-run install has no stored version; previous_ver must stay empty
    ///     rather than becoming a bare "-Win".
    /// </summary>
    [TestMethod]
    public async Task PostVersion_WhenNoPreviousVersion_LeavesPreviousEmpty()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";
        preferenceService.Model.Version = "";

        await backendService.PostVersion();

        Assert.AreEqual(1, testSqlIo.AddVersionCalls.Count);
        Assert.AreEqual(string.Empty, testSqlIo.AddVersionCalls[0].previous,
            "An absent previous version should stay empty, not gain a bare suffix");
    }

    #endregion

    #region DeleteUserData Tests

    [TestMethod]
    public async Task DeleteUserData_WhenConnectionNotConfigured_ReturnsFalse()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo(); // not configured
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        // Act
        var result = await backendService.DeleteUserData();

        // Assert
        Assert.IsFalse(result);
        Assert.IsTrue(testLogger.HasWarning("Skipping DeleteUserData"));
    }

    [TestMethod]
    public async Task DeleteUserData_WhenNoUserId_ReturnsFalse()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.UserId = 0; // no stored user ID

        // Act
        var result = await backendService.DeleteUserData();

        // Assert
        Assert.IsFalse(result);
        Assert.IsTrue(testLogger.HasWarning("no UserId stored"));
    }

    [TestMethod]
    public async Task DeleteUserData_WhenConfigured_CallsDeleteAndReturnsTrue()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.UserId = 42;

        // Act
        var result = await backendService.DeleteUserData();

        // Assert
        Assert.IsTrue(result);
        Assert.AreEqual(1, testSqlIo.DeleteUserCalls.Count);
        Assert.AreEqual(42, testSqlIo.DeleteUserCalls[0]);
    }

    [TestMethod]
    public async Task DeleteUserData_WhenDatabaseThrows_ReturnsFalse()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.ExceptionToThrow = new Exception("Connection lost");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.UserId = 42;

        // Act
        var result = await backendService.DeleteUserData();

        // Assert
        Assert.IsFalse(result);
        Assert.IsTrue(testLogger.HasError("Failed to delete user data"));
    }

    #endregion

    #region Backend Unreachable Classification Tests (MySQL 1042)

    /// <summary>
    ///     MySQL 1042 ("Unable to connect to any of the specified MySQL hosts") is raised
    ///     when the server name fails to resolve - the inner exception is
    ///     ArgumentException("The host name or IP address is invalid"). That is the same
    ///     "backend unreachable" condition as 2003/2013, so it must be logged as a Warning
    ///     and retried on the next startup, never reported to elmah.io as an Error.
    ///
    ///     Regression guard: before this fix 1042 fell through to the generic
    ///     catch (MySqlException) handler, which calls LogException(LogLevel.Error, ...)
    ///     and therefore produced elmah Error events on every launch for any client
    ///     pointed at a retired database host.
    /// </summary>
    [TestMethod]
    public async Task PostPreferences_WithMySqlBadHost_LogsAsWarningNotError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.ExceptionToThrow = CreateMySqlException(1042,
            "Unable to connect to any of the specified MySQL hosts");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);
        preferenceService.Model.Email = "storycad-tests@example.org";

        // Act
        await backendService.PostPreferences(preferenceService.Model);

        // Assert
        Assert.IsTrue(testLogger.HasWarning("Transient MySQL error during preferences posting"),
            "1042 should be classified as an unreachable-backend condition, like 2003/2013");
        Assert.IsTrue(testLogger.HasWarning("Code 1042"),
            "Should log error code 1042");
        Assert.AreEqual(0, testLogger.ErrorCount,
            "1042 must not be logged at Error - Error is what reaches elmah.io");
    }

    /// <summary>
    ///     PostVersion mirror of PostPreferences_WithMySqlBadHost_LogsAsWarningNotError.
    ///     Both posts run back-to-back on startup, so an unresolvable host produced two
    ///     Error paths per launch before this fix.
    /// </summary>
    [TestMethod]
    public async Task PostVersion_WithMySqlBadHost_LogsAsWarningNotError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.ExceptionToThrow = CreateMySqlException(1042,
            "Unable to connect to any of the specified MySQL hosts");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);
        preferenceService.Model.Email = "storycad-tests@example.org";

        // Act
        await backendService.PostVersion();

        // Assert
        Assert.IsTrue(testLogger.HasWarning("Transient MySQL error during version posting"),
            "1042 should be classified as an unreachable-backend condition, like 2003/2013");
        Assert.IsTrue(testLogger.HasWarning("Code 1042"),
            "Should log error code 1042");
        Assert.AreEqual(0, testLogger.ErrorCount,
            "1042 must not be logged at Error - Error is what reaches elmah.io");
    }

    #endregion

    #region Network Problems Wrapped in Error Number 0 (#1669)

    // Each exception below is built from an elmah.io report: the outer message and
    // the innermost exception type that the report gives. A network problem must
    // log at Warn, because Error is what reaches elmah.io.

    private static (TestLogService log, BackendService backend, PreferenceService prefs) NetworkBackend(Exception toThrow)
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        preferenceService.Model.Email = "storycad-tests@example.org";
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.ExceptionToThrow = toThrow;
        return (testLogger, new BackendService(testLogger, appState, preferenceService, testSqlIo), preferenceService);
    }

    /// <summary>#1669: error number 0 around a SocketException, during PostPreferences.</summary>
    [TestMethod]
    public async Task PostPreferences_MySqlError0WithSocketException_LogsAsWarningNotError()
    {
        // Arrange
        var (log, backend, prefs) = NetworkBackend(CreateMySqlException(0,
            "Fatal error encountered during command execution.", new SocketException()));
        prefs.Model.RecordPreferencesStatus = false;

        // Act
        await backend.PostPreferences(prefs.Model);

        // Assert
        Assert.AreEqual(0, log.ErrorCount, "A network problem must not be logged at Error");
        Assert.AreEqual(1, log.WarningCount, "A network problem must be logged once at Warn");
        Assert.IsFalse(prefs.Model.RecordPreferencesStatus,
            "The send must stay owed so that the next startup tries again");
    }

    /// <summary>#1670: error number 0 around a SocketException, during PostVersion.</summary>
    [TestMethod]
    public async Task PostVersion_MySqlError0WithSocketException_LogsAsWarningNotError()
    {
        // Arrange
        var (log, backend, _) = NetworkBackend(CreateMySqlException(0,
            "Fatal error encountered during command execution.", new SocketException()));

        // Act
        await backend.PostVersion();

        // Assert
        Assert.AreEqual(0, log.ErrorCount, "A network problem must not be logged at Error");
        Assert.AreEqual(1, log.WarningCount, "A network problem must be logged once at Warn");
    }

    /// <summary>#1671: the stream read failed, with a SocketException inside, during PostVersion.</summary>
    [TestMethod]
    public async Task PostVersion_StreamReadFailure_LogsAsWarningNotError()
    {
        // Arrange
        var (log, backend, _) = NetworkBackend(CreateMySqlException(0,
            "Reading from the stream has failed.", new SocketException()));

        // Act
        await backend.PostVersion();

        // Assert
        Assert.AreEqual(0, log.ErrorCount, "A network problem must not be logged at Error");
        Assert.AreEqual(1, log.WarningCount, "A network problem must be logged once at Warn");
    }

    /// <summary>#1690: error number 0 around a TimeoutException, during PostPreferences.</summary>
    [TestMethod]
    public async Task PostPreferences_MySqlTimeoutExpired_LogsAsWarningNotError()
    {
        // Arrange
        var (log, backend, prefs) = NetworkBackend(CreateMySqlException(0,
            "Timeout expired.  The timeout period elapsed prior to completion of the operation or the server is not responding.",
            new TimeoutException()));
        prefs.Model.RecordPreferencesStatus = false;

        // Act
        await backend.PostPreferences(prefs.Model);

        // Assert
        Assert.AreEqual(0, log.ErrorCount, "A network problem must not be logged at Error");
        Assert.AreEqual(1, log.WarningCount, "A network problem must be logged once at Warn");
        Assert.IsFalse(prefs.Model.RecordPreferencesStatus,
            "The send must stay owed so that the next startup tries again");
    }

    /// <summary>#1691: a TimeoutException with no MySqlException around it, during PostVersion.</summary>
    [TestMethod]
    public async Task PostVersion_TimeoutException_LogsAsWarningNotError()
    {
        // Arrange
        var (log, backend, _) = NetworkBackend(new TimeoutException("Timeout in IO operation"));

        // Act
        await backend.PostVersion();

        // Assert
        Assert.AreEqual(0, log.ErrorCount, "A network problem must not be logged at Error");
        Assert.AreEqual(1, log.WarningCount, "A network problem must be logged once at Warn");
    }

    /// <summary>A rejected password is a server error and stays at Error.</summary>
    [TestMethod]
    public async Task PostPreferences_MySqlAuthFailure_LogsAsError()
    {
        // Arrange
        var (log, backend, prefs) = NetworkBackend(CreateMySqlException(1045, "Access denied for user"));

        // Act
        await backend.PostPreferences(prefs.Model);

        // Assert
        Assert.AreEqual(1, log.ErrorCount, "A server error must still be logged at Error");
    }

    /// <summary>#1372: error number 0 with nothing inside is a server error and stays at Error.</summary>
    [TestMethod]
    public async Task PostVersion_MySqlError0WithNoInnerException_LogsAsError()
    {
        // Arrange
        var (log, backend, _) = NetworkBackend(CreateMySqlException(0,
            "Procedure or function cannot be found in database"));

        // Act
        await backend.PostVersion();

        // Assert
        Assert.AreEqual(1, log.ErrorCount, "A server error must still be logged at Error");
    }

    #endregion

    #region StartupRecording Exception Handling Tests

    /// <summary>
    /// These tests verify that StartupRecording handles different exception types appropriately
    /// with correct log levels (Warning for transient, Error for permanent failures)
    /// </summary>
    [TestMethod]
    public async Task StartupRecording_WithTaskCanceledException_LogsAsWarning()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        backendService.SetPostVersionException(new TaskCanceledException("Connection timeout"));
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasWarning("Backend operation timed out during startup"),
            "Should log TaskCanceledException as Warning");
        var hasInfoRetry = testLogger.LogCalls.Any(x =>
            x.level == LogLevel.Info && x.message.Contains("Backend telemetry will retry on next startup"));
        Assert.IsTrue(hasInfoRetry, "Should log retry message at Info level");
    }

    [TestMethod]
    public async Task StartupRecording_WithOperationCanceledException_LogsAsWarning()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        backendService.SetPostVersionException(new OperationCanceledException("Operation was cancelled"));
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasWarning("Backend operation cancelled during startup"),
            "Should log OperationCanceledException as Warning");
    }

    [TestMethod]
    public async Task StartupRecording_WithMySqlAuthFailure_LogsAsError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        var authException = CreateMySqlException(1045, "Access denied for user");
        backendService.SetPostVersionException(authException);
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasError("Backend authentication failed"),
            "Should log MySQL auth failure as Error");
        Assert.IsTrue(testLogger.HasError("Code 1045"),
            "Should log error code 1045");
    }

    /// <summary>
    ///     #1669: StartupRecording uses the same unreachable check as the two sends,
    ///     so a network problem wrapped in error number 0 logs at Warn.
    /// </summary>
    [TestMethod]
    public async Task StartupRecording_WithMySqlError0AndSocketException_LogsAsWarning()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        backendService.SetPostVersionException(CreateMySqlException(0,
            "Fatal error encountered during command execution.", new SocketException()));
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.AreEqual(0, testLogger.ErrorCount, "A network problem must not be logged at Error");
    }

    [TestMethod]
    public async Task StartupRecording_WithMySqlTimeout_LogsAsWarning()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        var timeoutException = CreateMySqlException(2013, "Lost connection to MySQL server");
        backendService.SetPostVersionException(timeoutException);
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasWarning("Backend server temporarily unavailable"),
            "Should log MySQL timeout as Warning");
        Assert.IsTrue(testLogger.HasWarning("Code 2013"),
            "Should log error code 2013");
        var hasInfoRetry = testLogger.LogCalls.Any(x =>
            x.level == LogLevel.Info && x.message.Contains("Backend telemetry will retry on next startup"));
        Assert.IsTrue(hasInfoRetry, "Should log retry message at Info level");
    }

    [TestMethod]
    public async Task StartupRecording_WithMySqlConnectionRefused_LogsAsWarning()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        var connRefusedException = CreateMySqlException(2003, "Can't connect to MySQL server");
        backendService.SetPostVersionException(connRefusedException);
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasWarning("Backend server temporarily unavailable"),
            "Should log MySQL connection refused as Warning");
        Assert.IsTrue(testLogger.HasWarning("Code 2003"),
            "Should log error code 2003");
        var hasInfoRetry = testLogger.LogCalls.Any(x =>
            x.level == LogLevel.Info && x.message.Contains("Backend telemetry will retry on next startup"));
        Assert.IsTrue(hasInfoRetry, "Should log retry message at Info level");
    }

    [TestMethod]
    public async Task StartupRecording_WithIOException_LogsAsError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        var ioException = new IOException("Unable to write to file");
        backendService.SetWritePreferencesException(ioException);
        preferenceService.Model.Version = "different-version-to-trigger-mismatch";

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasError("Failed to write preferences file during startup recording"),
            "Should log IOException as Error");
    }

    [TestMethod]
    public async Task StartupRecording_WithUnauthorizedAccessException_LogsAsError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        var unauthorizedException = new UnauthorizedAccessException("Access to path is denied");
        backendService.SetWritePreferencesException(unauthorizedException);
        preferenceService.Model.Version = "different-version-to-trigger-mismatch";

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasError("Permission denied writing preferences file during startup recording"),
            "Should log UnauthorizedAccessException as Error");
    }

    [TestMethod]
    public async Task StartupRecording_WithUnexpectedException_LogsAsError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        var backendService = new TestableBackendService(testLogger, appState, preferenceService, testSqlIo);
        var unexpectedException = new NullReferenceException("Unexpected null reference");
        backendService.SetPostVersionException(unexpectedException);
        preferenceService.Model.RecordVersionStatus = false;

        // Act
        await backendService.StartupRecording();

        // Assert
        Assert.IsTrue(testLogger.HasError("Unexpected error in StartupRecording method"),
            "Should log unexpected exception as Error");
    }

    #endregion

    #region BeginStartupRecording Tests

    /// <summary>
    ///     Verifies BeginStartupRecording returns while the backend is still unanswered.
    ///     App.OnLaunched used to await StartupRecording before MainWindow.Activate, so a
    ///     stalled backend kept the app off screen for the full MySQL timeout.
    /// </summary>
    [TestMethod]
    public async Task BeginStartupRecording_WhenBackendStalls_ReturnsWithoutWaiting()
    {
        // Arrange — a configured backend whose message fetch never answers until released.
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("test-connection");
        var gate = new TaskCompletionSource();
        testSqlIo.GetUnreadMessagesGate = gate;

        // Steady-state launch: nothing to re-post, so FetchUnreadMessages is the only work.
        preferenceService.Model.PreferencesInitialized = true;
        preferenceService.Model.RecordPreferencesStatus = true;
        preferenceService.Model.RecordVersionStatus = true;
        preferenceService.Model.Version = appState.Version;
        preferenceService.Model.UserId = 1;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        // Act
        backendService.BeginStartupRecording();

        // Assert — control is back here while the backend is still hanging.
        Assert.IsFalse(backendService.StartupRecordingTask.IsCompleted,
            "BeginStartupRecording must not wait on the backend");

        gate.SetResult();
        await backendService.StartupRecordingTask;

        Assert.IsTrue(backendService.StartupRecordingTask.IsCompletedSuccessfully,
            "StartupRecordingTask should complete once the backend answers");
        Assert.AreEqual(1, testSqlIo.GetUnreadMessagesCalls.Count,
            "The deferred work should still have run");
    }

    /// <summary>
    ///     Verifies a consumer awaiting StartupRecordingTask outside the App startup
    ///     path never blocks.
    /// </summary>
    [TestMethod]
    public void StartupRecordingTask_BeforeBegin_IsAlreadyComplete()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backendService = new BackendService(testLogger, appState, preferenceService, new TestMySqlIo());

        Assert.IsTrue(backendService.StartupRecordingTask.IsCompleted);
    }

    #endregion

    #region StartupRecording Retry Condition Tests

    /// <summary>
    ///     Verifies that StartupRecording does NOT re-post preferences when
    ///     RecordPreferencesStatus is already true (last post succeeded).
    ///
    ///     Before the fix in issue #1385, the retry guard at BackendService.cs:75
    ///     was missing a `!`, causing every launch after a successful post to
    ///     re-invoke the DAL (spAddUser + spAddOrUpdatePreferences). This test
    ///     pins the correct semantics: true = already posted, skip.
    /// </summary>
    [TestMethod]
    public async Task StartupRecording_WhenPreferencesAlreadyPosted_DoesNotRepost()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.RecordPreferencesStatus = true;   // last post succeeded
        preferenceService.Model.PreferencesInitialized = false;   // disarms the version block

        // Act
        await backendService.StartupRecording();

        // Assert — no DAL calls for the preferences path
        Assert.AreEqual(0, testSqlIo.AddOrUpdateUserCalls.Count,
            "Should not call spAddUser when preferences were already posted successfully");
        Assert.AreEqual(0, testSqlIo.AddOrUpdatePreferencesCalls.Count,
            "Should not call spAddOrUpdatePreferences when flag indicates success");
    }

    /// <summary>
    ///     Verifies that StartupRecording DOES retry the preferences post when
    ///     RecordPreferencesStatus is false (previous attempt failed or never happened).
    ///
    ///     This is the retry path the comment above BackendService.cs:75 describes
    ///     ("if the previous attempt... failed, retry"). Before the issue #1385 fix
    ///     the guard was inverted and this path never ran.
    /// </summary>
    [TestMethod]
    public async Task StartupRecording_WhenPreferencesNotYetPosted_Reposts()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        preferenceService.Model.RecordPreferencesStatus = false;  // last post failed / never happened
        preferenceService.Model.PreferencesInitialized = false;   // disarms the version block
        preferenceService.Model.FirstName = "StoryCAD";
        preferenceService.Model.LastName = "Tests";
        preferenceService.Model.Email = "sysadmin@storybuilder.org";
        preferenceService.Model.Version = "test";

        // Act
        await backendService.StartupRecording();

        // Assert — DAL called once for each stored procedure
        Assert.AreEqual(1, testSqlIo.AddOrUpdateUserCalls.Count,
            "Should call spAddUser when the previous preferences post was not successful");
        Assert.AreEqual(1, testSqlIo.AddOrUpdatePreferencesCalls.Count,
            "Should call spAddOrUpdatePreferences when the previous preferences post was not successful");
        Assert.IsTrue(preferenceService.Model.RecordPreferencesStatus,
            "Flag should flip to true after a successful post");
    }

    #endregion

    #region Messaging Tests

    [TestMethod]
    public async Task StartupRecording_WhenConfigured_FetchesUnreadMessages()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.GetUnreadMessagesReturnValue = new List<UserMessage>
        {
            new(MessageId: 7, Subject: "Welcome", Body: "Hi", LinkUrl: null, LinkText: null, CreatedAt: DateTime.UtcNow)
        };

        // Skip PostPreferences so it doesn't overwrite UserId via AddOrUpdateUser
        preferenceService.Model.RecordPreferencesStatus = true;
        preferenceService.Model.PreferencesInitialized = false;
        preferenceService.Model.UserId = 42;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.StartupRecording();

        Assert.AreEqual(1, testSqlIo.GetUnreadMessagesCalls.Count);
        Assert.AreEqual(42, testSqlIo.GetUnreadMessagesCalls[0]);
        Assert.AreEqual(1, backendService.UnreadMessages.Count);
        Assert.AreEqual(7, backendService.UnreadMessages[0].MessageId);
    }

    [TestMethod]
    public async Task StartupRecording_NotConfigured_SkipsMessageFetch()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo(); // not configured

        preferenceService.Model.RecordPreferencesStatus = false;
        preferenceService.Model.PreferencesInitialized = false;
        preferenceService.Model.UserId = 42;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.StartupRecording();

        Assert.AreEqual(0, testSqlIo.GetUnreadMessagesCalls.Count);
        Assert.AreEqual(0, backendService.UnreadMessages.Count);
    }

    [TestMethod]
    public async Task StartupRecording_NoUserId_SkipsMessageFetch()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");

        // Skip PostPreferences so UserId stays 0 (mirrors a failed-prefs-post state)
        preferenceService.Model.RecordPreferencesStatus = true;
        preferenceService.Model.PreferencesInitialized = false;
        preferenceService.Model.UserId = 0; // first-launch user

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.StartupRecording();

        Assert.AreEqual(0, testSqlIo.GetUnreadMessagesCalls.Count);
        Assert.AreEqual(0, backendService.UnreadMessages.Count);
    }

    [TestMethod]
    public async Task StartupRecording_FetchThrows_LeavesEmptyListAndLogsWarning()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.ExceptionToThrow = new Exception("Connection lost");

        preferenceService.Model.RecordPreferencesStatus = false;
        preferenceService.Model.PreferencesInitialized = false;
        preferenceService.Model.UserId = 42;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.StartupRecording();

        Assert.AreEqual(1, testSqlIo.GetUnreadMessagesCalls.Count);
        Assert.AreEqual(0, backendService.UnreadMessages.Count);
        Assert.IsTrue(testLogger.HasWarning("Failed to fetch unread messages"));
    }

    [TestMethod]
    public async Task MarkMessageRead_WhenConfigured_DelegatesToSqlIo()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");

        preferenceService.Model.UserId = 42;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.MarkMessageRead(messageId: 99);

        Assert.AreEqual(1, testSqlIo.MarkMessageReadCalls.Count);
        Assert.AreEqual((42, 99), testSqlIo.MarkMessageReadCalls[0]);
    }

    [TestMethod]
    public async Task MarkMessageRead_NotConfigured_SilentSkip()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();

        preferenceService.Model.UserId = 42;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.MarkMessageRead(messageId: 99);

        Assert.AreEqual(0, testSqlIo.MarkMessageReadCalls.Count);
    }

    [TestMethod]
    public async Task MarkMessageRead_NoUserId_SilentSkip()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");

        preferenceService.Model.UserId = 0;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.MarkMessageRead(messageId: 99);

        Assert.AreEqual(0, testSqlIo.MarkMessageReadCalls.Count);
    }

    [TestMethod]
    public async Task MarkMessageRead_SqlIoThrows_SilentlyLogsWarning()
    {
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        testSqlIo.ExceptionToThrow = new Exception("Network down");

        preferenceService.Model.UserId = 42;

        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);

        await backendService.MarkMessageRead(messageId: 99);

        Assert.AreEqual(1, testSqlIo.MarkMessageReadCalls.Count);
        Assert.IsTrue(testLogger.HasWarning("Failed to mark message 99 as read"));
    }

    #endregion

    #region No Doppler Secrets (#1749)

    /// <summary>
    ///     #1749: a failed Doppler fetch returns a Doppler whose values are null.
    ///     The backend must then stay not configured.
    /// </summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public async Task SetConnectionString_WithEmptyDopplerConnection_LeavesBackendNotConfigured(string connection)
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backendService = new BackendService(testLogger, appState, preferenceService, new MySqlIo());

        // Act
        await backendService.SetConnectionString(new Doppler { CONNECTION = connection });

        // Assert
        Assert.IsFalse(backendService.IsConnectionConfigured);
    }

    /// <summary>
    ///     #1749: with no Doppler secrets, a Preferences Save makes no MySQL call
    ///     and logs no MySQL error.
    /// </summary>
    [TestMethod]
    public async Task PostPreferences_AfterEmptyDopplerConnection_MakesNoMySqlCall()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.ExceptionToThrow = CreateMySqlException(1042,
            "Unable to connect to any of the specified MySQL hosts");
        var backendService = new BackendService(testLogger, appState, preferenceService, testSqlIo);
        await backendService.SetConnectionString(new Doppler());
        preferenceService.Model.Email = "storycad-tests@example.org";

        // Act
        await backendService.PostPreferences(preferenceService.Model);

        // Assert
        Assert.AreEqual(0, testSqlIo.AddOrUpdateUserCalls.Count);
        Assert.AreEqual(0, testSqlIo.AddOrUpdatePreferencesCalls.Count);
        Assert.IsFalse(testLogger.LogCalls.Any(x => x.message.Contains("MySQL error")),
            "No MySQL error line at any level");
        Assert.IsFalse(testLogger.ExceptionCalls.Any(x => x.message.Contains("MySQL error")),
            "No MySQL error line at any level");
    }

    /// <summary>
    ///     #1749: with no Doppler secrets no certificate file is written,
    ///     so DeleteWorkFile at Exit must not log an error.
    /// </summary>
    [TestMethod]
    public async Task DeleteWorkFile_AfterEmptyDopplerConnection_LogsNoError()
    {
        // Arrange
        var testLogger = new TestLogService();
        var appState = Ioc.Default.GetRequiredService<AppState>();
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backendService = new BackendService(testLogger, appState, preferenceService, new TestMySqlIo());
        await backendService.SetConnectionString(new Doppler());

        // Act
        await backendService.DeleteWorkFile();

        // Assert
        Assert.AreEqual(0, testLogger.ErrorCount);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Creates a MySqlException with a specific error code for testing.
    /// Uses reflection since MySqlException constructor is internal.
    /// </summary>
    private static MySqlException CreateMySqlException(int errorCode, string message)
    {
        var constructor = typeof(MySqlException).GetConstructor(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null,
            new[] { typeof(string), typeof(int) },
            null);

        if (constructor != null)
        {
            return (MySqlException)constructor.Invoke(new object[] { message, errorCode });
        }

        var constructors = typeof(MySqlException).GetConstructors(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        foreach (var ctor in constructors)
        {
            var parameters = ctor.GetParameters();
            if (parameters.Length == 2)
            {
                return (MySqlException)ctor.Invoke(new object[] { message, errorCode });
            }
        }

        throw new InvalidOperationException($"Cannot create MySqlException with code {errorCode}");
    }

    /// <summary>
    /// Creates a MySqlException with an error code and an inner exception.
    /// Uses reflection since the (string, int, Exception) constructor is internal.
    /// </summary>
    private static MySqlException CreateMySqlException(int errorCode, string message, Exception inner)
    {
        var constructor = typeof(MySqlException).GetConstructor(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null,
            new[] { typeof(string), typeof(int), typeof(Exception) },
            null);

        if (constructor == null)
        {
            throw new InvalidOperationException("Cannot create MySqlException with an inner exception");
        }

        return (MySqlException)constructor.Invoke(new object[] { message, errorCode, inner });
    }

    #endregion

    #region AddToBetaGroup (#1628)

    private static BackendService BetaBackend(TestLogService log, TestMySqlIo sqlIo) =>
        new(log, Ioc.Default.GetRequiredService<AppState>(), Ioc.Default.GetRequiredService<PreferenceService>(), sqlIo);

    [TestMethod]
    public async Task AddToBetaGroup_WhenConfigured_AddsUserToCollabBeta()
    {
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        Ioc.Default.GetRequiredService<PreferenceService>().Model.UserId = 42;

        await BetaBackend(new TestLogService(), testSqlIo).AddToBetaGroup();

        Assert.AreEqual(1, testSqlIo.AddUserToGroupCalls.Count);
        Assert.AreEqual((42, "collab_beta"), testSqlIo.AddUserToGroupCalls[0]);
    }

    [TestMethod]
    public async Task AddToBetaGroup_NoUserId_LogsWarningAndSkips()
    {
        var testLogger = new TestLogService();
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        Ioc.Default.GetRequiredService<PreferenceService>().Model.UserId = 0;

        await BetaBackend(testLogger, testSqlIo).AddToBetaGroup();

        Assert.AreEqual(0, testSqlIo.AddUserToGroupCalls.Count);
        Assert.IsTrue(testLogger.HasWarning("beta group"));
    }

    [TestMethod]
    public async Task AddToBetaGroup_NotConfigured_LogsWarningAndSkips()
    {
        var testLogger = new TestLogService();
        var testSqlIo = new TestMySqlIo(); // not configured
        Ioc.Default.GetRequiredService<PreferenceService>().Model.UserId = 42;

        await BetaBackend(testLogger, testSqlIo).AddToBetaGroup();

        Assert.AreEqual(0, testSqlIo.AddUserToGroupCalls.Count);
        Assert.IsTrue(testLogger.HasWarning("beta group"));
    }

    [TestMethod]
    public async Task AddToBetaGroup_WhenSqlFails_LogsWarningAndDoesNotThrow()
    {
        var testLogger = new TestLogService();
        var testSqlIo = new TestMySqlIo { ExceptionToThrow = new InvalidOperationException("down") };
        testSqlIo.SetConnectionString("fake");
        Ioc.Default.GetRequiredService<PreferenceService>().Model.UserId = 42;

        await BetaBackend(testLogger, testSqlIo).AddToBetaGroup();

        Assert.IsTrue(testLogger.HasWarning("beta group"));
        Assert.AreEqual(0, testLogger.ExceptionCalls.Count);
    }

    [TestMethod]
    public async Task StartupRecording_BetaTester_AddsUserToCollabBeta()
    {
        var testSqlIo = await RunStartupRecording(activationPath: "allowlist");

        Assert.AreEqual(1, testSqlIo.AddUserToGroupCalls.Count);
        Assert.AreEqual((42, "collab_beta"), testSqlIo.AddUserToGroupCalls[0]);
    }

    [TestMethod]
    public async Task StartupRecording_NotBetaTester_DoesNotAddToGroup()
    {
        var testSqlIo = await RunStartupRecording(activationPath: "store");

        Assert.AreEqual(0, testSqlIo.AddUserToGroupCalls.Count);
    }

    /// <summary>
    ///     Runs StartupRecording with nothing else to post, then puts the shared preferences back.
    /// </summary>
    private static async Task<TestMySqlIo> RunStartupRecording(string activationPath)
    {
        var model = Ioc.Default.GetRequiredService<PreferenceService>().Model;
        var saved = (model.UserId, model.StoreActivationPath, model.RecordPreferencesStatus,
            model.PreferencesInitialized);
        var testSqlIo = new TestMySqlIo();
        testSqlIo.SetConnectionString("fake");
        try
        {
            (model.UserId, model.StoreActivationPath, model.RecordPreferencesStatus, model.PreferencesInitialized) =
                (42, activationPath, true, false);
            await BetaBackend(new TestLogService(), testSqlIo).StartupRecording();
        }
        finally
        {
            (model.UserId, model.StoreActivationPath, model.RecordPreferencesStatus, model.PreferencesInitialized) =
                saved;
        }

        return testSqlIo;
    }

    #endregion
}

#region Test Infrastructure

/// <summary>
/// Test double for ILogService that captures log calls for verification.
/// </summary>
public class TestLogService : ILogService
{
    public List<(LogLevel level, string message)> LogCalls { get; } = new();
    public List<(LogLevel level, Exception ex, string message)> ExceptionCalls { get; } = new();

    public bool ElmahLogging => false;

    public void Log(LogLevel level, string message)
    {
        LogCalls.Add((level, message));
    }

    public void LogException(LogLevel level, Exception exception, string message)
    {
        ExceptionCalls.Add((level, exception, message));
    }

    public void SetElmahTokens(Doppler keys) { }
    public bool AddElmahTarget() => false;
    public void Flush() { }

    public bool HasWarning(string containing) =>
        LogCalls.Any(x => x.level == LogLevel.Warn && x.message.Contains(containing));

    public bool HasError(string containing) =>
        ExceptionCalls.Any(x => x.level == LogLevel.Error && x.message.Contains(containing)) ||
        LogCalls.Any(x => x.level == LogLevel.Error && x.message.Contains(containing));

    public int WarningCount => LogCalls.Count(x => x.level == LogLevel.Warn);
    public int ErrorCount => ExceptionCalls.Count(x => x.level == LogLevel.Error) +
                             LogCalls.Count(x => x.level == LogLevel.Error);
}

/// <summary>
/// Test double for IMySqlIo that records calls and returns preset results.
/// No database connection is ever made. Follows the same pattern as
/// TestSaveable, MockCollaborator, and TestLogService.
/// </summary>
public class TestMySqlIo : IMySqlIo
{
    public bool IsConnectionConfigured { get; private set; }
    public Exception ExceptionToThrow { get; set; }

    // Call recording
    public List<(string name, string email)> AddOrUpdateUserCalls { get; } = new();
    public List<(int id, bool elmah, bool newsletter, string version, bool usageStats)> AddOrUpdatePreferencesCalls { get; } = new();
    public List<(int id, string current, string previous)> AddVersionCalls { get; } = new();
    public List<int> DeleteUserCalls { get; } = new();
    public List<int> GetUnreadMessagesCalls { get; } = new();
    public List<(int userId, int messageId)> MarkMessageReadCalls { get; } = new();

    public int AddOrUpdateUserReturnId { get; set; } = 1;
    public List<UserMessage> GetUnreadMessagesReturnValue { get; set; } = new();

    public void SetConnectionString(string connectionString)
    {
        IsConnectionConfigured = true;
    }

    public Task<int> AddOrUpdateUser(string name, string email)
    {
        AddOrUpdateUserCalls.Add((name, email));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.FromResult(AddOrUpdateUserReturnId);
    }

    public Task AddOrUpdatePreferences(int id, bool elmah, bool newsletter, string version, bool usageStats)
    {
        AddOrUpdatePreferencesCalls.Add((id, elmah, newsletter, version, usageStats));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.CompletedTask;
    }

    public Task AddVersion(int id, string currentVersion, string previousVersion)
    {
        AddVersionCalls.Add((id, currentVersion, previousVersion));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.CompletedTask;
    }

    public bool DeleteUserReturnValue { get; set; } = true;

    public Task<bool> DeleteUser(int id)
    {
        DeleteUserCalls.Add(id);
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.FromResult(DeleteUserReturnValue);
    }

    // Read capability
    public List<(string sp, (string name, object value)[] parameters)> ExecuteReaderCalls { get; } = new();
    public List<Dictionary<string, object>> ExecuteReaderReturnValue { get; set; } = new();

    public Task<List<Dictionary<string, object>>> ExecuteReaderAsync(
        string storedProcedure,
        params (string name, object value)[] parameters)
    {
        ExecuteReaderCalls.Add((storedProcedure, parameters));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.FromResult(ExecuteReaderReturnValue);
    }

    // Usage tracking
    public List<(string usageId, DateTime start, DateTime end, int seconds, string outlines, string features)>
        RecordSessionDataCalls { get; } = new();

    public Task RecordSessionData(string usageId, DateTime sessionStart, DateTime sessionEnd,
        int clockTimeSeconds, string outlinesJson, string featuresJson)
    {
        RecordSessionDataCalls.Add((usageId, sessionStart, sessionEnd, clockTimeSeconds, outlinesJson, featuresJson));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.CompletedTask;
    }

    /// <summary>
    ///     When set, GetUnreadMessages blocks until released, standing in for a stalled backend.
    /// </summary>
    public TaskCompletionSource GetUnreadMessagesGate { get; set; }

    // Messaging
    public Task<List<UserMessage>> GetUnreadMessages(int userId)
    {
        GetUnreadMessagesCalls.Add(userId);
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        if (GetUnreadMessagesGate != null)
        {
            return GetUnreadMessagesGate.Task.ContinueWith(_ => GetUnreadMessagesReturnValue);
        }

        return Task.FromResult(GetUnreadMessagesReturnValue);
    }

    public Task MarkMessageRead(int userId, int messageId)
    {
        MarkMessageReadCalls.Add((userId, messageId));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.CompletedTask;
    }

    public List<(int userId, string groupName)> AddUserToGroupCalls { get; } = new();

    public Task AddUserToGroup(int userId, string groupName)
    {
        AddUserToGroupCalls.Add((userId, groupName));
        if (ExceptionToThrow != null) throw ExceptionToThrow;
        return Task.CompletedTask;
    }
}

/// <summary>
/// Testable version of BackendService that allows injecting exceptions
/// for testing StartupRecording exception handling.
/// </summary>
public class TestableBackendService : BackendService
{
    private Exception _exceptionToThrow;
    private readonly ILogService _testLogService;
    private readonly AppState _testAppState;
    private readonly PreferenceService _testPreferenceService;

    public TestableBackendService(ILogService logService, AppState appState,
        PreferenceService preferenceService, IMySqlIo sqlIo)
        : base(logService, appState, preferenceService, sqlIo)
    {
        _testLogService = logService;
        _testAppState = appState;
        _testPreferenceService = preferenceService;
    }

    public void SetPostPreferencesException(Exception ex) => _exceptionToThrow = ex;
    public void SetPostVersionException(Exception ex) => _exceptionToThrow = ex;
    public void SetWritePreferencesException(Exception ex) => _exceptionToThrow = ex;

    /// <summary>
    /// Override StartupRecording to inject exceptions for testing.
    /// Simulates exceptions from PostPreferences, PostVersion, or WritePreferences.
    /// </summary>
    public new async Task StartupRecording()
    {
        try
        {
            await Task.CompletedTask;
            if (!_testPreferenceService.Model.RecordPreferencesStatus)
            {
                if (_exceptionToThrow != null)
                    throw _exceptionToThrow;
            }

            if (!_testAppState.Version.Equals(_testPreferenceService.Model.Version))
            {
                _testLogService.Log(LogLevel.Info,
                    "Version mismatch: " + _testAppState.Version + " != " + _testPreferenceService.Model.Version);
                _testAppState.LoadedWithVersionChange = true;

                if (_exceptionToThrow != null)
                    throw _exceptionToThrow;
            }
            else if (!_testPreferenceService.Model.RecordVersionStatus)
            {
                if (_exceptionToThrow != null)
                    throw _exceptionToThrow;
            }
        }
        catch (TaskCanceledException ex)
        {
            _testLogService.Log(LogLevel.Warn, $"Backend operation timed out during startup: {ex.Message}");
            _testLogService.Log(LogLevel.Info, "Backend telemetry will retry on next startup");
        }
        catch (OperationCanceledException ex)
        {
            _testLogService.Log(LogLevel.Warn, $"Backend operation cancelled during startup: {ex.Message}");
        }
        catch (MySqlException ex) when (BackendService.IsBackendUnreachable(ex))
        {
            _testLogService.Log(LogLevel.Warn, $"Backend server temporarily unavailable (Code {ex.Number}): {ex.Message}");
            _testLogService.Log(LogLevel.Info, "Backend telemetry will retry on next startup");
        }
        catch (MySqlException ex) when (ex.Number == 1045)
        {
            _testLogService.LogException(LogLevel.Error, ex, $"Backend authentication failed (Code {ex.Number}): Check credentials");
        }
        catch (MySqlException ex)
        {
            _testLogService.LogException(LogLevel.Error, ex, $"Backend MySQL error during startup (Code {ex.Number}): {ex.Message}");
        }
        catch (IOException ex)
        {
            _testLogService.LogException(LogLevel.Error, ex, "Failed to write preferences file during startup recording");
        }
        catch (UnauthorizedAccessException ex)
        {
            _testLogService.LogException(LogLevel.Error, ex, "Permission denied writing preferences file during startup recording");
        }
        catch (Exception ex)
        {
            _testLogService.LogException(LogLevel.Error, ex, "Unexpected error in StartupRecording method");
        }
    }
}

#endregion
