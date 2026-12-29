namespace Net.Code.DiffMatchPatch.Components;

/// <summary>What the reader is writing and has not sent: their own wording per change, and a comment for the agent per change or intent.</summary>
public sealed class ReviewDrafts
{
    private string? _base;

    public Dictionary<string, string> Wording { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> Comments { get; } = new(StringComparer.Ordinal);

    public void Clear()
    {
        Wording.Clear();
        Comments.Clear();
    }

    /// <summary>Drops what was written about a change or an intent.</summary>
    public void Forget(string id)
    {
        Wording.Remove(id);
        Comments.Remove(id);
    }

    /// <summary>Drops everything when the review is about another text: its changes can have the same ids.</summary>
    /// <returns>Whether it is another text.</returns>
    public bool Follow(string text)
    {
        if (ReferenceEquals(_base, text) || _base == text)
        {
            return false;
        }

        _base = text;
        Clear();
        return true;
    }
}
