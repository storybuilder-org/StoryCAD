# Core File Operations Test Plan
**Time**: ~20 minutes  
**Purpose**: Verify essential file operations work correctly

## Platform Notes

| Action | Windows | macOS |
|--------|---------|-------|
| Save | Ctrl+S | Cmd+S |
| Open/Create file | Ctrl+O | Cmd+O |
| Save As | Ctrl+Shift+S | Cmd+Shift+S |
| File dialogs | Windows native | macOS native |
| Test folder location | Documents\TestInputs | ~/Documents/TestInputs |

**macOS testers**: Substitute Cmd for Ctrl. File pickers are macOS-native — use the sidebar to navigate. The test folder path will use forward slashes.

## Setup
1. Launch StoryCAD
2. Note: Sample outlines are in File > Open/Create file > Sample outlines
3. Create test folder: TestInputs/CoreTests (in Documents or a convenient location)

---

### CF-001: New Story Creation
**Priority:** Critical  
**Time:** ~2 minutes

**Steps:**
1. Click File > Open/Create file > Create new outline  
   **Expected:** The New outline page opens; Project path is the folder from Preferences

2. Set Project path to TestInputs/CoreTests, enter "CF002_TestSave" as Project Name, and click Create outline  
   **Expected:** The outline file is created at once; title bar shows "Currently editing CF002_TestSave"

3. Enter "Core Test Story" in the Name field  
   **Expected:** Tree updates to show name

4. Add Story Idea text  
   **Expected:** Text saves in field

5. Verify the changed indicator  
   **Expected:** The pencil icon in the status bar is red

**Pass/Fail:** ______

---

### CF-002: Save New Story
**Priority:** Critical  
**Time:** ~1 minute

**Steps:**
1. With new story from CF-001, press Ctrl+S (Cmd+S on macOS)  
   **Expected:** File saves silently; the outline got its name and folder when it was created, so no Save dialog appears

2. Verify the changed indicator cleared  
   **Expected:** The pencil icon is green

3. Check title bar  
   **Expected:** Shows "Currently editing CF002_TestSave"

**Pass/Fail:** ______

---

### CF-003: Open Existing Story
**Priority:** Critical  
**Time:** ~2 minutes

**Steps:**
1. Click File > Close Story, then File > Open/Create file (or Ctrl+O / Cmd+O) > Open from file  
   **Expected:** Open dialog appears

2. Select CF002_TestSave.stbx from the CoreTests folder  
   **Expected:** File opens

3. Verify content preserved  
   **Expected:** "Core Test Story" and idea text present

**Pass/Fail:** ______

---

### CF-004: Save As Function
**Priority:** High  
**Time:** ~1 minute

**Steps:**
1. With file open, press Ctrl+Shift+S  
   **Expected:** Save as dialog appears

2. Change New project Name to "CF004_SaveAs.stbx" and click Save  
   **Expected:** File saves with new name

3. Verify title bar updated  
   **Expected:** Shows "Currently editing CF004_SaveAs"

4. Verify original file still exists  
   **Expected:** Both files in folder; File > Open/Create file > Open from file opens CF002_TestSave

**Pass/Fail:** ______

---

### CF-005: Open Sample Outline
**Priority:** Medium  
**Time:** ~1 minute

**Steps:**
1. Click File > Open/Create file > Sample outlines  
   **Expected:** List of samples

2. Select "Hamlet" and click Open sample  
   **Expected:** Sample opens

3. Browse the outline content  
   **Expected:** Can navigate and view all elements

4. Click File > Close Story without changing anything  
   **Expected:** No save prompt

**Pass/Fail:** ______

---

### CF-006: Unsaved Changes Dialog
**Priority:** Critical  
**Time:** ~2 minutes

**Steps:**
1. Open any story and make a change  
   **Expected:** The pencil icon turns red

2. Click File > Exit  
   **Expected:** "Save changes?" dialog with Yes, No and Cancel

3. Click Cancel  
   **Expected:** StoryCAD stays open. The change is in the outline. The pencil icon is red

4. Click File > Exit, then press Escape  
   **Expected:** The same result as step 3

5. Click File > Exit, then click No  
   **Expected:** Exits without saving

6. Start StoryCAD and reopen the file  
   **Expected:** Changes not present

**Pass/Fail:** ______

---

### CF-007: Open Another Outline With Unsaved Changes
**Priority:** Critical  
**Time:** ~5 minutes

**Steps:**
1. Open a story and make a change. Open File > Open/Create file, select a recent file, and click Open Outline  
   **Expected:** "Save changes?" dialog with Yes, No and Cancel

2. Click Cancel  
   **Expected:** The first story stays open. The change is in the outline. The pencil icon is red

3. Do steps 1 and 2 again with a sample outline  
   **Expected:** The same results

4. Do steps 1 and 2 again with a backup  
   **Expected:** The same results

5. Do steps 1 and 2 again with Create new outline  
   **Expected:** The same results. No new outline file is in the folder

6. Select a sample outline again, then click No  
   **Expected:** The sample opens

7. Open the first story  
   **Expected:** Changes not present

8. Make a change. Select a sample outline, then click Yes  
   **Expected:** The sample opens

9. Open the first story  
   **Expected:** Changes present

10. With no change in the story, select a sample outline  
    **Expected:** The sample opens. No "Save changes?" dialog

