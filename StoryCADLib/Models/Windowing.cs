using System.Resources;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Dispatching;
using System.Runtime.InteropServices;
using StoryCADLib.DAL;
using StoryCADLib.Services;
using StoryCADLib.Services.Messages;
using Windows.Storage.Pickers;
using Windows.UI;
using Windows.UI.ViewManagement;
using LogLevel = StoryCADLib.Services.Logging.LogLevel;
#if WINDOWS
using Microsoft.UI.Windowing;
using Windows.Graphics;
#endif
#if WINDOWS && !HAS_UNO
// The Windows App SDK pickers work when StoryCAD runs as administrator;
// the Windows.Storage.Pickers ones do not (#1724).
using NewPickers = Microsoft.Windows.Storage.Pickers;
#endif
#if HAS_UNO
using StoryCADLib.Services.MacInterop;
#endif

namespace StoryCADLib.Models;

#if HAS_UNO
// The iOS SDK has an ObjCRuntime namespace, which hides the class of the same name on net10.0-ios.
using ObjCRuntime = StoryCADLib.Services.MacInterop.ObjCRuntime;
#endif

/// <summary>
/// This class contains window (MainWindow) related items etc.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class Windowing : ObservableRecipient
{
    private readonly AppState _appState;
    private readonly ILogService _logService;

    public Windowing(AppState appState, ILogService logService)
    {
        _appState = appState;
        _logService = logService;
    }

    /// <summary>
    /// A pointer to the App Window (MainWindow) handle
    /// </summary>
    public IntPtr WindowHandle;

    /// Tools that copy data into StoryElements must access and update the viewmodel currently
    /// active viewmodel at the time the tool is invoked. The viewmodel type is identified
    /// by the navigation service page key.
    public string PageKey;

    // MainWindow is the main window displayed by the app.
    // Resize events can be tracked via ShellPage.xaml.cs ShellPage_SizeChanged
    public Window MainWindow;

    /// <summary>
    /// A defect in early WinUI 3 Win32 code is that ContentDialog
    /// controls don't have an established XamlRoot. A workaround
    /// is to assign the dialog's XamlRoot to the root of a visible
    /// Page. The Shell page's XamlRoot is stored here and accessed wherever needed.
    /// </summary>
    public XamlRoot XamlRoot;

    /// <summary>
    /// A universal dispatcher to show messages/change UI from
    /// a non UI thread. Example: Showing a warning from backup.
    /// </summary>
    public DispatcherQueue GlobalDispatcher = null;

    /// <summary>
    /// This is used to track if a ContentDialog is already open
    /// within ShowContentDialog() as spwaning two at once will
    /// cause a crash.
    /// </summary>
    private bool _isContentDialogOpen;

    private ElementTheme _requestedTheme = ElementTheme.Default;
    public ElementTheme RequestedTheme
    {
        get => _requestedTheme;
        set => SetProperty(ref _requestedTheme, value);
    }

    /// <summary>
    /// Returns the users accent color
    /// (Set in Windows Settings)
    /// </summary>
    public Color AccentColor => new UISettings().GetColorValue(UIColorType.Accent);

    // Visual changes
    private SolidColorBrush _primaryBrush;
    /// <summary>
    /// Sets the shell color
    /// </summary>
    public SolidColorBrush PrimaryColor
    {
        get => _primaryBrush;
        set => SetProperty(ref _primaryBrush, value);
    }

    private SolidColorBrush _secondaryBrush;
    /// <summary>
    /// Handles various other colorations
    /// </summary>
    public SolidColorBrush SecondaryColor
    {
        get => _secondaryBrush;
        set => SetProperty(ref _secondaryBrush, value);
    }

    /// <summary>
    ///     This is a color that should in most cases
    ///     contrast the users accent color
    /// </summary>
    public SolidColorBrush ContrastColor
    {
        get
        {
            Color Contrast = AccentColor;
            Contrast.R = (byte)(Contrast.R * 1.4);
            Contrast.B = (byte)(Contrast.B * 1.4);
            Contrast.G = (byte)(Contrast.G * 1.4);
            return new SolidColorBrush(Contrast);
        }
    }

    /// <summary>
    /// This will dynamically update the title based
    /// on the current conditions of the app.
    /// </summary>
    public void UpdateWindowTitle()
    {
        if (_appState.Headless || _appState.IsClosing) { return; }

        string BaseTitle = "StoryCAD ";

        //Developer Build title warning
        if (_appState.DeveloperBuild
            && Environment.GetEnvironmentVariable(AppState.PlainTitleVariable) != "1")
        {
            BaseTitle += "(DEV BUILD) ";
        }

        if (!string.IsNullOrEmpty(_appState.CurrentDocument?.FilePath))
        {
            BaseTitle += $"- Currently editing {Path.GetFileNameWithoutExtension(_appState.CurrentDocument.FilePath)}";
        }

        //Set window Title.
        MainWindow.Title = BaseTitle;
    }

    /// <summary>
    /// This will update the elements of the UI to
    /// match the theme set in RequestedTheme.
    /// </summary>
    public void UpdateUIToTheme()
    {
        (MainWindow.Content as FrameworkElement).RequestedTheme = RequestedTheme;

        // Notify subscribers (ShellViewModel) to save and navigate to safe state
        if (!string.IsNullOrEmpty(_appState.CurrentDocument?.FilePath))
        {
            WeakReferenceMessenger.Default.Send(new ThemeChangedMessage());
        }
    }

	/// <summary>
	/// Reference to currently open dialog.
	/// </summary>
    private ContentDialog OpenDialog;

    /// <summary>
    /// The ShowAsync call of the open dialog. A forced dialog waits on it, so that the
    /// first dialog is gone before the next one shows (issue #1636).
    /// </summary>
    private Task<ContentDialogResult> _openDialogTask;

    /// <summary>
    /// The longest a forced dialog waits for the dialog it closed.
    /// </summary>
    private static readonly TimeSpan ForcedCloseTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// This takes a ContentDialog and shows it to the user
    /// It will handle theming, XAMLRoot and showing the dialog.
    /// </summary>
    /// <param name="Dialog">Content dialog to show</param>
    /// <param name="force">Force show content dialog, will close currently open dialog if one
    /// is already open
    /// </param>
    /// <remarks>This will return primary if running under headless mode</remarks>
    /// <returns>A ContentDialogResult value</returns>
    public Task<ContentDialogResult> ShowContentDialog(ContentDialog Dialog, bool force=false)
    {
        return ShowContentDialog(Dialog, XamlRoot, force);
    }

    /// <summary>
    /// Shows a content dialog on a given window (issue #1546: the beat tree window).
    /// </summary>
    /// <param name="Dialog">Content dialog to show</param>
    /// <param name="root">The XamlRoot of the window that shows the dialog. Null gives the main window.</param>
    /// <param name="force">Force show content dialog, will close currently open dialog if one
    /// is already open
    /// </param>
    /// <remarks>This will return primary if running under headless mode.
    /// One dialog shows at a time, for all windows together.</remarks>
    /// <returns>A ContentDialogResult value</returns>
    public async Task<ContentDialogResult> ShowContentDialog(ContentDialog Dialog, XamlRoot root, bool force=false)
    {
	    ILogService logger = _logService;

        // Don't show dialog if headless
        AppState state = _appState;
        if (state.Headless) { return ContentDialogResult.Primary; }

        logger.Log(LogLevel.Info, $"Requested to show dialog {Dialog.Title}");

		//force close any other dialog if one is open
		//(if force is enabled)
		if (force && _isContentDialogOpen && OpenDialog != null)
	    {
		    logger.Log(LogLevel.Info, $"Force closing open content dialog: ({OpenDialog.Title})");
			var closedTitle = OpenDialog.Title;
			var closing = _openDialogTask;
			OpenDialog.Hide();

			//Wait until the first dialog is gone: two dialogs cannot be open at once.
			//The time limit keeps the app running if that dialog never reports its close.
			if (closing != null && await Task.WhenAny(closing, Task.Delay(ForcedCloseTimeout)) != closing)
			{
				logger.Log(LogLevel.Warn, $"Content dialog ({closedTitle}) did not close in {ForcedCloseTimeout.TotalSeconds} seconds");
			}

			//The first call may not have run its cleanup yet, so clear the fields here.
			_isContentDialogOpen = false;
			OpenDialog = null;
			logger.Log(LogLevel.Info, $"Closed content dialog: ({closedTitle})");
		}

		//Checks a content dialog isn't already open
		if (!_isContentDialogOpen)
        {
			logger.Log(LogLevel.Trace, $"Showing dialog {Dialog.Title}");
			OpenDialog = Dialog;

			//Set XAML root and correct theme.
			OpenDialog.XamlRoot = root ?? XamlRoot;
			OpenDialog.RequestedTheme = RequestedTheme;

            OpenDialog.Resources["ContentDialogMaxWidth"] = 1080;
            OpenDialog.Resources["ContentDialogMaxHeight"] = 1080;

            _isContentDialogOpen = true;

			//Show and log result.
            _openDialogTask = OpenDialog.ShowAsync().AsTask();
            ContentDialogResult Result = await _openDialogTask;
            switch (Result)
            {
	            case ContentDialogResult.None:
		            logger.Log(LogLevel.Info, "User selected no option.");
					break;
	            case ContentDialogResult.Primary:
		            logger.Log(LogLevel.Info, $"User selected primary option {Dialog.PrimaryButtonText}");
					break;
	            case ContentDialogResult.Secondary:
		            logger.Log(LogLevel.Info, $"User selected secondary option {Dialog.SecondaryButtonText}");
					break;
            }
			//A forced dialog may have replaced this one: its fields are not ours to clear.
			if (ReferenceEquals(OpenDialog, Dialog))
			{
				_isContentDialogOpen = false;
				OpenDialog = null;
				_openDialogTask = null;
			}
            return Result;
        }
        return ContentDialogResult.None;
    }

    /// <summary>
    /// Dismisses the current content dialog
    /// </summary>
    public void CloseContentDialog()
    {
        if (_isContentDialogOpen)
        {
            OpenDialog.Hide();
        }
    }


    /// <summary>
    /// When a second instance is opened, this code will be ran on the main (first) instance
    /// to bring the main window forward.
    /// </summary>
    public void ActivateMainInstance()
    {
        MainWindow.Activate();
    }

    /// <summary>
    /// Shows a file picker.
    /// </summary>
    /// <returns>A StorageFile object, of the file picked.</returns>
    public Task<StorageFile> ShowFilePicker(string buttonText = "Open", string filter = "*")
        => ShowFileOpenPicker(buttonText, new[] { filter });

    /// <summary>
    /// Shows a file picker filtered to common image formats. Used to attach
    /// pictures to story elements.
    /// </summary>
    /// <returns>A StorageFile object, of the image picked (or null if cancelled).</returns>
    public Task<StorageFile> ShowImagePicker(string buttonText = "Add Picture")
        => ShowFileOpenPicker(buttonText,
            new[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff" });

    /// <summary>
    /// Shared core for the file-open pickers. Spawns a single-file picker
    /// restricted to the supplied extension filters and, on macOS, persists a
    /// security-scoped bookmark so the sandbox grant survives restarts.
    /// </summary>
    private async Task<StorageFile> ShowFileOpenPicker(string buttonText, string[] filters)
    {
	    ILogService logger = _logService;

	    // No window owns the picker, as in the unit test host. Act as a cancel.
	    if (MainWindow == null)
	    {
		    logger.Log(LogLevel.Warn, "File picker not shown: there is no main window.");
		    return null;
	    }

		try
		{
			logger.Log(LogLevel.Info, $"Trying to open a file picker with filter: {string.Join(", ", filters)}");

#if WINDOWS && !HAS_UNO
			NewPickers.FileOpenPicker filePicker = new(MainWindow.AppWindow.Id)
			{
				CommitButtonText = buttonText,
				SuggestedStartLocation = NewPickers.PickerLocationId.DocumentsLibrary,
			};
			foreach (string filter in filters)
			{
				filePicker.FileTypeFilter.Add(filter);
			}

			var result = await filePicker.PickSingleFileAsync();
			StorageFile file = result == null ? null : await StorageFile.GetFileFromPathAsync(result.Path);
#else
			FileOpenPicker filePicker = new()
		    {
			    CommitButtonText = buttonText,
			    SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
		    };
			foreach (string filter in filters)
			{
				filePicker.FileTypeFilter.Add(filter);
			}

			//Init and spawn file picker
		    WinRT.Interop.InitializeWithWindow.Initialize(filePicker, WindowHandle);
			StorageFile file = await filePicker.PickSingleFileAsync();
#endif

			//Null check
			if (file == null)
			{
				logger.Log(LogLevel.Warn, "File picker returned null, this is because the user probably clicked cancel.");
				return null;
			}

			logger.Log(LogLevel.Info, $"Picked file {file.Path}");

            #if !HAS_UNO
                logger.Log(LogLevel.Info, $"Picked file attributes {file.Attributes}");
            #endif

			// Save a security-scoped bookmark so the sandbox grant persists across restarts
			if (OperatingSystem.IsMacOS())
			{
				var prefs = Ioc.Default.GetRequiredService<PreferenceService>();
				MacSecurityBookmarks.SaveBookmark(file.Path, prefs.Model.SecurityBookmarks, logger);
				await new PreferencesIo().WritePreferences(prefs.Model);
			}

			return file;
		}
	    catch (Exception e)
	    {
			//See below for possible exception cause.
		    // WinRT picker failures often carry an empty Message; the HResult names the cause.
		    logger.Log(LogLevel.Error, $"File picker error!, ex:{e.GetType().Name} 0x{e.HResult:X8} {e.Message} {e.StackTrace}");
		    throw;
	    }

    }
    /// <summary>
    /// Shows a file save as picker.
    /// </summary>
    /// <returns>A StorageFile object, of the file picked.</returns>
    public async Task<StorageFile> ShowFileSavePicker(string buttonText, string extension)
    {
	    ILogService logger = _logService;

		try
		{
			logger.Log(LogLevel.Info, $"Trying to save a file picker with extension: {extension}");

#if WINDOWS && !HAS_UNO
			NewPickers.FileSavePicker filePicker = new(MainWindow.AppWindow.Id)
			{
				CommitButtonText = buttonText,
				SuggestedStartLocation = NewPickers.PickerLocationId.DocumentsLibrary,
				DefaultFileExtension = extension,
				ShowOverwritePrompt = true,
			};

			filePicker.FileTypeChoices.Add("File", new List<string>() { extension });

			var result = await filePicker.PickSaveFileAsync();
			StorageFile file = null;
			if (result != null)
			{
				// The Windows App SDK save picker returns only a path; the callers write to a StorageFile.
				StorageFolder parent = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(result.Path));
				file = await parent.CreateFileAsync(Path.GetFileName(result.Path), CreationCollisionOption.OpenIfExists);
			}
#else
			FileSavePicker filePicker = new()
		    {
			    CommitButtonText = buttonText,
			    SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
#if !__IOS__ // Not implemented in Uno on iOS (UNO0001).
                DefaultFileExtension = extension,
#endif
            };

            filePicker.FileTypeChoices.Add("File", new List<string>() {extension });

            //Init and spawn file picker
            WinRT.Interop.InitializeWithWindow.Initialize(filePicker, WindowHandle);
			StorageFile file = await filePicker.PickSaveFileAsync();
#endif

			//Null check
			if (file == null)
			{
				logger.Log(LogLevel.Warn, "File picker returned null, this is because the user probably clicked cancel.");
				return null;
			}

			logger.Log(LogLevel.Info, $"Picked folder {file.Path}");

			// The Linux (xdg-desktop-portal) save dialog returns the name exactly as typed;
			// Windows and macOS add the extension themselves. Without this, "report" is
			// written as a PDF that no file manager recognizes.
			if (OperatingSystem.IsLinux())
			{
				file = await AddMissingExtensionAsync(file, extension, logger);
			}

			return file;
		}
	    catch (Exception e)
	    {
			//See below for possible exception cause.
		    logger.Log(LogLevel.Error, $"File picker error!, ex:{e.Message} {e.StackTrace}");
		    throw;
	    }

    }

    /// <summary>
    /// Returns <paramref name="path"/> with <paramref name="extension"/> (".pdf") added,
    /// unless it already ends with it (compared without regard to case).
    /// </summary>
    internal static string AppendMissingExtension(string path, string extension)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(extension) ||
            path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        return path + extension;
    }

    private static async Task<StorageFile> AddMissingExtensionAsync(StorageFile file, string extension,
        ILogService logger)
    {
        var picked = file.Path;
        var wanted = AppendMissingExtension(picked, extension);
        if (wanted == picked)
        {
            return file;
        }

        // The dialog asked about overwriting the name as typed, not this one, so never
        // replace an existing file the writer was not asked about. Keep the typed name instead.
        if (File.Exists(wanted))
        {
            logger.Log(LogLevel.Warn, $"{wanted} already exists, saving as {picked} without the extension.");
            return file;
        }

        await using (File.Create(wanted))
        {
        }

        // Remove the empty placeholder the picker may have created under the typed name.
        if (File.Exists(picked) && new FileInfo(picked).Length == 0)
        {
            File.Delete(picked);
        }

        logger.Log(LogLevel.Info, $"Added the missing {extension} extension: {wanted}");
        return await StorageFile.GetFileFromPathAsync(wanted);
    }

	/// <summary>
	/// Spawn a folder picker for the user to select a folder.
	/// </summary>
	/// <param name="buttonText">Text shown on the confirmation button</param>
	/// <param name="filter">Filter filetype?</param>
	/// <returns></returns>
    public async Task<StorageFolder> ShowFolderPicker(string buttonText = "Select folder", string filter = "*")
    {
		ILogService logger = _logService;

		try
	    {
		    logger.Log(LogLevel.Info, $"Trying to open a folder picker with filter:{filter}");
		    // Find a home for the new project
#if WINDOWS && !HAS_UNO
			// The Windows App SDK folder picker has no file type filter, so 'filter' is not used here.
			NewPickers.FolderPicker folderPicker = new(MainWindow.AppWindow.Id)
			{
				CommitButtonText = buttonText,
				SuggestedStartLocation = NewPickers.PickerLocationId.DocumentsLibrary,
			};

			var result = await folderPicker.PickSingleFolderAsync();
			StorageFolder folder = result == null ? null : await StorageFolder.GetFolderFromPathAsync(result.Path);
#else
		    FolderPicker folderPicker = new()
		    {
			    CommitButtonText = buttonText,
			    SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
				FileTypeFilter = { filter }
		    };

			//Initialize and show picker
		    WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, WindowHandle);
			StorageFolder folder = await folderPicker.PickSingleFolderAsync();
#endif

			//Null check
			if (folder == null)
			{
				logger.Log(LogLevel.Warn, "File picker returned null, this is because the user probably clicked cancel.");
				return null;
			}

			//Log it was successful
			logger.Log(LogLevel.Info, $"Picked folder {folder.Path}");
            #if !HAS_UNO
                logger.Log(LogLevel.Info, $"Picked folder attributes {folder.Attributes}");
            #endif

			// Save a security-scoped bookmark so the sandbox grant persists across restarts
			if (OperatingSystem.IsMacOS())
			{
				var prefs = Ioc.Default.GetRequiredService<PreferenceService>();
				MacSecurityBookmarks.SaveBookmark(folder.Path, prefs.Model.SecurityBookmarks, logger);
				await new PreferencesIo().WritePreferences(prefs.Model);
			}

			return folder;
	    }
	    catch (Exception e)
	    {
			//I'm not really sure how we can get an error with the folder picker
			//But I'm aware WinUI will throw an exception if the app is running
			//as administrator. (See microsoft/WindowsAppSDK #2504)
			logger.Log(LogLevel.Error, $"Folder picker error!, ex:{e.Message} {e.StackTrace}");
		    throw;
	    }

    }

    /// <summary>
    /// Prevents the user from resizing the window below a usable minimum.
    /// Uses WM_GETMINMAXINFO subclassing on Windows (hard minimum) and
    /// NSWindow.setMinSize: on macOS.
    /// Must be called after MainWindow.Activate() on both platforms.
    /// </summary>
    public void SetMinimumSize(Window window, int minWidthDip = 400, int minHeightDip = 600)
    {
#if WINDOWS && !HAS_UNO
        if (WindowHandle == IntPtr.Zero) return;
        var dpi = GetDpiForWindow(WindowHandle);
        float scale = dpi / 96f;
        _minWidthPx  = (int)(minWidthDip  * scale);
        _minHeightPx = (int)(minHeightDip * scale);
        _newWndProc  = MinSizeWndProc;
        _prevWndProc = SetWindowLongPtr(WindowHandle, GWLP_WNDPROC,
                           Marshal.GetFunctionPointerForDelegate(_newWndProc));
        if (_prevWndProc == IntPtr.Zero)
            _logService.Log(LogLevel.Warn, "SetMinimumSize (Windows): SetWindowLongPtr failed — minimum not enforced");
        else
            _logService.Log(LogLevel.Info,
                $"SetMinimumSize (Windows): {minWidthDip}x{minHeightDip} DIPs = {_minWidthPx}x{_minHeightPx} px (DPI={dpi}), WndProc subclassed");
#elif HAS_UNO
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            var nsApp    = ObjCRuntime.objc_msgSend(
                               ObjCRuntime.objc_getClass("NSApplication"),
                               ObjCRuntime.sel_registerName("sharedApplication"));
            var nsWindow = ObjCRuntime.objc_msgSend(nsApp,
                               ObjCRuntime.sel_registerName("mainWindow"));
            if (nsWindow == IntPtr.Zero)
            {
                _logService.Log(LogLevel.Info, "SetMinimumSize (macOS): mainWindow is nil, trying keyWindow");
                nsWindow = ObjCRuntime.objc_msgSend(nsApp, ObjCRuntime.sel_registerName("keyWindow"));
            }
            if (nsWindow == IntPtr.Zero)
            {
                // Neither mainWindow nor keyWindow is set yet (UNO startup timing).
                // Fall back to the first window in the application's window list.
                var windows = ObjCRuntime.objc_msgSend(nsApp, ObjCRuntime.sel_registerName("windows"));
                int count = windows != IntPtr.Zero
                    ? ObjCRuntime.objc_msgSend_int(windows, ObjCRuntime.sel_registerName("count"))
                    : 0;
                if (count > 0)
                {
                    nsWindow = ObjCRuntime.objc_msgSend_index(windows,
                        ObjCRuntime.sel_registerName("objectAtIndex:"), 0);
                    _logService.Log(LogLevel.Info, "SetMinimumSize (macOS): using windows[0] as fallback");
                }
            }
            if (nsWindow == IntPtr.Zero)
            {
                _logService.Log(LogLevel.Warn, "SetMinimumSize (macOS): no window found, minimum not enforced");
                return;
            }
            ObjCRuntime.objc_msgSend(nsWindow,
                ObjCRuntime.sel_registerName("setMinSize:"),
                new ObjCRuntime.CGSize(minWidthDip, minHeightDip));
            _logService.Log(LogLevel.Info, $"SetMinimumSize (macOS): {minWidthDip}x{minHeightDip}");
        }
        catch (Exception ex)
        {
            _logService.Log(LogLevel.Warn, $"SetMinimumSize (macOS) failed: {ex.Message}");
        }
