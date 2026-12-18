# Preferences Test Plan
**Time**: ~10 minutes
**Purpose**: Verify all Preferences dialog tabs and settings persist correctly
**Priority**: Tier 2

## Platform Notes

| Feature | Windows | macOS |
|---------|---------|-------|
| Open Preferences | Preferences button on the command bar (Ctrl+,) | StoryCAD menu > Preferences... (Cmd+,) |
| Theme options | Light / Dark / System | Same (verify macOS dark mode integration) |
| Directory paths | Windows paths (C:\...) | macOS paths (/Users/...) |
| Store review | Links to Microsoft Store | Links to Mac App Store |
| File picker for directories | Windows folder picker | macOS folder picker |
| Collaborator menu item (PF-009 step 4) | Not applicable | Tools menu |

**macOS-specific concerns**:
- Theme switching should respect macOS system appearance. Verify "System" theme follows macOS dark/light mode.
- Directory pickers use macOS native dialogs. Verify they work and return valid paths.
- The "About" tab may show different store links on macOS.

**Script**: `StoryCADTests/AutomationScripts/Preferences.scs` runs this plan with Usage_Statistics_Test_Plan.md, in the automation VM only. The steps that need a restart of StoryCAD, a folder picker or a web browser stay manual; the script header lists them.

## Setup
1. Launch StoryCAD
2. Note current preferences so you can restore them after testing
3. Have an outline open (some settings only apply when a file is open)

---

### PF-001: Open and Navigate Preferences Dialog
**Priority:** Critical
**Time:** ~1 minute

**Steps:**
1. Click the Preferences button on the command bar (macOS: StoryCAD menu > Preferences...)
   **Expected:** Preferences dialog opens

