namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>Writes files whole or not at all (add-review-app, design D8).</summary>
internal static class SafeFile
{
    /// <summary>Writes to a temporary file in the same folder and moves it over the old one, which stays when writing fails.</summary>
    public static void Write(string path, ReadOnlySpan<byte> bytes)
    {
        // Through a link to the file itself: moving over the link would replace the link.
        var target = (File.Exists(path) ? File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName : null) ?? Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(target)!, $".{Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            Replace(temporary, target);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void Replace(string temporary, string target)
    {
        if (!File.Exists(target))
        {
            File.Move(temporary, target);
        }
        else if (OperatingSystem.IsWindows())
        {
            // Replace, unlike Move, keeps the permissions and attributes of the old file.
            File.Replace(temporary, target, destinationBackupFileName: null);
        }
        else
        {
            File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
            File.Move(temporary, target, overwrite: true);
        }
    }
}
