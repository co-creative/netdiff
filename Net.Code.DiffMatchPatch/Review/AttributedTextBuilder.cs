namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Builds an <see cref="AttributedText"/> from left to right: pieces of an attributed base, taken in increasing base
/// order, and text with its own origin. Adjacent spans with equal origins are combined as they are added.
/// </summary>
internal sealed class AttributedTextBuilder
{
    private readonly AttributedText _base;
    private readonly StringBuilder _text;
    private readonly ImmutableArray<AttributedSpan>.Builder _spans;
    private int _baseSpan;
    private int _spansEnd;

    public AttributedTextBuilder(AttributedText baseText, int capacity, int spanCapacity)
    {
        _base = baseText;
        _text = new StringBuilder(capacity);
        _spans = ImmutableArray.CreateBuilder<AttributedSpan>(spanCapacity);
    }

    /// <summary>Append the base's text from <paramref name="start"/> of <paramref name="length"/>, keeping the origins of its characters.</summary>
    public void AppendBase(int start, int length)
    {
        if (length == 0) return;
        _text.Append(_base.Text, start, length);

        var spans = _base.Spans;
        var end = start + length;
        while (spans[_baseSpan].Start + spans[_baseSpan].Length <= start)
            _baseSpan++;
        for (var position = start; position < end;)
        {
            var span = spans[_baseSpan];
            var spanEnd = span.Start + span.Length;
            var pieceEnd = Math.Min(spanEnd, end);
            var origin = span.Origin is BaseOrigin baseOrigin && position > span.Start
                ? new BaseOrigin(baseOrigin.BaseStart + position - span.Start)
                : span.Origin;
            AddSpan(pieceEnd - position, origin);
            position = pieceEnd;
            if (position == spanEnd) _baseSpan++;
        }
    }

    /// <summary>Append <paramref name="text"/> with <paramref name="origin"/>.</summary>
    public void Append(string text, SpanOrigin origin)
    {
        if (text.Length == 0) return;
        _text.Append(text);
        AddSpan(text.Length, origin);
    }

    public AttributedText ToAttributedText()
    {
        var spans = _spans.Count == _spans.Capacity ? _spans.MoveToImmutable() : _spans.ToImmutable();
        return new AttributedText(_text.ToString(), spans);
    }

    private void AddSpan(int length, SpanOrigin origin)
    {
        var start = _spansEnd;
        _spansEnd += length;
        if (_spans.Count > 0)
        {
            var last = _spans[_spans.Count - 1];
            var combine = last.Origin is BaseOrigin lastBase
                ? origin is BaseOrigin baseOrigin && baseOrigin.BaseStart == lastBase.BaseStart + last.Length
                : last.Origin.Equals(origin);
            if (combine)
            {
                _spans[_spans.Count - 1] = last with { Length = last.Length + length };
                return;
            }
        }
        _spans.Add(new AttributedSpan(start, length, origin));
    }
}
