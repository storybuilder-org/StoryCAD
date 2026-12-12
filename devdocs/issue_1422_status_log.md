# Issue 1422 status log

Session recovery for #1422 (manual test plans as automation scripts, with their manual pages and images). The issue body is the checklist; this file holds build state, test counts and progress only.

## 2026-10-17 (PR 1, Core_Navigation, in progress)

- Branch `issue-1422-core-navigation` from `dev`.
- Runner: menu search removed (menu items open through their XAML owners); lint rejects `menu <id>` for non-toolbar items; menu text paths linted as whole paths; `labels` command; image name standard in `devdocs/automation_naming_convention.md`; new `expect <target> expanded|collapsed`; `tab` and `drag` scroll into view; drag sends real input moves; ComboBox text reads the selected item; `set` reaches an AutoSuggestBox's inner text box; `type` waits 500 ms after typing (#1634); screenshots wait 500 ms.
- App: clearing the search also clears its "Found N matches" message (`ShellViewModel.ClearSearch`), with two unit tests.
- `StoryCADTests/AutomationScripts/Core-Navigation.scs`: all six plan steps pass on Brigid (54.1 s, `--window 1554x1116`). `Core_Navigation.md` step CN-001.3 corrected.
- Images replaced and renamed: `Content-Pane.png`, `Character-Tabs.png`, `Search-Results.png`. `Explorer-and-Navigator-Views.png` stays hand-maintained.
- Tests: Automation 135+ passed; ShellViewModel, OutlineViewModel and Automation together 283 passed, 0 failed.
- Full WinAppSDK suite at `c9c14093`: 1910 tests, 1893 passed, 17 skipped, 0 failed.
- Parked 2026-10-17 for Collaborator work. A read-only agent was comparing the seven manual pages with the code; rerun that comparison on resume if its result is gone.
- Manual page comparison finished (label check: 8 pages, 0 misses). Fixes to apply:
  - Navigation_and_Content_Panes.md: narrow window shows the Navigation Pane full width (not stacked); add StoryWorld to the element list; trash node is "Deleted Story Elements"; "Most forms" have a Notes tab; "Content Panel" typo.
  - Tabs.md: tab names are all one size; Character's tabs overflow at normal width and scroll with the arrows.
  - Status_Bar.md: delete Filter Status; add AutoSave and Backup indicators; name the pencil icon.
  - Search.md: clearing is changing the text or clicking X; search covers every text field, any case.
  - Rearranging_Content.md: narrator root is "Narrative View"; Old Man and the Sea example is wrong (it uses folders); template drop-down is under File > Open/Create file > Create new outline; a dropped node becomes the last child; "parent node", not "parent folder"; Hamlet's acts are Folders, not Sections.
  - Move_Story_Elements.md: Narrative View cannot move either.
  - Clean: Navigating_in_StoryCAD.md, Story_Explorer_and_Story_Narrator_Views.md.
- Manual fixes applied to the six pages; `labels` reports no misses on them.
- Next: open the PR for Core_Navigation.

## 2026-10-17 (PR 2 branch started)

- PR #1635 (Core_Navigation) open, CI green, ready for review.
- Branch `issue-1422-core-file-operations` from PR 1's branch. Added from the PR 1 evaluation: `--keep-going` (a failure skips the rest of its step) and `--window` as the visible frame in 100%-scale pixels. Automation tests 139 passed. Not yet run live: the next live run checks `--window 1036x744`.
- Image standard (Terry, 2026-10-17): 1036 x 744 frame at 100% scale, no "(DEV BUILD)" in the title; the runner sets `STORYCAD_PLAIN_TITLE=1` (`3d0de6f7`). Rebuild `StoryCAD` before the next live run so the app reads it.
- Paused for a reboot to turn on Hyper-V. After the reboot: create the automation VM (Terry supplies the Windows 11 ISO and license, and clicks through setup), then run `Core-Navigation.scs` there with `--window 1036x744` to check both new options, then start translating Core_File_Operations.md.

## 2026-10-18 (automation VM)

