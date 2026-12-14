using System.Text.RegularExpressions;

namespace StoryCADLib.Services;

/// <summary>
///     Rewrites Mac shortcut glyphs in menu text as the names Windows and Linux keyboards use.
///     Shell.xaml picks its shortcut labels at compile time (win: / not_win:), so the desktop head
///     carries the Mac glyphs on every OS it runs on: a Linux menu read "Save Story ⌘S" although
///     the shortcut is Ctrl+S.
/// </summary>
public static partial class ShortcutText
{
    // One or more modifier glyphs followed by the key: "⌘S", "⇧⌘S", "⌘⇧P", "⌥F", "⌘,".
    [GeneratedRegex(@"([⌘⌃⌥⇧]+)([^\s()⌘⌃⌥⇧]+)")]
    private static partial Regex MacShortcut();

    /// <summary>
    ///     Returns <paramref name="text" /> with each Mac shortcut replaced by its PC spelling,
    ///     for example "Save Story As  ⇧⌘S" becomes "Save Story As  Ctrl+Shift+S".
    ///     Text without Mac glyphs comes back unchanged.
    /// </summary>
    public static string ToPcShortcuts(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        return MacShortcut().Replace(text, match =>
        {
            var glyphs = match.Groups[1].Value;
            var parts = new List<string>(4);
            // Command maps to Ctrl: Shell's key handler treats the two as the same modifier.
            if (glyphs.Contains('⌘') || glyphs.Contains('⌃'))
            {
                parts.Add("Ctrl");
            }

            if (glyphs.Contains('⌥'))
            {
                parts.Add("Alt");
            }

            if (glyphs.Contains('⇧'))
            {
                parts.Add("Shift");
            }

            parts.Add(match.Groups[2].Value);
            return string.Join("+", parts);
        });
    }
}
