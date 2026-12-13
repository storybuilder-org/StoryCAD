using System.Diagnostics;
using StoryCADLib.ViewModels.Tools;

namespace StoryCADLib.Services.Dialogs.Tools;

public sealed partial class PreferencesDialog : Page
{
    public PreferencesDialog()
    {
        InitializeComponent();
        DataContext = PreferencesVm;
        ShowInfo();
    }

    public PreferencesViewModel PreferencesVm => Ioc.Default.GetService<PreferencesViewModel>();
    public LogService Logger => Ioc.Default.GetRequiredService<LogService>();
    public AppState State => Ioc.Default.GetRequiredService<AppState>();
    public Windowing window => Ioc.Default.GetRequiredService<Windowing>();

    /// <summary>
    ///     Sets info text for changelog and dev menu
    /// </summary>
    private async void ShowInfo()
    {
        DevInfo.Text = Logger.SystemInfo();

        var logger = Ioc.Default.GetService<ILogService>();
        var appState = Ioc.Default.GetService<AppState>();
        Changelog.Text = await new Changelog(logger, appState).GetChangelogText();

        if (PreferencesVm.WrapNodeNames == TextWrapping.Wrap)
        {
            TextWrap.IsChecked = true;
        }
        else
        {
            TextWrap.IsChecked = false;
        }

        SearchEngine.SelectedIndex = (int)PreferencesVm.PreferredSearchEngine;

        //Dev Menu is only shown on unofficial builds
        if (!State.DeveloperBuild)
        {
            PivotView.TabItems.Remove(Dev);
        }
    }

    /// <summary>
    ///     Opens the Log Folder
    /// </summary>
    private void OpenLogFolder(object sender, RoutedEventArgs e)
    {
        // iPadOS has no shell that opens a folder. Later work: show the folder in the Files app.
        if (OperatingSystem.IsIOS())
        {
            return;
        }

        // A folder, not a URL, so this stays with the shell (Explorer, Finder, xdg-open).
        // "logs" is the name LogService writes; the case matters on Linux.
        Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Ioc.Default.GetRequiredService<AppState>().RootDirectory, "logs"),
            UseShellExecute = true, Verb = "open"
        });
    }

    /// <summary>
    ///     Handles the confirmed Delete My Data action from the Flyout.
    ///     Deletes backend + local data, shows result, exits on success.
    /// </summary>
    private async void DeleteMyData_Confirmed(object sender, RoutedEventArgs e)
    {
        // Close the flyout
        if (sender is Button btn && btn.Parent is StackPanel panel
            && panel.Parent is Flyout flyout)
        {
            flyout.Hide();
        }

        bool success = await PreferencesVm.DeleteMyDataAsync();

        if (success)
        {
            DeleteStatusText.Text = "Your data has been deleted. Thank you for using StoryCAD.";
            DeleteStatusText.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Green);
            await Task.Delay(2000);
            Application.Current.Exit();
        }
        else
        {
            DeleteStatusText.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Red);
            DeleteStatusText.Text = "Deletion failed. Please try again later, or contact support@storybuilder.org.";
        }
    }

    private void OnBackupPathSelected(object sender, string path)
    {
        PreferencesVm.BackupDirectory = path;
    }

    private void OnProjectPathSelected(object sender, string path)
    {
        PreferencesVm.ProjectDirectory = path;
    }

    /// <summary>
    ///     This function throws an error as it is used to test errors.
    /// </summary>
    private void ThrowException(object sender, RoutedEventArgs e)
    {
        throw new NotImplementedException(
            "This is a test exception thrown by the developer Menu and should be ignored.");
    }

    /// <summary>
    ///     This sets init to false, meaning the next time
    ///     StoryCAD is opened the PreferencesInitialization
    ///     page will be shown.
    /// </summary>
    private void SetInitToFalse(object sender, RoutedEventArgs e)
    {
        PreferencesVm.PreferencesInitialized = false;
    }

    /// <summary>
    ///     Refreshes developer stats such as sys info.
    /// </summary>
    public void RefreshDevStats(object sender, RoutedEventArgs e)
    {
        DevInfo.Text = Logger.SystemInfo();
    }

    /// <summary>
    ///     This toggles the status of preferences.TextWrapping
    /// </summary>
    private void ToggleWrapping(object sender, RoutedEventArgs e)
    {
        if ((sender as CheckBox).IsChecked == true)
        {
            PreferencesVm.WrapNodeNames = TextWrapping.Wrap;
        }
        else
        {
            PreferencesVm.WrapNodeNames = TextWrapping.NoWrap;
        }
    }


    /// <summary>
    ///     This is used to open social media links when
    ///     they clicked in the about page.
    /// </summary>
    private void OpenURL(object sender, RoutedEventArgs e)
    {
        //The launcher opens the default app for the
        //protocol i.e firefox for https:// and spark for mailto:
        string url = null;

        //Select URL based on tag of button that was clicked.
        switch ((sender as Button).Tag)
        {
            case "Mail":
                url = "mailto:support@storybuilder.org";
                break;
            case "Discord":
                url = "http://discord.gg/bpCyAQnWCa";
                break;
            case "Github":
                url = "https://github.com/storybuilder-org/StoryCAD";
                break;
            case "FaceBook":
                url = "https://www.facebook.com/StoryCAD";
                break;
            case "Twitter":
                url = "https://twitter.com/StoryCAD";
                break;
            case "Youtube":
                url = "https://www.youtube.com/@StoryCAD";
                break;
            case "Website":
                url = "https://storybuilder.org/";
                break;
        }

        //Launch relevant app (browser/mail client)
        if (url != null)
        {
            _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri(url));
        }
    }
}
