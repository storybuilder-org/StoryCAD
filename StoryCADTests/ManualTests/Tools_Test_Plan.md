# StoryCAD Tools Menu Test Plan
**Time**: ~15 minutes  
**Purpose**: Verify all Tools menu functions, and the builder tools on the element forms, work correctly

## Platform Notes

| Action | Windows | macOS |
|--------|---------|-------|
| Tools menu | Toolbar dropdown | Same |
| Dialog behavior | Windows ContentDialog | UNO ContentDialog (same visual) |

**macOS testers**: All tools use ContentDialog overlays — behavior should be identical on both platforms.

**Script**: `StoryCADTests/AutomationScripts/Tools.scs` runs this plan and Copy_Elements_Test_Plan.md.

**Not in this plan**: Copy Elements (see Copy_Elements_Test_Plan.md), Beat Tree (see Beat_Tree_Test_Plan.md), and Search, which is the box above the Navigation Pane, not a Tools menu item (see Core_Navigation.md CN-005).

## Setup
1. Launch StoryCAD
2. Open sample outline "Danger Calls" (File > Open Sample Outline)
3. Disable auto-save in Preferences if not already done

Master Plots, Dramatic Situations and Stock Scenes add their new element as the last child of the selected node.

---

### TT-001: Master Plots Tool
**Priority:** High  
**Time:** ~2 minutes

**Steps:**
1. Select Story Overview node  
   **Expected:** Node highlighted

2. Click Tools > Plotting Aids > Master Plots  
   **Expected:** "Master plots" dialog opens with a Master Plot list

3. Select "Quest"  
   **Expected:** The notes for Quest appear below the list

4. Click "Copy"  
   **Expected:** A Problem named "Quest" is added under Story Overview; its Notes hold the master plot's notes

5. Verify nodes in tree  
   **Expected:** The new Problem is visible. A master plot with more than one scene (Ascent/Descent) also adds its scenes under the new Problem

**Pass/Fail:** ______

---

### TT-002: Dramatic Situations Tool  
**Priority:** Medium  
**Time:** ~2 minutes

**Steps:**
1. Select the Problem "Catching the drug dealer Lacas"  
   **Expected:** Problem form displays

2. Click Tools > Plotting Aids > Dramatic Situations  
   **Expected:** "Dramatic situations" dialog opens with a list of 36 situations

3. Select "Deliverance"  
   **Expected:** "Deliverance" shows in the list box

4. Click "Copy as scene"  
   **Expected:** A Scene named "Deliverance" is added under the Problem; its Notes hold the situation's text. "Copy as problem" adds a Problem the same way

**Pass/Fail:** ______

---

### TT-003: Stock Scenes Tool
**Priority:** Medium  
**Time:** ~2 minutes

**Steps:**
1. Select the Problem "Catching the drug dealer Lacas", then click Tools > Plotting Aids > Stock Scenes  
   **Expected:** "Stock scenes" dialog opens

2. Select "Chase Scenes" in Scene Categories  
   **Expected:** The Scenes list shows the chase scenes

3. Select "The chase leads into an ambush"  
   **Expected:** Row highlighted

4. Click "Add Scene"  
   **Expected:** A Scene named "The chase leads into an ambush" is added under the Problem

**Pass/Fail:** ______

---

### TT-004: Key Questions Tool
**Priority:** High  
**Time:** ~2 minutes

**Steps:**
1. Select a Character node  
   **Expected:** Character form displays

2. Click Tools > Key Questions  
   **Expected:** "Key questions" dialog opens. The Story Element Type box does not follow the selected node; on the first open it shows Story Overview

3. Select "Character" in Story Element Type, then click "Next Question" and "Previous Question"  
   **Expected:** Questions for a character show, each with the tab it is about

4. Select "Problem" in Story Element Type, then click "Close"  
   **Expected:** Questions update for Problem type; the dialog closes

**Pass/Fail:** ______

---

### TT-005: Search Function
Removed: Search is the box above the Navigation Pane, not a Tools menu item. Core_Navigation.md CN-005 tests it.

---

### TT-006: Trait Builder and Flaw Builder
**Priority:** Low  
**Time:** ~2 minutes

These tools are buttons on the Character form, not Tools menu items.

**Steps:**
1. Select the Character "Leonard Kraskin"  
   **Expected:** Character form displays

2. On the Outer Traits tab, click "Trait Builder"  
   **Expected:** "Trait builder" dialog opens with Trait Categories and Examples

3. Select "Behaviors", select "(Behavior): Amiable", and click "Copy trait"  
   **Expected:** The trait is added to the character's trait list

4. On the Flaw tab, click "Flaw Builder"  
   **Expected:** "Flaw Builder" dialog opens with Wound Category and Wound Summary

5. Select "Crime and Victimization" and "A carjacking", and click "Copy flaw example"  
   **Expected:** The Flaw box holds "A carjacking"

**Pass/Fail:** ______

---

### TT-007: Conflict Builder Tool
**Priority:** Low  
**Time:** ~1 minute

**Steps:**
1. Select the Problem "Catching the drug dealer Lacas"  
   **Expected:** Problem form displays

2. On the Protagonist tab, click "Conflict Builder". It is a button on the Protagonist and Antagonist tabs, not a Tools menu item  
   **Expected:** "Conflict builder" dialog opens with Conflict Categories, Subcategories and Examples

3. Select "Structural", "External changes (drought, flood, need to migrate, etc.)" and "A hurricane's bearing down on your town"  
   **Expected:** Each list fills after the one above it is chosen

4. Click "Copy to Protagonist"  
   **Expected:** The Protagonist tab's Conflict box holds the example

**Pass/Fail:** ______

---

### TT-008: Narrative Editor Tool
**Priority:** Medium  
**Time:** ~2 minutes

**Steps:**
1. Ensure Story Explorer view active  
   **Expected:** Hierarchical tree visible

2. Click Tools > Open Narrative Editor (Ctrl+N)  
   **Expected:** "Narrative Editor" dialog opens with the Story Explorer View on the left and the Story Narrator View on the right

3. Select "The chase leads into an ambush" on the left and click "Add Scene", then click "Add all unused Scenes"  
   **Expected:** The scenes appear in the right panel, "Deliverance" among them

4. Click "Done"  
   **Expected:** Changes reflected in Story Narrator view

**Pass/Fail:** ______

---

### TT-009: Topic Information
**Priority:** Low  
**Time:** ~1 minute

**Steps:**
1. Click Tools > Topic Information  
   **Expected:** "Topic Information" dialog opens with Topics, Subtopic and Notes

2. Select "Aspects of a Crime"  
   **Expected:** Subtopic shows "The Crime Itself" and its notes

3. Click "Next Subtopic", then "Previous Subtopic"  
   **Expected:** Subtopic shows "Scene of the Crime", then "The Crime Itself" again

4. Click "Done"  
   **Expected:** Dialog closes

**Pass/Fail:** ______

---

## TOOLS TEST RESULT: _____ / 8 Passed

**Issues Found**:
_____________________

**Tested by**: _________ **Date**: _________ **Build**: _________
