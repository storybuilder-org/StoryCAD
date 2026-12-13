#pragma warning disable CS8632 // Nullable annotations used without nullable context
using System.Diagnostics;
using dotenv.net;
using StoryCADLib.DAL;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.Services.IoC;
using StoryCADLib.Services.Json;
using StoryCADLib.Services.Locking;
using StoryCADLib.Services.Logging;
using StoryCADLib.Services.MacFileAssociation;
using StoryCADLib.Services.Navigation;
using StoryCAD.Views;
using Uno.Extensions;
using UnhandledExceptionEventArgs = Microsoft.UI.Xaml.UnhandledExceptionEventArgs;

namespace StoryCAD;

public partial class App : Application
{
    private const string HomePage = "HomePage";
    private const string OverviewPage = "OverviewPage";
    private const string ProblemPage = "ProblemPage";
    private const string CharacterPage = "CharacterPage";
    private const string ScenePage = "ScenePage";
    private const string FolderPage = "FolderPage";
    private const string SettingPage = "SettingPage";
    private const string TrashCanPage = "TrashCanPage";
    private const string WebPage = "WebPage";
    private const string StoryWorldPage = "StoryWorldPage";

    private readonly ILogService _log;
    private string launchPath = string.Empty;

    /// <summary>
    ///     Initializes the singleton application object. This is the first line of authored code
    ///     executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
#if WINDOWS10_0_18362_0_OR_GREATER
        // Single-instance gate: if another StoryCAD is already running, forward this
        // launch's activation (including any .stbx file) to it and exit.
        var mainInstance = Microsoft.Windows.AppLifecycle.AppInstance.FindOrRegisterForKey("StoryCAD-main"); 
        var activationArgs = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs();
        if (!mainInstance.IsCurrent)
        {
            mainInstance.RedirectActivationToAsync(activationArgs).AsTask().GetAwaiter().GetResult();
            Environment.Exit(0);
        }
        mainInstance.Activated += OnSecondaryInstanceActivated;
#endif

        //Set up IOC and the services.
        #if COLLABORATOR
        BootStrapper.Initialise(false, collaboratorFactory: () => new StoryCollaborator.Collaborator());
        #else
        BootStrapper.Initialise(false);
        #endif


#if WINDOWS10_0_18362_0_OR_GREATER
        //Check how app was invoked and handle file activation if necessary.
        if (activationArgs != null && activationArgs.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.File)
        {
            if (activationArgs.Data is Windows.ApplicationModel.Activation.IFileActivatedEventArgs fileArgs)
            {
                var file = fileArgs.Files.OfType<StorageFile>().FirstOrDefault();
                if (file != null && file.Path.EndsWith(".stbx", StringComparison.OrdinalIgnoreCase))
                {
                    launchPath = file.Path;
                }
            }
        }
#endif
        // No activation event carried a file: look for one on the command line. This is how
        // Linux hands over a double-clicked outline (the .desktop file runs `StoryCAD %f`),
        // and it makes `StoryCAD story.stbx` work from a terminal on every OS.
        if (launchPath == string.Empty)
        {
            launchPath = CommandLineLaunch.GetOutlinePath(Environment.GetCommandLineArgs().Skip(1)) ?? string.Empty;
        }

        try
        {
            // Determine if running as packaged or unpackaged
            var isPackaged = false;
            try
            {
                var package = Package.Current;
                isPackaged = package != null;
            }
            catch
            {
            }

            var path = isPackaged
                ? Path.Combine(Package.Current.InstalledLocation.Path, ".env")
                : Path.Combine(AppContext.BaseDirectory, ".env");

            DotEnvOptions options = new(false, new[] { path });
            DotEnv.Load(options);
            Ioc.Default.GetRequiredService<AppState>().EnvPresent = true;
        }
        catch
        {
        }

        InitializeComponent();

        // Make sure ToolsData is loaded by forcing instantiation
        Ioc.Default.GetRequiredService<ToolsData>();

        _log = Ioc.Default.GetService<ILogService>();
        Current.UnhandledException += OnUnhandledException;
    }

