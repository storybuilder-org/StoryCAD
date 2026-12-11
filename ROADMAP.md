# StoryCAD Roadmap

Where StoryCAD is going, how the team plans new features, and how you can suggest what gets built next. Plain English; no GitHub experience required.

---

## The short version

- StoryCAD is currently at version **4.3**. The next public release is **4.4**.
- **4.3** put **Collaborator**, StoryCAD's optional AI assistant, inside StoryCAD as a free beta for a limited group of testers.
- **4.4** is Collaborator's production release, open to all StoryCAD users. It holds what Collaborator needs before it goes on sale, and fixes to Collaborator's quality. You can track it on the GitHub milestone page.
- **4.5** brings StoryCAD to Linux and the iPad.
- **4.6** follows with StoryCAD improvements such as a Plot Board window for the beat structure.
- All public planning lives on **GitHub**: <https://github.com/storybuilder-org/StoryCAD>.
- Releases ship when they're ready. There is **no fixed calendar** for any version, by design.

---

## What's planned for 4.4

Release 4.4 makes Collaborator available to everyone. It moves in two stages after the 4.3 beta:

1. **Purchase testing.** The team buys Collaborator through the Microsoft Store and the Mac App Store, on Windows and macOS, and checks that a real purchase turns Collaborator on.
2. **Public sale.** Collaborator is published for sale in both stores.

For Release 4.4 to ship, Collaborator must work like this:

1. You can buy it in the Microsoft Store and the Mac App Store.
2. When you open Collaborator, you can subscribe, or restore a purchase made on the same store account, and then use the paid version.
3. Its workflows run on the production service, on the AI model the team chooses.
4. When something fails, it tells you what happened, and you are not charged.

StoryCAD work in Release 4.4 (public issues):

