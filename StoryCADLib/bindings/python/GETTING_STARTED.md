# Getting Started with `storycad`

`storycad` is a Python wrapper around StoryCAD's .NET API. It lets you build and
edit StoryCAD outlines (`.stbx` files) from Python — create characters, scenes,
problems, beat sheets, relationships, and more — without opening the StoryCAD
app.

Under the hood it hosts the .NET CLR in-process via
[`pythonnet`](https://pythonnet.github.io/) and exposes a Pythonic, snake_case
surface. You don't need to know any C# to use it.

---

## 1. Install

**Prerequisites**

- Python 3.10 or newer
- The [.NET 10 runtime](https://dotnet.microsoft.com/download) (the runtime, not
  the full SDK)

```bash
pip install StoryCADLib
```

Contributors working from a repo checkout build the package locally instead —
see [Running against a source build](#appendix-running-against-a-source-build).

---

## 2. Your first outline

```python
from storycad import StoryCAD

sc = StoryCAD()

# Every outline starts from a template. "0" is the blank template.
sc.create_empty_outline(name="My First Story", author="Your Name", template_index="0")

# Save it to disk.
sc.write_outline("/tmp/my_first_story.stbx")
```

That's a complete, valid StoryCAD file. Open it in the StoryCAD app to confirm.

---

## 3. Core concepts

### The `StoryCAD` object

`StoryCAD()` boots the engine and gives you a single handle for everything. Pass
`headless=True` if you're running on a server or in tests (no UI services):

```python
sc = StoryCAD(headless=True)
```

There is one "current outline" at a time. `create_empty_outline(...)` and
`open_outline(...)` both replace it.

### Elements and their GUIDs

An outline is a tree of **story elements** — the overview, characters, settings,
scenes, problems, and so on. Every element has a unique id, returned to you as a
Python `uuid.UUID`. You pass those ids back to address elements:

```python
hero = sc.add_element(sc.item_type.Character, parent.uuid, "Hero")
# hero is a uuid.UUID you use in later calls
```

### Element types

Element types live on `sc.item_type` (a passthrough to the C# enum):

```python
sc.item_type.Character
sc.item_type.Scene
sc.item_type.Setting
sc.item_type.Problem
sc.item_type.StoryWorld
sc.item_type.Folder
sc.item_type.Section
```

### The overview is the root

Most elements hang off the **StoryOverview**, the root of the outline. Grab it
after creating or opening a file:

```python
overview = next(e for e in sc.get_all_elements() if e.element_type == "StoryOverview")
```

`get_all_elements()` returns lightweight `ElementSummary` objects with
`.uuid`, `.name`, and `.element_type`.

### Errors

Any failed operation raises `StoryCADError` (instead of returning a C#
`OperationResult` you'd have to check). Wrap calls that can fail:

```python
from storycad import StoryCADError

try:
    sc.get_story_element(some_guid)
except StoryCADError as e:
    print("not found:", e)
```

---

## 4. A complete worked example

This builds a small but real outline end to end:

```python
from storycad import StoryCAD

sc = StoryCAD()
sc.create_empty_outline("The Lighthouse", "Author", "0")
overview = next(e for e in sc.get_all_elements() if e.element_type == "StoryOverview")

# --- characters -----------------------------------------------------------
keeper = sc.add_element(sc.item_type.Character, overview.uuid, "Elias Trevethan")
apprentice = sc.add_element(sc.item_type.Character, overview.uuid, "Wren Carlyon")

# Set properties. NOTE: property values must be strings (see Gotchas).
sc.update_element_properties(keeper, {"Role": "Protagonist", "Age": "52", "Sex": "Male"})
sc.update_element_property(apprentice, "Role", "Deuteragonist")

# A relationship between them (mirror=True makes it reciprocal).
sc.add_relationship(keeper, apprentice, "Mentor and reluctant apprentice", mirror=True)

# --- settings -------------------------------------------------------------
sc.add_element(sc.item_type.Setting, overview.uuid, "Tregarrow Lighthouse")

# --- a problem with a beat sheet ------------------------------------------
problem = sc.add_element(sc.item_type.Problem, overview.uuid, "The Light Must Not Go Out")

sheet_name = sc.get_beat_sheet_names()[0]          # e.g. "Three Act Play"
sc.apply_beat_sheet_to_problem(problem, sheet_name)

# --- scenes, bound to the problem's beats ---------------------------------
scenes = [
    sc.add_element(sc.item_type.Scene, overview.uuid, title)
    for title in ["The Lamp Flickers", "Wren Arrives", "The Light Goes Out"]
]
for i, scene in enumerate(scenes):
    sc.assign_element_to_beat(problem, i, scene)

# Cast a character into the opening scene.
sc.add_cast_member(scenes[0], keeper)

# --- inspect --------------------------------------------------------------
structure = sc.get_problem_structure(problem)
print(f"{structure.title}: {len(structure.beats)} beats")
for beat in structure.beats:
    linked = " (assigned)" if beat.linked_element else ""
    print(f"  - {beat.title}{linked}")

# --- save -----------------------------------------------------------------
sc.write_outline("/tmp/lighthouse.stbx")
```

---

## 5. Common tasks

### Open an existing outline

```python
sc.open_outline("/tmp/lighthouse.stbx")
```

### Find elements

```python
characters = sc.get_elements_by_type(sc.item_type.Character)
world = sc.get_story_world()                       # None if there isn't one

hits = sc.search_for_text("lighthouse")            # list of dicts
refs = sc.search_for_references(character_guid)     # who references this element
subtree_hits = sc.search_in_subtree(folder_guid, "lamp")
```

### Move and delete

```python
sc.move_element(child_guid, new_parent_guid)        # optional index= to position it
sc.delete_element(guid)                              # moves to Trash
sc.restore_from_trash(guid)                          # bring it back
sc.empty_trash()                                     # permanent
```

### Collections (e.g. a StoryWorld's physical worlds)

Pass a `dict` for structured collection entries — it's marshaled for you:

```python
world = sc.add_element(sc.item_type.StoryWorld, overview.uuid, "World")
idx = sc.add_collection_entry(world, "PhysicalWorlds", {"Name": "Aerth"})
sc.update_collection_entry(world, "PhysicalWorlds", idx, {"Name": "Aerth Prime"})
sc.remove_collection_entry(world, "PhysicalWorlds", idx)
```

### Beats

```python
sc.create_beat(problem, "Midpoint", "Everything changes")
sc.update_beat(problem, 0, "Opening Image", "The world before")
sc.move_beat(problem, 0, 1)
sc.delete_beat(problem, 0)
sc.save_beat_sheet(problem, "/tmp/beats.json")
sc.load_beat_sheet(other_problem, "/tmp/beats.json")
```

To read the whole beat tree in one call, use `get_beat_tree()`. It returns one
column for each Problem, in the order of the Beat Tree window. The first column
is the Story Problem:

```python
for column in sc.get_beat_tree():
    print(column.number, column.problem_name, column.beat_sheet_name)
    for beat in column.beats:
        print("  ", beat.index, beat.title, beat.element.name if beat.element else "")

story = sc.get_beat_tree()[0]                    # the Story Problem
sc.apply_beat_sheet_to_problem(story.problem_guid, "Save The Cat")
```

Use `problem_guid` to change a column. The column numbers can change when you
change the beats. An outline with no Story Problem raises `StoryCADError`.

### Pictures

A Character, Setting, Scene or Notes element can hold pictures. Give the path of
a PNG, JPEG, GIF, BMP or WebP file:

```python
image_id = sc.add_image(keeper, "elias.jpg", "Elias at the lamp")
sc.update_image_caption(keeper, image_id, "Elias, 1911")
sc.remove_image(keeper, image_id)
```

To find the pictures on an element, read `Images` in the JSON that
`get_element` returns.

A picture over 2048 pixels on its longer side is made smaller when you add it,
as in StoryCAD. On Linux it is stored at full size, so make large pictures
smaller first.

### Reference data (no outline needed)

These read StoryCAD's built-in reference content:

```python
sc.get_examples("Tone")
sc.get_conflict_categories()
sc.get_conflict_subcategories(category)
sc.get_conflict_examples(category, subcategory)
sc.get_key_questions("Character")                   # list of KeyQuestion(topic, question)
sc.get_master_plot_names()
sc.get_master_plot_scenes(plot_name)                # list of PlotScene(title, notes)
sc.get_stock_scene_categories()
```

---

## 6. Gotchas

- **Property values must be strings.** `update_element_property` /
  `update_element_properties` send values to a typed .NET property setter.
  Pass `"42"`, not `42` — a non-string raises
  `StoryCADError: Specified cast is not valid`.
- **Collection entries take dicts.** For structured collections (like
  `PhysicalWorlds`), pass a Python `dict`; the binding converts it. A plain
  string only works for collections whose element type is a string.
- **Search results contain raw values.** `search_for_text` / `_references` /
  `_in_subtree` return lists of dicts whose values may be .NET objects (e.g. a
  `Guid`). Call `str(value)` if you need text.
- **One outline at a time.** Creating or opening an outline replaces the
  current one — there is no multi-document support.
- **Templates are required.** `create_empty_outline` needs a `template_index`;
  `"0"` is the blank template.

---

## 7. Where to go next

- `README.md` — concise install/build reference.
- `tests/test_api.py` — runnable examples of every API method.
- The StoryCAD user manual: https://manual.storybuilder.org/

---

## Appendix: Running against a source build

If you cloned the repo instead of installing a wheel, build the runtime once,
then point Python at it:

```bash
cd StoryCAD/StoryCADLib/bindings/python
./build-wheel.sh          # publishes StoryCADLib into storycad/runtime/

# Run a script or the tests:
python -m pytest tests/
```

`StoryCAD()` looks for `StoryCADLib.dll` in this order:

1. `publish_dir=` argument to `StoryCAD(...)`
2. the `STORYCAD_DLL_PATH` environment variable (file or directory)
3. the bundled `storycad/runtime/` directory

So you can also point it anywhere explicitly:

```bash
export STORYCAD_DLL_PATH=/path/to/publish
```

```python
sc = StoryCAD(publish_dir="/path/to/publish")
```
