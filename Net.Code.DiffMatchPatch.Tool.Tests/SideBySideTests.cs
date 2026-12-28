using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class SideBySideTests
{
    private static ReviewView View(string left, string right) => ReviewView.From(Proposal.FromText(left, right, [], []), []);

    private static string Text(SideLine? line) => line is null ? "-" : string.Concat(line.Parts.Select(part => part.Text)).TrimEnd('\r', '\n');

    private static string Show(ImmutableArray<SideRow> rows) => string.Join('\n', rows.Select(row => $"{Text(row.Left)}|{Text(row.Right)}"));

    private static string Show(string left, string right) => Show(SideBySide.Rows(View(left, right).Pieces));

    [Test]
    [Arguments("a\nb\nc\nd\n", "a\nb\nX\nY\nZ\nc\nd\n", "a|a\nb|b\n-|X\n-|Y\n-|Z\nc|c\nd|d")]
    [Arguments("a\nX\nY\nb\n", "a\nb\n", "a|a\nX|-\nY|-\nb|b")]
    [Arguments("the old name\nb\n", "the new name\nb\n", "the old name|the new name\nb|b")]
    [Arguments("a\nlast", "a\nlast\nmore", "a|a\nlast|last\n-|more")]
    [Arguments("a\nold", "a\nnew", "a|a\nold|new")]
    [Arguments("a\r\nb\r\n", "a\r\nX\r\nb\r\n", "a|a\n-|X\nb|b")]
    [Arguments("", "a\nb", "-|a\n-|b")]
    [Arguments("same\n", "same\n", "same|same")]
    [Arguments("", "", "")]
    public async Task Corresponding_lines_are_next_to_each_other(string left, string right, string expected)
        => await Assert.That(Show(left, right)).IsEqualTo(expected);

    [Test]
    public async Task A_change_across_lines_keeps_the_shared_text_together()
    {
        const string Text = "keep one\ntwo keep this long end\nlast\n";
        var proposal = Proposal.FromChanges(Text, [], [new ProposedChange("c1", null, 5, 7, "X")]);

        var rows = SideBySide.Rows(ReviewView.From(proposal, []).Pieces);

        await Assert.That(Show(rows)).IsEqualTo("keep one|-\ntwo keep this long end|keep X keep this long end\nlast|last");
        await Assert.That(rows[0].Left!.Parts.Last().Change!.ChangeId).IsEqualTo("c1");
        await Assert.That(rows[1].Left!.Parts[0].Change!.ChangeId).IsEqualTo("c1");
    }

    [Test]
    public async Task Both_sides_are_the_texts_and_every_change_is_in_both_views()
    {
        // Texts of a few words and line endings, made from fixed seeds.
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var (left, right) = (Make(random), Make(random));
            var view = View(left, right);

            var rows = SideBySide.Rows(view.Pieces);

            await Assert.That(Join(rows.Select(row => row.Left))).IsEqualTo(left);
            await Assert.That(Join(rows.Select(row => row.Right))).IsEqualTo(right);
            var ids = rows.SelectMany(row => (row.Left?.Parts ?? []).Concat(row.Right?.Parts ?? [])).Select(part => part.Change?.ChangeId).OfType<string>().Distinct();
            await Assert.That(ids.Order().SequenceEqual(view.Proposal!.Changes.Select(change => change.Id).Order())).IsTrue();
            await Assert.That(rows.Any(row => row.Left is null && row.Right is null)).IsFalse();
            await Assert.That(string.Concat(SideBySide.Fold(rows).SelectMany(section => section.Rows).Select(row => row.ToString()))).IsEqualTo(string.Concat(rows.Select(row => row.ToString())));
        }

        static string Make(Random random) => string.Concat(Enumerable.Range(0, random.Next(12)).Select(_ => random.GetItems(["a", "b", " ", "c d", "\n", "\r\n", "\n\n"], 1)[0]));

        static string Join(IEnumerable<SideLine?> lines) => string.Concat(lines.OfType<SideLine>().SelectMany(line => line.Parts).Select(part => part.Text));
    }

    [Test]
    public async Task A_rejected_change_shows_the_base_on_both_sides()
    {
        var start = Proposal.FromText("a\nold\nb\n", "a\nnew\nb\n", [], []);

        var rejected = ReviewView.From(start, [new ReviewAction(ReviewActionKind.Reject, "c1")]);

        var rows = SideBySide.Rows(rejected.Pieces);
        await Assert.That(Show(rows)).IsEqualTo("a|a\nold|old\nb|b");
        await Assert.That(rows[1].Right!.Parts[0].Change).IsEqualTo(rejected.Pieces.Single(piece => piece.ChangeId == "c1"));
        await Assert.That(rows[1].Right!.Parts[0].Change!.State).IsEqualTo(ChangeState.Rejected);
    }

    [Test]
    public async Task Alternatives_stand_together_until_one_is_chosen()
    {
        var start = Proposal.FromChanges("a old b\n", [], [new ProposedChange("c1", null, 2, 3, "X") { ChoiceKey = "k" }, new ProposedChange("c2", null, 2, 3, "Y") { ChoiceKey = "k" }]);

        var open = SideBySide.Rows(ReviewView.From(start, []).Pieces);
        await Assert.That(Show(open)).IsEqualTo("a old b|a XY b");
        await Assert.That(open[0].Right!.Parts.Count(part => part.Change is { Alternative: true })).IsEqualTo(2);

        var chosen = SideBySide.Rows(ReviewView.From(start, [new ReviewAction(ReviewActionKind.Choose, "c2")]).Pieces);
        await Assert.That(Show(chosen)).IsEqualTo("a old b|a Y b");
    }

    [Test]
    public async Task Long_unchanged_parts_are_folded_around_the_changes()
    {
        var lines = Enumerable.Range(1, 40).Select(n => $"line {n}\n").ToList();
        var left = string.Concat(lines);
        lines[19] = "line twenty\n";

        var sections = SideBySide.Fold(SideBySide.Rows(View(left, string.Concat(lines)).Pieces));

        await Assert.That(sections.Select(section => (section.Folded, section.Rows.Length))).IsEquivalentTo([(true, 16), (false, 7), (true, 17)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(sections[2].Rows[0].Left!.Number).IsEqualTo(24);
    }

    [Test]
    public async Task A_short_unchanged_part_is_not_folded()
    {
        var sections = SideBySide.Fold(SideBySide.Rows(View("a\n1\n2\n3\n4\n5\n6\n7\nb\n", "A\n1\n2\n3\n4\n5\n6\n7\nB\n").Pieces));

        await Assert.That(sections).HasSingleItem();
        await Assert.That(sections[0].Folded).IsFalse();
    }
}
