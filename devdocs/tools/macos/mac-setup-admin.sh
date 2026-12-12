#!/bin/bash
# mac-setup-admin.sh: every Mac setup step for StoryCAD UI tests that needs
# sudo (issue 1741). A person runs it in Terminal at the Mac, not in a Claude
# session:
#
#     sudo bash mac-setup-admin.sh
#
# It stops at the first step that fails and names that step.
# Run it again after each update of Xcode or of macOS (mac-setup.md).

if [ "$(id -u)" -ne 0 ]; then
    echo "Run this script with sudo: sudo bash mac-setup-admin.sh"
    exit 1
fi

XCODE_DEVELOPER=/Applications/Xcode.app/Contents/Developer

run_step() {
    # run_step <number> <description> <command...>
    local number=$1 description=$2
    shift 2
    echo "Step $number: $description"
    if ! "$@"; then
        echo
        echo "Step $number did not pass: $description"
        echo "Command: $*"
        exit 1
    fi
}

run_step 1 "Use the command line tools in Xcode" \
    xcode-select -s "$XCODE_DEVELOPER"
run_step 2 "Accept the Xcode license" \
    xcodebuild -license accept
run_step 3 "Do the first start of Xcode (installs its components)" \
    xcodebuild -runFirstLaunch
run_step 4 "Let the Mac2 driver start its runner with no password window" \
    automationmodetool enable-automationmode-without-authentication
run_step 5 "Keep the Mac and its display awake" \
    pmset -a sleep 0 displaysleep 0

echo
echo "All five steps passed."
