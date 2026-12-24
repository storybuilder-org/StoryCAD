---
title: Preferences
layout: default
nav_enabled: true
nav_order: 75
parent: Home
has_toc: false
---
To open the Preferences dialog, click the Preferences button (the gear) on the command bar, or press Ctrl+, (⌘, on a Mac):

![](../media/Preferences-Button.png)

The Preferences Dialog contains many options. It’s divided into a series of tabs which group the functions.

Account tab:

![](../media/Preferences-Account-Tab.png)

The name fields are used as the default Author on the Story Overview form on new outlines.

The name and your email address are used as your StoryCAD userid. The email address is also used with the elmah.io and newsletter options if you select those.

If you change your email address, type it again in Confirm your email. When you click **Save**, StoryCAD checks that the address is complete, that the two fields match, and that the domain has mail servers. If the address is incomplete or the fields differ, StoryCAD shows a message and does not save. If the domain looks like a misspelling of a common one, such as gmial.com, or StoryCAD cannot find its mail servers, for example because you are offline, it shows a warning; you can correct the address, or click Save again to keep it as you typed it. StoryCAD never changes the address for you. If you do not change your email address, it is not checked, so you can save your other preferences as before.

Delete My Data permanently deletes your account, your error reporting preferences, and your version tracking history from our servers. Your story files on your own computer are not deleted. It does not remove you from our email list; to stop receiving emails, use the Unsubscribe link at the foot of any email we send you. StoryCAD closes after the deletion.

Save Locations tab:

![](../media/Preferences-Save-Locations-Tab.png)

The project directory is the default directory for new story outlines.

The backup directory is the folder which will hold your backups. StoryCAD puts every backup straight into this folder, with no subfolders. Each backup's name starts with the outline's name and ends with the date and time, for example `My Story as of 20261101_1712.zip`. The Backups list in File > Open/Create file shows the backups in this folder.

Backup tab:

![](../media/Preferences-Backup-Tab.png)

StoryCAD backups are  zip files containing your .stbx outline. 

Automatically Save every - If the outline has unsaved changes, StoryCAD saves it every so many seconds, just as File > Save does. After each save the edit icon on the status bar turns green. The Autosave icon beside it is green while AutoSave is running. The interval can be from 15 to 60 seconds.

Make a backup of the story when opened - Makes a backup when you open a story

Make timed backups - Makes a timed backup every so many minutes.

How often should backups be made? (Minutes) - How many minutes between timed backups, from 1 to 300.

Changes on the Backup tab take effect the next time you start StoryCAD.

Privacy tab:

![](../media/Preferences-Privacy-Tab.png)

Send error logs - This option uses a service, elmah.io, which collects error data and provides us with a log which gives us an idea of what happened. This information includes your email so that we can follow up for more information if needed. Your outline data is not retained or forwarded and no information is shared with anyone outside of Team StoryCAD.

Send anonymous usage statistics - Sends the StoryCAD team a small anonymous record of how you use StoryCAD each time you close it. It never includes the content of your outlines. The ? button beside it opens the [Usage Statistics](Usage_Statistics.html) page, which lists everything that is collected. If you turn it on, StoryCAD starts collecting at your next session. If you turn it off, it stops at once: the current session is not sent.

Send me StoryCAD newsletters - Your email address will be subscribed to the StoryCAD newsletter, which is usually sent about once a month.

Advanced logging - Makes StoryCAD write much more detail to its daily log files, which helps if we ask you to chase down a problem. Leave it off otherwise. It takes effect the next time you start StoryCAD.

Other tab:

![](../media/Preferences-Other-Tab.png)

Wrap node names - Wraps node names in the Story Explorer and Narrator treeviews, if the Name is longer than the treeview’s display width.

Show startup page - Shows the help dialog that offers a way to get started each time StoryCAD starts.

Show file picker on startup - Opens the file picker when StoryCAD starts, so you can choose the outline you want to work on.

Use beta documentation - Opens the beta version of this manual, instead of the released version, when you ask StoryCAD for help.

Show Collaborator - Shows the Collaborator and Buy Credits buttons on the StoryCAD toolbar, and on a Mac, the Collaborator item in the Tools menu. This box is checked to begin with. If you would rather work without Collaborator in view, clear it and click **Save**. The buttons disappear at once; you do not need to restart StoryCAD. Check the box again and click Save to bring them back. This setting hides the buttons only. The Collaborator pages of this manual stay where they are.

Hide in-window toolbar - This box appears only on a Mac. It hides the search and menu buttons inside the StoryCAD window so that you can use the Mac menu bar instead. It takes effect the next time you start StoryCAD.

Preferred Theme - This is the theme that StoryCAD will use. You can choose Use system theme, Light Theme or Dark Theme. Use system theme matches the theme you set in Windows.

A theme change takes effect the next time you start StoryCAD. Text in your outline takes the text color of the theme: black in the light theme, light in the dark theme. The outline file does not store a text color for the theme, so text you typed in the dark theme stays readable in the light theme, and the reverse. Earlier versions of StoryCAD could save white text that disappeared on a white background after a theme change; StoryCAD corrects that text when you open the outline.

Preferred Search Engine - This is the search engine that will be used within web nodes. You can choose DuckDuckGo, Google, Bing or Yahoo.

About tab:

![](../media/Preferences-About-Tab.png)

This tab identifies the current version and has links to keep up with StoryCAD on Social Media. You can also review StoryCAD here; additionally, you will also be prompted to review StoryCAD roughly once every six months.

The Open Logs folder button opens the logs folder, which is in StoryCAD's own data folder (the folder that holds your preferences), not the installation folder. It contains a list of the most recent log files written by StoryCAD (one file per day.)

![](../media/Logs-Folder-Display.png)

These files contain operational logs of StoryCAD sessions and if you have checked Send error logs, we may ask you to send us the log for a reported error, at your discretion.

The Discord server is the community meeting place for StoryCAD users; we urge you to join us.

What's new tab:

![](../media/Preferences-Whats-New-tb.png)

The What's new tab displays the Changelog for the current release. 
