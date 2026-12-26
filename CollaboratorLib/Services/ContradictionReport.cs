using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using StoryCADLib.Models;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.ViewModels;
using StoryCollaborator.Models;

namespace StoryCollaborator.Services;

/// <summary>
/// Collaborator #267 section 4: the chat message for the contradictions that a run reported. It
/// shows the model's words. It names the property only when it finds exactly one, and only then says
/// whether Collaborator was the last to change it.
/// </summary>
internal sealed class ContradictionReport
{
    internal const string Opening = "These may contradict each other. Please check.";
    internal const string ChangedLast = "Collaborator changed this last.";
    internal const string NoRecord = "Collaborator has no record of changing this.";
    internal const string NotAccepted = "This is in a suggestion you have not accepted.";
    private const int LongestText = 200;
    private const int ShortestPart = 20;

    private static readonly Regex LeadingName = new(@"^\s*([A-Za-z][A-Za-z /']{1,30}):\s*(.+)$", RegexOptions.Singleline);
    private static readonly Regex AnyGuid = new(@"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");

    private readonly StoryModel _model;
    private readonly List<StoryElement> _used;
    private readonly List<StoryElement> _others;
    private readonly IReadOnlyList<PendingUpdate> _open;
    private readonly IReadOnlyDictionary<string, string> _outputNames;

    /// <param name="model">The outline</param>
    /// <param name="used">The elements that the run used</param>
    /// <param name="open">The open suggestions of this run</param>
    /// <param name="outputNames">From a name in the model's answer to the property it writes</param>
    internal ContradictionReport(StoryModel model, IEnumerable<StoryElement> used,
        IReadOnlyList<PendingUpdate> open, IReadOnlyDictionary<string, string> outputNames)
    {
        _model = model;
        _open = open;
        _outputNames = outputNames;
        _used = used.Where(e => e != null).Distinct().ToList();
        _others = model.StoryElements.Where(e => !_used.Contains(e) && !IsInTrash(e)).ToList();
    }

    /// <summary>Where a side was found. Item is set when the text is one item of a list.</summary>
    private sealed record Place(StoryElement Element, string Property, object? Item, bool Suggested = false)
    {
        public string Key => $"{Element.Uuid}.{Property}";
    }

    /// <summary>One message for all of them, each shown once. Null when there is nothing to show.</summary>
    internal string? Build(IEnumerable<Contradiction> contradictions)
    {
        var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var parts = new List<string>();
        foreach (var contradiction in contradictions)
        {
            var about = _model.StoryElements.FirstOrDefault(e => e.Uuid == contradiction.About);
            var first = Find(contradiction.First, about);
            var second = Find(contradiction.Second, about);

            if (contradiction.First.Texts.Count == 0 || contradiction.Second.Texts.Count == 0)
            {
                if (NoProblem(contradiction, about) is { } line && shown.Add(line))
                    parts.Add(line);
                continue;
            }

            var keys = first != null && second != null
                ? new[] { first.Key, second.Key }
                : new[] { Joined(contradiction.First), Joined(contradiction.Second) };
            if (!shown.Add(string.Join("\n", keys.Order(StringComparer.OrdinalIgnoreCase))))
                continue;

            parts.Add($"{Opening}\n\n{Describe(contradiction.First, first)}\n\n{Describe(contradiction.Second, second)}");
        }
        return parts.Count == 0 ? null : string.Join("\n\n", parts);
    }

    /// <summary>A Protagonist or Antagonist that no Problem names: its Story Role and an empty list.</summary>
    private static string? NoProblem(Contradiction contradiction, StoryElement? about)
    {
        var role = contradiction.First.Texts.Concat(contradiction.Second.Texts).FirstOrDefault()?.Trim() ?? string.Empty;
        role = LeadingName.Match(role) is { Success: true } m ? m.Groups[2].Value.Trim() : role;
        return about is CharacterModel && role is "Protagonist" or "Antagonist"
            ? $"{about!.Name} is marked as {role}, but no Problem names this character."
            : null;
    }

    private string Describe(ContradictionSide side, Place? place)
    {
        var text = AnyGuid.Replace(string.Join(", ", side.Texts), m =>
            Guid.TryParse(m.Value, out var guid) && _model.StoryElements.FirstOrDefault(e => e.Uuid == guid) is { } e
                ? e.Name
                : m.Value).Trim();
        if (text.Length > LongestText)
            text = text[..LongestText].TrimEnd() + "...";
        if (place == null)
            return text;
        var title = $"**{FieldLabels.For(place.Element.ElementType, place.Property)} of {place.Element.Name}:**";
        return $"{title} {text}\n{WhoChanged(side, place)}";
    }

    private static string WhoChanged(ContradictionSide side, Place place)
    {
        if (place.Suggested)
            return NotAccepted;

        var values = CollaboratorText.CollaboratorValues(place.Element).Where(v => v.Property == place.Property).ToList();
        if (place.Item != null)
            return values.Any(v => Equals(v.Item, place.Item)) ? ChangedLast : NoRecord;

        // A whole list, such as a character's traits.
        if (values.Count > 0 && CollaboratorText.Read(place.Element, place.Property) is IEnumerable<string>)
        {
            var theirs = side.Texts.Where(t => values.Any(v => Same(v.Item as string, t))).ToList();
            var others = side.Texts.Except(theirs).ToList();
            if (theirs.Count > 0 && others.Count > 0)
                return $"Collaborator changed {Quoted(theirs)} last. It has no record of changing {Quoted(others)}.";
            return theirs.Count > 0 ? ChangedLast : NoRecord;
        }
        return values.Count > 0 ? ChangedLast : NoRecord;
    }

