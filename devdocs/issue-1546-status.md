# StoryCAD issue 1546: status of the work

Written 2026-11-28, after a power loss on 2026-11-26. Last changed on 2026-11-29, after the automation runs for pull request 1. A new session can start from this file. Keep it current: change it when a step below is done.

## Where the work stands

Issue 1546 is at step 3 of the process, the build. The design is approved, and the build has started.

| Step | State |
|------|-------|
| 1. Issue | Done. Rewritten and posted on 2026-11-26. Reviewed, with answers. Terry ticked "The issue is accepted." |
| 2. Design | Done. Terry ticked "The design is approved." on 2026-11-28, for revision 2. Revision 3, of the same day, brings the text to the ASD-STE100 rules of process pull request 10; the design itself is the same. A comment on the issue lists what changed. A reviewer read revision 1 only. |
| 3. Build | Started 2026-11-28. Pull request 1: the code of tasks 1 to 13 of part 23 is written, committed and pushed. A second switch on the beat tree window, which shows the description of each Scene and Problem, was added after Terry's trial (commit `e93f00bc`). The last full test run, on 2026-11-28, had 2,535 tests: 2,519 passed, 14 were skipped, and 2 failed for the reason under "Build notes". Terry tried the Structure tab and the beat tree window on Windows with real outlines and liked what was there. Still to do: the scripts of part 21.3, the manual test plan `StoryCADTests/ManualTests/Beat_Tree_Test_Plan.md`, the Mac build, the new pictures for the manual page, and task 14. Pull request 2: the branch `issue-1546-api` exists and holds no work yet. |
| 4. Pull request | Not started. |

## The next action

Pull request 1 is open: StoryCAD pull request 1717. It is checked on Windows by automation, and a reviewer has read it. The report, with answers, is `devdocs/issue-1546-pr-review.md` in `storybuilder-miscellaneous`. Its one blocking finding is that the tests on macOS are not done. The StoryCAD part of pull request 2 is written, tested and pushed. Its MCP part is written and is not built.

**What was run on 2026-11-29, in the automation VM** (the Hyper-V machine `StoryCAD-Automation`, run with `D:\VMs\Run-InVM.ps1 -Repo D:\dev\src\StoryCAD-1546 -Script <name>.scs`; nobody needs to keep hands off the desktop):

- `Tutorial-Creating-a-Story.scs`: passed, 27 steps.
- `Tutorial-Video.scs`, as a test run: passed.
- `Beat-Tree.scs`, a new script that does the steps of `Beat_Tree_Test_Plan.md`: passed. It takes a picture of each result, and the session compared each picture with the plan. The Windows column of the plan has the results. BT-020 waits for pull request 3.
- The unit tests: 2,535 tests, 2,519 passed, 14 skipped, 2 failed for the reason under "Build notes".

**What the run found, and what was done:**

- The radio button "Problem" was cut off on the Structure tab at 1036 by 744. Fixed.
- Each list "On no beat" had the same accessible name. Each now has the name of its Problem.
- Two things the plan had wrong are what StoryCAD did before this issue, checked on a build of `dev`: a beat that moves is no longer selected, and the Beat Sheet box keeps the text "Load Custom Beat Sheet from file..." after a file is loaded. The plan now gives what the app does. Neither is fixed here.
- The comment on the issue for the second switch is posted. The plan's test BT-003 covers the two switches.
- The manual has the new pictures: `Problem-Structure-Tab.png`, `Beat-Tree-Window.png` and the five tutorial pictures of the Structure tab.

**Not done for pull request 1:**

- macOS. No session can reach a Mac. The macOS column of the plan is empty.
- Task 14: Terry's value for each item of part 19 of the design. Three things for Terry to look at are in the pictures in `D:\VMs\out\keep-1546\Beat-Tree`: at 1036 by 744 the Structure tab shows two beats and one row of the list "On no beat"; a connector to a far beat column goes across the beat columns between; the header "Scene descriptions" also covers the description of a Problem.
- Terry's own trial: an outline with Problems and Scenes and no structure.

