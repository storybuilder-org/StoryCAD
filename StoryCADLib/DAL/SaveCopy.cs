using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace StoryCADLib.DAL;

/// <summary>
///     Keeps the previous version of a file safe while StoryCAD writes over it (#1684).
///     Before the write, the file as it is now is copied into a folder of StoryCAD's own
///     (the save copy). The new text is then written into the same file, and the save copy is
///     removed after the write is complete. If the write fails, the save copy stays, and the
///     reader of the file can fall back to it.
///     This is Vim's 'writebackup' with 'backupcopy=yes' (Vim runtime/doc/options.txt):
///     writing into the same file keeps its permissions, links, Finder tags and sandbox access,
///     where renaming a new file into place does not.
/// </summary>
internal static class SaveCopy
{
    internal const string FolderName = "SaveCopies";

    /// <summary>
    ///     The path of the save copy of <paramref name="filePath" />: the SHA-256 of its full path,
    ///     so the name is always 64 characters plus the extension, however long the file's name.
    /// </summary>
    internal static string CopyPath(string filePath, string copyFolder)
    {
        var fullPath = Path.GetFullPath(filePath);
        var name = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath)))
                   + Path.GetExtension(filePath);
        return Path.Combine(copyFolder, name);
    }

    /// <summary>
    ///     Copies <paramref name="filePath" /> to its save copy. When the file is damaged and a
    ///     save copy is already there, the save copy holds the previous version and is kept.
    /// </summary>
    internal static async Task KeepAsync(string filePath, string copyFolder)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        byte[] bytes;
        using (var source = new FileStream(filePath, FileMode.Open, FileAccess.Read,
                   FileShare.ReadWrite | FileShare.Delete))
        using (var buffer = new MemoryStream())
        {
            await source.CopyToAsync(buffer);
            bytes = buffer.ToArray();
        }

        var copyPath = CopyPath(filePath, copyFolder);
        if (IsDamaged(Encoding.UTF8.GetString(bytes)) && File.Exists(copyPath))
        {
            return;
        }

        Directory.CreateDirectory(copyFolder);
        var tempPath = copyPath + ".tmp";
        await using (var target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await target.WriteAsync(bytes);
            target.Flush(true);
        }

        // After the stream is closed: Windows does not move a file that is open.
        File.Move(tempPath, copyPath, overwrite: true);
    }

    /// <summary>
    ///     Writes <paramref name="text" /> into <paramref name="filePath" /> itself, with the
    ///     encoding and sharing of File.WriteAllTextAsync, and flushes it to the disk.
    /// </summary>
    internal static async Task WriteInPlaceAsync(string filePath, string text)
    {
        // Bytes straight to the FileStream: a StreamWriter could still hold some after Flush(true).
        var bytes = new UTF8Encoding(false).GetBytes(text);
        await using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        await stream.WriteAsync(bytes);
        stream.Flush(true);
    }

    internal static void Remove(string filePath, string copyFolder) =>
        File.Delete(CopyPath(filePath, copyFolder));

    /// <summary>The text of the save copy of <paramref name="filePath" />, or null if there is none.</summary>
    internal static async Task<string> ReadCopyAsync(string filePath, string copyFolder)
    {
        var copyPath = CopyPath(filePath, copyFolder);
        return File.Exists(copyPath) ? await File.ReadAllTextAsync(copyPath) : null;
    }

    /// <summary>True when <paramref name="text" /> is empty, only white space, or not correct JSON.</summary>
    internal static bool IsDamaged(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        try
        {
            using var _ = JsonDocument.Parse(text);
            return false;
        }
        catch (JsonException)
        {
            return true;
        }
    }
}
