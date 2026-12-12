#!/bin/bash
# mac-check.sh: checks the Mac setup for StoryCAD UI tests (issue 1741).
# Run it in a Claude session on the Mac, without sudo, before any UI test.
# It prints "ready" or "not ready" for each check item, with the fix from
# mac-setup.md, then the idle time with "start UI tests" or "wait".
# Exit code: 0 when every item is ready, 1 when any item is not ready.
#
# Written for the bash 3.2 that macOS ships.

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../../.." && pwd)"
AUTOMATION_DIR="$HOME/storycad-automation"
CHECK_PORT=4790
MAC2_LIMIT_S=600
IDLE_NEEDED_S=300
FREE_GB_NEEDED=20

not_ready_count=0

report() {
    # report <0 for ready, other for not ready> <item> <fix>
    if [ "$1" -eq 0 ]; then
        printf 'ready      %s\n' "$2"
    else
        printf 'not ready  %s\n           fix: %s\n' "$2" "$3"
        not_ready_count=$((not_ready_count + 1))
    fi
}

# Free disk space
check_disk() {
    local free_gb
    free_gb=$(df -g "$HOME" | awk 'NR==2 {print $4}')
    [ -n "$free_gb" ] && [ "$free_gb" -ge "$FREE_GB_NEEDED" ]
}

# SSH: this shell came in over SSH, and the key of task 2 is allowed.
check_ssh() {
    [ -n "$SSH_CONNECTION" ] && grep -q 'storycad-mac' "$HOME/.ssh/authorized_keys" 2>/dev/null
}

# A user is logged in at the screen, and the screen is not locked.
check_console() {
    local root
    root=$(ioreg -n Root -d1)
    echo "$root" | grep -q '"kCGSSessionUserNameKey"="[^"]' || return 1
    ! echo "$root" | grep -q '"CGSSessionScreenIsLocked"=Yes'
}

check_screensaver() {
    [ "$(defaults -currentHost read com.apple.screensaver idleTime 2>/dev/null)" = "0" ]
}

check_sleep() {
    local sleep_v display_v
    sleep_v=$(pmset -g | awk '$1 == "sleep" {print $2; exit}')
    display_v=$(pmset -g | awk '$1 == "displaysleep" {print $2; exit}')
    [ "$sleep_v" = "0" ] && [ "$display_v" = "0" ]
}

check_xcode_select() {
    [ "$(xcode-select -p 2>/dev/null)" = "/Applications/Xcode.app/Contents/Developer" ]
}

check_license() {
    xcodebuild -license check >/dev/null 2>&1
}

check_first_launch() {
    xcodebuild -checkFirstLaunchStatus >/dev/null 2>&1
}

