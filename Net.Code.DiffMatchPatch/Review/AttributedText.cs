using System.Diagnostics.CodeAnalysis;

namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// The text <see cref="Proposal.Render"/> produces from a proposal's base and decisions, with the origin of every
/// character. The spans are ordered, do not overlap, are not empty and cover the text exactly; adjacent spans with equal
/// origins are combined, base spans only when their base offsets are contiguous.
/// Two values are equal when their texts and spans are equal.
/// </summary>
[Experimental("DMP0001")]
public sealed record AttributedText
{
    private ImmutableArray<SpanOrigin> _origins;

    internal AttributedText(string text, ImmutableArray<AttributedSpan> spans)
    {
        Text = text;
        Spans = spans;
    }

    /// <summary>The rendered text.</summary>
    public string Text { get; }

    /// <summary>The spans of <see cref="Text"/> with their origins, in text order.</summary>
    public ImmutableArray<AttributedSpan> Spans { get; }

    /// <summary>The distinct origins of the spans that are not <see cref="BaseOrigin"/>, in the order they first occur in the text.</summary>
    public ImmutableArray<SpanOrigin> Origins
    {
        get
        {
            if (_origins.IsDefault)
                ImmutableInterlocked.InterlockedInitialize(ref _origins, ComputeOrigins());
            return _origins;
        }
    }

    /// <summary>Whether <paramref name="other"/> has the same text and the same spans.</summary>
    /// <param name="other">The attributed text to compare with.</param>
    public bool Equals(AttributedText? other)
        => other is not null && (ReferenceEquals(this, other) || (Text == other.Text && Spans.SequenceEqual(other.Spans)));

    /// <summary>A hash code computed from the text and the number of spans.</summary>
    public override int GetHashCode() => HashCode.Combine(Text, Spans.Length);

    /// <summary>A text whose characters all come from the base: one <see cref="BaseOrigin"/> span, or none when it is empty.</summary>
    internal static AttributedText FromBase(string text)
        => new(text, text.Length == 0 ? [] : [new AttributedSpan(0, text.Length, new BaseOrigin(0))]);

    private ImmutableArray<SpanOrigin> ComputeOrigins()
    {
        var builder = ImmutableArray.CreateBuilder<SpanOrigin>();
        var seen = new HashSet<SpanOrigin>();
        foreach (var span in Spans)
        {
            if (span.Origin is not BaseOrigin && seen.Add(span.Origin))
                builder.Add(span.Origin);
        }
        return builder.ToImmutable();
    }
}
