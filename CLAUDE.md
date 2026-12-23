# StoryCAD Development Guide

The facts about the StoryCAD repo for an AI coding session: its parts, the rules for its code, and the commands that build and test it. The development process is `process.md` in the repo `storybuilder-org/process`.

## About StoryCAD

StoryCAD is a free, open-source outlining application for fiction writers, released under GNU GPL v3. It runs on Windows and macOS through the Uno Platform. A story's data stays on the user's machine. Telemetry and error reporting are opt-in.

## Branches

- `dev` is the default branch. It holds the work for the next release. Scheduled work branches from `dev` and its PR goes into `dev`.
- `main` holds released code. A production problem that must be fixed at once branches from `main`.

## Targets

| Target | Runs on |
|--------|---------|
| `net10.0-windows10.0.26100` (WinAppSDK head) | Windows |
| `net10.0-desktop` (desktop head) | macOS, and also Windows |

A Windows machine builds both targets. A Mac builds `net10.0-desktop` only. The .NET SDK and Uno.Sdk versions are pinned in `global.json`.

Write shared code first. Where code must differ by platform, follow what the code base already does:

- For macOS against Windows on the desktop head, use a run-time check: `OperatingSystem.IsMacOS()`. The desktop head is one build for both systems, so a compile-time symbol cannot separate them.
- For the WinAppSDK head against the desktop head, use the compile-time symbols `HAS_UNO` and `WINDOWS`, for example `#if HAS_UNO`.

Use paths and keyboard shortcuts that work on both platforms. A change that touches platform-specific code needs a test on that platform before it is merged.

## Build and test

Windows (PowerShell):

```powershell
# Build
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" StoryCAD.sln -t:Build -p:Configuration=Debug -p:Platform=x64

# Test. vstest.console.exe sees the Windows environment variables that some tests need
& "C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe" "StoryCADTests\bin\x64\Debug\net10.0-windows10.0.26100\StoryCADTests.dll"

# One test class
& "C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe" "StoryCADTests\bin\x64\Debug\net10.0-windows10.0.26100\StoryCADTests.dll" /Tests:StoryModelTests
```

Release build: the same build command with `-p:Configuration=Release`.

Run on macOS, from the `StoryCAD/` project folder:

```bash
dotnet run -f net10.0-desktop
```

A debugger on Windows cannot attach to the app on a Mac. Debug Mac problems on the Mac, or use the logs.

## Tests

- Arrange, Act, Assert inside each test. `[TestInitialize]` for setup, `[TestCleanup]` for teardown.
- Get services from the container with `Ioc.Default.GetRequiredService<T>()`. Do not build them by hand.
- Each public method of the API and of `OutlineService` has tests for its success path and its failure paths.
- Unit tests do not drive the UI. UI behavior is covered by the automation scripts in `StoryCADTests/AutomationScripts/` and the manual test plans in `StoryCADTests/ManualTests/`.

## The API has outside users

`StoryCADLib` is published, and other programs call its API. A change to a public API signature can break a program that the maintainers cannot see. Keep existing signatures; add, do not change. The contracts between the application and the Collaborator are in `StoryCADLib/Services/Collaborator/Contracts/` (`ICollaborator`, `IStoryCADAPI`).

## User manual

The manual's source is in `docs/` (Jekyll, Just the Docs theme). It is published at https://manual.storybuilder.org/ and, for the `dev` branch, at https://beta.manual.storybuilder.org/. Its readers are fiction writers, not programmers. The code and the manual should agree: when a change alters what a user sees, change the manual page in the same PR.

## Keep private material out of this repo

This repo is public. Do not add review findings, cost figures, account identifiers, or notes about the Foundation's private repos.