- Hyper-V VM `StoryCAD-Automation` on Brigid, stored in `D:\VMs`: Generation 2, 16 GB fixed memory, 4 processors, 128 GB disk, Default Switch, TPM on. Windows 11 Pro build 26300, not activated.
- Installed unattended from `D:\VMs\ISO\answer\autounattend.xml` (packed as `answer.iso`); local admin `storycad` signs in automatically. Host reaches it with PowerShell Direct (`Invoke-Command -VMName StoryCAD-Automation`).
- VM display fixed at 1920x1080, 100% scale (`Set-VMVideo -ResolutionType Single`); boots from its disk.
- `Core-Navigation.scs` passed in the VM in 26.4 s (54.1 s on Brigid), with `--window 1036x744 --keep-going`. The three screenshots are 1036 x 744 with no "(DEV BUILD)" in the title; they replace the 1536 x 1107 images from PR 1. No step failed, so `--keep-going` has not yet resumed after a failure live.
- VM layout: `C:\Automation\storycad` (the self-contained `win-x64` build, without `.env`), `C:\Automation\repo` (the repo's `.xaml` files and `StoryCAD.sln`, which the runner's XAML scan needs) with the runner, published self-contained, in `repo\runner`. The run goes through a scheduled task in the signed-in session, because PowerShell Direct has no desktop.
- Next: translate Core_File_Operations.md.

## 2026-10-18 (PR 2, Core_File_Operations)

- `StoryCADTests/AutomationScripts/Core-File-Operations.scs`: all six plan steps pass in the VM (35.8 s, `--window 1036x744`). Two runs; the first failure (an off-screen tree row) let `--keep-going` resume at the next step live. No new verbs.
- `Core_File_Operations.md` corrected: no New Story command (Ctrl+N opens the Narrative Editor); a new outline is written when created, so Save shows no dialog; the changed indicator is the red pencil, not "Changed" text; "Save changes?" has Yes and No only; menu paths updated.
- Manual: `Create-New-Outline-Dialog.png` replaced (old image showed the 3.x dialog). Page comparison (agent) found five mismatches, all fixed: Reading_and_Writing_Outlines.md (menu item names, Save As dialog, open saves silently, duplicate samples paragraph), Starting_and_Stopping_StoryCAD.md (single instance is Windows only), Key_Binds.md (Alt+A needs the Narrator view; macOS swaps the two report keys). Label check: no app-label misses.
- "Save changes?" with no Cancel, and opening another outline saving without asking: Terry ruled these defects; filed as #1636 (fix based on `dev`), which lists the #1422 script, plan, page and image updates to make after the fix.
- New `screenshot "Name.png" crop x,y,w,h` (Terry, 2026-10-18: keep close-up images): 100%-scale pixels from the window's top-left corner. Parser and `CropArea` unit tests (8 cases). `File-Menu.png` (was missing Create Backup) and `Status-Bar.png` (was missing the AutoSave and Backup icons) now come from the script. Final run: passed in 37.7 s.
- PR #1637 opened against `dev` (branch rebased onto `dev` after PR 1's merge); CI green; ready for Terry's review.

### Session recovery (2026-10-18, paused for Terry's demo)

