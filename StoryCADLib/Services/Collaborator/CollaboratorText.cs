using System.Collections;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using StoryCADLib.Services.Reports;

namespace StoryCADLib.Services.Collaborator;

/// <summary>
///     Collaborator #267: says which values of a story element Collaborator was the last to change.
///     A property that holds items (relationships, traits, cast, scene purposes, beats, cultures and
///     physical worlds) has a record for each item. Every change assigns a new dictionary and never
///     changes the one in use, because a background save may be reading it.
/// </summary>
public static class CollaboratorText
{
    private static readonly Regex WhitespaceRuns = new(@"\s+", RegexOptions.Compiled);

    /// <summary>One value that Collaborator was the last to change.</summary>
    /// <param name="Property">The property name</param>
    /// <param name="Item">The item, for a property that holds items; otherwise null</param>
    /// <param name="Record">What is kept about it</param>
    public sealed record Value(string Property, object Item, CollaboratorRecord Record);

    /// <summary>
    ///     The text as the writer sees it: without RTF, with quotes, dashes and whitespace made uniform.
    /// </summary>
    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var s = text.Trim();
        if (s.StartsWith(@"{\rtf", StringComparison.Ordinal))
            s = new RichTextStripper().StripRichTextFormat(s) ?? string.Empty;

        s = s
            .Replace('\u2018', '\'')
            .Replace('\u2019', '\'')
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Replace('\u2013', '-')
            .Replace('\u2014', '-')
            .Replace('\u00A0', ' ')
            // The same characters as RTF hex codes, which the stripper does not decode.
            .Replace('\u0091', '\'')
            .Replace('\u0092', '\'')
            .Replace('\u0093', '"')
            .Replace('\u0094', '"')
            .Replace('\u0096', '-')
            .Replace('\u0097', '-');