    private Place? Find(ContradictionSide side, StoryElement? about)
    {
        if (side.Texts.Count == 0)
            return null;

        var text = side.Texts[0];
        var leading = side.Texts.Count == 1 ? LeadingName.Match(text) : Match.Empty;
        foreach (var name in new[] { side.Name, leading.Success ? leading.Groups[1].Value : null })
        {
            if (name != null && about != null
                && FieldLabels.PropertyNamed(about, _outputNames.GetValueOrDefault(name, name)) is { } property)
                return new Place(about, property, side.Texts.Count == 1 ? ItemOf(about, property, text) : null);
        }

        if (side.Texts.Count > 1)
            return Only(_used.Concat(_others).SelectMany(e => Lists(e)
                .Where(l => side.Texts.All(t => l.Items.Any(i => Same(i, t))))
                .Select(l => new Place(e, l.Property, null))));

        var suggested = _open.Where(u => u.Value is string s && Same(s, text))
            .Select(u => (Update: u, Element: _model.StoryElements.FirstOrDefault(e => e.Uuid == u.ElementUuid)))
            .Where(u => u.Element != null)
            .Select(u => new Place(u.Element!, u.Update.Spec.Property, null, Suggested: true)).ToList();

        foreach (Func<string, bool> match in new Func<string, bool>[]
                 {
                     s => Same(s, text),
                     s => CollaboratorText.Normalize(text) is { Length: >= ShortestPart } part
                          && CollaboratorText.Normalize(s).Contains(part, StringComparison.OrdinalIgnoreCase)
                 })
        {
            foreach (var elements in new[] { _used, _others })
            {
                var places = elements.SelectMany(e => Places(e, match)).ToList();
                if (places.Count > 0)
                    return Only(places);
            }
            if (suggested.Count > 0)
                return Only(suggested);
        }
        return null;
    }

    /// <summary>The one place, or null when there are several.</summary>
    private Place? Only(IEnumerable<Place> places)
    {
        // The Premise is one property in two places, so the Overview's copy is not a second place.
        var all = places.ToList();
        var distinct = all.Where(p => !(p.Element is OverviewModel overview && p.Property == nameof(OverviewModel.Premise)
                                        && all.Any(o => o.Element.Uuid == overview.StoryProblem && o.Property == p.Property)))
            .DistinctBy(p => p.Key).Take(2).ToList();
        return distinct.Count == 1 ? distinct[0] : null;
    }

    private static IEnumerable<Place> Places(StoryElement element, Func<string, bool> match)
    {
        foreach (var property in element.GetType().GetProperties().Where(p => FieldLabels.Has(element.ElementType, p.Name)))
        {
            var value = property.GetValue(element);
            if (value is string s && match(s))
                yield return new Place(element, property.Name, null);
            else if (CollaboratorText.HoldsItems(value))
            {
                foreach (var item in ((IEnumerable)value!).Cast<object>().Where(i => ItemTexts(i).Any(match)))
                    yield return new Place(element, property.Name, item);
            }
        }
    }

    private static IEnumerable<(string Property, List<string> Items)> Lists(StoryElement element) =>
        element.GetType().GetProperties()
            .Where(p => FieldLabels.Has(element.ElementType, p.Name) && p.PropertyType == typeof(List<string>))
            .Select(p => (p.Name, (List<string>?)p.GetValue(element) ?? []));

    private static object? ItemOf(StoryElement element, string property, string text) =>
        CollaboratorText.Read(element, property) is { } value && CollaboratorText.HoldsItems(value)
            ? ((IEnumerable)value).Cast<object>().FirstOrDefault(i => ItemTexts(i).Any(t => Same(t, text)))
            : null;

    private static IEnumerable<string> ItemTexts(object item) => item is string s
        ? [s]
        : item.GetType().GetProperties()
            .Where(p => p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0
                        && p.IsDefined(typeof(System.Text.Json.Serialization.JsonIncludeAttribute), true))
            .Select(p => p.GetValue(item) as string ?? string.Empty);

    private static bool Same(string? a, string? b)
    {
        var x = CollaboratorText.Normalize(a);
        return x.Length > 0 && string.Equals(x, CollaboratorText.Normalize(b), StringComparison.OrdinalIgnoreCase);
    }

    private static string Joined(ContradictionSide side) => CollaboratorText.Normalize(string.Join(", ", side.Texts));

    private static string Quoted(IEnumerable<string> texts)
    {
        var all = texts.Select(t => $"\"{t}\"").ToList();
        return all.Count == 1 ? all[0] : $"{string.Join(", ", all.SkipLast(1))} and {all[^1]}";
    }

    private static bool IsInTrash(StoryElement element) =>
        element.Node != null && StoryNodeItem.RootNodeType(element.Node) == StoryItemType.TrashCan;
}
