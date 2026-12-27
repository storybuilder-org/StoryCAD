"""Integration tests that drive the real StoryCADLib through pythonnet.

Skipped automatically when no StoryCADLib.dll can be located (see conftest).
Each test gets a fresh outline via the ``outline`` fixture, so they are
order-independent even though they share one CLR-backed instance.
"""
from __future__ import annotations

import base64
import json
import struct
import sys
import uuid

import pytest

from storycad import ElementSummary, StoryCADError
from conftest import requires_dll

pytestmark = requires_dll


# ── lifecycle ────────────────────────────────────────────────────────────────

def test_create_empty_outline_returns_root_guids(sc):
    guids = sc.create_empty_outline("Lifecycle", "pytest", "0")
    assert len(guids) == 3
    assert all(isinstance(g, uuid.UUID) for g in guids)


def test_write_outline_creates_nonempty_file(outline, tmp_path):
    sc, _ = outline
    path = tmp_path / "out.stbx"
    sc.write_outline(str(path))
    assert path.exists()
    assert path.stat().st_size > 0


def test_write_then_open_roundtrip(outline, tmp_path):
    sc, overview = outline
    sc.add_element(sc.item_type.Character, overview.uuid, "Roundtrip Hero")
    path = tmp_path / "rt.stbx"
    sc.write_outline(str(path))

    sc.open_outline(str(path))
    names = [e.name for e in sc.get_all_elements()]
    assert "Roundtrip Hero" in names


# ── elements ─────────────────────────────────────────────────────────────────

def test_get_all_elements_has_overview(outline):
    sc, overview = outline
    elements = sc.get_all_elements()
    assert overview.element_type == "StoryOverview"
    assert any(e.uuid == overview.uuid for e in elements)


def test_add_element_returns_guid(outline):
    sc, overview = outline
    g = sc.add_element(sc.item_type.Character, overview.uuid, "Hero")
    assert isinstance(g, uuid.UUID)
    fetched = sc.get_story_element(g)
    assert fetched.name == "Hero"


def test_get_elements_by_type(outline):
    sc, overview = outline
    sc.add_element(sc.item_type.Character, overview.uuid, "A")
    sc.add_element(sc.item_type.Character, overview.uuid, "B")
    chars = sc.get_elements_by_type(sc.item_type.Character)
    assert len([c for c in chars if c.name in ("A", "B")]) == 2


def test_add_element_with_properties(outline):
    sc, overview = outline
    g = sc.add_element_with_properties(
        sc.item_type.Character, overview.uuid, "Detailed",
        {"Role": "Protagonist", "Age": "40"},
    )
    assert isinstance(g, uuid.UUID)


def test_update_element_property(outline):
    sc, overview = outline
    g = sc.add_element(sc.item_type.Character, overview.uuid, "Mutable")
    summary = sc.update_element_property(g, "Name", "Renamed")
    assert summary.name == "Renamed"


def test_get_story_world(outline):
    sc, overview = outline
    sc.add_element(sc.item_type.StoryWorld, overview.uuid, "My World")
    world = sc.get_story_world()
    assert world is not None
    assert world.element_type == "StoryWorld"


def test_delete_then_restore(outline):
    # delete_element moves the node to Trash (the StoryElement stays in the
    # model), and restore_from_trash brings it back. Both exercise async
    # CLR paths; assert the element survives the round-trip.
    sc, overview = outline
    g = sc.add_element(sc.item_type.Character, overview.uuid, "Doomed")
    sc.delete_element(g)
    sc.restore_from_trash(g)
    assert sc.get_story_element(g).name == "Doomed"


# ── relationships / cast ─────────────────────────────────────────────────────

def test_add_relationship(outline):
    sc, overview = outline
    a = sc.add_element(sc.item_type.Character, overview.uuid, "Mentor")
    b = sc.add_element(sc.item_type.Character, overview.uuid, "Student")
    sc.add_relationship(a, b, "Mentor and student", mirror=True)  # should not raise


def test_add_cast_member(outline):
    sc, overview = outline
    scene = sc.add_element(sc.item_type.Scene, overview.uuid, "Opening")
    char = sc.add_element(sc.item_type.Character, overview.uuid, "Lead")
    sc.add_cast_member(scene, char)  # should not raise


# ── search ───────────────────────────────────────────────────────────────────

def test_search_for_text_finds_added_element(outline):
    sc, overview = outline
    sc.add_element(sc.item_type.Character, overview.uuid, "Zephyrine")
    hits = sc.search_for_text("Zephyrine")
    assert any("Zephyrine" in str(v) for h in hits for v in h.values())


