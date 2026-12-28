using System.Text;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>The proposal of a document, stored beside it as <c>&lt;document&gt;.proposal.json</c> (add-review-app, design D4).</summary>
internal sealed class ProposalStore(string document)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public string Document { get; } = document;

    public string Path { get; } = document + ".proposal.json";

    /// <summary>The stored proposal.</summary>
    /// <exception cref="ToolException">There is none, or it is invalid.</exception>
    public Proposal Read() => Parse(ReadJson() ?? throw new ToolException($"There is no proposal for {Document}: {Path} does not exist."));

    /// <summary>The stored JSON, or null when there is none.</summary>
    public string? ReadJson()
    {
        try
        {
            return File.ReadAllText(Path, Utf8);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException or ArgumentException)
        {
            throw new ToolException($"The proposal {Path} cannot be read: {e.Message}", inner: e);
        }
    }

    public Proposal Parse(string json)
    {
        try
        {
            return ProposalJson.Deserialize(json);
        }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException)
        {
            throw new ToolException($"The proposal {Path} is not valid: {e.Message}", inner: e);
        }
    }

    public bool Exists => File.Exists(Path);

    /// <summary>Stores a new proposal; fails when there is one already, unless it may be replaced.</summary>
    /// <param name="proposal">The proposal.</param>
    /// <param name="force">Whether to replace a stored one.</param>
    /// <param name="refusal">The failure when there is one; null for the one a person gets.</param>
    public void Create(Proposal proposal, bool force, Func<ProposalStore, ToolException>? refusal = null) => Update(stored =>
        stored is not null && !force
            ? throw refusal?.Invoke(this) ?? new ToolException($"{Path} already holds a review of {Document}: run 'netdiff review {Document}' to continue it, or add --force to replace it and its decisions.")
            : ProposalJson.Serialize(proposal));

    /// <summary>
    /// Reads, changes and writes the proposal while no other netdiff can. <paramref name="change"/> gets the stored JSON,
    /// or null when there is none, and gives the JSON to store; nothing is written when it is the same or null.
    /// </summary>
    public void Update(Func<string?, string?> change)
    {
        using (FileLock.Take(Path))
        {
            var stored = ReadJson();
            if (change(stored) is { } next && next != stored)
            {
                Write(next);
            }
        }
    }

    private void Write(string json)
    {
        try
        {
            SafeFile.Write(Path, Utf8.GetBytes(json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"The proposal {Path} cannot be written: {e.Message}", inner: e);
        }
    }
}