| Issue | What it does |
|---|---|
| [#1655](https://github.com/storybuilder-org/StoryCAD/issues/1655) | Collaborator's sign-up moves from the beta to the paid version |
| [#1645](https://github.com/storybuilder-org/StoryCAD/issues/1645) | Edits you make while the Collaborator window is open reach Collaborator |
| [#1638](https://github.com/storybuilder-org/StoryCAD/issues/1638) | An error opening an outline stored on Google Drive |
| [#1546](https://github.com/storybuilder-org/StoryCAD/issues/1546) | Beat structure as a tree: the rules that protect it, and an API for it (the Plot Board window is 4.6) |
| [#1592](https://github.com/storybuilder-org/StoryCAD/issues/1592) | The startup help dialog links to the Collaborator section of the user manual |
| [#1656](https://github.com/storybuilder-org/StoryCAD/issues/1656) | StoryCAD tells you about Collaborator |
| [#1422](https://github.com/storybuilder-org/StoryCAD/issues/1422) | Automated tests that follow the user manual, starting with the Collaborator pages (the rest is 4.6) |
| [#1626](https://github.com/storybuilder-org/StoryCAD/issues/1626) | StoryCAD's YouTube channel, with an updated "Meet Collaborator" video |

Collaborator work in Release 4.4 (the Collaborator repository is private, so these have no links):

- Story gaps tell you which part of the story is missing and which workflow to run next.
- Collaborator records which property values it wrote, so a value it invented is not treated as yours.
- Outline gaps cover Settings and the Story World.
- Research on running Collaborator's AI on open models hosted by Cloudflare.
- Done: when the AI model fails, Collaborator shows a plain message, says you were not charged, and gives a code to send to support.

Release 4.4 also reviews, merges and tests [pull request #1733](https://github.com/storybuilder-org/StoryCAD/pull/1733), "Initial Linux and iPadOS support", by Rarisma. It holds the first Linux and iPad builds of StoryCAD. It is still a draft, and both platforms have known gaps; Release 4.5 works on them.

---

## What's planned for 4.5

Release 4.5 is the Linux and iPad release. It starts from the builds in pull request #1733 and aims to close as many of the remaining Linux and iPad issues as it can.

| Issue | What it does |
|---|---|
| [#1300](https://github.com/storybuilder-org/StoryCAD/issues/1300) | StoryCAD on Linux |
| [#1301](https://github.com/storybuilder-org/StoryCAD/issues/1301) | StoryCAD on the iPad (iPadOS) |

Known gaps on Linux, from pull request #1733:

- **Collaborator.** Linux has no app store, so StoryCAD has no way to sell Collaborator there. Today Collaborator says it needs the Microsoft Store or Mac App Store edition. Collaborator is not expected on Linux unless the team finds another way to charge for it.
- **Printing.** Print saves a PDF instead of opening a print dialog.
- **One copy at a time.** StoryCAD does not yet stop a second copy from starting, or hand an outline to the copy that is already running.
- **Samples.** A sample outline opens as a shared copy in the `/tmp` folder, where two users, or two copies of StoryCAD, would use the same file.
- **Installing.** StoryCAD needs a Linux package. Flatpak, through Flathub, is the recommended route. The package must also supply the WebKitGTK libraries that StoryCAD's Web page loads.

Known gaps on the iPad, from pull request #1733:

- **Typing in rich text.** Typing inside existing text in a rich-text field can insert the text typed so far a second time. Typing on an empty line is fine. The fault looks to be in Uno Platform, the framework StoryCAD is built on.
- **Toolbar.** The top toolbar draws under the iPad's status bar and can't be tapped.
- **Printing.** Print and Export as PDF show an error.
- **Collaborator doesn't open.** It uses a second window, and iPad apps can't create one.
- **Buying Collaborator.** The goal is to sell Collaborator on the iPad through the Apple App Store. That needs new work: today StoryCAD connects to the App Store only on the Mac.

On Linux, Mac and iPad alike, rich text loaded from a file shows no bold or italic (underline is fine). The formatting is still in the file, and editing and saving keep it.

Release 4.5 also aims to automate StoryCAD's user-interface tests on macOS, the iPad and Linux, in whatever form each platform allows. The team's test runner works only on Windows today. The Mac test plans, for Mac-only behavior and for moving outlines between Windows and the Mac, are run by hand because automating them on the Mac didn't work.

---

## What's planned for 4.6

Release 4.6 is a clean-up release.

StoryCAD work in Release 4.6 (public issues):

| Issue | What it does |
|---|---|
| [#1546](https://github.com/storybuilder-org/StoryCAD/issues/1546) | A Plot Board window for the beat structure |
| [#1636](https://github.com/storybuilder-org/StoryCAD/issues/1636) | Opening another outline asks before it saves your changes, and "Save changes?" gets a Cancel button |
| [#1652](https://github.com/storybuilder-org/StoryCAD/issues/1652) | Open from file works when StoryCAD runs as administrator |
| [#1452](https://github.com/storybuilder-org/StoryCAD/issues/1452) | A screen-reader name for the Notes box on Folder pages |
| [#1422](https://github.com/storybuilder-org/StoryCAD/issues/1422) | More automated tests that follow the user manual |
| [#1647](https://github.com/storybuilder-org/StoryCAD/issues/1647) | A tool that lets the team's test scripts drive StoryCAD step by step |
| [#1392](https://github.com/storybuilder-org/StoryCAD/issues/1392) | Build pipeline: separate secrets for each branch |

Collaborator work in Release 4.6: reorganized automated tests for Collaborator's code.

---

## Where to see what's planned

StoryCAD groups work into **releases**. Each release has a list of issues: bugs, feature requests, and improvements that the team plans to include. The full list of releases is here:

**<https://github.com/storybuilder-org/StoryCAD/milestones>**

Click any release to see the issues in it. Closed issues are done; open issues are still in progress or planned. The mix of open vs. closed gives you a feel for how far along that release is.

To see only the issues in a specific release, use a search like:

**<https://github.com/storybuilder-org/StoryCAD/issues?q=is%3Aissue+milestone%3A%22Release+4.4%22>**

Replace `Release+4.4` with another release name (for example `Release+4.3` or `Release+4.5`) to see a different release.

You don't need a GitHub account to read any of this; everything in the StoryCAD repository is public.

---

## How features get on the roadmap

The team picks what goes into a release based on two sources of input, in roughly this order of formality.

### 1. File a GitHub issue (anyone)

Best for clearly-defined bug reports or feature requests. Go to <https://github.com/storybuilder-org/StoryCAD/issues> and click **New issue**. You'll need a free GitHub account.

Be specific: describe what you want, what problem it solves, and (for bugs) the steps to reproduce. If a maintainer agrees the idea is worth pursuing, they'll assign it to a release milestone. That's when it joins the public roadmap.

### 2. Post in `#feature-requests` on Discord (anyone)

Best for half-formed ideas, "wouldn't it be cool if...", or just gauging whether anyone else wants the same thing before going through the trouble of writing a proper issue.

The StoryBuilder Discord server is at <https://discord.gg/bpCyAQnWCa>. The `feature-requests` channel under StoryCAD Support is open to everyone, free members included. Post your idea and react to others' ideas with emoji to signal what you'd like to see.

The team reads this channel and uses it to spot patterns: ideas that get a lot of reactions are candidates for becoming proper GitHub issues and getting on a release.

The 'how' of a production release is an internal decision for the development team and StoryBuilder Foundation's board. We fix bugs, we have things we need to update to remain current, and we even have improvements of our own we'd like to see.

But we believe the 'what' of a release, the features that it contains, should be user-driven as much as possible, and particularly for the features that enhance StoryCAD for you its users. GitHub issues and the `#feature-requests` channel are how we put control of the product (as much as is practical) in your hands.

---

## Why no release dates

You'll notice none of the milestones have due dates set. This is deliberate. StoryCAD is built primarily by volunteers; commercial-software-style ship dates would be set up to disappoint. The team prefers to ship a release when the issues in it are actually done, rather than rush to hit a calendar.

If you want to know roughly when something might land, the best signal is the open-vs.-closed issue count on the milestone page. A release with mostly closed issues is close; one with mostly open issues is further out.

---

## Why some details aren't public

The public StoryCAD GitHub repository holds the high-level picture, showing feature release targets and ongoing work. The StoryBuilder Foundation keeps the detailed planning (task breakdowns, prioritization spreadsheets, internal release boards) on private GitHub Project boards. Because the StoryBuilder Foundation is small (one paid system administrator and a four-person volunteer board), we believe over-promising features that slip is worse than under-communicating.

If a feature isn't on the public roadmap yet, it doesn't mean nobody is thinking about it; it usually means the team isn't ready to commit to a release for it.

---

## Following along without checking constantly

Three options:

1. **Watch the StoryCAD repo on GitHub.** Click the **Watch** button at <https://github.com/storybuilder-org/StoryCAD> and choose **Releases only**. You'll get an email when a new version ships.
2. **Follow the announcements channel on Discord.** We announce new releases there and include notes on what changed.
3. **Check the production user manual occasionally.** New features land in the manual at <https://manual.storybuilder.org/> when they ship.

---

## A note on Collaborator

StoryCAD has an optional AI assistant called **Collaborator**. It is part of StoryCAD itself, not a separate download. Release 4.3 opened it to a limited group of beta testers; Release 4.4 will make it available to everyone. Collaborator's own planning lives in a private repository, so you won't see its issues directly. The StoryCAD roadmap covers Collaborator features once they reach what you see in the app.

---

## Quick reference

| What you want | Where to go |
|---|---|
| All planned releases | <https://github.com/storybuilder-org/StoryCAD/milestones> |
| What's in 4.3 specifically | <https://github.com/storybuilder-org/StoryCAD/milestone/6> |
| What's in 4.4 specifically | <https://github.com/storybuilder-org/StoryCAD/milestone/7> |
| What's in 4.5 specifically | <https://github.com/storybuilder-org/StoryCAD/milestone/9> |
| What's in 4.6 specifically | <https://github.com/storybuilder-org/StoryCAD/milestone/8> |
| File a bug or feature request | <https://github.com/storybuilder-org/StoryCAD/issues/new> |
| Suggest an idea informally | `#feature-requests` on Discord |
| Read the current user manual | <https://manual.storybuilder.org/> |
| Discord server | <https://discord.gg/bpCyAQnWCa> |
| Foundation's main site | <https://storybuilder.org/> |