**Pass/Fail:** ______

---

### CF-008: Unsaved Changes on the Paths With No Script
**Priority:** Critical  
**Time:** ~5 minutes

The automation script does not do these steps. Do CF-006, CF-007 and CF-008 on Windows and on macOS.

**Steps:**
1. Open a story and make a change. Click the main window's Close (X) button  
   **Expected:** "Save changes?" dialog with Yes, No and Cancel

2. Click Cancel  
   **Expected:** StoryCAD stays open. The change is in the outline

3. Click the main window's Close (X) button, then click No  
   **Expected:** StoryCAD exits

4. Start StoryCAD and reopen the file  
   **Expected:** Changes not present

5. Make a change. Open File > Open/Create file, click Open from file, and cancel the file picker  
   **Expected:** No "Save changes?" dialog. The story stays open. The pencil icon is red

6. Click Open from file again and pick a different outline file  
   **Expected:** "Save changes?" dialog appears after the file picker closes

7. Click Cancel. With StoryCAD still open, double-click a different .stbx file in Explorer (Finder on macOS)  
   **Expected:** "Save changes?" dialog in StoryCAD

8. Click Cancel  
   **Expected:** The first story stays open. The change is in the outline

9. macOS only: select StoryCAD > Quit StoryCAD on the menu bar, then click Cancel  
   **Expected:** StoryCAD stays open. The change is in the outline

**Pass/Fail:** ______

---

### CF-009: File Open Menu After Changes to the Files
**Priority:** High  
**Time:** ~5 minutes

No unit test or automation script does steps 1 to 4 and step 7 (#1716).

**Steps:**
1. Open three different outlines, one after the other. Open File > Open/Create file and write down the names on Recently opened. Close StoryCAD  
   **Expected:** Recently opened shows the three outlines

2. In Explorer (Finder on macOS), change the name of the file of the outline on the first row  
   **Expected:** The file has the new name

3. Start StoryCAD. Open File > Open/Create file  
   **Expected:** Recently opened shows two rows. The outline with the changed file name is not on the list

4. Click row 2, then click Open Outline  
   **Expected:** The outline with the name of row 2 opens

5. Make sure that the backup folder in Preferences has two backups or more. Open File > Open/Create file and click Backups  
   **Expected:** The first row, the newest backup, shows as selected

6. Click the last row, then click Close. Open File > Open/Create file again and click Backups  
   **Expected:** The first row shows as selected

7. Click Close. Move all the backups out of the backup folder. Open File > Open/Create file, click Backups, then click Open backup  
   **Expected:** No row shows as selected. No file opens. StoryCAD continues to operate

8. Put the backups back in the backup folder. Give the file of step 2 its first name again

**Pass/Fail:** ______

---

### CF-010: File and Folder Boxes in Administrator Mode
**Priority:** Medium  
**Time:** ~15 minutes  
**Platform:** Windows only

A file box or a folder box is the dialog of Windows in which you select a file or a folder. Do all the steps two times. The first time, right-click StoryCAD in the Start menu and select Run as administrator. The second time, start StoryCAD as usual (#1724). `File-Open-From-File.scs` does step 1 with the automation runner.

**Steps:**
1. Open File > Open/Create file and click Open from file. Select an outline  
   **Expected:** The file box opens. The outline opens

2. Open File > Open/Create file and click Create new outline. Click Browse  
   **Expected:** The folder box opens. The folder that you select shows in the dialog

3. Click Save Story As. Click Browse  
   **Expected:** The folder box opens. The folder that you select shows in the dialog

4. Click Create Backup. Click Browse  
   **Expected:** The folder box opens. The folder that you select shows in the dialog

5. Open Preferences. Click each of the two Browse buttons  
   **Expected:** The folder box opens each time. The folder that you select shows in Preferences

6. Click Copy Elements to Another Outline. Click Browse. Select an outline  
   **Expected:** The file box opens. The elements of that outline show in the dialog

7. Select a Problem. On the page of the beat sheet, click Save beat sheet to file. Type a new name and click Save  
   **Expected:** The save box opens. The new `.stbeat` file is in the folder that you selected

8. Do step 7 again with the same name  
   **Expected:** The save box shows a question before it replaces the file

9. Load the `.stbeat` file of step 7 with the button that loads a beat sheet  
   **Expected:** The file box opens. The beats of the file show

10. Click PDF Reports. Select a report and export it to a PDF file  
    **Expected:** The save box opens. The PDF file is in the folder that you selected

11. Click Scrivener Reports. Click the button that selects the Scrivener project, and select a `.scrivx` file  
    **Expected:** The file box opens. The path of the `.scrivx` file shows in the dialog

12. Select a Character. On the page with the pictures, click Add Picture and select an image  
    **Expected:** The file box opens. The picture shows

13. Close StoryCAD. Give `Preferences.json` in the folder of StoryCAD data a different name. Start StoryCAD. On the first page, click each Browse button  
    **Expected:** The folder box opens each time. The folder that you select shows on the page

14. Close StoryCAD. Give `Preferences.json` its first name again

**Pass/Fail:** ______

---

## CORE FILE OPS RESULT: _____ / 10 Passed

**Critical Issues**: ________________

**Tested by**: _________ **Date**: _________
