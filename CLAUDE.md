# StoryCAD repository facts

Read the [StoryBuilder development process](https://github.com/storybuilder-org/process/blob/main/process.md) before starting work.

## About StoryCAD

StoryCAD is a free, open-source outlining application for fiction writers, released under GNU GPL v3. It runs on Windows and macOS through the Uno Platform. A story's data stays on the user's machine. Telemetry and error reporting are opt-in.

## Branches

`dev` is the default branch and holds work for the next release. `main` holds released code.

## Targets

| Target | Runs on |
|--------|---------|
| `net10.0-windows10.0.26100` (WinAppSDK head) | Windows |
| `net10.0-desktop` (desktop head) | macOS, and also Windows |

A Windows machine builds both targets. A Mac builds `net10.0-desktop` only. The .NET SDK and Uno.Sdk versions are pinned in `global.json`.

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

A Windows debugger cannot attach to the app on a Mac.

## Test locations

UI automation scripts are in `StoryCADTests/AutomationScripts/`. Manual test plans are in `StoryCADTests/ManualTests/`.

## Published API

`StoryCADLib` is published and called by other programs. The Collaborator contracts (`ICollaborator`, `IStoryCADAPI`) are in `StoryCADLib/Services/Collaborator/Contracts/`.

## User manual

The manual source is in `docs/` and uses Jekyll with the Just the Docs theme. The released manual is at <https://manual.storybuilder.org/>. The manual for `dev` is at <https://beta.manual.storybuilder.org/>.