#if WINDOWS10_0_18362_0_OR_GREATER
    // Fires on the primary instance when a secondary launch was redirected here.
    // Focus the main window and, if a .stbx was passed, open it.
    private void OnSecondaryInstanceActivated(object sender, Microsoft.Windows.AppLifecycle.AppActivationArguments e)
    {
        string path = null;
        if (e.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.File &&
            e.Data is Windows.ApplicationModel.Activation.IFileActivatedEventArgs fileArgs)
        {
            var file = fileArgs.Files.OfType<StorageFile>().FirstOrDefault();
            if (file != null && file.Path.EndsWith(".stbx", StringComparison.OrdinalIgnoreCase))
            {
                path = file.Path;
            }
        }

        var windowing = Ioc.Default.GetRequiredService<Windowing>();
        windowing.GlobalDispatcher?.TryEnqueue(() =>
        {
            windowing.ActivateMainInstance();
            if (path != null)
            {
                _ = Ioc.Default.GetRequiredService<ShellViewModel>().OutlineManager.OpenFile(path);
            }
        });
    }
#endif

    protected Window? MainWindow { get; private set; }

    private void ConfigureNavigation()
    {
        try
        {
            _log.Log(LogLevel.Info, "Configuring page navigation");
            var nav = Ioc.Default.GetService<NavigationService>();
            nav.Configure(HomePage, typeof(HomePage));
            nav.Configure(OverviewPage, typeof(OverviewPage));
            nav.Configure(ProblemPage, typeof(ProblemPage));
            nav.Configure(CharacterPage, typeof(CharacterPage));
            nav.Configure(FolderPage, typeof(FolderPage));
            nav.Configure(SettingPage, typeof(SettingPage));
            nav.Configure(ScenePage, typeof(ScenePage));
            nav.Configure(TrashCanPage, typeof(TrashCanPage));
            nav.Configure(WebPage, typeof(WebPage));
            nav.Configure(StoryWorldPage, typeof(StoryWorldPage));
        }
        catch (Exception ex)
        {
            _log.LogException(LogLevel.Error, ex, "Error configuring page navigation");
            AbortApp();
        }
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _log.LogException(LogLevel.Fatal, e.Exception, e.Message);
        _log.Flush();
        AbortApp();
    }

    /// <summary>
    ///     Closes the app
    /// </summary>
    private static void AbortApp()
    {
        Current.Exit();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _log.Log(LogLevel.Info, "StoryCAD.App launched");

        // iPadOS: the window must exist before the first await. The system connects the scene
        // while the awaits below run, and a window made after that is never shown (black screen).
        if (OperatingSystem.IsIOS())
        {
            MainWindow = new Window();
        }
        // Note: Shell_Loaded in Shell.xaml.cs will display a
        // connection status message as soon as it's displayable.

        var Preferences = Ioc.Default.GetRequiredService<PreferenceService>();

        // Configure backend connection: use local test DB if STORYCAD_TEST_CONNECTION is set,
        // otherwise fetch secrets from Doppler for production
        var testConnection = Environment.GetEnvironmentVariable("STORYCAD_TEST_CONNECTION");
        if (!string.IsNullOrEmpty(testConnection))
        {
            var backend = Ioc.Default.GetService<BackendService>();
            backend.SetConnectionString(testConnection);
            _log.Log(LogLevel.Info, "Using local test database connection");
        }
        else
        {
            try
            {
                Doppler doppler = new();
                var keys = await doppler.FetchSecretsAsync();
                var backend = Ioc.Default.GetService<BackendService>();
                await backend.SetConnectionString(keys);
                _log.SetElmahTokens(keys);
            }
            catch (Exception ex)
            {
                _log.LogException(LogLevel.Error, ex, ex.Message);
            }
        }

        var AppDat = Ioc.Default.GetRequiredService<AppState>();
        var pathMsg = string.Format("Configuration data location = " + AppDat.RootDirectory);
        _log.Log(LogLevel.Info, pathMsg);

        Trace.Listeners.Add(new TextWriterTraceListener(Console.Out));
        Trace.AutoFlush = true;
        Trace.Indent();
        Trace.WriteLine(pathMsg);

        //Load user preferences or initialise them.
        await new PreferencesIo().ReadPreferences();

        // Explicit startup step (issue #90 D8 as amended): generate and persist the client-side
        // user GUID on first launch, before store activation ever runs. Must run after
        // ReadPreferences and before the activation kickoff below.
        await Preferences.EnsureUserGuidProvisionedAsync();

        // Restore macOS security-scoped bookmarks so previously selected folders remain accessible
        if (OperatingSystem.IsMacOS())
        {
            var prefs = Ioc.Default.GetRequiredService<PreferenceService>();
            MacSecurityBookmarks.RestoreAllBookmarks(prefs.Model.SecurityBookmarks, _log);
        }

        // Store activation (issue #30): rehydrate any cached JWT and re-verify purchase proof so a
        // subscriber is Active before they first open Collaborator; constructing the service also
        // starts the platform store's entitlement/license listener. Must run after ReadPreferences;
        // fire-and-forget off the UI thread (InitializeAsync itself never throws).
        _ = Task.Run(() => Ioc.Default.GetRequiredService<StoryCADLib.Services.Store.IStoreActivationService>()
            .InitializeAsync());

        MainWindow ??= new Window();
#if DEBUG && !NO_HOTDESIGN
        MainWindow.UseStudio();
#endif

        // Report field errors, not our own debug sessions. Inverted in 4c0360da
        // (2025-10-16) while fixing elmah on Mac, which turned off reporting for
        // every real user and forwarded developer sessions instead. Do not flip it.
        if (Debugger.IsAttached)
        {
            _log.Log(LogLevel.Info, "Bypassing elmah.io as debugger is attached.");
        }
        else
        {
            if (Preferences.Model.ErrorCollectionConsent)
            {
                _log.AddElmahTarget();
                if (_log.ElmahLogging)
                {
                    _log.Log(LogLevel.Info, "elmah successfully added.");
                }
                else
                {
                    _log.Log(LogLevel.Info, "Couldn't add elmah.");
                }
            }
            else // can have several reasons (no doppler, or an error adding the target){
            {
                _log.Log(LogLevel.Info, "elmah.io log target bypassed");
            }
        }

        // Awaiting this held MainWindow.Activate below until MySQL answered. Shell awaits
        // StartupRecordingTask before it reads the results.
        Ioc.Default.GetService<BackendService>()!.BeginStartupRecording();
        Ioc.Default.GetService<IUsageTrackingService>()?.StartSession();
        ConfigureNavigation();

        // Do not repeat app initialization when the Window already has content,
        // just ensure that the window is active
        if (MainWindow.Content is not Frame rootFrame)
        {
            // Create a Frame to act as the navigation context and navigate to the first page
            rootFrame = new Frame();

            // Place the frame in the current Window
            MainWindow.Content = rootFrame;

            rootFrame.NavigationFailed += OnNavigationFailed;
        }

        if (rootFrame.Content == null)
        {
            // When the navigation stack isn't restored navigate to the first page,
            // configuring the new page by passing required information as a navigation
            // parameter
            // Navigate to the first page:
            //   If we've not yet initialized Preferences, it's PreferencesInitialization.
            //   If we have initialized Preferences, it Shell.
            // PreferencesInitialization will Navigate to Shell after it's done its business.
            if (!Preferences.Model.PreferencesInitialized)
            {
                rootFrame.Navigate(typeof(PreferencesInitialization));
            }
            else
            {
                //Set launch path if specified.
                if (launchPath != string.Empty)
                {
                    Ioc.Default.GetRequiredService<ShellViewModel>().FilePathToLaunch = launchPath;
                }
                else if (OperatingSystem.IsMacOS())
                {
                    // On macOS, a kAEOpenDocuments event may have fired during
                    // NSApplication.finishLaunching (before IoC was ready). Drain it now.
                    var pending = MacFileOpenService.ConsumePendingPath();
                    if (!string.IsNullOrEmpty(pending))
                    {
                        Ioc.Default.GetRequiredService<ShellViewModel>().FilePathToLaunch = pending;
                    }
                }
                rootFrame.Navigate(typeof(Shell));
            }
        }

        var window = Ioc.Default.GetRequiredService<Windowing>();
// Preserve both the Window and its Handle for future use
        window.MainWindow = MainWindow;

// Issue #1645: copy page edits into the model whenever the main window goes inactive
        var editFlush = Ioc.Default.GetRequiredService<EditFlushService>();
        MainWindow.Activated += (_, e) => editFlush.OnMainWindowActivationChanged(e.WindowActivationState);

// Configure SerializationLock to properly detect UI thread
        SerializationLock.ConfigureUi(() => window.GlobalDispatcher?.HasThreadAccess == true);

// Size via AppWindow before activation (safe on all platforms)
       window.SetWindowSize(MainWindow, 1800, 1200);     // Initial size in physical pixels (consistent across platforms)
// Realize the native window so a real HWND is created by Uno
        MainWindow.Activate();

// Get HWND (valid after Activate; OK if sentinel on desktop—Windowing guards it)
        IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow);

