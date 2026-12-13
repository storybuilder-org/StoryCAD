using System.Diagnostics;
using StoryCADAutomation.Driver;
using StoryCADAutomation.Scripting;

namespace StoryCADAutomation.Interpreting;

/// <summary>
///     Executes a parsed script against <see cref="IUiDriver" />: one handler per verb, verb
///     dispatch only — waits, patterns, and choreography live in the driver, and the handler
///     picks the realization (design, Components). No UIA or FlaUI type appears here (the
///     macOS-seam rule); a future macOS driver runs the same interpreter unchanged.
/// </summary>
public sealed class ScriptInterpreter
{
    /// <summary>
    ///     The close verb is the File > Exit path (design, Session verbs). Leaf id from the
    ///     #1420 inventory: Shell.xaml's ExitMenuItem under FileMenuButton; the driver's menu
    ///     choreography opens the parent.
    /// </summary>
    private const string ExitMenuItemId = "ExitMenuItem";

    /// <summary>
    ///     The single built-in substitution: the runner's per-run scratch directory. Not a
    ///     variable system (design, First script).
    /// </summary>
    private const string ScratchToken = "{scratch}";

    /// <summary>The Collaborator element picker's list (StoryCADLib/Collaborator/Views/ElementPicker.xaml).</summary>
    private const string PickerListId = "CollabPickerList";

    /// <summary>The ContentDialog template's primary button; on the element picker it reads "Select".</summary>
    private const string DialogPrimaryButtonId = "PrimaryButton";

    /// <summary>
    ///     The most pickers one pick line answers. The longest gather in WorkflowRegistry asks
    ///     four inputs; a picker that keeps coming back must fail the step, not loop forever.
    /// </summary>
    internal const int MaxPickers = 10;

    /// <summary>How long `expect ... text` waits for the expected value (the design's 5 s implicit wait).</summary>
    private static readonly TimeSpan ExpectTextTimeout = TimeSpan.FromSeconds(5);

    private readonly Func<IUiDriver> _launchDriver;
    private readonly InterpreterOptions _options;

    /// <param name="launchDriver">
    ///     Launch realization for the launch verb; the runner binds app path and driver
    ///     options here (launching is backend-specific and stays off the driver interface).
    /// </param>
    public ScriptInterpreter(Func<IUiDriver> launchDriver, InterpreterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(launchDriver);
        _launchDriver = launchDriver;
        _options = options ?? new InterpreterOptions();
    }

    /// <summary>
    ///     The live driver once launch has run. The interpreter never tears it down: the
    ///     runner owns teardown because it collects the app's NLog files and failure
    ///     diagnostics from scratch before the sweep (design, Reports).
    /// </summary>
    public IUiDriver? Driver { get; private set; }

