---
title: Copy Elements to Another Outline
layout: default
nav_enabled: true
nav_order: 64.5
parent: Tools
has_toc: false
---
## Copy Elements to Another Outline

The Copy Elements tool lets you copy story elements from your current outline to another outline file. This is useful when you want to reuse characters, settings, or other elements across multiple stories, such as in a series, or when building a library of reusable story elements.

### Opening the Tool

Select **Tools > Copy Elements to Another Outline** from the command bar.

![Tools menu with Copy Elements option](../media/Copy-Elements-Menu.png)

The dialog opens. Its title names your current outline: Copy Elements from "*your outline*" to Another Outline.

![Copy Elements dialog](../media/Copy-Elements-Dialog.png)

### Selecting a Target File

Before you can copy elements, you need to choose which outline will receive the copied elements.

1. Click the **Browse...** button at the top of the dialog.
2. Navigate to and select the outline file (.stbx) you want to copy elements into.
3. The file path appears in the **Target** box next to the button, and the status line at the bottom says "Target loaded:" and the target story's name.

You cannot choose the outline that is open now; the status line says "Cannot select current file as target."

If you change the target file after copying some elements, the list of copied elements will be cleared so you can start fresh with the new target.

### Understanding the Dialog Layout

The dialog has two main areas:

- **SOURCE (Current Outline)**, on the left: shows elements from your current outline, filtered by the selected type.
- **TARGET (Opened File)**, on the right: shows elements you have copied during this session.

Above the panes is a **Filter** dropdown that lets you select which type of element to display in the source list: Character, Setting, StoryWorld, Problem, Notes, or Web.

Between the panes are several buttons:
- **Right arrow** (**Copy to target**): copies the selected element to the target list
- **Left arrow** (**Remove from target (session only)**): removes the selected element from the target list
- **Up and down arrows** (**Move up**, **Move down**): select the element above or below in the source list

### Copying Elements

1. Use the **Filter** dropdown to select the type of element you want to copy (for example, Character).
2. The left pane will show all elements of that type in your current outline.
3. Select an element you want to copy.
4. Click the **right arrow** button to copy it to the target.
5. The copied element appears in the right pane, and the status line says "Copied:" and its name.

You can change the filter to copy different types of elements. The target list on the right preserves all elements you have copied during this session, regardless of which filter is currently selected.

![Dialog showing copied elements in the target list](../media/Copy-Elements-With-Copied.png)

### Copying Linked Characters

Characters and problems are linked to other characters. A character has relationships, and a problem has a protagonist and an antagonist. When you copy one of these elements, the tool checks whether the target outline already has the characters it is linked to.

If it doesn't, a panel opens below the two lists before anything is copied. It names the characters, each with a ticked box:

![The panel that offers to copy linked characters](../media/Copy-Elements-Offer.png)

- Click **Copy** to copy the element and every ticked character. Untick a character to leave it out.
- Click **Cancel** to copy nothing. The status line says "Not copied:" and the element's name.

While the panel is open, the Browse button, the Filter and the arrow buttons are greyed out. Only characters are offered. A character copied from the panel keeps only its relationships to characters that are in the target outline once the copy is done. The tool doesn't offer that character's own relationships in turn.

A copy never points at something the target outline doesn't have:

| What you copy | What the copy keeps |
|---|---|
| A character | Each relationship to a character in the target outline. A relationship to a character you left out is removed. |
| A problem | Its protagonist and antagonist, if they are in the target outline. A character you left out leaves that box empty. |
| A problem | Never its structure. The copy isn't part of any other problem, its structure list is empty, and its beats keep their titles and descriptions but show "Unassigned". Copying a problem doesn't copy the problems and scenes above or below it. |
| A setting, story world, note or web page | Everything. These elements don't link to other elements. |

When you copy two related characters in one step, through the panel, both keep the relationship. If you copy them one at a time instead, leaving the other one unticked the first time, only the character you copy second keeps its side of the relationship: when you copied the first one, the other wasn't in the target outline yet.

### Managing Copied Elements

The target list on the right shows all elements you have copied in this session. If you change your mind about an element:

1. Select the element in the target list.
2. Click the **left arrow** button to remove it.

You can only remove elements that you copied during this session. Elements that already existed in the target file cannot be removed through this dialog.

Removing an element also removes every link to it in the target outline. If you remove a character, the relationships to it disappear and a problem that had it as protagonist or antagonist is left with that box empty. Nothing else is removed: a character you copied along with the removed one stays in the target list until you remove it too.

### Saving Your Changes

When you are finished selecting elements to copy:

- Click **Save** to write the copied elements to the target file.
- Click **Cancel** to close the dialog without making any changes.

### Viewing Your Results

After saving, the dialog closes and your current outline stays open. Open the target outline to see your copied elements. They appear in the Navigation Pane under the story's top node, along with any elements that were already in the outline.

![Target outline showing copied elements](../media/Copy-Elements-Result.png)

### What You Can Copy

| Element Type | Can Copy | Notes |
|-------------|----------|-------|
| Character | Yes | Copies the full character with all properties |
| Setting | Yes | Copies the full setting with all properties |
| Problem | Yes | Copies story problems and conflicts |
| Notes | Yes | Copies research and notes |
| Web | Yes | Copies web links and references |
| StoryWorld | Yes | Only one StoryWorld is allowed per story |
| Scene | No | Scenes are specific to each story's narrative |
| Folder | No | Folders are organizational only |
| Section | No | Sections are part of narrative structure |

### Tips

**Building a series**: If you are writing a series of stories, you can create a "master" outline containing all your recurring characters and settings. Use Copy Elements to bring these elements into each new story in the series.

**StoryWorld limitation**: Each story can have only one StoryWorld element. If the target outline already has a StoryWorld, you cannot copy another one into it; the status line says "Target already has a StoryWorld. Only one allowed per story."

**The trash**: Elements in your outline's trash don't appear in the source list. Restore an element from the trash before you copy it.

**Elements already in the target**: Each element can be in the target outline once. If you copy an element that is already there, the status line says "Copy failed:" followed by the element's name and "is already in the target outline". If the element is in the target outline's trash, the status line tells you to restore it there first.

**Elements are copies**: When you copy an element to another outline, it becomes an independent copy. Changes you make to the original will not affect the copy, and vice versa.

**Building an element library**: Consider creating a separate outline file as a library of reusable elements. You can collect interesting characters, settings, and problems there, then copy them into new stories as needed.
