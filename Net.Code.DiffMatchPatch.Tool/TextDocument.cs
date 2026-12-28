using System.Text;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>
/// The text of a file with what is needed to write another text back the same way: its encoding and byte order mark
/// (add-review-app, design D7). Reading is strict: a file whose bytes would not come back the same is refused.
/// </summary>
internal sealed class TextDocument
{
    private static readonly Encoding[] Marked =
    [
        // UTF-32 first: its little-endian mark starts with the one of UTF-16.
        new UTF32Encoding(bigEndian: false, byteOrderMark: true, throwOnInvalidCharacters: true),
        new UTF32Encoding(bigEndian: true, byteOrderMark: true, throwOnInvalidCharacters: true),
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true),
        new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true),
        new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true),
    ];

    private readonly Encoding _encoding;
    private readonly bool _marked;

    static TextDocument() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private TextDocument(string text, Encoding encoding, bool marked)
    {
        Text = text;
        _encoding = encoding;
        _marked = marked;
    }

    public string Text { get; }

    /// <summary>Reads a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="encoding">The encoding of a file without a byte order mark; null for UTF-8.</param>
    /// <exception cref="ToolException">The file is missing, cannot be read or cannot be decoded.</exception>
    public static TextDocument Read(string path, string? encoding)
    {
        var fallback = encoding is null ? null : Named(encoding);
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ToolException($"The file {path} does not exist.", inner: e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ToolException($"The file {path} cannot be read: {e.Message}", inner: e);
        }

        return Decode(bytes, path, fallback);
    }

    /// <summary>The bytes of a text in this file's encoding, with its byte order mark.</summary>
    /// <exception cref="ToolException">The encoding has no bytes for a character.</exception>
    public byte[] Encode(string text)
    {
        try
        {
            var body = _encoding.GetBytes(text);
            return _marked ? [.. _encoding.Preamble, .. body] : body;
        }
        catch (EncoderFallbackException e)
        {
            throw new ToolException($"The accepted text has a character that the document's encoding, {_encoding.WebName}, cannot write.", inner: e);
        }
    }

    private static TextDocument Decode(byte[] bytes, string path, Encoding? fallback)
    {
        var mark = Array.Find(Marked, candidate => bytes.AsSpan().StartsWith(candidate.Preamble));
        var encoding = mark ?? fallback ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        TextDocument document;
        try
        {
            document = new TextDocument(encoding.GetString(bytes.AsSpan(mark is null ? 0 : mark.Preamble.Length)), encoding, mark is not null);
        }
        catch (DecoderFallbackException e)
        {
            throw Undecodable(path, encoding, e);
        }

        // UTF-16 without a mark, and most binary files that happen to be valid UTF-8, have null characters.
        var binary = mark is null && fallback is null && document.Text.Contains('\0');
        return !binary && document.Encode(document.Text).AsSpan().SequenceEqual(bytes) ? document : throw Undecodable(path, encoding, null);
    }

    private static ToolException Undecodable(string path, Encoding encoding, Exception? inner)
        => new($"The file {path} is not text in {encoding.WebName}; name its encoding with --encoding, such as --encoding windows-1252.", inner: inner);

    private static Encoding Named(string name)
    {
        try
        {
            return Encoding.GetEncoding(name, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            throw new ToolException($"The encoding '{name}' of --encoding is not known; use a name such as utf-8, utf-16 or windows-1252.", inner: e);
        }
    }
}