#endif
    }

    /// <summary>
    /// Sets the window size in physical pixels (consistent across all platforms regardless of DPI)
    /// </summary>
    /// <param name="window">The Window to resize</param>
    /// <param name="desiredWidthPx">Desired width in physical pixels</param>
    /// <param name="desiredHeightPx">Desired height in physical pixels</param>
    public void SetWindowSize(Window window, double desiredWidthPx, double desiredHeightPx)
    {
        ILogService logger = _logService;

        if (window == null)
        {
            logger.Log(LogLevel.Warn, "SetWindowSize called with null window");
            return;
        }

        // iPadOS owns the size and the position of the window (full screen, Split View, Stage Manager).
        if (OperatingSystem.IsIOS())
        {
            return;
        }

        // Parameters are physical pixels - pass directly to AppWindow.Resize
        // This ensures consistent window size across all platforms regardless of DPI scaling
        int targetWidth = (int)desiredWidthPx;
        int targetHeight = (int)desiredHeightPx;

        // Clamp to available screen space to prevent window from exceeding display bounds
        var (maxWidth, maxHeight) = GetMaxWindowSize();
        if (maxWidth > 0 && maxHeight > 0)
        {
            const int margin = 50; // Leave room for window chrome/shadows
            int clampedWidth = Math.Min(targetWidth, maxWidth - margin);
            int clampedHeight = Math.Min(targetHeight, maxHeight - margin);

            if (clampedWidth != targetWidth || clampedHeight != targetHeight)
            {
                logger.Log(LogLevel.Warn,
                    $"Requested size {targetWidth}x{targetHeight} exceeds screen {maxWidth}x{maxHeight}, " +
                    $"clamping to {clampedWidth}x{clampedHeight}");
                targetWidth = clampedWidth;
                targetHeight = clampedHeight;
            }
        }

        logger.Log(LogLevel.Info,
            $"Setting window size: {targetWidth}x{targetHeight} physical pixels");

        window.AppWindow.Resize(new Windows.Graphics.SizeInt32
        {
            Width = targetWidth,
            Height = targetHeight
        });
    }

    /// <summary>
    /// Gets the maximum available window size based on the current display's work area.
    /// Returns (0,0) if unable to determine screen dimensions.
    /// </summary>
    /// <returns>Tuple of (maxWidth, maxHeight) in physical pixels</returns>
    private (int width, int height) GetMaxWindowSize()
    {
        ILogService logger = _logService;

#if WINDOWS && !HAS_UNO
        // Use SystemParametersInfo to get work area (excludes taskbar)
        if (SystemParametersInfo(SPI_GETWORKAREA, 0, out RECT work, 0))
        {
            int w = work.Right - work.Left;
            int h = work.Bottom - work.Top;
            logger.Log(LogLevel.Trace, $"GetMaxWindowSize: work area = {w}x{h}");
            return (w, h);
        }
        // Fallback to full screen metrics
        int screenW = GetSystemMetrics(SM_CXSCREEN);
        int screenH = GetSystemMetrics(SM_CYSCREEN);
        logger.Log(LogLevel.Trace, $"GetMaxWindowSize: screen metrics fallback = {screenW}x{screenH}");
        return (screenW, screenH);
#elif HAS_UNO
        try
        {
            var di = Windows.Graphics.Display.DisplayInformation.GetForCurrentView();
            // Uno 7's reference assembly flags these Uno0001, but the Skia runtime implements them
            // (Uno.WinRT DisplayInformation.skia.cs reads IDisplayInformationExtension).
#pragma warning disable Uno0001
            int w = (int)di.ScreenWidthInRawPixels;
            int h = (int)di.ScreenHeightInRawPixels;
#pragma warning restore Uno0001
            logger.Log(LogLevel.Trace, $"GetMaxWindowSize (Uno): screen = {w}x{h}");
            return (w, h);
        }
        catch (Exception ex)
        {
            logger.Log(LogLevel.Warn, $"GetMaxWindowSize: failed to get display info - {ex.Message}");
            return (0, 0); // No clamping if we can't get screen size
        }
#else
        return (0, 0);
#endif
    }

    private double TryGetScaleFactor(Window window)
    {
        ILogService logger = _logService;

#if WINDOWS && !HAS_UNO
        // WinAppSDK (net10.0-windows10.0.26100) - use P/Invoke
        var dpi = GetDpiForWindow(new IntPtr((long)window.AppWindow.Id.Value));
        double scaleFactor = dpi / 96.0;
        logger.Log(LogLevel.Trace, $"Scale factor from WinAppSDK P/Invoke: {scaleFactor:F2} (DPI: {dpi})");
        return scaleFactor;
#elif HAS_UNO
        // Uno Skia (net10.0-desktop on Windows/macOS) - try DisplayInformation
        try
        {
            var displayInfo = Windows.Graphics.Display.DisplayInformation.GetForCurrentView();
#pragma warning disable Uno0001 // implemented on Skia; see GetMaxWindowSize
            double scaleFactor = displayInfo.RawPixelsPerViewPixel;
#pragma warning restore Uno0001
            logger.Log(LogLevel.Trace, $"Scale factor from DisplayInformation: {scaleFactor:F2}");
            return scaleFactor;
        }
        catch (Exception ex)
        {
            logger.Log(LogLevel.Warn, $"Failed to get DisplayInformation: {ex.Message}");

            // Fallback to checking environment variable
            var envScale = Environment.GetEnvironmentVariable("UNO_DISPLAY_SCALE_OVERRIDE");
            if (double.TryParse(envScale, out double scale))
            {
                logger.Log(LogLevel.Info, $"Using UNO_DISPLAY_SCALE_OVERRIDE: {scale:F2}");
                return scale;
            }

            // Final fallback
            logger.Log(LogLevel.Info, "Using default scale factor: 1.0");
            return 1.0;
        }
#endif
    }