    /// <summary>
    ///     Runs the script front to back. Default policy is abort-on-first-failure with the
    ///     remaining statements reported skipped (design, Failure policy); cancellation (the
    ///     runner's Ctrl+C path) also skips the remainder, checked between statements — a
    ///     statement mid-wait finishes its own timeout first.
    /// </summary>
    public ScriptRunResult Execute(ScriptParseResult script, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (!script.Success)
        {
            throw new ArgumentException(
                "Refusing to execute a script with parse errors (exit 2 before any launch).",
                nameof(script));
        }

        var outcomes = new List<StatementOutcome>(script.Statements.Count);
        string? currentStep = null;
        var aborted = false;
        var skipToNextStep = false;
        var replaying = _options.FromStep is not null;
        foreach (var statement in script.Statements)
        {
            // --keep-going resumes at the next step, not the next statement: the rest of a failed
            // step would act on the wrong screen (#1421 review M6, design Failure policy).
            if (skipToNextStep && statement.Verb == ScriptVerb.Step)
            {
                skipToNextStep = false;
            }

            if (replaying && statement.Verb == ScriptVerb.Step && statement.Text == _options.FromStep)
            {
                replaying = false;
            }

            // A screenshot costs about 1.8 s (Tutorial-Creating-a-Story.scs, 2026-11-29 VM runs:
            // 235 s with its 53 screenshots, 140 s for the same steps in Tutorial-Video.scs).
            if (aborted || skipToNextStep || cancellation.IsCancellationRequested ||
                (replaying && statement.Verb is ScriptVerb.Screenshot or ScriptVerb.ScreenshotDialog))
            {
                Emit(outcomes, new StatementOutcome(
                    statement, StatementStatus.Skipped, currentStep, DateTimeOffset.UtcNow, TimeSpan.Zero, null));
                continue;
            }

            var started = DateTimeOffset.UtcNow;
            var stopwatch = Stopwatch.StartNew();
            Exception? failure = null;
            try
            {
                currentStep = ExecuteStatement(statement, currentStep);
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            Emit(outcomes, new StatementOutcome(
                statement,
                failure is null ? StatementStatus.Passed : StatementStatus.Failed,
                currentStep, started, stopwatch.Elapsed, failure));

            if (failure is not null)
            {
                _options.Log($"FAIL line {statement.Line}: {statement.Source} :: {failure.Message}");
                CaptureFailure(statement.Line);
                aborted = !ShouldContinueAfter(statement, failure);
                skipToNextStep = !aborted && _options.KeepGoing;
            }
        }

        // The last step ends with the script: its narration and hold still play out.
        if (!aborted && !cancellation.IsCancellationRequested)
        {
            _options.Profile.EndStep();
        }

        return new ScriptRunResult { ScriptName = script.ScriptName, Outcomes = outcomes };
    }

    /// <summary>
    ///     The text of the step that --from names: its whole text, or its id before the colon
    ///     ("TC-026" for "TC-026: Save the outline"). Null when no step matches.
    /// </summary>
    public static string? FindFromStep(ScriptParseResult script, string from)
        => script.Statements
            .Where(s => s.Verb == ScriptVerb.Step && s.Text is not null)
            .Select(s => s.Text!)
            .FirstOrDefault(text => text == from || text.StartsWith(from + ":", StringComparison.Ordinal));

    private void Emit(List<StatementOutcome> outcomes, StatementOutcome outcome)
    {
        outcomes.Add(outcome);
        _options.OnStatement?.Invoke(outcome);
    }

    private bool ShouldContinueAfter(ScriptStatement statement, Exception failure)
    {
        // Session-fatal failures end the run under every policy: after app death or a failed
        // launch there is nothing left to drive (design, Failure policy).
        if (failure is AutomationLaunchException or AutomationStepException { AppExited: true })
        {
            return false;
        }

        if (_options.KeepGoing)
        {
            return true;
        }

        return IsAssertion(statement.Verb) && _options.Profile.ContinueOnAssertionFailure;
    }

    /// <summary>Runs the profile's approach (a cursor glide in presentation) and returns the driver.</summary>
    private IUiDriver Approach(ElementAddress target)
    {
        var d = RequireDriver();
        _options.Profile.Approach(d, target);
        return d;
    }

    private static bool IsAssertion(ScriptVerb verb) => verb is
        ScriptVerb.ExpectExists or ScriptVerb.ExpectText or ScriptVerb.ExpectEnabled or
        ScriptVerb.ExpectDisabled or ScriptVerb.ExpectExpanded or ScriptVerb.ExpectCollapsed or ScriptVerb.ExpectOffscreen or ScriptVerb.ExpectGone or ScriptVerb.ExpectTreeContains or ScriptVerb.ExpectWindow or
        ScriptVerb.ExpectNo or ScriptVerb.ExpectExit;

    /// <summary>Dispatches one statement; returns the (possibly updated) current step name.</summary>
    private string? ExecuteStatement(ScriptStatement s, string? currentStep)
    {
        switch (s.Verb)
        {
            case ScriptVerb.Script:
                _options.Log($"script: {s.Text}");
                return currentStep;
            case ScriptVerb.Step:
                // The wait for the step before this one runs here, so the report charges it to this line.
                _options.Profile.BeginStep(s.Seconds ?? 0);
                _options.Log($"step: {s.Text}");
                return s.Text;

            case ScriptVerb.Launch:
                if (Driver is not null)
                {
                    throw new AutomationStepException("launch may run only once per script; the app is already running.");
                }

                Driver = _launchDriver();
                return currentStep;
            case ScriptVerb.Close:
                {
                    var d = RequireDriver();
                    d.InvokeMenuItem(ElementAddress.FromAutomationId(ExitMenuItemId), Openers(ExitMenuItemId));
                    if (!d.WaitForExit(_options.ExitTimeout))
                    {
                        throw new AutomationStepException(
                            $"the app did not exit within {_options.ExitTimeout.TotalSeconds:0}s of File > Exit; " +
                            "close expects no unsaved changes (design, Session verbs).");
                    }

                    RequireCleanExitCode(d);
                    return currentStep;
                }

            case ScriptVerb.ExpectExit:
                {
                    var d = RequireDriver();
                    if (!d.WaitForExit(_options.ExitTimeout))
                    {
                        throw new AutomationStepException(
                            $"the app process was still running after {_options.ExitTimeout.TotalSeconds:0}s.");
                    }

                    RequireCleanExitCode(d);
                    return currentStep;
                }

            case ScriptVerb.Click:
                // A control below the visible part of its pane (a long Collaborator workflow list,
                // the Review Each Skip button) is found but off-screen, and readiness refuses it;
                // scroll it into view first, as a user scrolls (#1422). A target not found yet is
                // left to the click's own readiness wait and message.
                try
                {
                    RequireDriver().ScrollIntoView(s.Target!, TimeSpan.FromSeconds(1));
                }
                catch (AutomationException)
                {
                }

                if (s.Pointer)
                {
                    _options.Profile.Approach(RequireDriver(), s.Target!);
                    RequireDriver().ClickPointer(s.Target!);
                }
                else
                {
                    _options.Profile.Click(RequireDriver(), s.Target!);
                }

                return currentStep;
            case ScriptVerb.DoubleClick:
                RequireDriver().DoubleClickPointer(s.Target!);
                return currentStep;
            case ScriptVerb.RightClick:
                RequireDriver().RightClickPointer(s.Target!);
                return currentStep;
            case ScriptVerb.Drag:
                RequireDriver().Drag(s.Target!, s.DragTarget!);
                return currentStep;
            case ScriptVerb.Press:
                RequireDriver().PressChord(s.Text!);
                return currentStep;
            case ScriptVerb.Type:
                _options.Profile.Type(RequireDriver(), s.Text!);
                return currentStep;
            case ScriptVerb.Focus:
                Approach(s.Target!).Focus(s.Target!);
                return currentStep;

            case ScriptVerb.Set:
                _options.Profile.Set(RequireDriver(), s.Target!, s.Text!);
                return currentStep;
            case ScriptVerb.Select:
                Approach(s.Target!).SelectItem(s.Target!, s.Text!);
                return currentStep;
            case ScriptVerb.Toggle:
                Approach(s.Target!).Toggle(s.Target!, s.On!.Value);
                return currentStep;

            case ScriptVerb.OpenNode:
                Approach(s.Target!).ActivateTreeRow(s.Target!.Value);
                return currentStep;
            case ScriptVerb.Expand:
                Approach(s.Target!).Expand(s.Target!);
                return currentStep;
            case ScriptVerb.Collapse:
                Approach(s.Target!).Collapse(s.Target!);
                return currentStep;
            case ScriptVerb.Menu:
                ExecuteMenu(s);
                return currentStep;
            case ScriptVerb.ContextMenu:
                {
                    // Right-click is always real pointer (context menus need it), then the flyout
                    // path walks by item name: sub-items expand, the leaf invokes.
                    var d = RequireDriver();
                    d.RightClickPointer(s.Target!);
                    WalkFlyoutPath(d, s.Text!.Split('/'));
                    d.CloseContextFlyout();
                    return currentStep;
                }

            case ScriptVerb.Tab:
                // TabViewItem realizes selection via SelectionItem; id preferred, header text fallback.
                {
                    var tab = s.Target ?? ElementAddress.FromName(s.Text!);
                    // A tab past the edge of a narrow tab strip is off-screen until the strip
                    // scrolls (Core_Navigation CN-003, #1422).
                    RequireDriver().ScrollIntoView(tab);
                    Approach(tab).Select(tab);
                    return currentStep;
                }

            case ScriptVerb.SaveFileDialog:
                {
                    var d = RequireDriver();
                    d.CompleteSaveFileDialog(ResolveScratchPath(s.Text!, d.ScratchDirectory));
                    return currentStep;
                }

            case ScriptVerb.OpenFileDialog:
                {
                    var d = RequireDriver();
                    d.CompleteOpenFileDialog(ResolveScratchPath(s.Text!, d.ScratchDirectory));
                    return currentStep;
                }

            case ScriptVerb.Dialog:
                {
                    // Invoke inside the named dialog only (review M4); the profile only moves the cursor.
                    var d = RequireDriver();
                    if (s.IfShown)
                    {
                        try
                        {
                            d.WaitForWindowTitle(s.Text!);
                        }
                        catch (AutomationException)
                        {
                            _options.Log($"dialog \"{s.Text}\" did not open; nothing to click.");
                            return currentStep;
                        }
                    }

                    _options.Profile.ApproachInWindow(d, s.Text!, s.Target!);
                    d.InvokeInWindow(s.Text!, s.Target!);
                    return currentStep;
                }

            case ScriptVerb.Pick:
                ExecutePick(s);
                return currentStep;

            case ScriptVerb.Wait when s.Gone:
                // A run's progress text going away is its end (#1422); the long timeout covers a run.
                // Wait for it to show first: a run that has not started yet has no progress text,
                // and the wait would end before the run began.
                try
                {
                    RequireDriver().WaitUntilFound(s.Target!);
                }
                catch (AutomationException)
                {
                    _options.Log($"wait: {s.Target} did not appear; waiting for it to be gone anyway.");
                }

                if (s.Condense)
                {
                    _options.Profile.Condense(() => RequireDriver().WaitUntilGone(s.Target!, _options.CondenseTimeout));
                }
                else
                {
                    RequireDriver().WaitUntilGone(s.Target!, _options.CondenseTimeout);
                }

                return currentStep;
            case ScriptVerb.Wait when s.Condense:
                // A long wait; the presentation profile records it so the video can cut it (#1626).
                _options.Profile.Condense(() =>
                    RequireDriver().WaitUntilReady(s.Target!, ReadinessRequirement.Interactive, _options.CondenseTimeout));
                return currentStep;
            case ScriptVerb.Wait:
                // Explicit wait beyond the implicit one; same readiness bar, no pattern demand.
                RequireDriver().WaitUntilReady(s.Target!, ReadinessRequirement.Interactive);
                return currentStep;
            case ScriptVerb.WaitWindow:
                RequireDriver().WaitForWindowTitle(s.Text!);
                return currentStep;
            case ScriptVerb.Pause:
                {
                    var scaled = _options.Profile.ScalePause(s.Seconds!.Value);
                    if (scaled > TimeSpan.Zero)
                    {
                        Thread.Sleep(scaled);
                    }

                    return currentStep;
                }

            case ScriptVerb.ExpectExists:
                // Assertions use the found-only wait: they check state, never usability
                // (design, Verb set v1).
                RequireDriver().WaitUntilFound(s.Target!);
                return currentStep;
            case ScriptVerb.ExpectText:
                {
                    // Polls, because text often changes after the action that caused it: the status
                    // bar shows the previous message for a moment after a save. Reads the Value or
                    // Text pattern, else the UIA Name, which is how a TextBlock exposes its text
                    // (#1421 review M5).
                    var d = RequireDriver();
                    var expected = NormalizeText(s.Text);
                    var polling = Stopwatch.StartNew();
                    while (true)
                    {
                        var state = d.WaitUntilFound(s.Target!);
                        var actual = state.Text ?? state.Name; // an empty field reads empty, not as its label (#1422)
                        if (string.Equals(NormalizeText(actual), expected, StringComparison.Ordinal))
                        {
                            return currentStep;
                        }

                        if (polling.Elapsed >= ExpectTextTimeout)
                        {
                            throw new AutomationStepException(
                                $"{s.Target} text is \"{actual}\", expected \"{s.Text}\" " +
                                $"(polled for {ExpectTextTimeout.TotalSeconds:0}s).");
                        }

                        Thread.Sleep(200);
                    }
                }

            case ScriptVerb.ExpectEnabled:
                {
                    var state = RequireDriver().WaitUntilFound(s.Target!);
                    if (!state.IsEnabled)
                    {
                        throw new AutomationStepException($"{s.Target} is disabled, expected enabled.");
                    }

                    return currentStep;
                }

            case ScriptVerb.ExpectDisabled:
                {
                    var state = RequireDriver().WaitUntilFound(s.Target!);
                    if (state.IsEnabled)
                    {
                        throw new AutomationStepException($"{s.Target} is enabled, expected disabled.");
                    }

                    return currentStep;
                }

            case ScriptVerb.ExpectOffscreen:
                // Present but out of view: a stacked SplitView pushes the page past the window
                // edge instead of removing it, so expect-no cannot check it (#1422).
                RequireDriver().WaitUntilOffscreen(s.Target!);
                return currentStep;

            case ScriptVerb.ExpectGone:
                RequireDriver().WaitUntilGone(s.Target!);
                return currentStep;

            case ScriptVerb.ExpectExpanded:
            case ScriptVerb.ExpectCollapsed:
                {
                    // Reads the row's own ExpandCollapse state. Checking for a child row cannot
                    // work: resolving a tree path expands every parent on the way (#1422).
                    var want = s.Verb == ScriptVerb.ExpectExpanded;
                    var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
                    while (true)
                    {
                        var state = RequireDriver().WaitUntilFound(s.Target!);
                        if (state.IsExpanded == want)
                        {
                            return currentStep;
                        }

                        if (state.IsExpanded is null)
                        {
                            throw new AutomationStepException($"{s.Target} cannot expand or collapse.");
                        }

                        if (DateTime.UtcNow >= deadline)
                        {
                            throw new AutomationStepException(
                                $"{s.Target} is {(want ? "collapsed" : "expanded")}, expected {(want ? "expanded" : "collapsed")}.");
                        }

                        Thread.Sleep(200);
                    }
                }

            case ScriptVerb.ExpectTreeContains:
                RequireDriver().WaitUntilFound(ElementAddress.FromTreePath(s.Text!));
                return currentStep;
            case ScriptVerb.ExpectWindow:
                RequireDriver().WaitForWindowTitle(s.Text!);
                return currentStep;
            case ScriptVerb.ExpectNo:
                RequireDriver().VerifyNeverAppears(s.Target!);
                return currentStep;

            case ScriptVerb.Window:
                {
                    var d = RequireDriver();
                    if (s.WindowAction == WindowAction.Size && s.WindowTitle is { } sizeTitle)
                    {
                        d.SizeWindow(sizeTitle, s.WindowSize!.Value.Width, s.WindowSize.Value.Height);
                    }
                    else if (s.WindowAction == WindowAction.Size)
                    {
                        d.SizeMainWindow(s.WindowSize!.Value.Width, s.WindowSize.Value.Height);
                    }
                    else if (s.WindowTitle is { } stateTitle)
                    {
                        d.SetWindowState(stateTitle, s.WindowAction!.Value);
                    }
                    else
                    {
                        d.SetMainWindowState(s.WindowAction!.Value);
                    }

                    return currentStep;
                }

            case ScriptVerb.Narrate:
                _options.Profile.Narrate(s.Text!, _options.Log);
                return currentStep;

            // Cards are drawn by assembly from the run's log, not by the app; the run only
            // records them (video design, sections 6.3 and 9).
            case ScriptVerb.Title:
                _options.Log($"title: {s.Text}");
                return currentStep;
            case ScriptVerb.Closing:
                _options.Profile.EndStep();
                _options.Log($"closing: {s.Text}");
                return currentStep;
            case ScriptVerb.ShowImage:
                _options.Log($"show image: {s.Text}");
                return currentStep;
            case ScriptVerb.ShowText:
                _options.Log($"show text: {s.Text}");
                return currentStep;

            case ScriptVerb.Screenshot:
            case ScriptVerb.ScreenshotDialog:
                {
                    // Checked here as well as in the lint, like dialog paths: a bare file name only.
                    if (Path.GetFileName(s.Text!) != s.Text || !s.Text!.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new AutomationStepException($"screenshot name '{s.Text}' must be a plain .png file name.");
                    }

                    var path = Path.Combine(Path.GetFullPath(_options.OutputDirectory), s.Text);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                    // Page slide-ins and dropdowns animate after the step that started them; a
                    // capture without this caught a half-drawn page and a closed list (#1422).
                    Thread.Sleep(500);
                    if (s.Verb == ScriptVerb.ScreenshotDialog)
                    {
                        RequireDriver().CaptureOpenDialog(path);
                    }
                    else if (s.WindowTitle is { } title)
                    {
                        RequireDriver().CaptureWindow(path, title);
                    }
                    else if (s.CaptureTargets is { } targets)
                    {
                        RequireDriver().CaptureElements(path, targets, s.CaptureMargin ?? 0);
                    }
                    else
                    {
                        RequireDriver().CaptureMainWindow(path, s.Crop);
                    }

                    _options.Log($"screenshot: {path}");
                    return currentStep;
                }

            default:
                throw new AutomationStepException($"no handler for verb {s.Verb} (line {s.Line}).");
        }
    }

    private void ExecuteMenu(ScriptStatement s)
    {
        var d = RequireDriver();
        if (s.Target is not null)
        {
            // Leaf-id form: open the menus the XAML puts the item under, then click it.
            d.InvokeMenuItem(s.Target, Openers(s.Target.Value));
            return;
        }

        // Text-path form: the path itself names the parents, so this is plain composition —
        // the first segment is a top-level flyout-owning button, addressed by UIA Name.
        var segments = s.Text!.Split('/');
        if (segments.Length == 1)
        {
            d.Invoke(ElementAddress.FromName(segments[0]));
            return;
        }

        d.Expand(ElementAddress.FromName(segments[0]));
        WalkFlyoutPath(d, segments[1..]);
    }

    /// <summary>
    ///     Answers the element pickers a Collaborator workflow shows. Which pickers appear, and in
    ///     what order, depends on the fields earlier steps linked (WorkflowSessionService
    ///     ResolveInputsAsync: required inputs first, then optional ones; an optional input whose
    ///     reference is set asks "Change X" with that element chosen). So the line maps labels
    ///     to elements, and each picker is answered by its title: a mapped label selects its
    ///     element, an unmapped "Change X" keeps the current choice, an unmapped "Select X" fails.
    ///     No picker within the readiness timeout ends the step; a label no picker asked for is
    ///     logged, not an error, because the workflow may find that element itself (#1422).
    /// </summary>
    private void ExecutePick(ScriptStatement s)
    {
        var d = RequireDriver();
        var list = ElementAddress.FromAutomationId(PickerListId);
        var primary = ElementAddress.FromAutomationId(DialogPrimaryButtonId);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? previous = null;
        for (var answered = 0; ; answered++)
        {
            var dialog = d.WaitForDialogWith(list, previous);
            if (dialog is null)
            {
                break;
            }

            if (answered == MaxPickers)
            {
                throw new AutomationStepException(
                    $"the workflow showed more than {MaxPickers} element pickers; pick stops here.");
            }

            var (change, label) = PickerTitle(dialog.Texts) ?? throw new AutomationStepException(
                $"the element picker has no \"Select ...\" or \"Change ...\" title; it shows: {string.Join(" | ", dialog.Texts)}.");
            if (s.Picks!.TryGetValue(label, out var name))
            {
                Approach(list).SelectItem(list, name);
                used.Add(label);
                _options.Log($"pick: {(change ? "Change" : "Select")} {label} -> {name}");
            }
            else if (change)
            {
                _options.Log($"pick: Change {label} -> kept the current choice");
            }
            else
            {
                throw new AutomationStepException(
                    $"the workflow asks \"Select {label}\", and the pick line names no {label}=\"...\".");
            }

            _options.Profile.Click(d, primary);
            previous = dialog.Key;
        }

        var unused = s.Picks!.Keys.Where(k => !used.Contains(k)).ToList();
        if (unused.Count > 0)
        {
            _options.Log($"pick: no picker asked for {string.Join(", ", unused)}");
        }
    }

    /// <summary>
    ///     The first "Select X" or "Change X" text of a picker dialog, the title ElementPickerVM
    ///     ShowPicker builds. The bare "Select" is the button text and is skipped.
    /// </summary>
    internal static (bool Change, string Label)? PickerTitle(IEnumerable<string> texts)
    {
        foreach (var text in texts)
        {
            var parts = text.Trim().Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[0] is "Select" or "Change")
            {
                return (parts[0] == "Change", parts[1]);
            }
        }

        return null;
    }

