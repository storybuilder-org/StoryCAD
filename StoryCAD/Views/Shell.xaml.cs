using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.ViewManagement;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using CommunityToolkit.Mvvm.Messaging;
using StoryCADLib.Services.Messages;
using StoryCADLib.Helpers;
using StoryCADLib.Models.Tools;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.Services.Backup;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Dialogs;
using StoryCADLib.Services.Locking;
using StoryCADLib.Services.Logging;
using StoryCADLib.Services.MacMenuBar;
using StoryCADLib.Services.Ratings;
using StoryCADLib.ViewModels.SubViewModels;
using StoryCADLib.ViewModels.Tools;

namespace StoryCAD.Views;

public sealed partial class Shell : Page
{
    public LogService Logger;
    public CollaboratorFieldsViewModel CollaboratorFieldsVm { get; } = Ioc.Default.GetRequiredService<CollaboratorFieldsViewModel>();
    public PreferencesModel Preferences = Ioc.Default.GetRequiredService<PreferenceService>().Model;
    private CommandBarFlyout _contextFlyout;
    private TreeViewItem _rightTappedRow;
    private Brush _rightTappedRowBackground;
#if HAS_UNO
    private bool _addElementsFlyoutIsOpen;
    private bool _pointerInSubmenu;
    private bool _emptyTrashFlyoutIsOpen;
#endif

    public Shell()
    {
        try
        {
            InitializeComponent();
            AllowDrop = false;
            Logger = Ioc.Default.GetService<LogService>();
            DataContext = ShellVm;
            Ioc.Default.GetRequiredService<Windowing>().GlobalDispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            Loaded += Shell_Loaded;
            AppState.CurrentDocumentChanged += (_, __) => UpdateDocumentBindings();
            // Marshal to UI thread to prevent cross-thread deadlock when AutoSave fires this event
            SerializationLock.CanExecuteStateChanged += (_, __) =>
            {
                Windowing.GlobalDispatcher.TryEnqueue(() => ShellVm.RefreshAllCommands());
            };
        }
        catch (Exception ex)
        {
            // A shell initialization error is fatal
            Logger!.LogException(LogLevel.Error, ex, ex.Message);
            Logger.Flush();
            Application.Current.Exit(); // Win32
        }

        ShellVm.SplitViewFrame = SplitViewFrame;
        _contextFlyout = (CommandBarFlyout)ShellPage.Resources["AddStoryElementFlyout"];
        _contextFlyout.Closed += ContextFlyout_Closed;
        ShellVm.CurrentNodeChanged += (_, _) => QueueTreeHighlightSync();
        if (OperatingSystem.IsLinux() || OperatingSystem.IsWindows())
        {
            UsePcShortcutLabels();
        }
#if HAS_UNO
        // Issue #1323 Part 2: Pointer-tracked submenu for diagonal mouse movement on UNO Skia.
        //
        // Problem: UNO's Skia backend fires PointerEntered on sibling AppBarButtons when
        // the cursor moves diagonally from "Add Elements" toward a lower submenu item.
        // This causes UNO's internal logic to close the submenu prematurely.
        //
        // Solution: Track whether the pointer is inside the submenu via PointerEntered/
        // PointerExited on each MenuFlyoutItem. Cancel Closing while the pointer is in
        // the submenu. Also cancel the first Closing after open (before pointer reaches
        // the submenu) to handle the initial diagonal movement.
        // See issue #1323, WinUI #5617.
        if (_contextFlyout.SecondaryCommands[0] is AppBarButton addBtn
            && addBtn.Flyout is MenuFlyout mf)
        {
            mf.Closing += AddElementsFlyout_Closing;
            mf.Opened += (_, _) =>
            {
                _addElementsFlyoutIsOpen = true;
                _pointerInSubmenu = false;
            };
            mf.Closed += (_, _) =>
            {
                _addElementsFlyoutIsOpen = false;
                _pointerInSubmenu = false;
            };

            // Track pointer presence on each submenu item.
            foreach (var item in mf.Items)
            {
                item.PointerEntered += (s, e) => _pointerInSubmenu = true;
                item.PointerExited += (s, e) => _pointerInSubmenu = false;
                if (item is MenuFlyoutItem mfi)
                    mfi.Click += (s, e) => _pointerInSubmenu = false;
            }
        }

        // Attach Closing handler to Empty Trash flyout to prevent dismissal during pointer movement
        EmptyTrashFlyout.Closing += EmptyTrashFlyout_Closing;
        EmptyTrashFlyout.Opened += (_, _) => { _emptyTrashFlyoutIsOpen = true; };
        EmptyTrashFlyout.Closed += (_, _) => { _emptyTrashFlyoutIsOpen = false; };
#endif
    }