#if WINDOWS && !HAS_UNO
    // --- Minimum-size enforcement via WM_GETMINMAXINFO ---

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    private WndProcDelegate _newWndProc;
    private IntPtr _prevWndProc;
    private int _minWidthPx;
    private int _minHeightPx;

    private const int  GWLP_WNDPROC      = -4;
    private const uint WM_GETMINMAXINFO  = 0x0024;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private IntPtr MinSizeWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMinTrackSize.x = _minWidthPx;
            mmi.ptMinTrackSize.y = _minHeightPx;
            Marshal.StructureToPtr(mmi, lParam, false);
        }
        return CallWindowProc(_prevWndProc, hwnd, msg, wParam, lParam);
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    // P/Invoke declarations for CenterOnScreen
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out RECT pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    // Structures for Win32 API
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    // Constants for Win32 API
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SPI_GETWORKAREA = 0x0030;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
#endif

    // Helper methods for CenterOnScreen
    private static bool TryWmhCall(Window window, string methodName)
    {
#if HAS_UNO
        try
        {
            // Try to use Uno's WindowManagerHelper if available
            var wmhType = Type.GetType("Uno.UI.Xaml.WindowManagerHelper, Uno.UI");
            if (wmhType != null)
            {
                var instanceProp = wmhType.GetProperty("Instance");
                if (instanceProp != null)
                {
                    var helper = instanceProp.GetValue(null);
                    if (helper != null)
                    {
                        var method = helper.GetType().GetMethod(methodName);
                        if (method != null)
                        {
                            method.Invoke(helper, new object[] { window });
                            return true;
                        }
                    }
                }
            }
        }
        catch { }
#endif
        return false;
    }

    private static bool IsValidWin32Handle(IntPtr handle)
    {
        return handle != IntPtr.Zero && handle != new IntPtr(-1);
    }

    private static Microsoft.UI.Windowing.AppWindow GetAppWindow(Window window)
    {
        return window?.AppWindow;
    }

    public void CenterOnScreen(Window window)
    {
        ILogService logger = _logService;

        if (window == null)
        {
            logger.Log(LogLevel.Warn, "CenterOnScreen called with null window");
            return;
        }

        // iPadOS owns the position of the window. AppWindow.Move there put the content off the screen.
        if (OperatingSystem.IsIOS())
        {
            return;
        }

        logger.Log(LogLevel.Info, "Attempting to center window on screen");

        // 1) Uno helper (cross-platform) if present
        if (TryWmhCall(window, "Center"))
        {
            logger.Log(LogLevel.Info, "Window centered using Uno WindowManagerHelper");
            return;
        }

#if WINDOWS && !HAS_UNO
        // 2) WinAppSDK: center using monitor work area via Win32 P/Invoke
        if (IsValidWin32Handle(WindowHandle))
        {
            try
            {
                var hMon = MonitorFromWindow(WindowHandle, MONITOR_DEFAULTTONEAREST);
                MONITORINFO mi = new() { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref mi) && GetWindowRect(WindowHandle, out var rect))
                {
                    int winW = rect.Right - rect.Left;
                    int winH = rect.Bottom - rect.Top;
                    int workW = mi.rcWork.Right - mi.rcWork.Left;
                    int workH = mi.rcWork.Bottom - mi.rcWork.Top;

                    int x = mi.rcWork.Left + (workW - winW) / 2;
                    int y = mi.rcWork.Top + (workH - winH) / 2;

                    logger.Log(LogLevel.Trace, $"Centering window: size={winW}x{winH}, work area={workW}x{workH}, position={x},{y}");

                    SetWindowPos(WindowHandle, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_SHOWWINDOW);
                    logger.Log(LogLevel.Info, "Window centered using Win32 API");
                    return;
                }
            }
            catch (Exception ex)
            {
                logger.Log(LogLevel.Warn, $"Win32 centering failed: {ex.Message}");
            }
        }

        // 3) WinAppSDK fallback: compute work area via SPI, move via AppWindow
        try
        {
            RECT work;
            if (!SystemParametersInfo(SPI_GETWORKAREA, 0, out work, 0))
            {
                work = new RECT
                {
                    Left = 0,
                    Top = 0,
                    Right = GetSystemMetrics(SM_CXSCREEN),
                    Bottom = GetSystemMetrics(SM_CYSCREEN)
                };
                logger.Log(LogLevel.Trace, "Using screen dimensions as fallback work area");
            }

            var appWin = GetAppWindow(window);
            if (appWin != null)
            {
                var size = appWin.Size;  // Physical pixels (SizeInt32)

                // All values are in physical pixels - no conversion needed
                int winWidth = size.Width;   // Physical pixels
                int winHeight = size.Height; // Physical pixels

                int workW = work.Right - work.Left;  // Physical pixels
                int workH = work.Bottom - work.Top;  // Physical pixels

                int newX = work.Left + (workW - winWidth) / 2;
                int newY = work.Top + (workH - winHeight) / 2;

                // AppWindow.Move expects physical pixels
                appWin.Move(new Windows.Graphics.PointInt32 { X = newX, Y = newY });
                logger.Log(LogLevel.Info,
                    $"Window centered using AppWindow: size={winWidth}x{winHeight}px work={workW}x{workH}px position={newX},{newY}px");
                return;
            }
        }
        catch (Exception ex)
        {
            logger.Log(LogLevel.Warn, $"AppWindow centering failed: {ex.Message}");
        }