def test_remove_references_on_unused_guid_is_zero(outline):
    sc, _ = outline
    assert sc.remove_references(uuid.uuid4()) == 0


def test_search_alias_matches_search_for_text(outline):
    sc, overview = outline
    sc.add_element(sc.item_type.Character, overview.uuid, "Aliased")
    assert sc.search("Aliased") == sc.search_for_text("Aliased")


# ── resources ────────────────────────────────────────────────────────────────

def test_get_examples_returns_list(sc):
    examples = sc.get_examples("Tone")
    assert isinstance(examples, list)
    assert examples and all(isinstance(x, str) for x in examples)


def test_conflict_categories_and_subcategories(sc):
    cats = sc.get_conflict_categories()
    assert cats
    subs = sc.get_conflict_subcategories(cats[0])
    assert isinstance(subs, list)


def test_get_key_questions(sc):
    questions = sc.get_key_questions("Character")
    assert questions
    assert questions[0].topic and questions[0].question


def test_master_plot_names_and_notes(sc):
    names = sc.get_master_plot_names()
    assert names
    notes = sc.get_master_plot_notes(names[0])
    assert isinstance(notes, str)


def test_stock_scene_categories(sc):
    cats = sc.get_stock_scene_categories()
    assert cats
    scenes = sc.get_stock_scenes(cats[0])
    assert isinstance(scenes, list)


# ── beats ────────────────────────────────────────────────────────────────────

def test_beat_sheet_names(sc):
    names = sc.get_beat_sheet_names()
    assert names and all(isinstance(n, str) for n in names)


def test_apply_beat_sheet_and_get_structure(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "Central Problem")
    sheet = sc.get_beat_sheet_names()[0]
    sc.apply_beat_sheet_to_problem(problem, sheet)
    struct = sc.get_problem_structure(problem)
    assert struct.title
    assert len(struct.beats) > 0


