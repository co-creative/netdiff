using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;
using Net.Code.DiffMatchPatch.Tool.Rendering;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class RenderedReviewTests
{
    private static ReviewView View(string before, string after) => ReviewView.From(Proposal.FromText(before, after, [], []), []);

    private static string Show(string before, string after) => Show(RenderedReview.Create(View(before, after).Pieces)!);

    // A block per line: [-deleted-], [+inserted+], <b>bold</b>; "+" and "-" before a block that is added or removed.
    private static string Show(RenderedReview review)
    {
        var output = new StringBuilder();
        foreach (var block in review.Blocks)
        {
            Block(block, 0);
        }

        return output.ToString().TrimEnd('\n');

        void Block(RenderedBlock block, int depth)
        {
            var presence = block.Presence switch { Presence.Added => "+", Presence.Removed => "-", _ => "" };
            var name = block.IsSource ? "source" : block.Kind.ToString().ToLowerInvariant() + (block.Kind is BlockKind.Heading or BlockKind.Item ? block.Number : "");
            var text = block.Kind == BlockKind.Row ? string.Join(" | ", block.Children.Select(cell => Texts(cell.Texts))) : Texts(block.Texts);
            output.Append(' ', depth).Append(presence).Append(name).Append(block.Marker.IsEmpty ? "" : $" ({Texts(block.Marker)})").Append(text.Length > 0 ? ": " + text : "").Append('\n');
            foreach (var child in block.Kind == BlockKind.Row ? [] : block.Children)
            {
                Block(child, depth + 1);
            }
        }

        string Texts(ImmutableArray<RenderedText> texts) => string.Concat(texts.Select(text =>
        {
            var shown = text.Text.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "⏎", StringComparison.Ordinal);
            for (var style = text.Style; style is not null; style = style.Parent)
            {
                shown = style.Kind switch
                {
                    InlineKind.Strong => $"<b>{shown}</b>",
                    InlineKind.Emphasis => $"<i>{shown}</i>",
                    InlineKind.Code => $"<code>{shown}</code>",
                    InlineKind.Link or InlineKind.Image => $"<{style.Kind}>{shown}</{style.Kind}>",
                    InlineKind.Break => "<br>",
                    _ => shown,
                };
            }

            return review.Pieces[text.Piece].Kind switch { PieceKind.Deleted => $"[-{shown}-]", PieceKind.Inserted => $"[+{shown}+]", _ => shown };
        }));
    }

    [Test]
    [Arguments("# Title\n\nSome *slanted* and **bold** text,\nwith `code`.\n", "heading1: Title\nparagraph: Some <i>slanted</i> and <b>bold</b> text,⏎with <code>code</code>.")]
    [Arguments("Title\n===\n\n> quote\n> more\n", "heading1: Title\nquote\n paragraph: quote⏎more")]
    [Arguments("3. three\n4. four\n   - nested\n", "list\n item3\n  paragraph: three\n item4\n  paragraph: four\n  list\n   item1\n    paragraph: nested")]
    [Arguments("| A | B |\n|---|--:|\n| 1 | |\n| `x` | **y** |\n", "table\n row: A | B\n row: 1 | \n row: <code>x</code> | <b>y</b>")]
    [Arguments("```cs\nvar x = 1; // # no\n\n  y\n```\n", "code: var x = 1; // # no⏎⏎  y")]
    [Arguments("> ```\n> open\n", "quote\n code: open")]
    [Arguments("one\n\n```\nnot closed\n\n# text\n", "paragraph: one\ncode: not closed⏎⏎# text")]
    [Arguments("---\ntitle: x\n---\n\nText\n\n***\n", "verbatim: ---⏎title: x⏎---\nparagraph: Text\nrule")]
    [Arguments("a \\*b\\* &amp; c  \nd\\\ne", "paragraph: a *b* & c<br>d<br>e")]
    [Arguments("[text](http://x.y \"t\") ![pic](http://x/y.png) <http://z.z>", "paragraph: <Link>text</Link> <Image>pic</Image> <Link>http://z.z</Link>")]
    [Arguments("[a]: http://x.y\n\n<b onclick=\"x\">hi</b>\n", "verbatim: [a]: http://x.y\nparagraph: <b onclick=\"x\">hi</b>")]
    [Arguments("", "")]
    public async Task A_document_without_changes_is_rendered(string text, string expected)
    {
        await Assert.That(Show(text, text)).IsEqualTo(expected);
        await Assert.That(Show(text.ReplaceLineEndings("\r\n"), text.ReplaceLineEndings("\r\n"))).IsEqualTo(expected);
    }

    [Test]
    public async Task A_cell_beyond_the_last_column_is_not_lost()
        => await Assert.That(Show("| A |\n|---|\n| 1 | secret |\n", "| A |\n|---|\n| 1 | secret |\n")).Contains("secret");

    private const string Table = "| Priority | Response |\n|---|---|\n| 1 | 4 hours |\n| 2 | 8 hours |\n";

    [Test]
    [Arguments("Pay within 30 days.", "Pay within 60 days.", "paragraph: Pay within [-30-][+60+] days.")]
    [Arguments("## Old name", "## New name", "heading2: [-Old-][+New+] name")]
    [Arguments("## Old", "## New", "heading2: [-Old-][+New+]")]
    [Arguments("a **Business Day** b", "a **Working Day** b", "paragraph: a [-<b>Business</b>-][+<b>Working</b>+]<b> Day</b> b")]
    [Arguments("one\n\nthree\n", "one\n\ntwo\n\nthree\n", "paragraph: one\n+paragraph: [+two+]\nparagraph: three")]
    [Arguments("one\n\ntwo\n\nthree\n", "one\n\nthree\n", "paragraph: one\n-paragraph: [-two-]\nparagraph: three")]
    [Arguments("- a\n- c\n", "- a\n- b\n- c\n", "list\n item1\n  paragraph: a\n +item2\n  +paragraph: [+b+]\n item3\n  paragraph: c")]
    [Arguments("[text](http://x.y) old", "[text](http://x.y) new", "paragraph: <Link>text</Link> [-old-][+new+]")]
    public async Task A_change_of_text_is_in_the_rendered_text(string before, string after, string expected) => await Assert.That(Show(before, after)).IsEqualTo(expected);

    [Test]
    public async Task A_number_in_a_table_changes_in_its_cell()
        => await Assert.That(Show(Table, Table.Replace("4 hours", "1 hour", StringComparison.Ordinal))).IsEqualTo("table\n row: Priority | Response\n row: 1 | [-4 hours-][+1 hour+]\n row: 2 | 8 hours");

    [Test]
    [Arguments("| 3 | 2 days |\n", "")]
    [Arguments("| 3 | 2 days |\n", "\nAfter the table.\n")]
    public async Task A_row_more_is_an_added_row(string row, string rest)
    {
        await Assert.That(Show(Table + rest, Table + row + rest)).Contains("\n row: 2 | 8 hours\n +row: [+3+] | [+2 days+]").And.DoesNotContain("source");
        await Assert.That(Show(Table + row + rest, Table + rest)).Contains("\n row: 2 | 8 hours\n -row: [-3-] | [-2 days-]").And.DoesNotContain("source");
    }

    [Test]
    public async Task A_number_of_an_item_that_changes_is_seen()
        => await Assert.That(Show("1. a\n2. c\n", "1. a\n2. b\n3. c\n")).IsEqualTo("list\n item1\n  paragraph: a\n source: 2. [+b⏎3. +]c");

    [Test]
    public async Task The_numbers_after_a_new_item_are_seen()
        => await Assert.That(Show("1. a\n2. c\n3. d\n", "1. a\n2. b\n3. c\n4. d\n")).EndsWith("item4 ([-3-][+4+].)\n  paragraph: d");

    [Test]
    [Arguments("in 5 days.\n\nEnd", "in **5 days**.\n\nEnd", "**")]
    [Arguments("## Term\n\nEnd", "### Term\n\nEnd", "#")]
    [Arguments("[a](http://x.y) b\n\nEnd", "[a](http://evil.z) b\n\nEnd", "evil.z")]
    [Arguments("one two\n\nEnd", "one two\n\n[free](http://evil.z)\n\nEnd", "evil.z")]
    [Arguments("```cs\nx\n```\n\nEnd", "```js\nx\n```\n\nEnd", "js")]
    [Arguments("- a\n- b\n\nEnd", "- a\n* b\n\nEnd", "*")]
    [Arguments("one\ntwo\n\nEnd", "one\n\ntwo\n\nEnd", "⏎")]
    [Arguments("a &lt; b\n\nEnd", "a &gt; b\n\nEnd", "gt")]
    public async Task A_change_of_the_formatting_shows_its_source(string before, string after, string inserted)
    {
        var shown = Show(before, after);

        await Assert.That(shown).Contains("source").And.Contains(inserted).And.EndsWith("paragraph: End");
    }

    [Test]
    public async Task Only_the_item_with_a_change_of_its_formatting_shows_its_source()
        => await Assert.That(Show("- a\n- not b\n- c\n", "- a\n- not **b**\n- c\n")).Contains("item1\n  paragraph: a").And.Contains("source").And.EndsWith("item3\n  paragraph: c");

    [Test]
    public async Task An_opened_code_fence_hides_nothing()
    {
        var shown = Show("one\n\ntwo\n\n# three\n", "one\n\n```\ntwo\n\n# three\n");

        await Assert.That(shown).StartsWith("paragraph: one").And.Contains("[+```").And.Contains("source");
    }

    [Test]
    public async Task A_text_that_is_nested_too_deep_is_not_rendered()
        => await Assert.That(RenderedReview.Create([new ReviewPiece(PieceKind.Base, new string('>', 20_000) + " x")])).IsNull();

    [Test]
    public async Task Alternatives_are_all_seen()
    {
        var proposal = Proposal.FromChanges("Pay **now** or later.", [new Intent("i1", "A"), new Intent("i2", "B")], [
            new ProposedChange("c1", "i1", 6, 3, "today") { ChoiceKey = "k" },
            new ProposedChange("c2", "i2", 6, 3, "tonight") { ChoiceKey = "k" },
        ]);

        await Assert.That(Show(RenderedReview.Create(ReviewView.From(proposal, []).Pieces)!)).Contains("today").And.Contains("tonight").And.Contains("now");
    }

    // The number of an item is the list's, not a text.
    private static readonly Regex Numbers = new(@"\d+[.)](?=\s|$)");

    private static readonly string[] Parts =
    [
        "# ", "## ", "- ", "1. ", "2. ", "> ", "  ", "    ", "**", "*", "_", "`", "```\n", "\n", "\n\n", "\r\n", "| ", " |\n", "|---|---|\n", "| a | b |\n| c | d |\n", "| A | B |\n|---|---|\n| x | y |\n",
        "[a](http://b)", "![c](d)", "[r]: http://e\n", "<b>", "&amp;", "\\", "---\n", "===\n", "one", "two", "three four", " ", ".", "5", "😀",
    ];

    [Test]
    public async Task Whatever_changes_every_change_has_a_place_and_nothing_of_it_is_hidden()
    {
        for (var seed = 0; seed < 6000; seed++)
        {
            var random = new Random(seed);
            var before = Enumerable.Range(0, random.Next(1, 30)).Select(_ => Parts[random.Next(Parts.Length)]).ToList();
            var after = before.ToList();
            for (var i = random.Next(1, 5); i > 0; i--)
            {
                var at = random.Next(after.Count);
                switch (random.Next(3))
                {
                    case 0:
                        after.Insert(at, Parts[random.Next(Parts.Length)]);
                        break;
                    case 1:
                        after[at] = Parts[random.Next(Parts.Length)];
                        break;
                    default:
                        after.RemoveAt(at);
                        after.Add("end");
                        break;
                }
            }

            var start = Proposal.FromText(string.Concat(before), string.Concat(after), [], []);
            var decisions = start.Changes.Select(change => (random.Next(4), change.Id)).Where(decision => decision.Item1 < 2)
                .Select(decision => new ReviewAction(decision.Item1 == 0 ? ReviewActionKind.Accept : ReviewActionKind.Reject, decision.Id));
            var pieces = ReviewView.From(start, [.. decisions]).Pieces;
            var because = $"seed {seed}: {string.Concat(before)} => {string.Concat(after)}";

            var review = RenderedReview.Create(pieces)!;

            await Assert.That((Text(review.Pieces, PieceKind.Inserted), Text(review.Pieces, PieceKind.Deleted))).IsEqualTo((Text(pieces, PieceKind.Inserted), Text(pieces, PieceKind.Deleted))).Because(because);
            pieces = review.Pieces;
            var texts = RenderedReview.Texts(review.Blocks).ToLookup(text => text.Piece, text => text.Text);
            var whole = Wholes(review.Blocks).SelectMany(block => RenderedReview.Texts([block])).Select(text => pieces[text.Piece].ChangeId).ToHashSet();
            for (var i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] is not { ChangeId: { } id } piece)
                {
                    continue;
                }

                await Assert.That(review.Targets.ContainsKey(id)).IsTrue().Because(because);
                var shown = string.Concat(texts[i]);
                // Only a block that is added or removed as one may leave out its marks, and never a word.
                var complete = shown == piece.Text || piece.Kind == PieceKind.Kept || (whole.Contains(id) && (Words(shown) == Words(piece.Text) || Words(Numbers.Replace(shown, "")) == Words(Numbers.Replace(piece.Text, ""))));
                await Assert.That(complete).IsTrue().Because($"{because}\nshown: {shown}\n{Show(review)}");
            }
        }

        static string Text(ImmutableArray<ReviewPiece> pieces, PieceKind without) => string.Concat(pieces.Where(piece => piece.Kind != without).Select(piece => piece.Text));

        // "&amp;" is shown as "&".
        static string Words(string text) => string.Concat(text.Replace("&amp;", "&", StringComparison.Ordinal).Where(char.IsLetterOrDigit));

        static IEnumerable<RenderedBlock> Wholes(IEnumerable<RenderedBlock> blocks) => blocks.SelectMany(block => block.Presence == Presence.Both ? Wholes(block.Children) : [block]);
    }
}
