# Reports Test Plan
**Time**: ~15 minutes
**Purpose**: Verify Print, PDF export, and Scrivener export functionality
**Priority**: Tier 2

## Platform Notes

| Feature | Windows | macOS |
|---------|---------|-------|
| Print to physical printer | Yes (Windows print window) | Yes (macOS print window) |
| PDF export | Yes (SkiaSharp) | Yes (SkiaSharp) — **primary output method** |
| Scrivener export | Yes | Yes |
| File save picker | Windows native | macOS native |

**macOS-specific concerns**:
- Print Reports makes a PDF document and shows it in the macOS print window.
- PDF export uses SkiaSharp on both platforms — verify font rendering and page layout on macOS.
- Scrivener .scriv project format should work cross-platform.

**Script**: `StoryCADTests/AutomationScripts/Reports.scs` runs this plan. The steps that read a PDF file, print, or need a Scrivener project stay manual; the script header lists them.

## Setup
1. Launch StoryCAD
2. Open sample outline "Danger Calls" (File > Open Sample Outline) or use an outline with multiple element types
3. Save As to a test location if needed

---

### RP-001: Open Print Reports Dialog
**Priority:** Critical
**Time:** ~1 minute

**Steps:**
1. Click Reports > Print Reports.
   **Expected:** The Generate Reports dialog opens. The Reports menu also has PDF Reports and Scrivener Reports.

2. Verify report options are displayed
   **Expected:** Check boxes for Story Overview, Story Problem Structure, Story Synopsis, Story World, Character Relationships and Include Images Appendix. Tabs for Problems, Characters, Scenes, Settings and Websites.

3. Verify individual element selection lists are available
   **Expected:** Can select specific Problems, Characters, Settings, Scenes for detailed reports

**Pass/Fail:** ______

---

### RP-002: PDF Export — Summary Reports
**Priority:** Critical
**Time:** ~3 minutes

**Steps:**
1. Click Reports > PDF Reports. Select Story Overview. On the Characters tab, select "Print a list of all Characters".
   **Expected:** Options selected

2. Click Confirm.
   **Expected:** File save picker opens

3. Choose a location and filename (e.g., "TestReport.pdf")
   **Expected:** PDF file created

4. Open the PDF in a viewer
   **Expected:** Contains Story Overview section and a list of all characters; text is readable; pages are US Letter size

**Pass/Fail:** ______

---

### RP-003: PDF Export — Individual Element Reports
**Priority:** High
**Time:** ~2 minutes

**Steps:**
1. In the dialog, select 1-2 specific Characters and 1 Problem for detailed reports
   **Expected:** Elements selected

2. Export to PDF
   **Expected:** PDF created

3. Verify PDF contains detailed information for selected elements only
   **Expected:** Character details (role, physical, social, etc.) and Problem details present; unselected elements not included

**Pass/Fail:** ______

---

### RP-004: PDF Export — All Reports
**Priority:** Medium
**Time:** ~2 minutes

**Steps:**
1. Check all report options and select all individual elements
   **Expected:** Everything selected

2. Export to PDF
   **Expected:** PDF created (may take a moment for large outlines)

3. Verify PDF is complete and paginated correctly
   **Expected:** Multiple pages; page breaks between sections; no overlapping text; no truncated content

**Pass/Fail:** ______

---

### RP-005: Print to Printer (Windows Only)
**Priority:** Medium
**Time:** ~2 minutes

**Steps:**
1. Select a few report options
   **Expected:** Options selected

2. Open the dialog with Reports > Print Reports. Click Confirm.
   **Expected:** The Windows print window opens

3. Select a printer (or "Microsoft Print to PDF")
   **Expected:** Print dialog shows printer options

4. Print the report
   **Expected:** Report prints correctly; page breaks are clean

**macOS:** Do the same steps. The macOS print window opens.

**Pass/Fail:** ______

---

### RP-006: Scrivener Export
**Priority:** Medium
**Time:** ~3 minutes

**Steps:**
1. Click Reports > Scrivener Reports
   **Expected:** File picker opens for selecting a .scriv project file

2. Select or create a target .scriv project
   **Expected:** Export begins

3. Verify export completes without errors
   **Expected:** Success message or status update

4. Open the .scriv project in Scrivener (if available)
   **Expected:** StoryCAD folder exists in the Binder with ExplorerView, NarratorView, and Miscellaneous subfolders

5. Verify document content matches StoryCAD outline
   **Expected:** Characters, Problems, Scenes, Settings have corresponding Scrivener documents with RTF content

6. Leave the StoryCAD folder in the Binder. Run Scrivener Reports again on the same .scrivx
   **Expected:** Export completes without errors

7. Open the .scriv project in Scrivener
   **Expected:** Binder has one StoryCAD folder (the previous folder was replaced). Scrivener does not report duplicate keys.

8. Click Reports > Scrivener Reports. In the file picker, click Cancel
   **Expected:** The file picker closes. The status bar does not show "Generate Scrivener reports completed" (#1752)

**Pass/Fail:** ______

---

### RP-007: Empty Outline Report
**Priority:** Low
**Time:** ~1 minute

**Steps:**
1. Click File > Open/Create file > Create new outline. Use the Blank Outline template.
   **Expected:** Outline created

2. Open Print Reports and try to export a PDF
   **Expected:** PDF generated with just the Story Overview; no errors from empty lists

**Pass/Fail:** ______

---

### RP-008: Print Button Visibility by Platform
**Priority:** High
**Time:** ~1 minute
**Platform:** Both

**Steps:**
1. Open the Print Reports dialog
   **Expected:** Dialog opens

2. **Windows**: Open the Reports menu.
   **Expected:** The menu has Print Reports (Ctrl+P), PDF Reports (Ctrl+Shift+P) and Scrivener Reports (Ctrl+R)

3. **macOS**: Open the Reports menu.
   **Expected:** The menu has Print Reports (⌘⇧P), PDF Reports (⌘P) and Scrivener Reports (⌘R). Print Reports opens the macOS print window.

**Pass/Fail:** ______

---

### RP-009: PDF on Windows
**Priority:** High
**Time:** ~2 minutes
**Platform:** Windows

This test examines the PDF report on the Windows head after the change to `UnoFeatures` (#1675).

**Steps:**
1. Open the sample outline "Danger Calls". Open the Print Reports dialog.
   **Expected:** The dialog opens.

2. Select Story Overview and List of Characters. Make a PDF file.
   **Expected:** StoryCAD makes the PDF file.

3. Open the PDF file.
   **Expected:** The PDF shows the text of the two reports.

**Pass/Fail:** ______

---

## REPORTS RESULT: _____ / 9 Passed

**Critical Issues**: ________________

**Tested by**: _________ **Date**: _________ **Platform**: _________
