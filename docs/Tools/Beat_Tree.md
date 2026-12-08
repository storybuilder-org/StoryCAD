---
title: Beat Tree
layout: default
nav_enabled: true
nav_order: 68.5
parent: Plotting Aids
has_toc: false
---
### Beat Tree

![](../media/Beat-Tree-Window.png)

The Beat Tree window shows your whole plot at once: the Story Problem's beats, the beats of each Problem on them, and so on down. It is the Structure tab of every Problem side by side.

To open it, select **Tools > Plotting Aids > Beat Tree**. You need an open outline. If the window is already open, the menu brings it to the front. You can close it at any time; it also closes when you close the outline or open a different one.

The window needs a Story Problem. If your outline has none, the window shows only a line asking you to set one. Choose the Story Problem on the [Premise tab](../Story%20Elements/Premise_Tab.html) of the Story Overview form.

#### Columns

Each Problem is a column. The first column is the Story Problem. After a Problem's column come the columns of the Problems inside it, at every level: first the Problems on its beats, in beat order, then the Problems that belong to it but are on no beat. A Problem that is not part of this tree, or is in the trash, has no column.

The top of each column shows the Problem's name, its category, and the **Beat Sheet** box. Select a beat sheet there just as you would on the Structure tab. Starred beat sheets come first in the box. You star a beat sheet on the [Structure tab](../Story%20Elements/Structure_Tab.html), not in this window.

Each beat is a card. A card shows the beat's title and the Scene or Problem on it; an empty beat says "Unassigned". Below the cards is the **On no beat** list: the Scenes and Problems that belong to the Problem but are not on a beat yet.

A line joins each card or **On no beat** list that holds a Problem to the top of that Problem's column, so you can follow the plot from the Story Problem down to its smallest complication.

#### The Elements list

The **Elements** list on the right shows all the Scenes or all the Problems in your outline. Choose Scene or Problem above it. Beside each element the list says "on a beat" or "on no beat". An element with neither is not used by any Problem yet.

#### Descriptions

Two switches add text to the columns. **Beat descriptions** shows each beat's description on its card. **Scene descriptions** shows the description of the Scene or Problem on each card and in each **On no beat** list.

#### Buttons

The window has the same nine buttons as the Structure tab: **Assign Beat**, **Unassign Beat**, **Add to problem**, **Remove from problem**, **Add Beat**, **Delete Beat**, **Move Beat Up**, **Move Beat Down** and **Save Beat Sheet**. They work as described in the Structure tab's [Button Reference](../Story%20Elements/Structure_Tab.html#button-reference). Each button acts on the column that has the selection: select a beat or an element in a column, then click the button.

#### Drag and drop

- *From the Elements list:* drop an element on a card to put it on that beat, or on an **On no beat** list to add it to that Problem. This works as it does on the Structure tab.
- *Back to the Elements list:* drop a card, or an element from an **On no beat** list, on the Elements list to take that element out of its Problem.
- *Within a column:* dragging works as it does on the Structure tab.
- *Between columns:* drop a card on a card in another column to put its element on that beat, as **Assign Beat** does, or on another column's **On no beat** list to add it to that Problem, as **Add to problem** does. A Scene stays with the first Problem as well, because a Scene can be in more than one Problem. A Problem can belong to only one Problem, so StoryCAD asks "Already assigned!"; choose "Assign here" to move it.

#### The window and the Structure tab

The window and the Structure tab work on the same outline. A change to the beats in one shows at once in the other. A new Scene or Problem, or a new name, that you make in the main window shows in the Beat Tree when you come back to it.