// Store it for later interop and Win32 sizing/centering
        window.WindowHandle = hwnd;

// SetMinimumSize must come after Activate: on macOS the NSWindow doesn't exist until then
        window.SetMinimumSize(MainWindow, minWidthDip: 520);

// Now Win32 centering works on a valid HWND
        window.CenterOnScreen(MainWindow);

        _log.Log(LogLevel.Info, "StoryCAD App loaded and launched");

    }

    /// <summary>
    ///     Invoked when Navigation to a certain page fails
    /// </summary>
    /// <param name="sender">The Frame which failed navigation</param>
    /// <param name="e">Details about the navigation failure</param>
    private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        throw new InvalidOperationException($"Failed to load {e.SourcePageType.FullName}: {e.Exception}");
    }

    /// <summary>
    ///     Configures global Uno Platform logging
    /// </summary>
    public static void InitializeLogging()
    {
#if DEBUG
        // Logging is disabled by default for release builds, as it incurs a significant
        // initialization cost from Microsoft.Extensions.Logging setup. If startup performance
        // is a concern for your application, keep this disabled. If you're running on the web or
        // desktop targets, you can use URL or command line parameters to enable it.
        //
        // For more performance documentation: https://platform.uno/docs/articles/Uno-UI-Performance.html

        var factory = LoggerFactory.Create(builder =>
        {
#if __WASM__
            builder.AddProvider(new global::Uno.Extensions.Logging.WebAssembly.WebAssemblyConsoleLoggerProvider());
#elif __IOS__ || __MACCATALYST__
            builder.AddProvider(new global::Uno.Extensions.Logging.OSLogLoggerProvider());
#else
            builder.AddConsole();
#endif

            // Exclude logs below this level
            builder.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Information);

            // Default filters for Uno Platform namespaces
            builder.AddFilter("Uno", Microsoft.Extensions.Logging.LogLevel.Information);
            builder.AddFilter("Windows", Microsoft.Extensions.Logging.LogLevel.Information);
            builder.AddFilter("Microsoft", Microsoft.Extensions.Logging.LogLevel.Information);

            // Generic Xaml events
            // builder.AddFilter("Microsoft.UI.Xaml", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.VisualStateGroup", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.StateTriggerBase", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.UIElement", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.FrameworkElement", LogLevel.Trace );

            // Layouter specific messages
            // builder.AddFilter("Microsoft.UI.Xaml.Controls", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.Controls.Layouter", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.Controls.Panel", LogLevel.Debug );

            // builder.AddFilter("Windows.Storage", LogLevel.Debug );

            // Binding related messages
            // builder.AddFilter("Microsoft.UI.Xaml.Data", LogLevel.Debug );
            // builder.AddFilter("Microsoft.UI.Xaml.Data", LogLevel.Debug );

            // Binder memory references tracking
            // builder.AddFilter("Uno.UI.DataBinding.BinderReferenceHolder", LogLevel.Debug );

            // DevServer and HotReload related
            // builder.AddFilter("Uno.UI.RemoteControl", LogLevel.Information);

            // Debug JS interop
            // builder.AddFilter("Uno.Foundation.WebAssemblyRuntime", LogLevel.Debug );
        });

        LogExtensionPoint.AmbientLoggerFactory = factory;

#if HAS_UNO
        global::Uno.UI.Adapter.Microsoft.Extensions.Logging.LoggingAdapter.Initialize();
#endif
#endif
    }
}