    /// <summary>
    /// The desktop head's XAML carries the Mac shortcut glyphs (not_win:Text), and that one
    /// binary also runs on Linux and Windows. Respell them there: "⌘S" as "Ctrl+S", "⌥F" as "Alt+F".
    /// </summary>
    private void UsePcShortcutLabels()
    {
        var buttons = ShellCommandBar.PrimaryCommands
            .Concat(ShellCommandBar.SecondaryCommands)
            .Concat(_contextFlyout.PrimaryCommands)
            .Concat(_contextFlyout.SecondaryCommands)
            .OfType<AppBarButton>();
        foreach (var button in buttons)
        {
            if (ToolTipService.GetToolTip(button) is string toolTip)
            {
                ToolTipService.SetToolTip(button, ShortcutText.ToPcShortcuts(toolTip));
            }

            if (button.Flyout is MenuFlyout menu)
            {
                UsePcShortcutLabels(menu.Items);
            }
        }
    }

    private static void UsePcShortcutLabels(IEnumerable<MenuFlyoutItemBase> items)
    {
        foreach (var item in items)
        {
            if (item is MenuFlyoutItem menuItem)
            {
                // Assign only when something changed, so a bound Text keeps its binding.
                var text = ShortcutText.ToPcShortcuts(menuItem.Text);
                if (text != menuItem.Text)
                {
                    menuItem.Text = text;
                }
            }
            else if (item is MenuFlyoutSubItem subMenu)
            {
                UsePcShortcutLabels(subMenu.Items);
            }
        }
    }

    public ShellViewModel ShellVm => Ioc.Default.GetService<ShellViewModel>();
    public Windowing Windowing => Ioc.Default.GetService<Windowing>();
    public OutlineViewModel OutlineVM => Ioc.Default.GetService<OutlineViewModel>();
    public AppState AppState => Ioc.Default.GetService<AppState>();

    private async void Shell_Loaded(object sender, RoutedEventArgs e)
    {
        Windowing.XamlRoot = XamlRoot;
        Ioc.Default.GetService<AppState>()!.StartUpTimer.Stop();

        // Entry points show only in a Collaborator build with Show Collaborator set (#1692).
        ShellVm.UpdateCollaboratorVisibility();

        // Initialize native macOS menu bar (no-op on Windows)
        Ioc.Default.GetRequiredService<MacMenuBarService>().Initialize();

        // macOS-only: hide the in-window Shell CommandBar when the user has
        // opted to rely on the native Mac menu bar instead.
        if (OperatingSystem.IsMacOS() && Preferences.HideShellCommandBarOnMac)
        {
            ShellCommandBar.Visibility = Visibility.Collapsed;
        }

        ShellVm.ShowHomePage();
        ShellVm.ShowConnectionStatus();
        Windowing.UpdateWindowTitle();
        if (!Ioc.Default.GetService<AppState>()!.EnvPresent &&
            !Preferences.HideKeyFileWarning)
        {
            await ShellVm.ShowDotEnvWarningAsync();
        }

        if (!await Ioc.Default.GetRequiredService<WebViewModel>().CheckWebViewState())
        {
            var autoSaveService = Ioc.Default.GetRequiredService<AutoSaveService>();
            var backupService = Ioc.Default.GetRequiredService<BackupService>();
            var logService = Ioc.Default.GetRequiredService<LogService>();
            using (var serializationLock = new SerializationLock(logService))
            {
                await Ioc.Default.GetRequiredService<WebViewModel>().ShowWebViewDialog();
            }
        }

        // The version-change check below and ShowAdminMessagesAsync both consume
        // StartupRecording's results, so wait for it here, behind a window that is
        // already up. Normally already complete.
        var backendService = Ioc.Default.GetService<BackendService>();
        if (backendService is not null)
        {
            await backendService.StartupRecordingTask;
        }

        //Shows changelog if the app has been updated since the last launch.
        if (Ioc.Default.GetRequiredService<AppState>().LoadedWithVersionChange)
        {
            Ioc.Default.GetService<PreferenceService>()!.Model.HideRatingPrompt =
                false; //rating prompt re-enabled on updates.
            var logger = Ioc.Default.GetService<ILogService>();
            var appState = Ioc.Default.GetService<AppState>();
            await new Changelog(logger, appState).ShowChangeLog();
        }

        if (Preferences.ShowStartupDialog)
        {
            ContentDialog cd = new()
            {
                Title = "Need help getting started?",
                Content = new HelpPage(),
                PrimaryButtonText = "Close"
            };
            await Ioc.Default.GetRequiredService<Windowing>().ShowContentDialog(cd);
        }

        await ShowAdminMessagesAsync();

        ShellVm.HandleSizeChanged(ShellPage.ActualWidth);

        //If StoryCAD was loaded from a .STBX File then instead of showing the file open menu
        //We will instead load the file instead.
        Logger.Log(LogLevel.Info, $"Filepath to launch {ShellVm.FilePathToLaunch}");
        if (ShellVm.FilePathToLaunch == null)
        {
            // Only show the file open menu if the preference is enabled
            if (Preferences.ShowFilePickerOnStartup)
            {
                await ShellVm.OutlineManager.OpenFileOpenMenu();
            }
        }
        else
        {
            await ShellVm.OutlineManager.OpenFile(ShellVm.FilePathToLaunch);
        }

        //Ask user for review if appropriate.
        var rateService = Ioc.Default.GetService<RatingService>();
        if (rateService!.AskForRatings())
        {
            rateService.OpenRatingPrompt();
        }

        // Track when the application is shutting down

        // Hook up the Closing event for cleanup before window destruction
        if (Windowing.MainWindow.AppWindow != null)
        {
            Windowing.MainWindow.AppWindow.Closing += OnMainWindowClosing;
        }

    }

