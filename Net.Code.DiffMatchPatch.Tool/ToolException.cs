namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>A failure to report to the person in one message, with the exit code it gives.</summary>
internal sealed class ToolException(string message, int exitCode = ExitCodes.Error, Exception? inner = null) : Exception(message, inner)
{
    public int ExitCode { get; } = exitCode;
}

internal static class ExitCodes
{
    public const int Ok = 0;

    /// <summary>Nothing is wrong with the call, but the review is not finished or the document changed.</summary>
    public const int NotDone = 1;

    /// <summary>A wrong argument, a missing or unreadable file, an invalid proposal.</summary>
    public const int Error = 2;
}
