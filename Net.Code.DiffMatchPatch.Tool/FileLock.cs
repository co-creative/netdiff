using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>
/// One writer at a time for a proposal, between the processes of a person (add-review-app, design D8). The lock files are
/// in the person's local application data and stay there, empty: next to the document they would be litter, and deleting
/// a lock file lets two processes hold it on Linux.
/// </summary>
internal static class FileLock
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public static IDisposable Take(string path)
    {
        var full = Path.GetFullPath(path);
        var name = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsLinux() ? full : full.ToUpperInvariant())));
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        var folder = Path.Combine(local.Length > 0 ? local : Path.GetTempPath(), "netdiff", "locks");
        var waiting = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                Directory.CreateDirectory(folder);
                return new FileStream(Path.Combine(folder, name), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (waiting.Elapsed < Patience)
            {
                Thread.Sleep(20);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new ToolException($"{path} is in use by another netdiff, or its lock in {folder} cannot be made: {e.Message}", inner: e);
            }
        }
    }
}