        return WhitespaceRuns.Replace(s, " ").Trim();
    }

    /// <summary>A code computed from a value, or from one item. Equal text gives an equal code.</summary>
    public static string Fingerprint(object value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(TextOf(value))));

    /// <summary>True for a property value that holds items, such as a character's relationships.</summary>
    public static bool HoldsItems(object value) => value is IEnumerable and not string;

    /// <summary>Reads a property of an element; null when it has no such property.</summary>
    public static object Read(StoryElement element, string property) =>
        element?.GetType().GetProperty(property)?.GetValue(element);

    /// <summary>The fingerprint of a value, or of each item for a property that holds items.</summary>
    public static IReadOnlyList<string> Fingerprints(object value) =>
        HoldsItems(value) ? ((IEnumerable)value).Cast<object>().Select(Fingerprint).ToList() : [Fingerprint(value)];

    /// <summary>The values of the element that Collaborator was the last to change.</summary>
    public static IReadOnlyList<Value> CollaboratorValues(StoryElement element)
    {
        var values = new List<Value>();
        foreach (var (property, records) in element?.CollaboratorRecords ?? [])
            values.AddRange(Matching(element, property, records));
        return values;
    }

    /// <summary>
    ///     Records that Collaborator was the last to change a property, or the items at the given
    ///     positions. For a property that holds items, records that match no item are removed.
    /// </summary>
    internal static void Record(StoryElement element, string property, string workflow, IReadOnlyList<int> items = null)
    {
        var value = Read(element, property);
        var kept = new List<CollaboratorRecord>();
        if (HoldsItems(value))
        {
            var all = ((IEnumerable)value).Cast<object>().ToList();
            if (element.CollaboratorRecords?.TryGetValue(property, out var old) == true)
                kept.AddRange(Matching(element, property, old).Select(v => v.Record));
            foreach (var position in items ?? Enumerable.Range(0, all.Count).ToList())
                kept.Add(NewRecord(all[position], workflow));
        }
        else
        {
            kept.Add(NewRecord(value, workflow));
        }

        Assign(element, property, kept);
    }

    /// <summary>
    ///     Removes the records of values that changed. Call it on the UI thread, when no form or list
    ///     is half written.
    /// </summary>
    public static void RemoveStale(StoryElement element)
    {
        foreach (var property in element?.CollaboratorRecords?.Keys.ToList() ?? [])
            RemoveStale(element, property);
    }

    /// <summary>Removes the records of changed values from every element of the outline.</summary>
    public static void RemoveStale(StoryModel model)
    {
        foreach (var element in model?.StoryElements?.Where(e => e.CollaboratorRecords != null).ToList() ?? [])
            RemoveStale(element);
    }

    /// <summary>
    ///     The Premise is one property in two places. After StoryCAD copies it, both places have the
    ///     same record, or neither has one.
    /// </summary>
    internal static void MatchPremiseRecords(OverviewModel overview, ProblemModel problem)
    {
        const string premise = nameof(OverviewModel.Premise);
        RemoveStale(overview, premise);
        RemoveStale(problem, premise);
        if (Fingerprint(overview.Premise) != Fingerprint(problem.Premise))
            return;

        List<CollaboratorRecord> onOverview = null, onProblem = null;
        overview.CollaboratorRecords?.TryGetValue(premise, out onOverview);
        problem.CollaboratorRecords?.TryGetValue(premise, out onProblem);
        if (onOverview == null && onProblem != null)
            Assign(overview, premise, onProblem);
        else if (onProblem == null && onOverview != null)
            Assign(problem, premise, onOverview);
    }

    private static CollaboratorRecord NewRecord(object value, string workflow) =>
        new() { Fingerprint = Fingerprint(value), Workflow = workflow, Accepted = DateTime.UtcNow };

    private static void RemoveStale(StoryElement element, string property)
    {
        if (element.CollaboratorRecords?.TryGetValue(property, out var records) != true)
            return;
        var matching = Matching(element, property, records).Select(v => v.Record).ToList();
        if (matching.Count != records.Count)
            Assign(element, property, matching);
    }

    private static void Assign(StoryElement element, string property, List<CollaboratorRecord> records)
    {
        var next = element.CollaboratorRecords == null
            ? new Dictionary<string, List<CollaboratorRecord>>()
            : new Dictionary<string, List<CollaboratorRecord>>(element.CollaboratorRecords);
        if (records.Count == 0)
            next.Remove(property);
        else
            next[property] = [.. records];
        element.CollaboratorRecords = next.Count == 0 ? null : next;
    }

    private static IEnumerable<Value> Matching(StoryElement element, string property, List<CollaboratorRecord> records)
    {
        var value = Read(element, property);
        var open = new List<CollaboratorRecord>(records ?? []);
        var candidates = HoldsItems(value) ? ((IEnumerable)value).Cast<object>().ToList() : [null];
        foreach (var item in candidates)
        {
            var fingerprint = Fingerprint(item ?? value);
            var match = open.FirstOrDefault(r => r.Fingerprint == fingerprint);
            if (match == null)
                continue;
            open.Remove(match);
            yield return new Value(property, item, match);
        }
    }

    private static string TextOf(object value) => value switch
    {
        null => string.Empty,
        string s => Normalize(s),
        Guid g => g == Guid.Empty ? string.Empty : g.ToString(),
        IEnumerable<string> strings => string.Join("\n", strings.Select(Normalize)),
        IEnumerable items => string.Join("\n", items.Cast<object>().Select(TextOf)),
        _ => string.Join("\n", PartsOf(string.Empty, JsonSerializer.SerializeToElement(value, value.GetType())))
    };

    /// <summary>The non-empty parts of an item, each with its name.</summary>
    private static IEnumerable<string> PartsOf(string path, JsonElement json)
    {
        switch (json.ValueKind)
        {
            case JsonValueKind.Object:
                return json.EnumerateObject().SelectMany(p => PartsOf($"{path}/{p.Name}", p.Value));
            case JsonValueKind.Array:
                return json.EnumerateArray().SelectMany((e, i) => PartsOf($"{path}/{i}", e));
            default:
                var text = json.ValueKind == JsonValueKind.Null ? string.Empty : Normalize(json.ToString());
                return text.Length == 0 || text == Guid.Empty.ToString() ? [] : [$"{path}={text}"];
        }
    }
}
