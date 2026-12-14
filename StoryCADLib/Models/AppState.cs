using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using StoryCADLib.Services;
using StoryCADLib.ViewModels;

#nullable enable

namespace StoryCADLib.Models;

/// <summary>
///     This class holds developer tools and app data.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class AppState
{
    private StoryDocument? _currentDocument;

    /// <summary>
    ///     Is .env present?
    /// </summary>
    public bool EnvPresent = false;

    /// <summary>
    ///     Suppresses graphical output if True
    /// </summary>
    public bool Headless;

    /// <summary>
    ///     Indicates the application is in the process of shutting down.
    ///     Used to guard UI operations that would fail after window destruction.
    /// </summary>
    public bool IsClosing;

    /// <summary>
    ///     Returns true if the app has loaded with a version change.
    ///     If this is true a changelog will show, install service will
    ///     run and the server will update the version.
    /// </summary>
    public bool LoadedWithVersionChange = false;

    /// <summary>
    ///     This is a debug timer that counts the amount of time from
    ///     the app being opened to Shell being properly initialised.
    /// </summary>
    public readonly Stopwatch StartUpTimer = Stopwatch.StartNew();

    /// <summary>
    ///     Environment variable that replaces <see cref="RootDirectory" />: in Debug builds, and
    ///     in Release builds only when <see cref="Headless" /> is true (the headless Collaborator
    ///     MCP keeps its own Preferences.json and logs, #291).
    ///     The UI automation runner (StoryCADAutomation) sets it to a per-run scratch folder so a
    ///     test run reads its own Preferences.json and writes its logs there, never the user's
    ///     (#1421). A windowed Release build ignores it.
    /// </summary>
    public const string RootDirectoryOverrideVariable = "STORYCAD_ROOT_DIR";

    /// <summary>
    ///     Environment variable the UI automation runner sets to "1" so the title bar leaves out
    ///     "(DEV BUILD)": automated runs are always developer builds (no .env, no package identity),
    ///     and the user manual's screenshots must show the title users see (#1422).
    /// </summary>
    public const string PlainTitleVariable = "STORYCAD_PLAIN_TITLE";

    /// <summary>
    ///     This is the path where all app files are stored
    /// </summary>
    public string RootDirectory
    {
        get
        {
            // Debug builds, or any build running headless (Terry, 2026-10-04): a shipped
            // windowed Release build must not be redirectable by an environment variable.
            // The automation runner uses windowed Debug builds; a headless host has no window.
            var redirectable = Headless;
#if DEBUG
            redirectable = true;
#endif
            if (redirectable)
            {
                var overrideDirectory = Environment.GetEnvironmentVariable(RootDirectoryOverrideVariable);
                if (!string.IsNullOrWhiteSpace(overrideDirectory))
                {
                    return overrideDirectory;
                }
            }

            try
            {
                if (!Headless)
                {
                    //Try and get roaming folder
                    return Path.Combine(ApplicationData.Current.RoamingFolder.Path, "StoryCAD");
                }
            }
            catch
            {
            }

            //Return base directory
            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }

    /// <summary>
    ///     This variable will return true if any of following are true:
    ///     - The Build revision is NOT 0.
    ///     - A debugger i.e. VS2022 is attached.
    ///     - .ENV is missing.
    ///     - The process has no package identity (exe launched unpackaged).
    ///     Usually it's all or none of the above.
    /// </summary>
    public bool DeveloperBuild
    {
        get
        {
            if (Debugger.IsAttached || !EnvPresent)
            {
                return true;
            }

            try
            {
                PackageVersion version = Package.Current.Id.Version;

                // On the Uno desktop head Package.Current is a stub that doesn't
                // throw; its version stays at the default (all-zero) in any process
                // that never constructs an Uno Application, e.g. the test host.
                // No real package identity ever has version 0.0.0.0, so treat it
                // as unpackaged, same as the throw path below. (#1471)
                if (version is { Major: 0, Minor: 0, Build: 0, Revision: 0 })
                {
                    return true;
                }

                return version.Revision != 0;
            }
            catch
            {
                // Package.Current throws when the process has no package identity
                // (e.g. StoryCAD.exe launched straight from bin\); an unpackaged
                // run is never a Store release, so treat it as a developer build. (#1448)
                return true;
            }
        }
    }

    /// <summary>
    ///     Compile-time flag indicating this is a beta distribution.
    ///     Set by passing -p:IsBetaBuild=true at build time.
    /// </summary>
    public static bool IsBetaDistribution =>
#if BETA_BUILD
        true;
#else
        false;
#endif

    /// <summary>
    ///     Base URL for the user manual. Uses the UseBetaDocumentation preference
    ///     (which defaults to IsBetaDistribution but can be overridden by the user).
    /// </summary>
    public string ManualBaseUrl
    {
        get
        {
            var prefs = Ioc.Default.GetService<PreferenceService>();
            var useBeta = prefs?.Model.UseBetaDocumentation ?? IsBetaDistribution;
            return useBeta
                ? "https://beta.manual.storybuilder.org/"
                : "https://manual.storybuilder.org/";
        }
    }

    /// <summary>
    ///     The current version of StoryCADLib
    /// </summary>
    public string Version
    {
        get
        {
            //Get StoryCADLib Version and return it
            var assembly = Assembly.GetExecutingAssembly().GetName();
            return assembly.Version!.ToString();
        }
    }

    /// <summary>
    ///     Short code for the operating system this instance is running on,
    ///     used to break reported versions down per platform (#1428).
    ///     Detected at runtime rather than with #if, because the desktop head
    ///     is a single binary that runs on more than one OS.
    /// </summary>
    public string Platform
    {
        get
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return "Win";
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return "Mac";
            }

            if (OperatingSystem.IsIOS())
            {
                return "iOS";
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return "Linux";
            }

            return "Unknown";
        }
    }

    /// <summary>
    ///     The current version tagged with its platform, e.g. "4.2.0.0-Mac".
    ///     Reported to the backend versions table and to elmah.io. Version
    ///     itself stays unsuffixed - it is written to .stbx LastVersion and
    ///     compared against the stored preferences version.
    /// </summary>
    public string VersionWithPlatform => WithPlatform(Version);

    /// <summary>
    ///     Tags an arbitrary version string with the current platform code.
    ///     An empty or absent version stays empty, so a first-run install
    ///     reports no previous version rather than a bare "-Win".
    /// </summary>
    public string WithPlatform(string? version) =>
        string.IsNullOrEmpty(version) ? string.Empty : $"{version}-{Platform}";

    public StoryDocument? CurrentDocument
    {
        get => _currentDocument;
        set
        {
            _currentDocument = value;
            CurrentDocumentChanged?.Invoke(this, EventArgs.Empty); // <- notify Shell
        }
    }

    /// <summary>
    ///     The current ViewModel that can save its edits back to the model.
    ///     Set by pages in OnNavigatedTo when they have saveable content.
    ///     Null for pages without editable content (Home, Reports, etc.).
    /// </summary>
    public ISaveable? CurrentSaveable { get; set; }

    #region Navigation State (Issue #1146)
    // These properties were moved from ShellViewModel to enable service-layer access
    // without ViewModel dependencies. All access must occur on the UI thread.

    /// <summary>
    ///     The current view type (Explorer or Narrator).
    ///     Set by ShellViewModel.ViewChanged() when user switches views.
    /// </summary>
    public StoryViewType CurrentViewType { get; set; }

    /// <summary>
    ///     The currently selected node in the tree view.
    ///     Set by ShellViewModel.TreeViewNodeClicked() when user clicks a node.
    ///     Null when no node is selected.
    /// </summary>
    public StoryNodeItem? CurrentNode { get; set; }

    /// <summary>
    ///     The node that was right-clicked to open a context menu.
    ///     Set by Shell.xaml.cs right-click handler; cleared when a node is selected
    ///     (ShellViewModel.TreeViewNodeClicked), so an old right-click does not leak into later commands.
    ///     Null when no right-click menu is in use.
    /// </summary>
    public StoryNodeItem? RightTappedNode { get; set; }

    /// <summary>
    ///     The node a tree command (add, delete, restore, convert, print, narrative copy) acts on:
    ///     the right-clicked node while its menu is in use, else the selected node (#1422).
    ///     The Tools menu tools always use CurrentNode.
    /// </summary>
    public StoryNodeItem? CommandTargetNode => RightTappedNode ?? CurrentNode;

    #endregion

    /// <summary>
    ///     The currently open story document, combining the model and its file path.
    ///     Null when no document is open (app startup).
    ///     When set, triggers UI binding updates through the Shell.
    /// </summary>
    /// <summary>
    ///     Event fired when CurrentDocument changes to notify UI to refresh bindings.
    ///     Shell subscribes to this to update x:Bind bindings when the document changes.
    /// </summary>
    public event EventHandler? CurrentDocumentChanged;
}
