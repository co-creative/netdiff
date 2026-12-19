using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// How the agent edits of a <see cref="Proposal"/> were anchored, where that needs attention: the edits that did not
/// anchor, and the changes anchored with a method other than <see cref="AnchorMethod.Exact"/>.
/// Two reports are equal when they list the same unanchored edits and changes in the same order.
/// </summary>
[Experimental("DMP0001")]
public sealed record AnchorReport
{
    private const int QuoteLength = 40;

    private readonly string _baseText;
    private readonly ImmutableArray<string> _intentIds;
    private readonly int _maxCandidates;

    internal AnchorReport(string baseText, ImmutableArray<string> intentIds, int maxCandidates, ImmutableArray<UnanchoredEdit> unanchoredEdits, ImmutableArray<ProposedChange> inexactChanges)
    {
        _baseText = baseText;
        _intentIds = intentIds;
        _maxCandidates = maxCandidates;
        UnanchoredEdits = unanchoredEdits;
        InexactChanges = inexactChanges;
    }

    /// <summary>The edits that did not anchor, in input order.</summary>
    public ImmutableArray<UnanchoredEdit> UnanchoredEdits { get; }

    /// <summary>The changes anchored <see cref="AnchorMethod.WhitespaceNormalized"/> or <see cref="AnchorMethod.Fuzzy"/>, in base order.</summary>
    public ImmutableArray<ProposedChange> InexactChanges { get; }

    /// <summary>
    /// The unanchored edits as plain text an agent can act on: for each, its id, the reason, the candidate places with
    /// line, column and a quote of up to 40 characters of the base from there (line breaks and tabs escaped as in JSON),
    /// and what would resolve it. An empty string when every edit anchored.
    /// </summary>
    /// <returns>The feedback.</returns>
    public string ToFeedback()
    {
        if (UnanchoredEdits.IsEmpty) return "";
        var text = new StringBuilder();
        text.Append(UnanchoredEdits.Length == 1 ? "1 edit was" : $"{UnanchoredEdits.Length} edits were")
            .Append(" not applied. Correct the edits below and send them again with the same ids.\n");
        foreach (var unanchored in UnanchoredEdits)
        {
            var edit = unanchored.Edit;
            var count = unanchored.Candidates.Length;
            var matches = count == _maxCandidates && count > 0 ? $"{count} or more matches" : count == 1 ? "1 match" : $"{count} matches";
            text.Append('\n').Append("Edit ").Append(edit.Id).Append(": ");
            switch (unanchored.Reason)
            {
                case UnanchoredReason.NotFound:
                    text.Append("not found.").Append(count > 0 ? " Closest places:\n" : "\n");
                    AppendCandidates(text, unanchored);
                    text.Append("  To fix: check that \"before\" + \"find\" + \"after\" is copied exactly from the current text, white space included.\n");
                    break;
                case UnanchoredReason.Ambiguous:
                    text.Append("ambiguous, ").Append(matches).Append(":\n");
                    AppendCandidates(text, unanchored);
                    text.Append("  To fix: add \"before\" or \"after\" context that occurs only at the intended place, or set \"occurrence\" to the number of the place, or to \"all\".\n");
                    break;
                case UnanchoredReason.OccurrenceOutOfRange:
                    text.Append("occurrence ").Append(edit.Occurrence.N.ToString(CultureInfo.InvariantCulture)).Append(" is out of range: ").Append(matches).Append(":\n");
                    AppendCandidates(text, unanchored);
                    text.Append("  To fix: set \"occurrence\" to the number of the intended place, or add \"before\" or \"after\" context instead.\n");
                    break;
                case UnanchoredReason.Overlaps:
                    text.Append("overlaps change ").Append(unanchored.OverlapsChangeId).Append(" of an earlier edit:\n");
                    AppendCandidates(text, unanchored);
                    text.Append("  To fix: combine the two edits into one, or give both the same \"choiceKey\" if they are alternatives.\n");
                    break;
                default:
                    text.Append("names the unknown intent \"").Append(edit.IntentId).Append("\".\n");
                    text.Append("  To fix: set \"intentId\" to one of ").Append(string.Join(", ", _intentIds.Select(id => "\"" + id + "\""))).Append(".\n");
                    break;
            }
        }
        return text.ToString();
    }

    /// <summary>Whether <paramref name="other"/> lists the same unanchored edits and inexact changes.</summary>
    /// <param name="other">The report to compare with.</param>
    public bool Equals(AnchorReport? other)
        => other is not null && UnanchoredEdits.SequenceEqual(other.UnanchoredEdits) && InexactChanges.SequenceEqual(other.InexactChanges);

    /// <summary>A hash code computed from the numbers of unanchored edits and inexact changes.</summary>
    public override int GetHashCode() => HashCode.Combine(UnanchoredEdits.Length, InexactChanges.Length);

    private void AppendCandidates(StringBuilder text, UnanchoredEdit unanchored)
    {
        foreach (var candidate in unanchored.Candidates)
        {
            text.Append("  line ").Append(candidate.Line.ToString(CultureInfo.InvariantCulture))
                .Append(", column ").Append(candidate.Column.ToString(CultureInfo.InvariantCulture)).Append(": \"");
            var length = Math.Min(QuoteLength, _baseText.Length - candidate.Start);
            foreach (var c in _baseText.AsSpan(candidate.Start, length))
            {
                text.Append(c switch
                {
                    '\r' => "\\r",
                    '\n' => "\\n",
                    '\t' => "\\t",
                    '"' => "\\\"",
                    '\\' => "\\\\",
                    _ => c.ToString(),
                });
            }
            text.Append(candidate.Start + length < _baseText.Length ? "...\"\n" : "\"\n");
        }
    }
}
