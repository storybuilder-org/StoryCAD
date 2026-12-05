using StoryCADLib.Models.Tools;

namespace StoryCADLib.Services;

/// <summary>
///     iPadOS keeps the app's files in a container whose absolute path holds an identifier,
///     .../Containers/Data/Application/{identifier}/Documents/... The identifier can change when
///     the app is installed again or updated, so an absolute path saved in Preferences.json
///     (project folder, backup folder, recent files) can point at a container that is gone.
///     This class moves such a path onto the Documents folder of the current container.
/// </summary>
public static class IosContainerPaths
{
    private const string ContainerMarker = "/Containers/Data/Application/";
    private const string DocumentsSegment = "/Documents";

    /// <summary>
    ///     Moves a path saved from an older container onto the current Documents folder.
    ///     A path that is not inside the Documents folder of an app container is returned unchanged.
    /// </summary>
    /// <param name="path">The saved path.</param>
    /// <param name="currentDocuments">The Documents folder of the current container.</param>
    public static string Rebase(string path, string currentDocuments)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(currentDocuments))
        {
            return path;
        }

        var marker = path.IndexOf(ContainerMarker, StringComparison.Ordinal);
        if (marker < 0)
        {
            return path;
        }

        // Skip the identifier: the next segment after the marker.
        var afterIdentifier = path.IndexOf('/', marker + ContainerMarker.Length);
        if (afterIdentifier < 0)
        {
            return path;
        }

        var rest = path[afterIdentifier..];
        if (rest != DocumentsSegment && !rest.StartsWith(DocumentsSegment + "/", StringComparison.Ordinal))
        {
            return path;
        }

        return currentDocuments.TrimEnd('/') + rest[DocumentsSegment.Length..];
    }

    /// <summary>
    ///     Moves the saved folders and recent files of a preferences model onto the current
    ///     container. Does nothing on other operating systems.
    /// </summary>
    public static void RebasePreferences(PreferencesModel model)
    {
        if (model == null || !OperatingSystem.IsIOS())
        {
            return;
        }

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        model.ProjectDirectory = Rebase(model.ProjectDirectory, documents);
        model.BackupDirectory = Rebase(model.BackupDirectory, documents);
        if (model.RecentFiles != null)
        {
            model.RecentFiles = model.RecentFiles.Select(file => Rebase(file, documents)).ToList();
        }
    }
}