    private IReadOnlyList<string>? Openers(string menuItemId)
        => _options.MenuOpeners.TryGetValue(menuItemId, out var openers) ? openers : null;

    /// <summary>Walks flyout segments by name: sub-menu items expand, the leaf invokes.</summary>
    private static void WalkFlyoutPath(IUiDriver driver, string[] segments)
    {
        for (var i = 0; i < segments.Length - 1; i++)
        {
            driver.Expand(ElementAddress.FromName(segments[i]));
        }

        driver.Invoke(ElementAddress.FromName(segments[^1]));
    }

    /// <summary>
    ///     Substitutes {scratch} and normalizes to a full backend path. Scripts write
    ///     forward slashes (design, Dialogs).
    /// </summary>
    internal static string ResolveScratchPath(string scriptPath, string scratchDirectory)
    {
        var resolved = Path.GetFullPath(scriptPath
            .Replace(ScratchToken, scratchDirectory, StringComparison.Ordinal)
            .Replace('/', Path.DirectorySeparatorChar));

        // Checked here as well as in the lint: this is the last stop before the runner types a
        // path into a real file dialog, so a script that skipped `check` still cannot reach a
        // user folder (#1421 review B1). The trailing separator stops "run1" matching "run10".
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(scratchDirectory))
                   + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new AutomationStepException(
                $"dialog path '{scriptPath}' resolves to '{resolved}', outside the scratch folder '{root}'; " +
                "file dialogs may only use paths under {scratch}.");
        }

        return resolved;
    }

    /// <summary>
    ///     An exit counts as clean only with exit code 0, so a crash during File > Exit fails the
    ///     step instead of passing as "the app went away" (#1421 milestone 1 review).
    /// </summary>
    private static void RequireCleanExitCode(IUiDriver driver)
    {
        if (driver.ExitCode is not 0)
        {
            throw new AutomationStepException(
                $"the app exited with code {driver.ExitCode?.ToString() ?? "unknown"}, expected 0.");
        }
    }

    /// <summary>Line endings unified and trailing whitespace dropped before text comparison.</summary>
    private static string NormalizeText(string? value)
        => (value ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd();

    /// <summary>
    ///     Saves what the app showed when a step failed, as FAIL-line-N.png in the output folder.
    ///     A charged Collaborator run that fails should not need a second run to see why (#1422).
    /// </summary>
    private void CaptureFailure(int line)
    {
        if (Driver is not { HasExited: false } driver || string.IsNullOrEmpty(_options.OutputDirectory))
        {
            return;
        }

        try
        {
            var path = Path.Combine(Path.GetFullPath(_options.OutputDirectory), $"FAIL-line-{line}.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            driver.CaptureAppWindows(path);
            _options.Log($"failure capture: {path}");
        }
        catch (Exception ex)
        {
            _options.Log($"failure capture skipped: {ex.Message}");
        }
    }

    private IUiDriver RequireDriver()
        => Driver ?? throw new AutomationStepException("no app is running; the launch statement must come first.");
}