**Pull request 2** (parts 15.2 to 15.4 of the design, tasks 15 to 17). It is not open, because it is built on the branch of pull request 1, which is not merged.

1. Done, on the branch `issue-1546-api`, pushed: the four members `AddElementToProblem`, `RemoveElementFromProblem`, `GetElementsOnNoBeat` and `MoveBeatElement` in `IStoryCADAPI` and `StoryCADApi`, 8 tests in `StoryCADAPITests.cs`, the new help text of `ApplyBeatSheetToProblem` and `LoadBeatSheet`, the four Python functions with a test for each, and the lines in `docs/For Developers/Python_Bindings.md`. The suite has 2,543 tests: 2,527 pass, 14 are skipped, 2 fail for the reason under "Build notes". `pytest`: 66 passed, against a publish of `StoryCADLib` for `net10.0-desktop`.
2. Written and NOT built, in the repo `StoryCADAPI`: the worktree `D:\dev\src\mcp-1546\StoryCADAPI`, local branch `issue-1546-beat-tools`, commit `05b9734`, not pushed. It has the four MCP tools, 6 tests, and the new help text of five tools. `D:\dev\src\mcp-1546\StoryCAD` is a junction to this worktree, so that the MCP project's reference `../../StoryCAD` finds the new API.
3. To do: make that build work. `dotnet test` in `StoryCADMcp.Tests` fails inside `StoryCADLib` for `net10.0-desktop`, in code of pull request 1 (`BeatTreeView.xaml.cs` line 131, `BeatTreeWindowService.cs` line 97) and in code that is on `dev` (`RichEditBoxExtended.cs`, UNO0001). The cause is not found. `StoryCADAPI` pins Uno.Sdk 6.7.30 and .NET SDK 10.0.100 in `global.json`; StoryCAD pins Uno.Sdk 7.0.22 and 11.0.100. A trial with StoryCAD's `global.json` gave the same errors. GitHub's macOS build of pull request 1717 passes, so the code compiles for the desktop target in StoryCAD's own build.

The description of pull request 1 must list where the code went beyond the words of the design:

- `BeatSheetsViewModel` refreshes its list of elements on no beat for a message about any Problem, not only its own, so that a Problem that moved away leaves the list.
- `BeatSheetsViewModel.ProblemGuid`, `ApplyLoadedBeatSheet`, `VisibilityHolder`, `StructureDrag`, `RtfToPlainTextConverter`, `StructureBeat.ElementSummary`, `StructureBeat.RefreshElement`, `ShowElementDescriptions`, `BeatColumnControl.NoBeatListName` and the id `BeatTreeColumnsScrollViewer` are names that the design does not give. The text of pull request 1717 has the full list.
- The script `Beat-Tree.scs` is not in the design.
- The beat tree window was coded before the check of drag and drop that part 22 of the design puts first. The check on Windows is now done. The check on macOS is not.

Build notes: build with `-restore -nr:false`. MSBuild sometimes fails on this computer with an internal error (MSB4018, MSB4184 or WMC9999); the same command then works when it is run again. The Windows hardware log holds five processor errors that the processor corrected. A link between them and the build failures is not shown. Terry will check the hardware and the power. When StoryCAD is open its files are locked, so build only `StoryCADTests\StoryCADTests.csproj`. Do not run the automation runner without a time from Terry: it takes over the mouse and the keyboard. Two tests fail in this worktree for a reason that is not this work: `CheckDotEnvFile` and `CheckDoppler` need the file `StoryCADTests/.env`, which is not in the worktree.

The word list for the test plan is `devdocs/issue-1546-test-plan-glossary.yaml` in `storybuilder-miscellaneous`. Check the plan with `ste100 check --text-type description` and three word lists: the shared one, the design's and this one.

## Where each thing is

