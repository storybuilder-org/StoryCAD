namespace StoryCADLib.Services;

/// <summary>
///     Finds the outline to open in the arguments StoryCAD was started with.
///     The packaged Windows head gets its file from the AppLifecycle activation and macOS from an
///     Apple Event, but everywhere else (Linux file managers through the .desktop file's
///     <c>Exec=StoryCAD %f</c>, or anyone typing <c>StoryCAD story.stbx</c>) the path is an argument.
/// </summary>
public static class CommandLineLaunch
{
    private const string OutlineExtension = ".stbx";

    /// <summary>
    ///     Returns the full path of the first argument that names an existing .stbx file,
    ///     or null if there is none. Accepts plain paths (relative ones resolve against the
    ///     current directory) and file:// URIs, which some launchers pass instead of a path.
    /// </summary>
    /// <param name="args">The arguments after the executable name.</param>
    public static string GetOutlinePath(IEnumerable<string> args)
    {
        if (args is null)
        {
            return null;
        }

        foreach (var arg in args)
        {
            var path = ToLocalPath(arg);
            if (path is null || !path.EndsWith(OutlineExtension, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                path = Path.GetFullPath(path);
                if (File.Exists(path))
                {
                    return path;
                }
            }
            catch (Exception)
            {
                // Not a usable path (bad characters, too long); try the next argument.
            }
        }

        return null;
    }

    private static string ToLocalPath(string arg)
    {
        if (string.IsNullOrWhiteSpace(arg))
        {
            return null;
        }

        if (arg.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            return Uri.TryCreate(arg, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : null;
        }

        return arg;
    }
}
