using System.Buffers;

namespace Net.Code.DiffMatchPatch;

/// <summary>
/// Maps every distinct line or word token of text to a single character, so that a line or word diff
/// can be computed with the character diff algorithm (the original's diff_linesToChars, generalized).
/// One compressor encodes both texts of a diff, so equal tokens get the same character.
/// </summary>
/// <remarks>
/// Tokens are stored as ranges of their source text (no substring per token is allocated).
/// </remarks>
internal sealed class TokenCompressor
{
    /// <summary>The most distinct tokens for the first text, as in the original: two thirds of the characters.</summary>
    public const int MaxTokens1 = char.MaxValue * 2 / 3;

    /// <summary>The most distinct tokens for both texts together.</summary>
    public const int MaxTokens = char.MaxValue;

    private readonly struct Token
    {
        public readonly string Source;
        public readonly int Start;
        public readonly int Length;

        public Token(string source, int start, int length)
        {
            Source = source;
            Start = start;
            Length = length;
        }

        public ReadOnlySpan<char> Span => Source.AsSpan(Start, Length);
    }

    private sealed class TokenComparer : IEqualityComparer<Token>
    {
        public static readonly TokenComparer Instance = new();
        public bool Equals(Token x, Token y) => x.Span.SequenceEqual(y.Span);
        public int GetHashCode(Token token) => TextUtil.OrdinalHash(token.Span);
    }

    private readonly DiffGranularity _granularity;

    // e.g. _tokens[4] == "Hello\n"
    // e.g. _tokenHash["Hello\n"] == 4
    private readonly List<Token> _tokens = new();
    private readonly Dictionary<Token, char> _tokenHash = new(TokenComparer.Instance);

    /// <param name="granularity"><see cref="DiffGranularity.Line"/> or <see cref="DiffGranularity.Word"/>.</param>
    public TokenCompressor(DiffGranularity granularity) => _granularity = granularity;

    /// <summary>
    /// Compresses all tokens of a text to a series of indexes (starting at \u0000).
    /// </summary>
    public string Compress(string text, int maxTokens = MaxTokens) => Compress(text, 0, text.Length, maxTokens);

    /// <summary>
    /// Compresses all tokens of text[start..start+length] to a series of indexes.
    /// Once <paramref name="maxTokens"/> distinct tokens have been seen, the rest of the text is one token.
    /// </summary>
    public string Compress(string text, int start, int length, int maxTokens = MaxTokens)
    {
        if (length == 0) return string.Empty;
        var buffer = ArrayPool<char>.Shared.Rent(length);
        try
        {
            var count = 0;
            var end = start + length;
            var position = start;
            while (position < end)
            {
                var tokenEnd = _tokens.Count == maxTokens ? end : Tokenizer.TokenEnd(_granularity, text, position, end);
                var token = new Token(text, position, tokenEnd - position);
                if (!_tokenHash.TryGetValue(token, out var c))
                {
                    c = (char)_tokens.Count;
                    _tokens.Add(token);
                    _tokenHash.Add(token, c);
                }
                buffer[count++] = c;
                position = tokenEnd;
            }
            return new string(buffer, 0, count);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// The length of the token represented by <paramref name="c"/>.
    /// </summary>
    public int TokenLength(char c) => _tokens[c].Length;
}