In the StoryCAD repo, worktree `D:\dev\src\StoryCAD-1546`. The branch of pull request 1 is `issue-1546-beat-tree`, pushed. The worktree is checked out on `issue-1546-api`, the branch of pull request 2:

| File in `devdocs` | What it is |
|-------------------|------------|
| `issue-1546-status.md` | This file. |
| `issue-1546-discussion-notes.md` | Every decision Terry made on 2026-11-25 and 2026-11-26, what the code does today, and what is open. |
| `issue-1546-mockup.html` | The mock-up of the beat tree window and the Structure tab. It shows The Old Man and the Sea. Open it in a browser. |
| `issue-1546-rewrite-draft.md` | The text of the issue as posted. The issue on GitHub is the true copy; it has one more line that names the design. |
| `issue-1546-original-body.md` | The issue body that the rewrite replaced. |

In the repo `storybuilder-miscellaneous`, folder `D:\dev\src\storybuilder-miscellaneous\devdocs`, branch `november-2026-filing`, committed and pushed (the design's last commit is `8a02368`):

| File | What it is |
|------|------------|
| `issue-1546-design.md` | The design, revision 3. A plain English summary, then parts 1 to 23 in ASD-STE100, then Appendix A with the text for the manual page. |
| `issue-1546-design-review.md` | The reviewer's whole report on revision 1, with what the reviewer was given, and the answers. |
| `issue-1546-issue-review.md` | The reviewer's whole report on the issue, and the answers. |
| `issue-1546-design-glossary.yaml` | The word list that the ASD-STE100 checker uses for the design. |
| `issue-1546-design-check.json` | The checker's result: compliant, 0 findings. |
| `issue-1546-glossary-build.py` | The script that builds the word list and runs the checker with the shared word list of the process. Run it again after any change to the design, then commit, so the result file matches the committed design. |

On GitHub: StoryCAD issue 1546. Milestone Release 4.4. The body names the mock-up, the notes, the issue review, the design and the design review.

## The shape of the work, for a session that has not seen the conversation

- **The aim** (Terry): develop a plot from several Problems that in the end break down into Scenes.
- **Two goals:** a beat tree screen in StoryCAD, and a Collaborator workflow that works through the beat tree. Issue 1546 is the StoryCAD part. The Collaborator part gets its own issue, which is not written. Terry wants it written after the StoryCAD screen is up.
- **The idea underneath:** each Problem keeps a list of the Scenes and Problems that belong to it. An element is on a beat or on no beat. Nothing is lost when a beat sheet changes.
- **Three pull requests,** all for Release 4.4, in Terry's order:
  1. The list, the shared view model, the beat tree window.
  2. The AI's access: API methods and MCP tools.
  3. The protection: refusing a loop, and making the ways of changing a beat sheet agree.
- **The Structure tab and a column of the beat tree use the same view model** (Terry: "Do one thing one way, so that there is less confusion.").
- **Look and feel is settled on the branch with Terry,** without a new approval. Part 19 of the design lists the items.

## How Terry wants the work done

- Plain English in conversation. Explain each term. No shorthand such as "rule 6".
- Keep it as simple as possible. The work grows if allowed to.
- Listen. Do not take charge of the conversation.
- A session never ticks an approval box, and never unticks one. When the issue body is edited, start from the body as it stands on GitHub, so the tick on "The issue is accepted." is kept.
- Wording in the design is ASD-STE100, under the rules in `rules/writing-standards.md` of the process repo. The issue says "element" for a Scene or a Problem. The notes say "part". The design says "structure element", "beat column", "structure parent" and "structure child", because the shared word list fixes the meaning of "element", "column" and "parent".
- A change to the design after its approval needs a comment on the issue that says what changed.

## Things a new session must check before it acts

- That "The issue is accepted." is still ticked, and whether "The design is approved." is ticked: `gh issue view 1546 --repo storybuilder-org/StoryCAD`.
- That the StoryCAD `dev` branch has not moved in the files the design names. The design's facts are checked against commit `70890daf`.