def test_create_update_delete_beat(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    before = len(sc.get_problem_structure(problem).beats)

    sc.create_beat(problem, "New Beat", "desc")
    after_create = sc.get_problem_structure(problem).beats
    assert len(after_create) == before + 1
    new_index = len(after_create) - 1

    sc.update_beat(problem, new_index, "Updated Beat", "new desc")
    updated = sc.get_problem_structure(problem).beats[new_index]
    assert updated.title == "Updated Beat"

    sc.delete_beat(problem, new_index)
    assert len(sc.get_problem_structure(problem).beats) == before


def test_assign_and_clear_beat_assignment(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_beat_sheet_to_problem(problem, sc.get_beat_sheet_names()[0])
    scene = sc.add_element(sc.item_type.Scene, overview.uuid, "S")

    sc.assign_element_to_beat(problem, 0, scene)
    assert sc.get_problem_structure(problem).beats[0].linked_element == scene

    sc.clear_beat_assignment(problem, 0)
    assert sc.get_problem_structure(problem).beats[0].linked_element is None


def test_add_element_to_problem(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    scene = sc.add_element(sc.item_type.Scene, overview.uuid, "S")

    sc.add_element_to_problem(problem, scene)
    assert [e.uuid for e in sc.get_elements_on_no_beat(problem)] == [scene]


def test_remove_element_from_problem(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    scene = sc.add_element(sc.item_type.Scene, overview.uuid, "S")
    sc.add_element_to_problem(problem, scene)

    sc.remove_element_from_problem(problem, scene)
    assert sc.get_elements_on_no_beat(problem) == []


def test_get_elements_on_no_beat(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_beat_sheet_to_problem(problem, sc.get_beat_sheet_names()[0])
    on_beat = sc.add_element(sc.item_type.Scene, overview.uuid, "On a beat")
    on_no_beat = sc.add_element(sc.item_type.Scene, overview.uuid, "On no beat")
    sc.assign_element_to_beat(problem, 0, on_beat)
    sc.add_element_to_problem(problem, on_no_beat)

    elements = sc.get_elements_on_no_beat(problem)
    assert len(elements) == 1
    assert elements[0].uuid == on_no_beat
    assert elements[0].name == "On no beat"
    assert elements[0].element_type == "Scene"


def test_get_beat_tree(outline):
    sc, overview = outline
    story = sc.add_element(sc.item_type.Problem, overview.uuid, "Story")
    child = sc.add_element(sc.item_type.Problem, overview.uuid, "Child")
    scene = sc.add_element(sc.item_type.Scene, overview.uuid, "Waiting")
    sc.update_element_property(overview.uuid, "StoryProblem", str(story))
    sheet = sc.get_beat_sheet_names()[0]
    sc.apply_beat_sheet_to_problem(story, sheet)
    sc.assign_element_to_beat(story, 1, child)
    sc.add_element_to_problem(story, scene)

    columns = sc.get_beat_tree()

    assert [(c.number, c.level, c.problem_guid, c.problem_name) for c in columns] == [
        (1, 1, story, "Story"), (2, 2, child, "Child")]
    assert columns[0].beat_sheet_name == sheet
    assert [b.index for b in columns[0].beats] == list(range(len(columns[0].beats)))
    assert columns[0].beats[0].element is None
    assert columns[0].beats[1].element == ElementSummary(child, "Child", "Problem")
    assert columns[0].elements_on_no_beat == [ElementSummary(scene, "Waiting", "Scene")]
    assert (columns[1].beat_sheet_name, columns[1].beats) == ("", [])


def test_get_beat_tree_without_story_problem_raises(outline):
    sc, _ = outline
    with pytest.raises(StoryCADError, match="no Story Problem"):
        sc.get_beat_tree()


def test_apply_beat_sheet_keeps_members(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    names = sc.get_beat_sheet_names()
    sc.apply_beat_sheet_to_problem(problem, names[0])
    third = sc.add_element(sc.item_type.Scene, overview.uuid, "Third beat")
    first = sc.add_element(sc.item_type.Scene, overview.uuid, "First beat")
    sc.assign_element_to_beat(problem, 2, third)
    sc.assign_element_to_beat(problem, 0, first)

    sc.apply_beat_sheet_to_problem(problem, names[1])

    assert all(b.linked_element is None for b in sc.get_problem_structure(problem).beats)
    assert [e.uuid for e in sc.get_elements_on_no_beat(problem)] == [first, third]


def test_move_beat_element(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_beat_sheet_to_problem(problem, sc.get_beat_sheet_names()[0])
    scene = sc.add_element(sc.item_type.Scene, overview.uuid, "S")
    sc.assign_element_to_beat(problem, 0, scene)

    sc.move_beat_element(problem, 0, 1)
    beats = sc.get_problem_structure(problem).beats
    assert beats[0].linked_element is None
    assert beats[1].linked_element == scene


def test_save_and_load_beat_sheet(outline, tmp_path):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_beat_sheet_to_problem(problem, sc.get_beat_sheet_names()[0])
    path = tmp_path / "beats.json"

    sc.save_beat_sheet(problem, str(path))
    assert path.exists() and path.stat().st_size > 0

    other = sc.add_element(sc.item_type.Problem, overview.uuid, "P2")
    sc.load_beat_sheet(other, str(path))  # should not raise


# ── collection entries ───────────────────────────────────────────────────────

def test_add_collection_entry_with_dict(outline):
    sc, overview = outline
    world = sc.add_element(sc.item_type.StoryWorld, overview.uuid, "World")
    index = sc.add_collection_entry(world, "PhysicalWorlds", {"Name": "Aerth"})
    assert index == 0


def test_collection_entry_add_update_remove(outline):
    sc, overview = outline
    world = sc.add_element(sc.item_type.StoryWorld, overview.uuid, "World")
    sc.add_collection_entry(world, "PhysicalWorlds", {"Name": "Aerth"})
    second = sc.add_collection_entry(world, "PhysicalWorlds", {"Name": "Mirror"})
    assert second == 1

    # dict marshaling must work for updates too
    sc.update_collection_entry(world, "PhysicalWorlds", 0, {"Name": "Aerth-2"})
    sc.remove_collection_entry(world, "PhysicalWorlds", 1)  # should not raise


def test_add_collection_entry_rejects_non_collection(outline):
    sc, overview = outline
    world = sc.add_element(sc.item_type.StoryWorld, overview.uuid, "World")
    with pytest.raises(StoryCADError):
        sc.add_collection_entry(world, "WorldType", {"Name": "x"})


# ── element JSON / bulk update / move / extra deletes ────────────────────────

def test_get_element_returns_json(outline):
    sc, overview = outline
    ch = sc.add_element(sc.item_type.Character, overview.uuid, "JsonChar")
    raw = sc.get_element(ch)
    assert isinstance(raw, str)
    assert '"Type"' in raw and "Character" in raw


def test_update_story_element_json_roundtrip(outline):
    sc, overview = outline
    ch = sc.add_element(sc.item_type.Character, overview.uuid, "RT")
    raw = sc.get_element(ch)
    sc.update_story_element(raw, ch)  # feed the element's own JSON back; no raise
    assert sc.get_story_element(ch).name == "RT"


def test_update_element_properties_bulk(outline):
    sc, overview = outline
    ch = sc.add_element(sc.item_type.Character, overview.uuid, "Bulk")
    sc.update_element_properties(ch, {"Role": "Lead", "Age": "30"})  # no raise


def test_delete_story_element(outline):
    sc, overview = outline
    ch = sc.add_element(sc.item_type.Character, overview.uuid, "ToDelete")
    sc.delete_story_element(ch)  # string-path, non-async delete; should not raise


def test_move_element_into_folder(outline):
    sc, overview = outline
    folder = sc.add_element(sc.item_type.Folder, overview.uuid, "Folder")
    ch = sc.add_element(sc.item_type.Character, overview.uuid, "Mover")
    sc.move_element(ch, folder)
    # the moved element is now found when searching the folder's subtree
    hits = sc.search_in_subtree(folder, "Mover")
    assert any("Mover" in str(v) for h in hits for v in h.values())


def test_empty_trash(outline):
    sc, overview = outline
    ch = sc.add_element(sc.item_type.Character, overview.uuid, "Trashed")
    sc.delete_element(ch)
    sc.empty_trash()  # should not raise


# ── search (references / subtree) ────────────────────────────────────────────

def test_search_for_references_finds_relationship(outline):
    sc, overview = outline
    a = sc.add_element(sc.item_type.Character, overview.uuid, "Source")
    b = sc.add_element(sc.item_type.Character, overview.uuid, "Target")
    sc.add_relationship(a, b, "knows")
    refs = sc.search_for_references(b)
    assert isinstance(refs, list)
    assert len(refs) > 0


def test_search_in_subtree_finds_descendant(outline):
    sc, overview = outline
    sc.add_element(sc.item_type.Character, overview.uuid, "Findable")
    hits = sc.search_in_subtree(overview.uuid, "Findable")
    assert any("Findable" in str(v) for h in hits for v in h.values())


# ── conflict resources ───────────────────────────────────────────────────────

def test_get_conflict_examples(sc):
    cat = sc.get_conflict_categories()[0]
    sub = sc.get_conflict_subcategories(cat)[0]
    examples = sc.get_conflict_examples(cat, sub)
    assert examples and all(isinstance(x, str) for x in examples)


def test_apply_conflict_to_protagonist(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_conflict_to_protagonist(problem, "Fear of the dark")  # no raise


def test_apply_conflict_to_antagonist(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_conflict_to_antagonist(problem, "Greed for power")  # no raise


# ── key questions / plots / beat-sheet templates ─────────────────────────────

def test_get_key_question_elements(sc):
    elems = sc.get_key_question_elements()
    assert elems and all(isinstance(x, str) for x in elems)


def test_get_master_plot_scenes(sc):
    scenes = sc.get_master_plot_scenes(sc.get_master_plot_names()[0])
    assert scenes
    assert scenes[0].title and isinstance(scenes[0].notes, str)


def test_get_beat_sheet(sc):
    bs = sc.get_beat_sheet(sc.get_beat_sheet_names()[0])
    assert bs.description
    assert bs.beats and bs.beats[0].title
    assert bs.beats[0].linked_element is None


def test_move_beat_reorders(outline):
    sc, overview = outline
    problem = sc.add_element(sc.item_type.Problem, overview.uuid, "P")
    sc.apply_beat_sheet_to_problem(problem, sc.get_beat_sheet_names()[0])
    before = [b.title for b in sc.get_problem_structure(problem).beats]
    sc.move_beat(problem, 0, 1)
    after = [b.title for b in sc.get_problem_structure(problem).beats]
    assert after[0] == before[1] and after[1] == before[0]


# ── images ───────────────────────────────────────────────────────────────────

# A 1x1 PNG.
_PNG = base64.b64decode(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="
)


def _bmp(width: int, height: int) -> bytes:
    """An uncompressed 24-bit BMP of one color."""
    data = b"\x40\x80\xc0" * width
    data = (data + b"\0" * (-len(data) % 4)) * height
    return (
        struct.pack("<2sIHHI", b"BM", 54 + len(data), 0, 0, 54)
        + struct.pack("<IiiHHIIiiII", 40, width, height, 1, 24, 0, len(data), 0, 0, 0, 0)
        + data
    )


def _images(sc, element) -> list[dict]:
    return json.loads(sc.get_element(element))["Images"]


def _save_and_reopen(sc, tmp_path) -> None:
    path = str(tmp_path / "images.stbx")
    sc.write_outline(path)
    sc.open_outline(path)


@pytest.fixture
def png(tmp_path):
    path = tmp_path / "portrait.png"
    path.write_bytes(_PNG)
    return path


@pytest.mark.parametrize("kind", ["Character", "Setting", "Scene", "Notes"])
def test_image_add_caption_remove_survive_save(outline, tmp_path, png, kind):
    sc, overview = outline
    element = sc.add_element(getattr(sc.item_type, kind), overview.uuid, "Pictured")

    image_id = sc.add_image(element, png, "First")
    _save_and_reopen(sc, tmp_path)
    [image] = _images(sc, element)
    assert isinstance(image_id, uuid.UUID)
    assert uuid.UUID(image["Id"]) == image_id
    assert base64.b64decode(image["ImageData"]) == _PNG
    assert (image["ContentType"], image["FileName"], image["Caption"]) == (
        "image/png", "portrait.png", "First",
    )

    sc.update_image_caption(element, image_id, "Second")
    _save_and_reopen(sc, tmp_path)
    assert _images(sc, element)[0]["Caption"] == "Second"

    sc.remove_image(element, image_id)
    _save_and_reopen(sc, tmp_path)
    assert _images(sc, element) == []


def test_add_image_without_caption_stores_empty_text(outline, png):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    sc.add_image(character, str(png))
    assert _images(sc, character)[0]["Caption"] == ""


def test_add_image_to_folder_raises(outline, png):
    sc, overview = outline
    folder = sc.add_element(sc.item_type.Folder, overview.uuid, "F")
    with pytest.raises(StoryCADError, match="does not support images"):
        sc.add_image(folder, png)
    assert _images(sc, folder) == []


def test_add_image_missing_file_raises(outline, tmp_path):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    with pytest.raises(StoryCADError, match="File not found"):
        sc.add_image(character, tmp_path / "missing.png")
    assert _images(sc, character) == []


def test_add_image_unreadable_file_raises(outline, png):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    from System.IO import FileAccess, FileMode, FileShare, FileStream

    # Another program holds the file.
    lock = FileStream(str(png), FileMode.Open, FileAccess.ReadWrite, getattr(FileShare, "None"))
    try:
        with pytest.raises(StoryCADError, match="Cannot read"):
            sc.add_image(character, png)
    finally:
        lock.Dispose()
    assert _images(sc, character) == []


def test_add_image_text_named_png_raises(outline, tmp_path):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    text = tmp_path / "text.png"
    text.write_text("not a picture")
    with pytest.raises(StoryCADError, match="Not a picture"):
        sc.add_image(character, text)
    assert _images(sc, character) == []


def test_add_image_type_comes_from_contents(outline, tmp_path):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    misnamed = tmp_path / "photo.jpg"
    misnamed.write_bytes(_PNG)
    sc.add_image(character, misnamed)
    assert _images(sc, character)[0]["ContentType"] == "image/png"


@pytest.mark.skipif(
    sys.platform.startswith("linux"),
    reason="the Linux package has no SkiaSharp library, so pictures are not made smaller",
)
def test_add_image_makes_large_picture_smaller(outline, tmp_path):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    large = tmp_path / "large.bmp"
    large.write_bytes(_bmp(3000, 10))
    sc.add_image(character, large)
    [image] = _images(sc, character)
    assert image["ContentType"] == "image/webp"
    assert len(base64.b64decode(image["ImageData"])) < large.stat().st_size


def test_unknown_image_id_raises(outline, png):
    sc, overview = outline
    character = sc.add_element(sc.item_type.Character, overview.uuid, "C")
    sc.add_image(character, png, "Kept")
    with pytest.raises(StoryCADError, match="No image with Id"):
        sc.update_image_caption(character, uuid.uuid4(), "x")
    with pytest.raises(StoryCADError, match="No image with Id"):
        sc.remove_image(character, uuid.uuid4())
    assert [i["Caption"] for i in _images(sc, character)] == ["Kept"]


# ── error handling ───────────────────────────────────────────────────────────

def test_get_story_element_missing_raises(outline):
    sc, _ = outline
    with pytest.raises(StoryCADError) as exc:
        sc.get_story_element(uuid.uuid4())
    assert "not found" in str(exc.value).lower()


def test_get_story_element_empty_guid_raises(outline):
    sc, _ = outline
    with pytest.raises(StoryCADError):
        sc.get_story_element(uuid.UUID(int=0))