# The .NET SDK: from ~/.dotnet, and a version that global.json accepts.
# global.json uses rollForward latestPatch: the same feature band
# (for example 11.0.1xx) and a patch at or above the one it names.
check_dotnet() {
    local want have
    [ "$(command -v dotnet)" = "$HOME/.dotnet/dotnet" ] || return 1
    want=$(plutil -extract sdk.version raw -o - "$REPO_ROOT/global.json" 2>/dev/null) || return 1
    have=$(cd "$REPO_ROOT" && dotnet --version 2>/dev/null) || return 1
    [ "${want%.*}" = "${have%.*}" ] || return 1
    local want_p=${want##*.} have_p=${have##*.}
    [ "${want_p:0:1}" = "${have_p:0:1}" ] && [ "$have_p" -ge "$want_p" ]
}

check_ios_workload() {
    grep -q 'StoryCADIos' "$REPO_ROOT/StoryCAD/StoryCAD.csproj" || return 0
    dotnet workload list 2>/dev/null | grep -qE '^ios[[:space:]]'
}

check_node() {
    node --version >/dev/null 2>&1
}

check_appium_drivers() {
    local list
    list=$(appium driver list --installed 2>&1) || return 1
    echo "$list" | grep -q 'mac2' && echo "$list" | grep -q 'xcuitest'
}

# The same test that "appium driver doctor mac2" makes for Automation Mode.
check_automation_mode() {
    appium driver doctor mac2 >/dev/null 2>&1 || return 1
    automationmodetool 2>&1 | grep -q 'DOES NOT REQUIRE'
}

check_venv() {
    "$AUTOMATION_DIR/.venv/bin/python" -c "import appium" >/dev/null 2>&1
}

# An iPad device of iOS 17 or later.
check_ipad() {
    xcrun simctl list devices 2>/dev/null | awk '
        /^-- iOS [0-9]+/ { split($3, v, "."); major = v[1] + 0; next }
        /^-- /           { major = 0; next }
        /iPad/ && major >= 17 { found = 1 }
        END { exit found ? 0 : 1 }'
}

stop_runner() {
    pkill -f WebDriverAgentRunner >/dev/null 2>&1
    sleep 1
}

# Part 3.9 of the design: a Mac2 session with no app, its page source and a
# screenshot, within MAC2_LIMIT_S seconds. A password window stops the
# session, and the limit then gives "not ready".
check_mac2() {
    local log="$AUTOMATION_DIR/check-appium.log"
    local base="http://127.0.0.1:$CHECK_PORT"
    local server_pid session_id result=1 i

    mkdir -p "$AUTOMATION_DIR"
    stop_runner
    appium --port "$CHECK_PORT" >"$log" 2>&1 &
    server_pid=$!
    for i in $(seq 1 30); do
        curl -s "$base/status" 2>/dev/null | grep -q '"ready":true' && break
        sleep 1
    done

    session_id=$(curl -s --max-time "$MAC2_LIMIT_S" -X POST "$base/session" \
        -H 'Content-Type: application/json' \
        -d '{"capabilities":{"alwaysMatch":{"platformName":"mac","appium:automationName":"Mac2"}}}' \
        | sed -n 's/.*"sessionId":"\([^"]*\)".*/\1/p')

    if [ -n "$session_id" ]; then
        if curl -s --max-time 120 "$base/session/$session_id/source" | grep -q 'XCUIElementType' &&
           curl -s --max-time 120 "$base/session/$session_id/screenshot" | grep -q '"value":"iVBOR'; then
            result=0
        fi
        curl -s --max-time 60 -X DELETE "$base/session/$session_id" >/dev/null 2>&1
    fi

    kill "$server_pid" >/dev/null 2>&1
    wait "$server_pid" 2>/dev/null
    stop_runner
    return $result
}

# Part 3.10 of the design: VoiceOver takes a command from AppleScript.
check_voiceover() {
    local result=1 i
    open -a VoiceOver || return 1
    for i in $(seq 1 15); do
        pgrep -x VoiceOver >/dev/null && break
        sleep 1
    done
    sleep 2
    osascript -e 'tell application "VoiceOver" to output "check"' >/dev/null 2>&1 && result=0
    killall VoiceOver >/dev/null 2>&1
    return $result
}

idle_seconds() {
    ioreg -c IOHIDSystem | awk '/HIDIdleTime/ { print int($NF / 1000000000); exit }'
}

echo "StoryCAD Mac setup check, $(date '+%Y-%m-%d %H:%M')"
echo

check_disk;            report $? "Free disk space (${FREE_GB_NEEDED} GB or more)" \
    "Free disk space on the Mac. mac-setup.md gives the size of each tool."
check_ssh;             report $? "SSH connection with the storycad-mac key" \
    "Person steps 2 to 4 of mac-setup.md."
check_console;         report $? "A user is logged in and the screen is not locked" \
    "Log in at the Mac's screen (mac-setup.md, after a restart)."
check_screensaver;     report $? "Screen saver never starts" \
    "Person step 7 of mac-setup.md."
check_sleep;           report $? "Sleep and display sleep are off" \
    "Run the admin script again (person step 6 of mac-setup.md)."
check_xcode_select;    report $? "Xcode is the selected developer folder" \
    "Person step 5, then run the admin script again (person step 6)."
check_license;         report $? "The Xcode license is accepted" \
    "Run the admin script again (person step 6 of mac-setup.md)."
check_first_launch;    report $? "The first start of Xcode is done" \
    "Run the admin script again (person step 6 of mac-setup.md)."
check_dotnet;          report $? "The .NET SDK of global.json, from ~/.dotnet" \
    "Session steps 1 and 2 of mac-setup.md."
check_ios_workload;    report $? "The ios workload (only when StoryCAD has StoryCADIos)" \
    "Session step 3 of mac-setup.md."
check_node;            report $? "Node.js" \
    "Session step 4 of mac-setup.md."
check_appium_drivers;  report $? "Appium with the mac2 and xcuitest drivers" \
    "Session step 5 of mac-setup.md."
check_automation_mode; report $? "Automation Mode needs no password" \
    "Run the admin script again (person step 6 of mac-setup.md)."
check_venv;            report $? "The Python venv with Appium-Python-Client" \
    "Session step 6 of mac-setup.md."
check_ipad;            report $? "An iPad simulator of iOS 17 or later" \
    "Session steps 7 and 8 of mac-setup.md."
check_mac2;            report $? "A Mac2 session opens, gives the page source and a screenshot" \
    "Read $AUTOMATION_DIR/check-appium.log. If a password window stopped the session, run the admin script again. If the driver cannot find controls, give Xcode Helper the permission: open /Applications/Xcode.app/Contents/Developer/Platforms/MacOSX.platform/Developer/Library/Xcode/Agents/ in Finder, then drag Xcode Helper into System Settings, Privacy & Security, Device Control and Data Access. Then add that permission to the person steps of mac-setup.md."
check_voiceover;       report $? "VoiceOver takes commands from AppleScript" \
    "Person steps 9 and 10 of mac-setup.md."

echo
idle=$(idle_seconds)
if [ -n "$idle" ] && [ "$idle" -ge "$IDLE_NEEDED_S" ]; then
    echo "Idle time: ${idle} s. start UI tests"
else
    echo "Idle time: ${idle:-unknown} s. wait (UI tests need ${IDLE_NEEDED_S} s with no input)"
fi

echo
if [ "$not_ready_count" -eq 0 ]; then
    echo "All check items are ready."
    exit 0
fi
echo "$not_ready_count check item(s) not ready."
exit 1
