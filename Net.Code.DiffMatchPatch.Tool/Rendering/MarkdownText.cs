using System.Collections.Immutable;
using System.Globalization;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Net.Code.DiffMatchPatch.Tool.Rendering;

/// <summary>The kinds of blocks the page draws.</summary>
public enum BlockKind
{
    /// <summary>The whole text.</summary>
    Document,

    /// <summary>A paragraph.</summary>
    Paragraph,

    /// <summary>A heading, with its level.</summary>
    Heading,

    /// <summary>A quote, with blocks in it.</summary>
    Quote,

    /// <summary>A list of items.</summary>
    List,

    /// <summary>An item of a list, with blocks in it.</summary>
    Item,

    /// <summary>A table of rows.</summary>
    Table,

    /// <summary>A row of cells.</summary>
    Row,

    /// <summary>A cell of a table.</summary>
    Cell,

    /// <summary>Code.</summary>
    Code,

    /// <summary>Text that is shown as it is: front matter, link definitions, and what the page has no element for.</summary>
    Verbatim,

    /// <summary>A line across the page.</summary>
    Rule,
}

/// <summary>The formatting of text inside a block.</summary>
public enum InlineKind
{
    /// <summary>Bold.</summary>
    Strong,

    /// <summary>Italic.</summary>
    Emphasis,

    /// <summary>Code.</summary>
    Code,

    /// <summary>The text of a link.</summary>
    Link,

    /// <summary>The description of an image.</summary>
    Image,

    /// <summary>A line break that the document asks for.</summary>
    Break,

    /// <summary>A mark of the formatting; only where the source is shown.</summary>
    Mark,
}

/// <summary>The formatting around a character, from the inside out.</summary>
public sealed record InlineStyle(InlineKind Kind, string? Address, InlineStyle? Parent);

/// <summary>What the reader sees of a character of the source.</summary>
internal enum Visibility : byte
{
    /// <summary>A mark of the formatting, or white space without meaning.</summary>
    Hidden,
    Text,

    /// <summary>The number of a list item; the page shows the number that counts.</summary>
    Marker,
}

/// <summary>A block of a document with its place in the source.</summary>
internal sealed record MarkdownBlock(BlockKind Kind, int Start, int End, ImmutableArray<MarkdownBlock> Children)
{
    /// <summary>What two blocks must share to be the same block with other text: a level, the kind of list, a language.</summary>
    public string Attribute { get; init; } = string.Empty;

    /// <summary>The level of a heading or the number of a list item.</summary>
    public int Number { get; init; }

    /// <summary>Whether a list has paragraphs rather than lines.</summary>
    public bool Loose { get; init; }
}

