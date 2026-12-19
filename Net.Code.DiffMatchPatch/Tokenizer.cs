using System.Globalization;

namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Splits text into the line and word tokens of <see cref="DiffGranularity.Line"/> and <see cref="DiffGranularity.Word"/>.
/// Tokens are not materialized: <see cref="TokenEnd"/> returns where the token at a position ends.
/// </summary>
internal static class Tokenizer
{
    /// <summary>
    /// The end (exclusive) of the token that starts at <paramref name="position"/>, never beyond <paramref name="end"/>.
    /// </summary>
    /// <param name="granularity"><see cref="DiffGranularity.Line"/> or <see cref="DiffGranularity.Word"/>.</param>
    /// <param name="text">The text.</param>
    /// <param name="position">The start of the token; less than <paramref name="end"/>.</param>
    /// <param name="end">The end of the range being tokenized.</param>
    public static int TokenEnd(DiffGranularity granularity, string text, int position, int end)
        => granularity == DiffGranularity.Line ? LineEnd(text, position, end) : WordEnd(text, position, end);

    /// <summary>
    /// A line runs up to and including a line feed, or to the end of the range. A carriage return is an ordinary
    /// character of its line, as in the original's diff_linesToChars.
    /// </summary>
    private static int LineEnd(string text, int position, int end)
    {
        var i = text.AsSpan(position, end - position).IndexOf('\n');
        return i == -1 ? end : position + i + 1;
    }

    private enum Kind { Word, Ideograph, LineBreak, Space, Other }

    /// <summary>
    /// A word token is a run of word code points, a single ideograph or kana, a line break (\r\n, \n or \r),
    /// a run of other white space, or any other single code point (design D3).
    /// </summary>
    private static int WordEnd(string text, int position, int end)
    {
        var kind = Classify(text, position, end, out var length);
        var next = position + length;
        switch (kind)
        {
            case Kind.LineBreak:
                return text[position] == '\r' && next < end && text[next] == '\n' ? next + 1 : next;
            case Kind.Word:
            case Kind.Space:
                while (next < end && Classify(text, next, end, out length) == kind)
                    next += length;
                return next;
            default:
                return next;
        }
    }

    private static Kind Classify(string text, int position, int end, out int length)
    {
        var c = text[position];
        if (position + 1 < end && char.IsSurrogatePair(c, text[position + 1]))
        {
            length = 2;
            var codePoint = char.ConvertToUtf32(c, text[position + 1]);
            return IsIdeographic(codePoint) ? Kind.Ideograph : Classify(CharUnicodeInfo.GetUnicodeCategory(text, position));
        }

        length = 1;
        if (c is '\n' or '\r') return Kind.LineBreak;
        if (c is '\t' or '\v' or '\f') return Kind.Space;
        return IsIdeographic(c) ? Kind.Ideograph : Classify(CharUnicodeInfo.GetUnicodeCategory(c));
    }

    private static Kind Classify(UnicodeCategory category) => category switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter
            or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber
            or UnicodeCategory.ConnectorPunctuation => Kind.Word,
        UnicodeCategory.SpaceSeparator => Kind.Space,
        _ => Kind.Other,
    };

    /// <summary>The ideographic and kana code points, each of which is a token of its own.</summary>
    private static bool IsIdeographic(int c) => c switch
    {
        < 0x2E80 => false,
        <= 0x2FDF => true,
        >= 0x3005 and <= 0x3007 => true,
        >= 0x3021 and <= 0x3029 => true,
        >= 0x3038 and <= 0x303B => true,
        >= 0x3040 and <= 0x30FF => true,
        >= 0x31F0 and <= 0x31FF => true,
        >= 0x3400 and <= 0x4DBF => true,
        >= 0x4E00 and <= 0x9FFF => true,
        >= 0xF900 and <= 0xFAFF => true,
        >= 0xFF66 and <= 0xFF9F => true,
        >= 0x20000 and <= 0x3FFFF => true,
        _ => false,
    };
}
