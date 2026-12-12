# Mac setup for StoryCAD UI tests

This page sets up the maintainer's Mac mini so that a Claude Code session, started from the Windows computer over SSH, can run StoryCAD's macOS and iPad UI tests with no one at the Mac. It comes from [StoryCAD #1741](https://github.com/storybuilder-org/StoryCAD/issues/1741) and its design, `storybuilder-miscellaneous/devdocs/issue-1741-design.md`.

Three files in this folder do the work:

- `mac-setup.md`, this page: the person steps, the admin script, the session steps, what to redo after updates, and the rules for sessions.
- `mac-setup-admin.sh`, the admin script: every step that needs `sudo` (macOS's run-as-administrator command). A person runs it once, in Terminal, and types the password once.
- `mac-check.sh`, the check script: a session runs it before any UI test. It prints `ready` or `not ready` for each setup item, with the fix for each item that is not ready.

## How the session's input stays apart from a person's

No person uses the Mac while UI tests run (choice (a) of issue 1741). This choice needs no extra disk space: no second user account and no virtual machine.

A session starts UI tests only after 300 seconds with no keyboard or mouse input. The check script reads that time from `HIDIdleTime` (macOS's idle counter). The counter counts all input, a person's and the test driver's alike, so it says nothing once a run has started. For that reason a session tells the maintainer before a run starts and again when the Mac is free.

## Disk space

The Mac needs 30 GB free before the person steps, and 20 GB free after the setup, for builds and simulator data. These two values are the design's choice; they are not measured.

| Tool | Disk space |
|---|---|
| `~/.dotnet` (the .NET SDK and workloads) | to be measured |
| Appium and its drivers | to be measured |
| The Python venv | to be measured |
| The iOS simulator runtime | to be measured |

Session step 9 measures these and writes them here.

## Person steps

Do these at the Mac, in one sitting, in this order.

1. Make sure the Mac has 30 GB of free disk space.
2. In System Settings, General, Sharing, turn on Remote Login for your user.
3. Add the public key `storycad-mac.pub`, from the `issue-1741-setup` folder in My Drive, to `~/.ssh/authorized_keys` of your user.
4. On the Windows computer, in the Claude desktop app, save an SSH connection to the Mac with this key and your user.
5. If Xcode is not in `/Applications`, install it from the App Store with your Apple ID. Do not open Xcode.
6. In Terminal, not in a Claude session, run `sudo bash mac-setup-admin.sh` from this folder. Type your password once.
7. In System Settings, Lock Screen, set "Start Screen Saver when inactive" to Never.
8. In System Settings, Lock Screen, set "Require password after screen saver begins or display is turned off" to Never.
9. In VoiceOver Utility, turn on "Allow VoiceOver to be controlled with AppleScript".
10. Start VoiceOver once. On its first screen, choose the option that stops that screen from showing again. Stop VoiceOver.

The admin script does Xcode's first start (`xcodebuild -runFirstLaunch`), which installs Xcode's components. That is why step 5 does not open Xcode: opening it would ask for the password a second time.

The Mac2 driver's getting-started page says to give Xcode Helper the "Device Control and Data Access" permission. Its page `accessibility-permission.md` says the driver can find controls, click and type without it. This setup tests without the permission. If the check script's Mac2 item is not ready, the check script names the permission as the fix, and it becomes person step 11 here.

## The admin script

`mac-setup-admin.sh` runs these steps in order. It stops at the first step that fails and names it.

1. `xcode-select -s /Applications/Xcode.app/Contents/Developer`. The Mac2 driver needs the command line tools inside Xcode, not those in `/Library/Developer/CommandLineTools`.
2. `xcodebuild -license accept`.
3. `xcodebuild -runFirstLaunch`.
4. `automationmodetool enable-automationmode-without-authentication`. This stops the password window that appears when the Mac2 driver starts its test runner.
5. `pmset -a sleep 0 displaysleep 0`. This keeps the Mac and its display awake.

## Session steps

A Claude session on the Mac does these, without `sudo`, from the root of a StoryCAD clone.

1. Install the .NET SDK that `global.json` names into `~/.dotnet`:
   `curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh && bash /tmp/dotnet-install.sh --jsonfile global.json --install-dir ~/.dotnet`
2. Put `~/.dotnet` first in `PATH` in `~/.zprofile`:
   `export DOTNET_ROOT="$HOME/.dotnet"` and `export PATH="$HOME/.dotnet:$PATH"`.
3. If `StoryCAD/StoryCAD.csproj` has `StoryCADIos`, install the `ios` workload: `~/.dotnet/dotnet workload install ios`.
4. If `node` is not found, install Node.js with Homebrew: `brew install node`.
5. Install Appium and its drivers: `npm install -g appium`, `appium driver install mac2`, `appium driver install xcuitest`.
6. Make a Python venv (a private set of Python packages) in `~/storycad-automation/.venv` and install `Appium-Python-Client` in it:
   `python3 -m venv ~/storycad-automation/.venv && ~/storycad-automation/.venv/bin/pip install Appium-Python-Client`
7. Install the iOS simulator runtime: `xcodebuild -downloadPlatform iOS`.
8. If `xcrun simctl list devices` shows no iPad, make one with `xcrun simctl create`. Use an iPad device type from `xcrun simctl list devicetypes` and the newest iOS runtime.
9. Measure the disk space of `~/.dotnet`, of Appium and its drivers, of the venv and of the simulator runtime. Write each value in the table under "Disk space".
10. Find the `defaults` keys that person steps 9 and 10 changed. If a `defaults write` command can set the same key, put that command here as a session step and remove the person step.

## After a restart or an update

| When | Person step |
|---|---|
| The Mac restarts | Log in at the Mac's screen. FileVault (macOS disk encryption) prevents automatic login. |
| Xcode is updated | Do person step 6 again. |
| macOS is updated | Do person steps 6, 7 and 8 again. |
| The check script names a person step as the fix | Do that person step. |

## Rules for a Claude session on the Mac

1. Run `bash devdocs/tools/macos/mac-check.sh` before UI tests. Do not start UI tests if any item is `not ready`.
2. Start UI tests only when the check script ends with `start UI tests` (300 seconds or more with no input).
3. Before UI tests, tell the maintainer that a session is using the Mac. After them, tell the maintainer that the Mac is free.
4. On macOS, open StoryCAD with `appium:appPath` and also give `appium:bundleId`. Do not use `appium:bundleId` alone: other installed copies of StoryCAD share the bundle ID `com.storybuilder.storycad`, and the driver can attach to the wrong one.
5. On the iPad simulator, remove each app with StoryCAD's `CFBundleIdentifier`, then install the build with `xcrun simctl install`.
6. Take screenshots through the Mac2 driver, not with `screencapture`. The Mac2 driver needs no privacy permission for them (`RESULTS.md` of issue 1740).
7. Never ask a person to type a password into a Claude session. Every `sudo` step goes in the admin script.
8. Do not push to GitHub from the Mac. Write each change to a repo file into the `issue-1741-setup` folder in My Drive (Google Drive, synced on both computers). A session on the Windows computer puts the change on the branch.
