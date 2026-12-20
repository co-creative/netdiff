// Self-contained (no implicit usings): this file is also compiled into the tests and the site.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>A fenced code block of a documentation page.</summary>
/// <param name="Line">The 1-based line of its opening fence.</param>
/// <param name="Info">The language of the fence, such as <c>csharp</c>.</param>
/// <param name="Arguments">What follows the language on the fence line, such as <c>fragment</c>.</param>
/// <param name="Code">The code, with <c>\n</c> line endings and no final line ending.</param>
/// <param name="Heading">The nearest heading above it of level 2 or deeper, or empty.</param>
/// <param name="Title">The page's level 1 heading, or empty.</param>
internal sealed record DocumentationBlock(int Line, string Info, string Arguments, string Code, string Heading, string Title);

/// <summary>
/// Which examples of the documentation run (design D5): the C# blocks that are not marked <c>fragment</c> and state what
/// they print. One source file, compiled into the playground (its samples), linked into the site (its "Try it" links)
/// and called by DocumentationSnippetTests (which runs them), so the three agree.
/// </summary>
internal static partial class DocumentationExample
{
    /// <summary>The fenced code blocks of a Markdown page, in order. Front matter is skipped.</summary>
    public static IEnumerable<DocumentationBlock> Blocks(string markdown)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var title = string.Empty;
        var heading = string.Empty;
        var i = 0;
        if (lines.Length > 0 && lines[0] == "---")
        {
            for (i = 1; i < lines.Length && lines[i] != "---"; i++)
            {
            }

            i++;
        }

        for (; i < lines.Length; i++)
        {
            if (Heading().Match(lines[i]) is { Success: true } match)
            {
                if (match.Groups["level"].Length == 1)
                {
                    title = match.Groups["text"].Value.Trim();
                }
                else
                {
                    heading = match.Groups["text"].Value.Trim();
                }

                continue;
            }

            if (Fence().Match(lines[i]) is not { Success: true } fence)
            {
                continue;
            }

            var indent = fence.Groups["indent"].Length;
            var marker = fence.Groups["marker"].Value;
            var start = i;
            var code = new List<string>();
            for (i++; i < lines.Length && !IsClosing(lines[i], marker); i++)
            {
                code.Add(lines[i].Length >= indent && string.IsNullOrWhiteSpace(lines[i][..indent]) ? lines[i][indent..] : lines[i].TrimStart());
            }

            yield return new DocumentationBlock(start + 1, fence.Groups["info"].Value, fence.Groups["arguments"].Value.Trim(), string.Join('\n', code), heading, title);
        }
    }

    /// <summary>Whether a block is a C# example that is compiled: <c>csharp</c> or <c>cs</c>, and not marked <c>fragment</c>.</summary>
    public static bool IsCompiled(string info, string arguments)
        => info is "csharp" or "cs" && !arguments.Contains("fragment", StringComparison.Ordinal);

    /// <summary>Whether a block is an example that is run: compiled, and stating what it prints.</summary>
    public static bool IsRunnable(string info, string arguments, string code)
        => IsCompiled(info, arguments) && ExpectedOutput(code).Count > 0;

    /// <summary>
    /// The lines an example says it prints, in order: a comment at the end of a line that prints, or comment lines right
    /// after a line that prints or a closing brace.
    /// </summary>
    public static List<string> ExpectedOutput(string code)
    {
        var lines = code.ReplaceLineEndings("\n").Split('\n');
        var expected = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            var inline = PrintsComment().Match(lines[i]);
            if (inline.Success)
            {
                expected.Add(inline.Groups["output"].Value.Trim());
                continue;
            }

            var previous = lines[i].Trim();
            if (previous == "}" || PrintsStatement().IsMatch(previous))
            {
                while (i + 1 < lines.Length && OutputLine().Match(lines[i + 1]) is { Success: true } output)
                {
                    expected.Add(output.Groups["output"].Value.Trim());
                    i++;
                }
            }
        }

        return expected;
    }

    private static bool IsClosing(string line, string marker)
    {
        var trimmed = line.Trim();
        return trimmed.Length >= marker.Length && trimmed.All(c => c == marker[0]);
    }

    [GeneratedRegex(@"^(?<level>#{1,6})\s+(?<text>.+?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?<indent> {0,3})(?<marker>`{3,}|~{3,})(?<info>[^\s`]*)(?<arguments>[^`]*)$")]
    private static partial Regex Fence();

    [GeneratedRegex(@"^\s*Console\.Write(Line)?\(.*\);\s*//\s*(?<output>.+)$")]
    private static partial Regex PrintsComment();

    [GeneratedRegex(@"^Console\.Write(Line)?\(.*\);$")]
    private static partial Regex PrintsStatement();

    [GeneratedRegex(@"^\s*//\s?(?<output>.*)$")]
    private static partial Regex OutputLine();
}