2. Verify tabs are visible (Account, Save Locations, Backup, Privacy, Other, About, What's new)
   **Expected:** All tabs display and are clickable. A developer build (no .env) also has a Dev tab

3. Click through each tab
   **Expected:** Each tab loads its content without errors

**Pass/Fail:** ______

---

### PF-002: User Information
**Priority:** High
**Time:** ~4 minutes

**Steps:**
1. Go to the Account tab
   **Expected:** Fields for Your first name, Your surname, Your email, Confirm your email, and a Delete My Data button

2. Enter or update the first name and surname
   **Expected:** Fields accept text

3. Enter an email address and enter it again in Confirm your email
   **Expected:** Both fields accept text; the confirmation field is not saved as a preference

4. Try `test123` in both email fields and click Save
   **Expected:** The dialog stays open and explains that the address format is invalid

5. Try `writer@gmial.com` in both fields and click Save
   **Expected:** The dialog stays open and suggests `writer@gmail.com`; the app does not change the typed address. Click Save again to explicitly keep the entered address.

6. Enter two different, otherwise valid email addresses and click Save
   **Expected:** The dialog stays open and reports that the entries do not match

7. Enter a valid address with a matching confirmation
   **Expected:** Both fields contain the same address

8. Go to the Privacy tab and toggle the "Send error logs" check box
   **Expected:** Check box toggles

9. Click Save
   **Expected:** If DNS cannot verify a mail route, the first Save shows a warning and the dialog remains open. Click Save again to acknowledge the warning and continue. An unchanged legacy address with invalid syntax does not block unrelated preference changes.

10. Reopen Preferences
   **Expected:** All entered values persisted

**Pass/Fail:** ______

---

### PF-002a: Initial Setup Email
**Priority:** High
**Time:** ~2 minutes

**Steps:**
1. Launch StoryCAD with no initialized preferences
   **Expected:** The first-run setup page includes Email address and Confirm email address fields

2. Enter `test123` in both fields and click Continue
   **Expected:** Setup stays open and explains that the address format is invalid

3. Enter `writer@gmial.com` in both fields and click Continue
   **Expected:** Setup stays open and suggests `writer@gmail.com`; the app does not change the typed address. Click Continue again to explicitly keep the entered address.

4. Enter two different valid addresses and click Continue
   **Expected:** Setup stays open and reports that the entries do not match

5. Enter a valid address with matching confirmation and click Continue
   **Expected:** If DNS cannot verify a mail route, setup stays open and displays a warning. A second Continue click acknowledges the warning and proceeds; offline or indeterminate DNS does not permanently block setup.

**Pass/Fail:** ______

---

### PF-003: Theme Switching
**Priority:** High
**Time:** ~2 minutes

**Steps:**
1. In Preferences, go to the Other tab and find Preferred Theme
   **Expected:** Options: Use system theme, Light Theme, Dark Theme

2. Select "Dark Theme"
   **Expected:** Selection accepted

3. Save and close Preferences
   **Expected:** No prompt; the status bar shows "Theme will be applied when you restart." Restart StoryCAD for steps 4 to 6

4. Verify the UI reflects the dark theme
   **Expected:** Dark background, light text throughout the app

5. Switch to "Light Theme"
   **Expected:** Light background, dark text

6. Switch to "Use system theme"
   **Expected:** Follows OS dark/light setting

**Pass/Fail:** ______

---

### PF-004: AutoSave Settings
**Priority:** High
**Time:** ~1 minute

**Steps:**
1. Go to the Backup tab and find the "Automatically Save every" check box
   **Expected:** Check box and a seconds interval field visible

2. Check and clear "Automatically Save every"
   **Expected:** Check box toggles; the interval field is disabled when it is clear

3. Set interval to 15 seconds (minimum)
   **Expected:** Accepted

4. Try setting interval below 15 or above 60
   **Expected:** Value clamped or validation error shown

5. Save and reopen
   **Expected:** Settings persisted

**Pass/Fail:** ______

---

### PF-005: Backup Settings
**Priority:** Medium
**Time:** ~2 minutes

**Steps:**
1. Go to the Backup tab
   **Expected:** "Make a backup of the story when opened" and "Make timed backups" check boxes and the "How often should backups be made? (Minutes)" field visible

2. Check and clear "Make a backup of the story when opened"
   **Expected:** Check box toggles

3. Check and clear "Make timed backups"
   **Expected:** Check box toggles

4. Go to the Save Locations tab and change the Backup directory using the folder picker
   **Expected:** Native folder picker opens; new path appears after selection

5. Save and reopen
   **Expected:** All backup settings persisted, including directory path

**Pass/Fail:** ______

---

### PF-006: Search Engine Preference
**Priority:** Low
**Time:** ~1 minute

**Steps:**
1. Go to the Other tab and find Preferred Search Engine
   **Expected:** Drop-down with options DuckDuckGo, Google, Bing, Yahoo

2. Change the selection
   **Expected:** New engine selected

3. Save and reopen
   **Expected:** Selection persisted

**Pass/Fail:** ______

---

### PF-007: Project Directory Setting
**Priority:** Medium
**Time:** ~1 minute

**Steps:**
1. Go to the Save Locations tab and find the Project directory field
   **Expected:** Current path displayed with a browse button

2. Click browse and select a new directory
   **Expected:** Native folder picker; path updates

3. Save and reopen
   **Expected:** New path persisted

**Pass/Fail:** ______

---

### PF-008: About Tab
**Priority:** Low
**Time:** ~1 minute

**Steps:**
1. Click the About tab
   **Expected:** Version info, Open Logs folder button, contributors link, store review link, social media buttons visible

2. Verify version number is displayed
   **Expected:** Shows current StoryCAD version

3. Click the store review link (if safe to do so)
   **Expected:** Opens appropriate store (Microsoft Store on Windows, Mac App Store on macOS)

4. Click the YouTube button
   **Expected:** The browser opens the StoryCAD channel, https://www.youtube.com/@StoryCAD

**Pass/Fail:** ______

---

### PF-009: Show Collaborator
**Priority:** Medium
**Time:** ~3 minutes

**Precondition:** A StoryCAD build that includes Collaborator (the Collaborator button is on the command bar). On macOS, Hide in-window toolbar is cleared.

**Steps:**
1. Open Preferences, select the Other tab, and make sure Show Collaborator is checked
   **Expected:** Show Collaborator is checked

2. Clear Show Collaborator and click Save
   **Expected:** Dialog closes without a restart prompt

3. Look at the command bar
   **Expected:** The Collaborator button and the Buy Credits button are not on the command bar

4. (macOS only) Open the Tools menu
   **Expected:** The Tools menu has no Collaborator item

5. Open Preferences, check Show startup page, click Save, and restart StoryCAD
   **Expected:** The startup help dialog appears

6. Look at the startup help dialog
   **Expected:** The Meet Collaborator (Video) link is still there

7. Look at the command bar after the restart
   **Expected:** The Collaborator button is not on the command bar

8. Open Preferences, check Show Collaborator, and click Save
   **Expected:** Dialog closes

9. Look at the command bar
   **Expected:** The Collaborator button and the Buy Credits button are on the command bar again

10. Open Preferences, clear Show Collaborator, and click Cancel
    **Expected:** The buttons stay on the command bar

**Pass/Fail:** ______

---

### PF-010: Text Color After a Theme Change
**Priority:** High
**Time:** ~4 minutes
**Platform:** Do this test on Windows and on macOS.

A theme change applies after a restart of StoryCAD.

**Steps:**
1. In Preferences, set Preferred Theme to Dark Theme. Restart StoryCAD.
   **Expected:** StoryCAD shows the dark theme.

2. Type text in a rich text field. Save the outline.
   **Expected:** The text is light.

3. Set Preferred Theme to Light Theme. Restart StoryCAD. Open the outline.
   **Expected:** The text is black.

4. Type more text in the same field. Save the outline.
   **Expected:** The new text is black.

5. Set Preferred Theme to Dark Theme. Restart StoryCAD. Open the outline.
   **Expected:** All the text in the field is light.

**Pass/Fail:** ______

---

### PF-011: Outline from a Previous Version
**Priority:** High
**Time:** ~4 minutes
**Platform:** Windows

**Precondition:** A release of StoryCAD that does not have the repair for #1675, and the build that you test.

**Steps:**
1. Open the previous release. Set Preferred Theme to Dark Theme. Restart StoryCAD.
   **Expected:** StoryCAD shows the dark theme.

2. Type text in a rich text field. Save the outline. Close StoryCAD.
   **Expected:** StoryCAD saves the file.

3. Open the build that you test. Set Preferred Theme to Light Theme. Restart StoryCAD.
   **Expected:** StoryCAD shows the light theme.

4. Open the outline of step 2.
   **Expected:** The text is black.

**Pass/Fail:** ______

---

## PREFERENCES RESULT: _____ / 11 Passed

**Critical Issues**: ________________

**Tested by**: _________ **Date**: _________ **Platform**: _________