#endif

#if HAS_UNO
        try
        {
            var appWin = GetAppWindow(window);
            if (appWin != null)
            {
                // Get screen size in physical pixels (no DisplayArea API on UNO)
                var di = Windows.Graphics.Display.DisplayInformation.GetForCurrentView();
#pragma warning disable Uno0001 // implemented on Skia; see GetMaxWindowSize
                var scale = di.RawPixelsPerViewPixel; // e.g., 1.5 for 150%
                int screenWpx = (int)di.ScreenWidthInRawPixels;   // Physical pixels
                int screenHpx = (int)di.ScreenHeightInRawPixels;  // Physical pixels
#pragma warning restore Uno0001

                // AppWindow.Size is in physical pixels on Uno/Skia (same as WinAppSDK)
                int w = appWin.Size.Width;   // Physical pixels
                int h = appWin.Size.Height;  // Physical pixels

                // Center in physical pixels relative to (0,0)
                int x = Math.Max(0, (screenWpx - w) / 2);
                int y = Math.Max(0, (screenHpx - h) / 2);

                appWin.Move(new Windows.Graphics.PointInt32 { X = x, Y = y });

                logger.Log(LogLevel.Info,
                    $"Window centered (Uno): pos={x},{y}px size={w}×{h}px screen={screenWpx}×{screenHpx}px (scale={scale:F2})");
                return;
            }
        }
        catch (Exception ex)
        {
            logger.Log(LogLevel.Warn, $"Uno centering fallback failed: {ex.Message}");
        }
#endif



    }

    #region Com stuff for File/Folder pickers
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("EECDBF0E-BAE9-4CB6-A68E-9598E1CB57BB")]
    internal interface IWindowNative
    {
        IntPtr WindowHandle { get; }
    }

    [ComImport]
    [Guid("3E68D4BD-7135-4D10-8018-9FB6D9F33FA1")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInitializeWithWindow
    {
        void Initialize(IntPtr hwnd);
    }

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Auto, PreserveSig = true, SetLastError = false)]
    public static extern IntPtr GetActiveWindow();
    #endregion

    /// <summary>
    /// Shows an error message to the user that there's an issue
    /// with the app, and it needs to be reinstalled.
    /// </summary>
    public async void ShowResourceErrorMessage()
    {
        await new ContentDialog
        {
            XamlRoot = this.XamlRoot,
            Title = "Error loading resources",
            Content = "An error has occurred, please reinstall StoryCAD, your outlines will not be affected.",
            CloseButtonText = "Close",
            RequestedTheme = RequestedTheme
        }.ShowAsync();
        throw new MissingManifestResourceException();
    }
}