/// <summary>
/// A Markdown text as blocks, and for each character whether it is seen and how (markdown-display, design D3). Markdig only
/// parses: its HTML is never used (D6). Immutable once made.
/// </summary>
internal sealed class MarkdownText
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().UsePipeTables().UseYamlFrontMatter().DisableHtml().Build();

    private readonly Visibility[] _visible;
    private readonly InlineStyle?[] _styles;

    // Hidden text the page knows about: an address, the language of code. Other hidden words would be a loss.
    private readonly bool[] _known;
    private readonly Dictionary<int, string> _shown = [];

    private MarkdownText(string text)
    {
        Text = text;
        _visible = new Visibility[text.Length];
        _styles = new InlineStyle?[text.Length];
        _known = new bool[text.Length];
        var blocks = ImmutableArray.CreateBuilder<MarkdownBlock>();
        var at = 0;
        foreach (var block in Blocks(Markdown.Parse(text, Pipeline)))
        {
            Between(block.Start);
            blocks.Add(Loses(block) ? AsVerbatim(block) : block);
            at = block.End;
        }

        Between(text.Length);
        Root = new MarkdownBlock(BlockKind.Document, 0, text.Length, blocks.ToImmutable());

        // Text that is in no block is shown as it is.
        void Between(int end)
        {
            while (at < end && char.IsWhiteSpace(text[at]))
            {
                at++;
            }

            if (at < end)
            {
                blocks.Add(AsVerbatim(new MarkdownBlock(BlockKind.Verbatim, at, End(at, end), [])));
            }
        }
    }

    public string Text { get; }

    public MarkdownBlock Root { get; }

    /// <exception cref="ArgumentException">The text is nested too deep.</exception>
    public static MarkdownText Parse(string text) => new(text);

    public Visibility VisibilityOf(int position) => _visible[position];

    public InlineStyle? StyleOf(int position) => _styles[position];

    /// <summary>What is seen of a visible character: itself, or what an entity such as <c>&amp;amp;</c> stands for.</summary>
    public string? ShownAt(int position) => _shown.GetValueOrDefault(position);

    private IEnumerable<MarkdownBlock> Blocks(ContainerBlock container) => container.Where(block => !block.Span.IsEmpty).OrderBy(block => block.Span.Start).Select(block =>
    {
        // A block can end before what is in it.
        var converted = Convert(block);
        return converted.Children.IsEmpty ? converted : converted with { End = Math.Max(converted.End, converted.Children[^1].End) };
    });

    private MarkdownBlock Convert(Block block)
    {
        var (start, end) = (block.Span.Start, End(block.Span.Start, Math.Min(block.Span.End + 1, Text.Length)));
        switch (block)
        {
            case HeadingBlock heading:
                Inlines(heading);
                return new MarkdownBlock(BlockKind.Heading, start, end, []) { Number = heading.Level, Attribute = heading.Level.ToString(CultureInfo.InvariantCulture) };
            case ParagraphBlock paragraph:
                Inlines(paragraph);
                return new MarkdownBlock(BlockKind.Paragraph, start, end, []);
            case QuoteBlock quote:
                return new MarkdownBlock(BlockKind.Quote, start, end, [.. Blocks(quote)]);
            case ListBlock list:
                return List(list, start, end);
            case Table table:
                return ConvertTable(table, start, end);
            case CodeBlock code and not Markdig.Extensions.Yaml.YamlFrontMatterBlock when CodeLines(code):
                var info = code is FencedCodeBlock fenced ? $"{fenced.Info} {fenced.Arguments}".Trim() : string.Empty;
                Known(start, LineEnd(start));
                if (code.Lines.Count > 0)
                {
                    // The place of a fence that is not closed is only its first line.
                    end = Math.Max(end, End(start, code.Lines.Lines[code.Lines.Count - 1].Slice.End + 1));
                }

                return new MarkdownBlock(BlockKind.Code, start, end, []) { Attribute = info };
            case ThematicBreakBlock:
                return new MarkdownBlock(BlockKind.Rule, start, end, []);
            default:
                return AsVerbatim(new MarkdownBlock(BlockKind.Verbatim, start, end, []));
        }
    }

    private MarkdownBlock List(ListBlock list, int start, int end)
    {
        var items = ImmutableArray.CreateBuilder<MarkdownBlock>();
        var number = int.TryParse(list.OrderedStart, NumberStyles.None, CultureInfo.InvariantCulture, out var first) ? first : 1;
        foreach (var block in list)
        {
            var item = (ListItemBlock)block;
            var (from, to) = (item.Span.Start, End(item.Span.Start, Math.Min(item.Span.End + 1, Text.Length)));
            if (list.IsOrdered)
            {
                // "12." or "12)".
                var at = from;
                while (at < to && char.IsAsciiDigit(Text[at]))
                {
                    at++;
                }

                _visible.AsSpan(from, Math.Min(at + 1, to) - from).Fill(Visibility.Marker);
            }

            ImmutableArray<MarkdownBlock> blocks = [.. Blocks(item)];
            items.Add(new MarkdownBlock(BlockKind.Item, from, blocks.IsEmpty ? to : Math.Max(to, blocks[^1].End), blocks) { Number = number++ });
        }

        return new MarkdownBlock(BlockKind.List, start, end, items.ToImmutable()) { Attribute = list.IsOrdered ? "ordered" : "bullets", Loose = list.IsLoose };
    }

    private MarkdownBlock ConvertTable(Table table, int start, int end)
    {
        var rows = ImmutableArray.CreateBuilder<MarkdownBlock>();
        foreach (var block in table)
        {
            var row = (TableRow)block;
            var cells = ImmutableArray.CreateBuilder<MarkdownBlock>();
            foreach (var part in row)
            {
                var cell = (TableCell)part;
                foreach (var leaf in cell.OfType<LeafBlock>())
                {
                    Inlines(leaf);
                }

                var alignment = cells.Count < table.ColumnDefinitions.Count ? table.ColumnDefinitions[cells.Count].Alignment : null;
                cells.Add(new MarkdownBlock(BlockKind.Cell, cell.Span.IsEmpty ? 0 : cell.Span.Start, cell.Span.IsEmpty ? 0 : cell.Span.End + 1, []) { Attribute = alignment?.ToString() ?? string.Empty });
            }

            // The place of a row begins after its first bar and leaves out empty cells: take the line.
            if (row.Span.IsEmpty)
            {
                continue;
            }

            var from = Math.Max(start, Text.LastIndexOf('\n', Math.Max(0, row.Span.Start - 1)) + 1);
            rows.Add(new MarkdownBlock(BlockKind.Row, from, Math.Min(end, End(from, LineEnd(row.Span.End))), cells.ToImmutable()) { Attribute = row.IsHeader ? "header" : string.Empty });
        }

        return new MarkdownBlock(BlockKind.Table, start, end, rows.ToImmutable()) { Attribute = string.Join(',', table.ColumnDefinitions.Select(column => column.Alignment)) };
    }

    // The content of a code block without its indentation; false when its places are not those of the text.
    private bool CodeLines(CodeBlock code)
    {
        for (var i = 0; i < code.Lines.Count; i++)
        {
            var slice = code.Lines.Lines[i].Slice;
            if (!ReferenceEquals(slice.Text, Text))
            {
                return false;
            }

            Show(slice.Start, slice.End + 1, null);
            if (i < code.Lines.Count - 1)
            {
                var feed = slice.End + 1;
                while (feed < Text.Length && Text[feed] is ' ' or '\t')
                {
                    feed++;
                }

                Show(feed, Math.Min(LineEnd(feed) + 1, Text.Length), null);
            }
        }

        return true;
    }

    private void Inlines(LeafBlock leaf)
    {
        for (var inline = leaf.Inline?.FirstChild; inline is not null; inline = inline.NextSibling)
        {
            Inlines(inline, null);
        }
    }

    private void Inlines(Inline inline, InlineStyle? style)
    {
        var (start, end) = (inline.Span.Start, Math.Min(inline.Span.End + 1, Text.Length));
        if (inline.Span.IsEmpty)
        {
            start = end = 0;
        }

        switch (inline)
        {
            case LiteralInline literal:
                Literal(literal, start, end, style);
                return;
            case LineBreakInline line:
                var feed = line.IsBackslash ? start + 1 : start;
                Known(start, end);
                if (feed < Text.Length)
                {
                    // One line ending: "\n" or "\r\n".
                    Show(feed, Text[feed] == '\r' && feed + 1 < Text.Length && Text[feed + 1] == '\n' ? feed + 2 : feed + 1, line.IsHard ? new InlineStyle(InlineKind.Break, null, style) : style);
                }

                return;
            case CodeInline code:
                Show(start + code.DelimiterCount, end - code.DelimiterCount, new InlineStyle(InlineKind.Code, null, style));
                return;
            case HtmlEntityInline entity when end > start:
                Known(start, end);
                Show(start, start + 1, style);
                _shown[start] = entity.Transcoded.ToString();
                return;
            case AutolinkInline auto:
                Show(start + 1, end - 1, new InlineStyle(InlineKind.Link, null, style));
                return;
            case LinkInline link:
                Known(start, end);
                style = new InlineStyle(link.IsImage ? InlineKind.Image : InlineKind.Link, string.IsNullOrEmpty(link.Title) ? link.Url : $"{link.Url} \"{link.Title}\"", style);
                break;
            case EmphasisInline { DelimiterChar: '*' or '_' } emphasis:
                style = new InlineStyle(emphasis.DelimiterCount == 2 ? InlineKind.Strong : InlineKind.Emphasis, null, style);
                break;
            default:
                // Nothing the page knows: the source, with what is inside it.
                Show(start, end, style);
                break;
        }

        for (var child = (inline as ContainerInline)?.FirstChild; child is not null; child = child.NextSibling)
        {
            Inlines(child, style);
        }
    }

    // The place of a literal can have a backslash before it, or the spaces of a table cell around it.
    private void Literal(LiteralInline literal, int start, int end, InlineStyle? style)
    {
        var content = literal.Content.AsSpan();
        var from = literal.IsFirstCharacterEscaped && start < end && Text[start] == '\\' ? start + 1 : start;
        while (from < end && end - from > content.Length && char.IsWhiteSpace(Text[from]))
        {
            from++;
        }

        if (from + content.Length <= Text.Length && Text.AsSpan(from, content.Length).SequenceEqual(content))
        {
            Show(from, from + content.Length, style);
        }
        else
        {
            Show(start, end, style);
        }
    }

    private void Show(int start, int end, InlineStyle? style)
    {
        if (end > start)
        {
            _visible.AsSpan(start, end - start).Fill(Visibility.Text);
            _styles.AsSpan(start, end - start).Fill(style);
        }
    }

    private void Known(int start, int end) => _known.AsSpan(start, Math.Max(0, end - start)).Fill(true);

    private MarkdownBlock AsVerbatim(MarkdownBlock block)
    {
        Show(block.Start, block.End, null);
        for (var i = block.Start; i < block.End; i++)
        {
            _shown.Remove(i);
        }

        return new MarkdownBlock(BlockKind.Verbatim, block.Start, block.End, []);
    }

    // Whether the page would leave out a word, such as a cell beyond the last column.
    private bool Loses(MarkdownBlock block)
    {
        for (var i = block.Start; i < block.End; i++)
        {
            if (_visible[i] == Visibility.Hidden && !_known[i] && char.IsLetterOrDigit(Text[i]))
            {
                return true;
            }
        }

        return false;
    }

    private int LineEnd(int position)
    {
        var feed = Text.IndexOf('\n', Math.Min(position, Text.Length));
        return feed < 0 ? Text.Length : feed;
    }

    private int End(int start, int end)
    {
        while (end > start && char.IsWhiteSpace(Text[end - 1]))
        {
            end--;
        }

        return end;
    }
}