    private bool _closingHandled;
    private bool _closeQuestionOpen;

    /// <summary>
    ///     Displays unread admin-to-user messages on launch as sequential
    ///     mandatory popups. Each acknowledgement marks the message read.
    ///     Mark-as-read is fire-and-forget — failure leaves the message
    ///     unread so it re-appears on next launch (per design).
    /// </summary>
    private async Task ShowAdminMessagesAsync()
    {
        var backend = Ioc.Default.GetService<BackendService>();
        if (backend is null || backend.UnreadMessages.Count == 0)
        {
            return;
        }

        var windowing = Ioc.Default.GetRequiredService<Windowing>();
        foreach (var msg in backend.UnreadMessages)
        {
            var dialog = new ContentDialog
            {
                Title = msg.Subject,
                Content = new AdminMessagePage(msg),
                PrimaryButtonText = "OK"
            };
            await windowing.ShowContentDialog(dialog);
            _ = backend.MarkMessageRead(msg.MessageId);
        }
    }

    /// <summary>
    ///     Handles the main window closing event. Calls ShellViewModel to perform cleanup.
    ///     Uses cancel-then-exit: on first fire, cancel the OS close so async cleanup
    ///     (telemetry flush, preferences save, document close) can actually finish on
    ///     platforms (e.g. macOS) where the OS otherwise kills the process immediately.
    ///     After cleanup, Application.Current.Exit() triggers a re-entrant call, and
    ///     the _closingHandled flag lets it through.
    /// </summary>
    private async void OnMainWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closingHandled) return;

        args.Cancel = true;

        // Ask "Save changes?" before any cleanup starts. On Cancel the window stays open
        // (issue #1636). A second click on Close while the question shows does nothing.
        if (_closeQuestionOpen) return;
        _closeQuestionOpen = true;
        bool exit;
        try
        {
            exit = await ShellVm.OutlineManager.ConfirmExitAsync();
        }
        catch (Exception ex)
        {
            Logger.LogException(LogLevel.Error, ex, "Error asking Save changes? on window close");
            exit = false;
        }
        finally
        {
            _closeQuestionOpen = false;
        }

        if (!exit) return;

        try
        {
            await ShellVm.OnApplicationClosing();
        }
        catch (Exception ex)
        {
            Logger.LogException(LogLevel.Error, ex, "Error during application closing");
        }
        finally
        {
            _closingHandled = true;
            Application.Current.Exit();
        }
    }

    /// <summary>
    ///     Makes the TreeView lose its selection when there is no corresponding main menu item.
    /// </summary>
    /// <remarks>But I don't know why...</remarks>
    private void SplitViewFrame_OnNavigated(object sender, NavigationEventArgs e)
    {
        (SplitViewFrame.Content as FrameworkElement)!.RequestedTheme = Windowing.RequestedTheme;
        SplitViewFrame.Background = Windowing.RequestedTheme == ElementTheme.Light
            ? new SolidColorBrush(Colors.White)
            : new SolidColorBrush(Colors.Black);
        if (!((FrameworkElement)SplitViewFrame.Content).BaseUri.ToString().Contains("HomePage"))
        {
            ((Page)SplitViewFrame.Content).Margin = new Thickness(0, 0, 0, 5);
        }

        // Collaborator #267: the page left has saved its edits by now.
        CollaboratorText.RemoveStale(AppState.CurrentDocument?.Model);
        CollaboratorFieldsVm.Show(e.Parameter as StoryElement);
    }

    /// <summary>
    ///     Collaborator #267: when the writer leaves a field, text they changed is no longer
    ///     Collaborator's. Queued, so that the field's own binding runs first.
    /// </summary>
    private void SplitViewFrame_OnLostFocus(object sender, RoutedEventArgs e)
    {
        if (CollaboratorFieldsVm.Visibility == Visibility.Collapsed)
            return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!SerializationLock.IsIdle)
                return;
            Ioc.Default.GetRequiredService<EditFlushService>().FlushCurrentEdits();
            CollaboratorFieldsVm.Refresh();
        });
    }

    /// <summary>
    ///     Navigates to the specified source page type.
    /// </summary>
    public bool Navigate(Type sourcePageType, object parameter = null)
    {
        return SplitViewFrame.Navigate(sourcePageType, parameter);
    }

    private void TreeViewItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true; // Stop event propagation to prevent recursion

        // Accent-mark the row the menu acts on until the menu closes (ContextFlyout_Closed).
        RestoreRightTappedRow();
        var item = (TreeViewItem)sender;
        _rightTappedRow = item;
        _rightTappedRowBackground = item.Background;
        item.Background = new SolidColorBrush(new UISettings().GetColorValue(UIColorType.Accent));

        AppState.RightTappedNode = (StoryNodeItem)item.DataContext;
        ShellVm.ShowFlyoutButtons();

        // Programmatically show the flyout on the clicked item
        _contextFlyout?.ShowAt(item, new FlyoutShowOptions
        {
            Position = e.GetPosition(item)
        });
    }

    /// <summary>
    ///     Updates the bindings when the document changes.
    ///     Called when AppState.CurrentDocument is set to refresh x:Bind bindings
    ///     for the tree views (CurrentView and TrashView) in the Shell UI.
    /// </summary>
    public void UpdateDocumentBindings()
    {
        Bindings.Update();
    }

    /// <summary>
    ///     Treat a treeview item as if it were a button
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="args"></param>
    private void TreeViewItem_Invoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        ShellVm.TreeViewNodeClicked(args.InvokedItem);
        args.Handled = true;
    }

    private void Search(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        ShellVm.OutlineManager.SearchNodes();
    }

    private void ClearNodes(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        ShellVm.ClearSearch();
    }

    private void ContextFlyout_Closed(object sender, object e)
    {
        RestoreRightTappedRow();
        // Escape or a click outside closes the menu without a command; later Alt keys and
        // Delete must act on the selected node, not this one. Low priority: a menu command
        // runs first and reads its target at its start (#1422 review).
        DispatcherQueue?.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () => AppState.RightTappedNode = null);
        // A right-click can move the TreeView's own selection to the clicked row; put the
        // highlight back on the node the content pane shows.
        QueueTreeHighlightSync();
    }

    private void RestoreRightTappedRow()
    {
        if (_rightTappedRow != null)
        {
            _rightTappedRow.Background = _rightTappedRowBackground;
            _rightTappedRow = null;
            _rightTappedRowBackground = null;
        }
    }

    /// <summary>
    ///     Runs SyncTreeHighlight on the UI thread after the current input has settled: the TreeView
    ///     updates its own selection after ItemInvoked and DragItemsCompleted return, and
    ///     TreeViewNodeClicked can be called off the UI thread.
    /// </summary>
    private void QueueTreeHighlightSync() => DispatcherQueue?.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, SyncTreeHighlight);

    /// <summary>
    ///     Highlights exactly one row: the node the content pane shows (AppState.CurrentNode).
    ///     Each root row sits outside any TreeView and each root's children are a separate
    ///     TreeView (see the drag-and-drop overview below), so clicking a root, a right-click,
    ///     a drag, or navigation done in code (add, convert, tools, view switch) left another
    ///     row selected (#1422). Container references are never kept: TreeView recycles them.
    /// </summary>
    private void SyncTreeHighlight()
    {
        var current = AppState.CurrentNode;
        foreach (var element in TreeRows(TreePanel))
        {
            try
            {
                if (element is TreeView tree)
                {
                    var target = current != null && TreeHolds(tree, current) ? current : null;
                    // A moved node is removed and re-inserted: SelectedItem can still name it while
                    // its new row is not selected, so check the row too and reassign if needed.
                    var row = target == null ? null : tree.ContainerFromItem(target) as TreeViewItem;
                    if (!ReferenceEquals(tree.SelectedItem, target) || (row != null && !row.IsSelected))
                    {
                        tree.SelectedItem = null;
                        tree.SelectedItem = target;
                    }

                    // A right-click menu or a drop captures the pointer, so the row under it never
                    // leaves its PointerOver state and stays grey after the menu closes or the drop
                    // ends. Put every realized row back in its resting state (#1422, 2026-11-01).
                    foreach (var tvi in RowContainers(tree))
                    {
                        var selected = target != null && ReferenceEquals(tree.ItemFromContainer(tvi), target);
                        if (tvi.IsSelected != selected)
                        {
                            tvi.IsSelected = selected;
                        }

                        VisualStateManager.GoToState(tvi, selected ? "Selected" : "Normal", false);
                    }
                }
                else if (element is TreeViewItem rootRow)
                {
                    rootRow.IsSelected = current != null && ReferenceEquals(rootRow.DataContext, current);
                    VisualStateManager.GoToState(rootRow, rootRow.IsSelected ? "Selected" : "Normal", false);
                }
            }
            catch (Exception ex)
            {
                Logger.LogException(LogLevel.Warn, ex, "SyncTreeHighlight failed for one tree.");
            }
        }
    }

    /// <summary>Root rows and TreeViews under the navigation pane; does not descend into a TreeView.</summary>
    private bool TreeHasFocus()
    {
        for (var d = FocusManager.GetFocusedElement(XamlRoot) as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (ReferenceEquals(d, TreePanel))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<TreeViewItem> RowContainers(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TreeViewItem tvi)
            {
                yield return tvi;
            }

            foreach (var found in RowContainers(child))
            {
                yield return found;
            }
        }
    }

    private static IEnumerable<FrameworkElement> TreeRows(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TreeView or TreeViewItem)
            {
                yield return (FrameworkElement)child;
                continue;
            }

            foreach (var found in TreeRows(child))
            {
                yield return found;
            }
        }
    }

    private static bool TreeHolds(TreeView tree, StoryNodeItem node)
    {
        if (tree.ItemsSource is not IEnumerable<StoryNodeItem> items)
        {
            return false;
        }

        for (var n = node; n != null; n = n.Parent)
        {
            if (items.Contains(n))
            {
                return true;
            }
        }

        return false;
    }

    private void ShellPage_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ShellVm.HandleSizeChanged(e.NewSize.Width);
    }

    /* Drag-and-drop overview
       - Root nodes are rendered by an ItemsRepeater as standalone TreeViewItems.
         They only handle tap or right-tap via RootClick and perform no pointer tracking.

       - Each root hosts a nested TreeView bound to its Children. The TreeView has
         CanReorderItems enabled so the control handles dragging internally.

       - NavigationTree_DragItemsCompleted runs after a drop to update the moved
         item's parent in the story model.
    */

    /// <summary>
    ///     Ran when root nodes are clicked.
    ///     This is because you can't attach the TreViewItem_Invoked event
    ///     to the root nodes as they are not within a tree view,
    ///     so this just forwards the click so it can run normally.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void RootClick(object s, RoutedEventArgs e) =>
        ShellVm.TreeViewNodeClicked((s as FrameworkElement).DataContext);

    /// <summary>
    ///     Makes a root row ignore presses on its expand/collapse area. A root row is a TreeViewItem outside
    ///     any TreeView (see the drag-and-drop overview above), and WinUI's handler for a press on
    ///     that area reads the item's TreeViewNode without a null check. Outside a TreeView the node
    ///     is null, so a click there crashed the app with 0xC0000005 (#1602). Root rows never expand
    ///     or collapse; their children always show in the nested TreeView.
    /// </summary>
    private void RootItem_Loaded(object sender, RoutedEventArgs e)
    {
        // Hit testing only: collapsing the area changed the row's layout and the root's
        // right-click menu stopped opening.
        if (sender is TreeViewItem item && FindDescendant(item, "ExpandCollapseChevron") is UIElement chevron)
        {
            chevron.IsHitTestVisible = false;
        }
    }

    private static DependencyObject FindDescendant(DependencyObject parent, string name)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is FrameworkElement { Name: var childName } && childName == name)
            {
                return child;
            }

            if (FindDescendant(child, name) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    ///     This updates the parent of a node in a drag and drop to correctly update backing store (story model)
    ///     when the parent of the item being moved is supposed to be the root of the tree view.
    /// </summary>
    private void NavigationTree_DragItemsCompleted(TreeView sender, TreeViewDragItemsCompletedEventArgs args)
    {
        try
        {
            //Block all other operations
            if (args.DropResult != DataPackageOperation.Move)
            {
                return;
            }

            //Update parent field of item in storymodel so it's correct
            var movedItem = (StoryNodeItem)args.Items[0];
            var parent = args.NewParentItem as StoryNodeItem;

            // If parent is null, use the CurrentView view's root node
            if (parent == null)
            {
                var storyModel = Ioc.Default.GetService<AppState>()!.CurrentDocument!.Model;
                if (storyModel?.CurrentView?.Count > 0)
                {
                    //This gets the parent grid containing the tree's data context
                    //this will be the correct root in the cases where there are
                    //multiple roots in view (i.e. explorer view has the overview and trash)
                    var root = (sender.Parent as FrameworkElement).DataContext;
                    movedItem.Parent = (StoryNodeItem)root;
                }
            }
            else
            {
                movedItem.Parent = parent;
            }

            // A drop changes the outline; the pencil turns red until it is saved (#1422).
            WeakReferenceMessenger.Default.Send(new IsChangedMessage(true));
        }
        catch (Exception ex)
        {
            Logger.LogException(LogLevel.Error, ex, "Error during drag and drop operation.");
        }
        finally
        {
            // The drag moves the TreeView's selection to the dragged row; the content pane did not change.
            QueueTreeHighlightSync();
        }
    }

    /// <summary>
    /// Centralized keyboard shortcut handler using KeyboardHelper for cross-platform support.
    /// This replaces individual KeyboardAccelerator elements in XAML.
    /// </summary>
    private void ShellPage_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        try
        {
            // Don't process keyboard shortcuts if the event has already been handled
            // by a child element (like a text box or context menu)
            if (e.Handled)
            {
                return;
            }

            var ctrl = KeyboardHelper.IsControlPressed();
            var shift = KeyboardHelper.IsShiftPressed();
            var alt = KeyboardHelper.IsAltPressed();

            // On macOS, the native menu bar handles Cmd+key shortcuts.
            // Skip Ctrl/Cmd shortcuts here to avoid double-firing.
            bool macMenuHandlesCtrl = OperatingSystem.IsMacOS() && ctrl;

            // Global shortcuts that work regardless of focus (file operations, etc.)
            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.O)
            {
                ShellVm.OpenFileOpenMenuCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.S)
            {
                ShellVm.SaveFileCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && shift && !alt && e.Key == VirtualKey.S)
            {
                ShellVm.SaveAsCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.B)
            {
                ShellVm.CreateBackupCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Don't process element-specific shortcuts if focus is in a text input control
            if (e.OriginalSource is TextBox || e.OriginalSource is RichEditBox ||
                e.OriginalSource is AutoSuggestBox || e.OriginalSource is PasswordBox)
            {
                return;
            }

            // Add Menu shortcuts (Alt+Letter)
            // Note: On macOS, Option+Letter normally produces special characters (e.g., ñ, ß).
            // UNO Platform's Skia backend may intercept these before the OS does.
            // If Alt+Letter shortcuts don't work on macOS, consider Ctrl+Shift+Letter alternatives.
            if (!ctrl && !shift && alt && e.Key == VirtualKey.F && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddFolderCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.A && ShellVm.NarratorVisibility == Visibility.Visible)
            {
                ShellVm.AddSectionCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.P && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddProblemCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.C && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddCharacterCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.L && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddSettingCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.S && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddSceneCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.W && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddWebCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.N && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddNotesCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!ctrl && !shift && alt && e.Key == VirtualKey.B && ShellVm.ExplorerVisibility == Visibility.Visible)
            {
                ShellVm.AddStoryWorldCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Delete key (no modifiers)
            // Only from the tree: Delete on a check box or list in the content pane trashed the
            // shown element once commands fell back to the selected node (#1422 review).
            if (!ctrl && !shift && !alt && e.Key == VirtualKey.Delete && ShellVm.ExplorerVisibility == Visibility.Visible
                && (AppState.RightTappedNode != null || TreeHasFocus()))
            {
                ShellVm.RemoveStoryElementCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Exit shortcut (Cmd+Q on macOS, Ctrl+Q on Windows)
            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.Q)
            {
                ShellVm.ExitCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Tools Menu shortcuts
            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.N)
            {
                ShellVm.NarrativeToolCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.M)
            {
                ShellVm.MasterPlotsCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.D)
            {
                ShellVm.DramaticSituationsCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.L)
            {
                ShellVm.StockScenesCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.K)
            {
                ShellVm.KeyQuestionsCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Reports Menu shortcuts
            // Ctrl+P: Print Reports on Windows, PDF Export on macOS (Print is unsupported on macOS)
#if HAS_UNO_WINUI
            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.P)
            {
                ShellVm.PrintReportsCommand.Execute(null);
                e.Handled = true;
                return;
            }
#else
            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.P)
            {
                ShellVm.ExportReportsToPdfCommand.Execute(null);
                e.Handled = true;
                return;
            }
#endif

            if (!macMenuHandlesCtrl && ctrl && shift && !alt && e.Key == VirtualKey.P)
            {
                ShellVm.ExportReportsToPdfCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == VirtualKey.R)
            {
                ShellVm.ScrivenerReportsCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Preferences shortcut (Ctrl+, / ⌘,)
            if (!macMenuHandlesCtrl && ctrl && !shift && !alt && e.Key == (VirtualKey)188)
            {
                ShellVm.PreferencesCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // Help shortcut
            if (!ctrl && !shift && !alt && e.Key == VirtualKey.F1)
            {
                ShellVm.HelpCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }
        catch (Exception ex)
        {
            Logger?.LogException(LogLevel.Error, ex, "Error handling keyboard shortcut");
        }
    }

#if HAS_UNO
    /// <summary>
    /// Keeps the Add Elements submenu open while the pointer is inside it.
    /// Cancels spurious Closing events from UNO Skia's sibling PointerEntered handling.
    /// Also cancels the first close after opening to cover the initial diagonal movement
    /// before the pointer reaches the submenu.
    /// See issue #1323, WinUI #5617.
    /// </summary>
    private void AddElementsFlyout_Closing(object sender, FlyoutBaseClosingEventArgs args)
    {
        if (_pointerInSubmenu || _addElementsFlyoutIsOpen)
        {
            args.Cancel = true;
            _addElementsFlyoutIsOpen = false;
        }
    }

    /// <summary>
    /// Prevents the Empty Trash confirmation flyout from dismissing when the pointer
    /// moves from the button to the flyout popup. Cancels the first close attempt after
    /// the flyout opens, allowing the pointer to reach the content.
    /// </summary>
    private void EmptyTrashFlyout_Closing(object sender, FlyoutBaseClosingEventArgs args)
    {
        // If the flag is set, this is the first close attempt (pointer exiting button)
        // Cancel it to allow pointer to reach the flyout content
        if (_emptyTrashFlyoutIsOpen)
        {
            args.Cancel = true;
            _emptyTrashFlyoutIsOpen = false; // Next close attempt will proceed normally
        }
        // Otherwise, allow the close (user clicked outside, pressed Escape, or clicked button)
    }
#endif
}