- Waiting on Terry: review of PR #1637.
- After #1637 merges: merge-cleanup (tick C2 on #1422, `log.md` merge entry, wiki page for the crop option), then C3, Core_Story_Elements, on a new branch from `dev`.
- Separate: #1636 (Save changes dialog), fix based on `dev`; its body lists the #1422 follow-ups.
- VM runs: stage the build to `D:\VMs\stage` (StoryCAD `win-x64` without `.env`; runner published self-contained into the VM's `C:\Automation\repo\runner`), set the script name in `C:\Automation\run.cmd`, start it as a scheduled task in the signed-in session, copy `C:\Automation\out` back.

How to run locally: build Debug x64, move `StoryCAD/bin/x64/Debug/net10.0-windows10.0.22621/win-x64/.env` aside, run `StoryCADAutomation\bin\x64\Debug\net10.0-windows10.0.22621\StoryCADAutomation.exe run StoryCADTests\AutomationScripts\Core-Navigation.scs --window 1036x744 --out <folder>`, then restore `.env`. Keep hands off the mouse and keyboard during the run.

## 2026-10-18 (PR 3 branch started, Core_Story_Elements)

- Branch `issue-1422-core-story-elements` from `dev` at `8abc5c54` (after PR #1637 merged).
- New `screenshot "Name.png" of <target> [<target> ...] [margin N]`: the image covers the named elements plus a margin in 100%-scale pixels, clipped to the window (Terry, 2026-10-18: close-ups by element name instead of pixel numbers). `Core-File-Operations.scs` uses it for `Status-Bar.png` and `File-Menu.png`. Automation tests 158 passed; lint clean.
- VM runs are one command: `D:\VMs\Run-InVM.ps1 -Repo <worktree> -Script <name>.scs` stages the Debug build, runner and XAML, runs in the VM, and copies results to `D:\VMs\out\<script>`. The script lives on Brigid, not in the repo. First run: Core_File_Operations passed, 42.1 s in the VM, 97 s end to end.
- Open: the new `Status-Bar.png` takes a thin strip of the page above the status bar (margin 8 reaches past its top edge). Fix the margin, retake both images into `docs/media`, then start the Core_Story_Elements script.

### Session recovery (2026-10-19)

- Merged since this branch started: #1639 (PR #1643), #1641 (PR #1642), Collaborator #197 (PR #1646, `d0b427cf`). Rebase this branch on `dev` before more work.
- From #197: the runner no longer refuses a `.env` in the app folder, so local runs no longer need `.env` moved aside. Use `--window 1036x744` on every local run (it gives StoryCAD the focus).
- Next on this branch: fix the `Status-Bar.png` margin (a strip of the page above shows), retake `Status-Bar.png` and `File-Menu.png` into `docs/media`, then script Core_Story_Elements (C3).

## 2026-10-19 (PR 3, Core_Story_Elements)

- Branch already on `dev` at `d0b427cf`; no rebase needed. The worktree needed a restore for Uno.Sdk 6.7.30 before it built.
- `Status-Bar.png`: margin 0 (the status bar buttons fill the bar's height, so margin 8 reached into the page). `Status-Bar.png` and `File-Menu.png` retaken in the VM (`d4deefea`).
- `D:\VMs\stage` held `runner` and `runner-build` folders from the 2026-10-18 hand runs; they broke `Run-InVM.ps1` and were deleted.
- `StoryCADTests/AutomationScripts/Core-Story-Elements.scs`: all six plan steps pass in the VM, three runs in a row (44.3 to 44.5 s). No new verbs.
- Script facts: Locale is an editable drop-down that refuses a direct value write, so the script focuses it and types; Notes use `FolderNotesTabRichEdit`; the multi-line Notes text has no text check because a script string cannot hold a line break; the right-click flyout stays open (an empty box) after an item runs through UI Automation and catches the next pointer input; it failed CI `ui-smoke` on PR #1650. Runner fix: `context-menu` ends with `CloseContextFlyout`, which presses Escape unless the item opened a dialog. Smoke_Test, Core-Story-Elements and Core-Navigation each passed three VM runs with it; automation unit tests 166 passed. The second CI run failed `ui-smoke` at ST-005 for another reason: the open-file flow ends by selecting the root node (`FileOpenVM.NavigateToOverview`), and the CI app log shows it landing after the script had opened Test Character. Smoke_Test and Core-Story-Elements now wait for the Overview title box after each open; six VM runs passed.
- `Core_Story_Elements.md` corrected: setup creates the outline by name; menu paths are Add Elements > Add ...; "Major Role", "Person vs. Person", "New Note"; deleting an unreferenced element shows no dialog; restore is Restore Element on the node under Deleted Story Elements.
- Images: `CharRoleTab.png` and `CharPhysTab.png` renamed to `Character-Role-Tab.png` and `Character-Physical-Tab.png` (links fixed); `Problem-Problem-Tab.png` and `Scene-Scene-Tab.png` retaken. `Setting-Setting-Tab.png` retaken. Its Locale box is blank: an editable drop-down shows a saved value only when the value is in its list (Hamlet stores "Castle"). Terry, 2026-10-19: not an app defect.
- Label check on the five pages: 0 misses. Page comparison (agent) found mismatches on all five, all fixed: Role_Tab.md (six story roles, Ally and Higher Self archetypes), Physical_Tab.md (heading, field list, Appearance is its own tab), Problem_Tab.md ("Discover", "Person vs. Nature" with its own text, "Person vs. Self", Problem Category added, "Problem Source"), Scene_Tab.md (Date and Time are two fields, Viewpoint Character, SceneType added, Cast is its own tab), Setting_Tab.md (Setting Summary added, broken Props sentence finished).

### Session recovery (2026-10-20, before a restart)

- PR #1650 merged into `dev` as `9f80a06b`; merge-cleanup done (C3 ticked, wiki `log.md` entry, sync-state at `9f80a06b`).
- Next: C4, Window_Management (`StoryCADTests/ManualTests/Window_Management.md`), on branch `issue-1422-window-management` from `9f80a06b`, in the worktree `D:\dev\src\StoryCAD-1422`. Nothing done on it yet.
- Per plan: translate to a `.scs` script with `--window 1036x744`, run in the VM, retake the manual images it covers under the image name standard, run `labels` on the pages, have an agent compare the pages with the code, fix plan and pages, one PR.
- VM runs: `D:\VMs\Run-InVM.ps1 -Repo D:\dev\src\StoryCAD-1422 -Script <name>.scs`; results in `D:\VMs\out\<script>`. Build Debug x64 in the worktree first; after a `dev` package change, build with `-t:Restore,Build`.
- Script facts: wait for `TitleTextBox` after opening a file before opening a node; right-click menus close themselves now (`CloseContextFlyout`); a script string cannot hold a line break.
- The worktree has no `.env`, so `CheckDotEnvFile` and `CheckDoppler` fail in a local full-suite run there.

## 2026-10-20 (PR 4, Window_Management)

- `StoryCADTests/AutomationScripts/Window-Management.scs`: WM-001, WM-002, WM-003, WM-005 and WM-006 steps 1 to 9 pass in the VM, five runs in a row (18.8 to 20.3 s). Not scripted: WM-004 (Windows has no full-screen command) and WM-006 step 10 (needs a rotating display).
- New runner pieces: `window size WxH`, `window minimize|maximize|restore` (restore fails unless the frame is back where it was); `expect <target> offscreen` (a stacked pane pushes the page out of view but UI Automation still finds it); `expect <target> gone` (waits for a control to go away); the linter accepts `MoreButton`, the CommandBar "..." button from the WinUI template.
- `expect-no` after the hamburger click failed 2 of 5 VM runs. The app ran every toggle; UI Automation keeps the pane for a moment after the app hides it, and `expect-no` fails on its first poll. Five such checks in Core-File-Operations, Core-Navigation and Core-Story-Elements now use `gone`; each script passed one VM run after the change.
- The hamburger button keeps keyboard focus after the click and shows its tooltip, so the script focuses another control before each screenshot.
- Separate-agent review: five defects, all fixed. `gone` passes only after the target stays absent for the 1 s settle (a single empty search can be a relayout); `offscreen` waits and counts a read error as not yet; restore handles a window maximized before it was minimized; `window size` and a failed restore no longer leave a stale saved frame. After the fixes Window-Management passed three VM runs (26.9 to 28.4 s) and the three Core scripts one each.
- Automation unit tests: 200 passed (parser tests for `window`, `offscreen`, `gone`; linter test for `MoreButton`). Lint: 8 scripts, 0 errors.
- `Window_Management.md` corrected: minimum width 520 (not about 400); no "..." button above 800 wide; no full-screen command on Windows; the overflow holds Tools, Reports, Preferences, Report Feedback and Help; a node clicked in stacked mode opens behind the pane.
- Manual images: `Show-and-Hide-Navigation.png`, `Navigation-and-Content-Pane.png` and `Navigation-and-Content-Pane-1.png` replaced by `Navigation-Pane-Hidden.png`, `Content-Pane-Stacked.png` and `Navigation-Pane-Stacked.png` (links fixed); `Menu-Bar.png` retaken; new `Menu-Bar-Overflow.png`.
- Pages: ShowHide_Navigation_Pane.md, Navigation_and_Content_Panes.md, Story_Elements.md (stacked mode is one pane at a time, not one above the other; element list adds Web, Notes, StoryWorld; most forms, not every form, have a Notes tab), Menu_Bar.md (the "..." button), Starting_and_Stopping_StoryCAD.md (520 minimum, 800 one-pane rule). Label check: 0 app-label misses. Page comparison (agent): five mismatches, all fixed.

### Session recovery (2026-10-20, PR 4 in review)

- Waiting on Terry: review of PR #1653.
- After #1653 merges: merge-cleanup (tick C4 on #1422, wiki `log.md` merge entry, ui-automation-accessibility page for `window`, `offscreen`, `gone`), then C5, the evaluation point with Terry.

## 2026-10-22 (PR 5, Tutorial, paused)

- Branch `issue-1422-tutorial` from `dev` at `7f497656`. `Tutorial-Creating-a-Story.scs` (27 steps, `TC-001` to `TC-027`) passes locally with `--window 1036x744`, 358 s, 52 screenshots. Lint: `check StoryCADTests` 9 scripts, 0 errors. No runner changes. The VM run is still needed.
- Plan `Tutorial_Creating_a_Story.md` written as a draft table.
- Not done: copy the 52 images into `docs/media` (local captures are 150% scale; scale to 1036 x 744), rename to the standard, drop the old 51 and fix links in the ten pages and `Status_Bar.md`, label check, page comparison by a separate agent, page rewrites.
- Page rewrites needed: Three Act Play is a beat sheet on the Problem Structure tab, not a Master Plot; Master Plots add one Problem; folder menus are Add Elements submenus; Concept tab has no tooltip; Problem Type and Conflict Type are editable lists; Cast is its own scene tab; "Detective" is in the Role list.
- App findings to report: the Overview Premise tab does not show the Story Problem's premise, and a save after choosing it erased the Problem's own premise; a new character shows the previous character's Story Role; Master Plots and Stock Scenes insert under the last right-clicked node, not the selected one; selecting the last beat (Denouement) in the Three Act Play list hung the app.
- Script facts: editable lists open with Alt+Down, and long lists need type-ahead; keep the tree short with `collapse` or its root row leaves the realized rows.


## 2026-11-01 (PR 5, Tutorial, resumed)

- Branch rebased on `dev` at `4570db84`; Debug x64 rebuilt.
- `D:\VMs\Run-InVM.ps1` runs from a normal PowerShell. The account is in the Hyper-V Administrators group, so no administrator session is needed. Earlier entries that said otherwise are corrected.
- The 2026-10-22 local captures are gone; the VM run supplies the 52 images at 1036 x 744, so no scaling step.
- The tutorial video series (StoryCAD #1626 comment, 2026-10-24: a video or series following the manual's start-to-finish tutorial) waits on this script.
- Terry, 2026-11-01: fix every fault the run found, app faults included. Three agents fix them in separate worktrees: premise, Story Role and changed indicator; tree highlight, tool target, folder menu, status messages and the Denouement hang; layout and tool-list text. Script capture fixes are mine.
- Tutorial script passes in the VM (about 250 s, 53 images at 1036 x 744). The ten tutorial pages, Status_Bar.md and Tabs.md match the app; 52 images replaced 51, plus a new Denouement beat image.
- App fixes found by the run ride this PR: Overview premise, carried-over drop-downs, changed flag on tool inserts, drops and conversions, Last Changed, tool target is the selected node, per-type right-click items, scene purposes and cast layout, beat selection after Assign, tree highlight after moves, menus and drops, startup status messages, Character tabs sized to their titles, respelled list values with old-outline mapping, System.IO file writes.
- Runner: select scrolls a list row into view; an empty field reads as empty; the pointer parks on the status bar with real input moves before a screenshot and after context-menu and drag; the linter accepts the TabView scroll buttons; seeded preferences carry a sample author name.
- Tests: 2195 passed, 17 skipped; CheckDotEnvFile and CheckDoppler need a .env. Automation tests 355 passed. The seven other scripts pass in the VM.

### Session recovery (2026-11-01, end of day)

- PR #1673 (C6 Tutorial) merged into `dev` as `c31db959`; merge-cleanup done (C6 Tutorial ticked, wiki `log.md` merge entry, sync-state at `c31db959`).
- Next: C6 item 2, Collaborator_Test_Plan (`StoryCADTests/ManualTests/Collaborator_Test_Plan.md`, manual section `docs/StoryCAD Collaborator/`). Branch `issue-1422-collaborator` from `c31db959`, in the worktree `D:\dev\src\StoryCAD-1422`. Nothing scripted yet.
- Read first: the Collaborator item in the #1422 issue body. It lists the pages and images Problem Beats (Collaborator #302) made out of date: three Problem Builder images that show beats, the workflow list, pane and customize images, and the Scene_Workflows caption.
- Each Collaborator run is charged to the Worker ledger. The automation VM has no Collaborator sign-in; runs that call Collaborator need Brigid (hands off), and Terry's yes before a desktop run.
- Per plan: translate to a `.scs` script with `--window 1036x744`, run it with `D:\VMs\Run-InVM.ps1` (normal PowerShell), retake the manual images under the image name standard, run `labels` on the pages, have an agent compare the pages with the app, fix every fault the run finds, have separate agents review the images and the code, one PR.
- Script facts: `pause` is zero in test runs; `click <target> pointer` opens a dialog without a focus ring; a tab with keyboard focus shows its tooltip, so focus a text box before a screenshot.

## 2026-11-02 (PR 6, Collaborator, started)

- Draft `StoryCADTests/AutomationScripts/Collaborator.scs` and table plan `Collaborator_Test_Plan.md`: the nine plan cases plus manual-only steps TC-121 to TC-138, 32 screenshots (Join dialog not scripted: it needs a machine without activation). One full pass: 12 workflow runs, 2 chat turns, 2 interview turns, all charged. Runs happen on Brigid's desktop with Terry's yes; the VM has no Collaborator sign-in.
- TC-112 and TC-113 (AutoSave and backup pause) stay manual: a script cannot check file times.
- Runner work before the first run: capture and size the "Story Collaborator" window, `screenshot ... of` across app windows, a waitable chat-reply signal, an id on the Review Each card.
- Collaborator #300 (issue comment 2026-11-02): plain model-error and model-busy messages in the chat column, from StoryCAD #1674 (draft). The error and help pages get them once #1674 is on `dev`. The #300 session reviews the Collaborator pages after the rewrite. The Meet Collaborator re-render (#1626) waits for this PR, so no AutomationId renames.

### Session recovery (2026-11-02, before a restart)

- Branch `issue-1422-collaborator`, `dev` merged in, no PR. Script `StoryCADTests/AutomationScripts/Collaborator.scs`; 32 images in `docs/media/Collaborator` from pass 6 and two reruns; pages partly rewritten.
- Runner added this branch: `window "<title>" size|minimize|maximize|restore`, `screenshot ... window "<title>"`, screenshots across app windows, `click <target> pointer`, `pick LABEL="name" ...`, idempotent `expand`, `wait <target> gone [condense]`, FAIL-line-N.png captures, click and expand scroll into view, focus into an AutoSuggestBox. Tests: 2264 passed; automation 409.
- Desktop runs need Terry's yes each time; each workflow run is charged.
- The next steps and the review findings are in a private project note of 2026-11-02 (C6 Collaborator, paused for a session restart).

## 2026-11-02 (PR 6, Collaborator, full run passed)

- `Collaborator.scs` passed one full run on Brigid's desktop in 688 s; 32 images in `docs/media/Collaborator` replaced from that run.
- Runner: `dialog "title" click <target> if-shown` clicks only when the dialog opens; `wait <target> gone` first waits for the target to appear.
- Script: answers "Replace existing content?" when it opens, sets the Collaborator window taller for the workflow list image, sets a Problem Category on the scene's Problem before Scene Builder.
- Tests: 2292 run, 2273 passed, 17 skipped, 2 failed (CheckDotEnvFile and CheckDoppler need a .env). Automation tests 417 passed.

## 2026-11-02 (Collaborator manual pages)

- Branch `issue-1422-collaborator-pages` from `dev` at `c88c3a66`. Twelve pages under `docs/StoryCAD Collaborator/`: captions and examples now describe the Danger Calls images from the PR #1677 run, and the text matches the app (Buy Credits on the StoryCAD toolbar, gaps count is fields, star on hover, per-row buttons, one Replace question for held rows, "Error:" before model errors, chat opens after proposals, interview picker and saving, picker Create).
- Label check: 22 pages, 30 bold labels not in XAML, all dialog buttons built in code (Replace, Cancel, Join, Not now, Subscribe, Restore purchases) or workflow names.

### Session recovery (2026-11-03, before a reboot)

- PR #1677 (Collaborator script and 32 images) merged into `dev` as `c88c3a66`; merge-cleanup done. Issue #1422 is on the Release 4.5 milestone and Project 14.
- PR #1679 (Collaborator manual pages) is open on branch `issue-1422-collaborator-pages`, CI green, waiting for Terry's merge. After it merges: wiki `log.md` merge entry, sync-state, delete the branch.
- Next after that: the Release 4.5 plans in C6 (Tools with Copy_Elements, StoryWorld, Preferences with Usage_Statistics, Reports, Beat_Sheet).

## 2026-12-11 (PR 7, Tools with Copy_Elements, E1)

First plan under the new working rules: one full passing run, one separate-agent review (the page comparison), no new runner commands, app faults filed instead of fixed, no Collaborator calls.

- Branch `issue-1422-tools` from `origin/dev` at `296d2360`, created 07:56. `StoryCADTests/AutomationScripts/Tools.scs` covers Tools_Test_Plan.md (TT-001 to TT-004, TT-006 to TT-009) and Copy_Elements_Test_Plan.md (CP-001 to CP-007). Not scripted: TT-005, Search, which is not on the Tools menu; Core-Navigation.scs CN-005 covers it. No runner changes, no C# changes.
- Sessions: 1.
- Live runs, all in the VM (`Run-InVM.ps1`):
  1. Full, 08:04, failed (13). Line 83: `select WoundSummaryCombo "A carjacking"` found no row in the 121-row list; the Flaw Builder dialog stayed open and the 12 later failures followed from it. Changed to type-ahead.
  2. Full, 08:07, failed (7). Line 158: the Character form opened on the tab used last (Flaw), so `StoryRoleCombo` was not on screen; lines 206 to 243: a ListView is not keyboard-focusable itself; lines 257 and 278 followed from nothing being copied.
  3. `-From CP-SETUP-1`, 08:11, failed (6). Line 211: Tab and Home from the Filter box selected no source row, so nothing was copied. Changed to `click name:"<row>" pointer` with the main tree collapsed.
  4. `-From CP-SETUP-1`, 08:15, failed (2). Line 264: the copied Story World has no Physical Worlds entries, an app fault (#1744); the script now checks today's behavior. Line 280: selecting a Filter row failed on the second dialog open; the Filter keeps its last choice, so CP-005 sets it back to Character.
  5. `-From CP-SETUP-1`, 08:18, failed (1). Line 266: `open-node` on a root row (no Invoke pattern); changed to `click tree`.
  6. `-From CP-006`, 08:21, passed in 105.1 s. Every statement ran; the screenshots before CP-006 come from runs 2 and 5.
  7. Full, 2026-12-12 04:18, passed in 127.2 s, no failures (Terry asked for one full run without `-From`, so that every image comes from one passing run).
- App fault filed: #1744 (Copy Elements drops a StoryWorld's Physical Worlds entries).
- Manual: 11 pages under `docs/Tools/` changed, 13 images replaced. All 13 images in the PR come from run 7; against the earlier captures, 11 are byte-identical and 2 changed (`Copy-Elements-Result.png`, `Copy-Elements-With-Copied.png`). Renamed to the image standard: `ConflictBuilderDialog.png` to `Conflict-Builder-Dialog.png`, `KeyQuestions.png` to `Key-Questions-Dialog.png`, `NarrativeEditors.png` to `Narrative-Editor-Dialog.png`, `TopicDialog.png` to `Topic-Information-Subtopic.png`. Label check: 30 bold phrases match no XAML label, all dialog buttons built in code, data names (topics, conflict categories) or tip headings. Page comparison (one agent) found mismatches on all 11 pages; the "fix" items are applied, the "decide" items are in the PR body.
- Lint: `check StoryCADTests` 0 errors.
- Time: branch created 07:56, branch ready and pushed 08:24 (28 minutes). The session hook refused `gh pr create` because #1422 has no ticked "The design is approved." box; Terry opens the PR.

## 2026-12-12 (PR 8, Preferences with Usage_Statistics, E1)

Second plan under the working rules of PR 7 (one full passing run, one separate-agent review, no new runner commands, app faults filed, no Collaborator calls).

- Branch `issue-1422-preferences` from `origin/dev` at `cd9b74e6`, created 04:50. `StoryCADTests/AutomationScripts/Preferences.scs` covers Preferences_Test_Plan.md (PF-001 to PF-007 and PF-009 without the restart, folder-picker, browser and NumberBox-limit steps) and the Preferences dialog part of Usage_Statistics_Test_Plan.md (TC-1333-002, 003, 019). No runner changes, no C# changes. Run only in the VM: each Save posts the preferences to the backend when a `.env` is present.
- Not scripted: PF-003 steps 4 to 6, PF-009 steps 5 to 7, PF-010 and PF-011 (restart); PF-004 step 4 (no runner command reads a NumberBox value); PF-005 step 4 and PF-007 step 2 (folder picker); PF-008 steps 3 and 4 and TC-1333-019 steps 2 to 5 (browser); TC-1333-001 to 003 file checks (`Preferences.json`); TC-1333-004 to 018 (test database).
- Sessions: 1.
- Live runs, all in the VM (`Run-InVM.ps1`), all full (no `-From`):
  1. 04:57, failed (2). Line 37: `PreferencesProjectDirTextBox` is the id of the BrowseTextBox control; its text box takes a derived id at run time, which lint rejects, so the script finds the path boxes by their headers. Line 125: `expect ... text` on the autosave NumberBox read its Name, because a NumberBox has no Value pattern; the limit check (PF-004 step 4) became manual.
  2. 05:00, passed in 42.1 s.
  3. 05:06, passed in 40.2 s, after the What's new screenshot left the script (a developer build shows no changelog) and the page changes. All images in the PR come from this run.
- App fault filed: #1749 (the backend counts as configured when the Doppler fetch fails, so each Save tries MySQL; seen as "Unable to connect to any of the specified MySQL hosts" in every run; nothing left the VM).
- Manual: 2 pages under `docs/Preferences/` changed, 7 images replaced. Renamed to the image standard: `Prefences-CommandBar-Button-1.png` to `Preferences-Button.png`. Kept as manual captures: `Logs-Folder-Display.png` (File Explorer) and `Preferences-Whats-New-tb.png` (needs a release build). Label check: 13 bold phrases match no XAML label, all emphasis in Usage_Statistics.md. Page comparison (one agent): 11 findings; 8 fixed in the pages, 1 (the What's new image link) dropped when that screenshot left the script, 2 for a decision in the PR body.
- Lint: `check StoryCADTests`, 19 scripts, 0 errors.
- Time: branch created 04:50, ready and pushed 05:08 (18 minutes). The session hook refuses `gh pr create` because #1422 has no ticked "The design is approved." box; Terry opens the PR.

## 2026-12-12 (PR 9, Reports, E1)

Third plan under the working rules of PR 7.

- Branch `issue-1422-reports` from `origin/dev` at `878552e4`, created 06:55. `StoryCADTests/AutomationScripts/Reports.scs` covers Reports_Test_Plan.md (RP-001 to RP-005, RP-007 to RP-009 without the PDF reading, printing and macOS steps). No runner changes, no C# changes.
- Not scripted: reading the PDF files (RP-002 step 4, RP-003 step 3, RP-004 step 3, RP-009 step 3); RP-005 steps 2 to 4 (Windows print window); RP-006 (needs a Scrivener project, which `Run-InVM.ps1 -Assets` cannot stage); RP-003 with two characters (`select` replaces the list selection); RP-008 step 3 (macOS).
- Sessions: 1.
- Live runs, all in the VM, all full (no `-From`):
  1. 07:10, passed in 42.8 s.
  2. 07:13, passed in 42.3 s, after the page comparison corrected the script comments on which dialog choices persist. All images in the PR come from this run.
- App faults filed: #1752 (Scrivener Reports shows "completed" after a cancelled file picker), #1753 (the dialog does not clear "Print all websites" between openings).
- Manual: 3 pages under `docs/Reports/` changed (Reports.md unchanged), 2 images replaced. Renamed to the image standard: `Print-Reports-Button-and-Menu-1.png` to `Reports-Menu.png`. Kept as manual captures: `Print-Manager.png`, `Scrivener-Reports-File-Picker.png`, `Scrivener-Reports-Generated-Status-Message.png`, `Scrivener-Binder-with-StoryCAD-Outline.png`, `Scrivener-Split-Screen-with-StoryCAD.png`. Label check: 4 bold phrases match no XAML label, all Confirm and Cancel (button text set in C#). Page comparison (one agent): 12 findings; 9 fixed in the pages or the script, 2 filed as app faults, 1 confirmed the image links.
- Lint: `check StoryCADTests`, 20 scripts, 0 errors.
- Time: branch created 06:55, ready and pushed 07:17 (22 minutes). Terry opens the PR.
