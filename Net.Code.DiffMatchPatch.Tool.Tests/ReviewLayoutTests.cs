using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

/// <summary>The reasons, the cards and the decisions of the page (changes-beside-the-text).</summary>
public sealed class ReviewLayoutTests
{
    private const string Text = "The Buyer pays the Seller. The Buyer signs. Pay within 30 days, in Ghent, by bank.";

    // i1: the Buyer, twice, decided together. i2: the term and the place, one by one. And one change without a reason.
    private static Proposal Start(Cohesion cohesion = Cohesion.Atomic) => Proposal.FromChanges(
        Text,
        [
            new Intent("i1", "Rename the Buyer") { Cohesion = cohesion, Rationale = "One name.", Producer = "drafter" },
            new Intent("i2", "Softer terms") { Cohesion = Cohesion.Divisible, Rationale = "They asked." },
            new Intent("i3", "Unused"),
        ],
        [Change("c1", "Buyer", "Customer", "i1"), Change("c2", "Buyer", "Customer", "i1", last: true), Change("c3", "30", "60", "i2"), Change("c4", "Ghent", "Bruges", "i2"), Change("c5", "bank", "card", null)]);

    private static ProposedChange Change(string id, string old, string proposed, string? intent, bool last = false)
        => new(id, intent, last ? Text.LastIndexOf(old, StringComparison.Ordinal) : Text.IndexOf(old, StringComparison.Ordinal), old.Length, proposed);

    private static ReviewView View(params ReviewAction[] actions) => ReviewView.From(Start(), [.. actions]);

    private static ReviewGroup Group(ReviewView view, string key) => ReviewGroup.Of(view.Proposal!).Single(group => group.Key == key);

    private static string[] Actions(string html) => [.. Regex.Matches(html, "data-action=\"(\\w+)\"").Select(match => match.Groups[1].Value)];

    [Test]
    public async Task The_reasons_with_changes_come_in_the_order_of_the_proposal_and_then_what_has_none()
    {
        var groups = ReviewGroup.Of(Start());

        await Assert.That(string.Join('|', groups.Select(group => $"{group.Key} {group.Changes.Length}"))).IsEqualTo("i1 2|i2 2| 1");
    }

    [Test]
    public async Task Going_through_a_reason_starts_again_after_the_last_change()
    {
        var view = View();
        var group = Group(view, "i1");
        var went = new List<string>();
        string? current = null;
        for (var i = 0; i < 3; i++)
        {
            current = group.After(current, view.Order);
            went.Add($"{current} {group.Where(current, view.Order)}");
        }

        var (first, second) = (group.In(view.Order)[0], group.In(view.Order)[1]);
        await Assert.That(went).IsEquivalentTo([$"{first} 1 of 2", $"{second} 2 of 2", $"{first} 1 of 2"]);
        await Assert.That(group.Where(null, view.Order)).IsEqualTo("2 changes");
    }

    [Test]
    public async Task Going_to_a_reason_from_a_change_of_another_one_starts_at_its_first()
    {
        var view = View();
        var other = Group(view, "i1").In(view.Order)[1];

        await Assert.That(Group(view, "i2").After(other, view.Order)).IsEqualTo(Group(view, "i2").In(view.Order)[0]);
    }

    [Test]
    public async Task A_decided_change_is_not_skipped()
    {
        var ids = Group(View(), "i2").In(View().Order);
        var view = View(new ReviewAction(ReviewActionKind.Reject, ids[1]));

        await Assert.That(Group(view, "i2").After(ids[0], view.Order)).IsEqualTo(ids[1]);
    }

    [Test]
    public async Task A_reason_without_a_change_in_the_text_has_nowhere_to_go()
    {
        var rebased = ReviewView.From(Start(), [ReviewAction.Rebase("Something else entirely.")]);
        var group = Group(rebased, "i2");

        await Assert.That(group.After(null, rebased.Order)).IsNull();
        await Assert.That(group.Where(null, rebased.Order)).IsEqualTo("2 changes");
    }

    [Test]
    [Arguments("i1", "AcceptIntent,RejectIntent,Split")]
    [Arguments("i2", "AcceptIntent,RejectIntent")]
    [Arguments("", "")]
    public async Task A_reason_offers_the_decisions_it_allows(string key, string actions)
    {
        var view = View();

        var html = await Html.OfAsync<ReasonDecisions>(("View", view), ("Group", Group(view, key)));

        await Assert.That(string.Join(',', Actions(html))).IsEqualTo(actions);
        await Assert.That(html.Contains("decided together", StringComparison.Ordinal)).IsEqualTo(key == "i1");
    }

    [Test]
    public async Task A_small_card_has_no_decisions()
    {
        var html = await CardAsync(View(), "i2", 0, chosen: false);

        await Assert.That(Actions(html)).IsEmpty();
        await Assert.That(html).Contains("Softer terms").And.Contains("60").And.DoesNotContain("They asked.").And.Contains("aria-expanded=\"false\"");
        // Tab goes past the small cards.
        await Assert.That(html).Contains("class=\"card-head\" tabindex=\"-1\"");
    }

    [Test]
    public async Task The_chosen_card_has_the_reason_and_the_decisions()
    {
        var html = await CardAsync(View(), "i2", 0, chosen: true);

        await Assert.That(string.Join(',', Actions(html))).IsEqualTo("Accept,Reject");
        await Assert.That(html).Contains("They asked.").And.Contains("Rewrite").And.Contains("data-ask=\"c").And.Contains("1 of 2 with this reason");
    }

    [Test]
    public async Task The_card_of_a_change_that_is_decided_together_decides_and_asks_about_the_reason()
    {
        var html = await CardAsync(View(), "i1", 1, chosen: true);

        await Assert.That(string.Join(',', Actions(html))).IsEqualTo("AcceptIntent,RejectIntent,Split");
        await Assert.That(html).Contains("data-ask=\"i1\"");
    }

    [Test]
    public async Task A_decided_card_can_be_reopened_and_has_nothing_to_ask()
    {
        var id = Group(View(), "i2").Changes[0].Id;

        var html = await CardAsync(View(new ReviewAction(ReviewActionKind.Accept, id)), "i2", 0, chosen: true);

        await Assert.That(string.Join(',', Actions(html))).IsEqualTo("Reopen");
        await Assert.That(html).Contains("aria-label=\"Accepted\"").And.DoesNotContain("data-ask");
    }

    [Test]
    public async Task The_form_stays_open_when_another_version_arrives()
    {
        var view = View();
        var drafts = new ReviewDrafts();
        drafts.Follow(view.Proposal!.Base);
        var id = Group(view, "i2").Changes[0].Id;
        drafts.Wording[id] = "forty-five";

        await Assert.That(drafts.Follow(new string(Text))).IsFalse();
        await Assert.That(await CardAsync(View(new ReviewAction(ReviewActionKind.AcceptIntent, "i1")), "i2", 0, chosen: true, drafts)).Contains("value=\"forty-five\"");
        await Assert.That(drafts.Follow("Another text")).IsTrue();
        await Assert.That(drafts.Wording).IsEmpty();
    }

    [Test]
    public async Task What_has_no_reason_needs_attention_and_comes_first()
    {
        var html = await ListAsync(View());

        await Assert.That(html.IndexOf("No reason given", StringComparison.Ordinal)).IsLessThan(html.IndexOf("Rename the Buyer", StringComparison.Ordinal));
        await Assert.That(html).Contains("by drafter");
    }

    [Test]
    public async Task The_states_of_a_reason_have_marks_of_different_shapes_with_a_name()
    {
        var ids = Group(View(), "i1").Changes.Select(change => change.Id).ToArray();
        var view = ReviewView.From(Start(Cohesion.Divisible), [new ReviewAction(ReviewActionKind.Accept, ids[0]), new ReviewAction(ReviewActionKind.Reject, ids[1])]);

        var html = Regex.Match(await ListAsync(view), "data-reason=\"i1\".*?</article>", RegexOptions.Singleline).Value;
        var marks = Regex.Matches(html, "<svg class=\"mark.*?aria-label=\"(.*?)\".*?</svg>", RegexOptions.Singleline);

        await Assert.That(string.Join(',', marks.Select(mark => mark.Groups[1].Value))).IsEqualTo("Accepted,Rejected");
        await Assert.That(marks.Select(mark => Regex.Match(mark.Value, "<path d=\"(.*?)\"").Groups[1].Value).Distinct().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task A_change_that_is_out_of_date_is_dismissed_in_the_list_and_has_no_card()
    {
        var view = ReviewView.From(Start(), [ReviewAction.Rebase(Text.Replace("30 days", "two weeks", StringComparison.Ordinal))]);
        var stale = view.Proposal!.Changes.Single(change => change.State == ChangeState.Stale);

        var html = Regex.Match(await ListAsync(view), "Needs attention.*?</section>", RegexOptions.Singleline).Value;

        await Assert.That(view.Order).DoesNotContain(stale.Id);
        await Assert.That(html).Contains("Out of date").And.Contains("Dismiss");
    }

    [Test]
    public async Task Alternatives_are_chosen_on_their_card_and_what_was_not_chosen_is_with_the_reason()
    {
        var start = Proposal.FromChanges(Text, [new Intent("i1", "Another term") { Cohesion = Cohesion.Divisible }],
            [Change("c1", "30", "45", "i1") with { ChoiceKey = "term" }, Change("c2", "30", "60", "i1") with { ChoiceKey = "term" }]);
        var before = ReviewView.From(start, []);
        var after = ReviewView.From(start, [new ReviewAction(ReviewActionKind.Choose, "c1")]);

        await Assert.That(string.Join(',', Actions(await CardAsync(before, "i1", 1, chosen: true)))).IsEqualTo("Choose,Reject");
        await Assert.That(string.Join(',', Actions(await Html.OfAsync<ReasonDecisions>(("View", before), ("Group", Group(before, "i1")))))).IsEqualTo("RejectIntent");
        await Assert.That(after.Order.Contains("c2")).IsFalse();
        var choice = Choice(after);
        choice.ChooseNext("i1");
        await Assert.That(await Html.OfAsync<ReasonList>(("View", after), ("Choice", choice))).Contains("class=\"elsewhere\"").And.Contains("Not chosen");
    }

    [Test]
    public async Task An_edit_without_a_place_needs_attention()
    {
        var view = ReviewView.From(Proposal.FromEdits(Text, [new Intent("i1", "Rename")], [new AgentEdit("i1", "The Buyer", "The Customer")]), []);

        await Assert.That(await ListAsync(view)).Contains("An edit without a place");
    }

    [Test]
    public async Task The_page_has_a_card_for_each_change_in_the_order_of_the_text()
    {
        using var workspace = new Workspace();
        using var session = ReviewOperation.Open(new ReviewRequest(workspace.Write("a.txt", "one two three\n"), workspace.Write("b.txt", "ONE two THREE\n")));
        session.TextView = TextView.InPlace;

        var page = await Html.PageAsync(session);

        await Assert.That(string.Join(',', Regex.Matches(page, "id=\"card-(\\w+)\"").Select(match => match.Groups[1].Value))).IsEqualTo(string.Join(',', session.State.View.Order));
        await Assert.That(session.State.View.Order.Length).IsEqualTo(2);
    }

    [Test]
    public async Task The_result_has_no_cards()
    {
        using var workspace = new Workspace();
        using var session = ReviewOperation.Open(new ReviewRequest(workspace.Write("a.txt", "one\n"), workspace.Write("b.txt", "two\n")));
        session.TextView = TextView.Result;

        var page = await Html.PageAsync(session);

        await Assert.That(page).DoesNotContain("id=\"card-").And.Contains("data-reason=\"\"");
    }

    [Test]
    public async Task Every_icon_has_a_shape_and_is_hidden_from_screen_readers()
    {
        foreach (var name in Enum.GetValues<IconName>())
        {
            await Assert.That(await Html.OfAsync<ReviewIcon>(("Name", name))).Contains("aria-hidden=\"true\"").And.Contains("<path d=\"M");
        }
    }

    [Test]
    public async Task A_button_with_only_an_icon_has_a_name_and_a_tooltip()
    {
        using var workspace = new Workspace();
        using var session = ReviewOperation.Open(new ReviewRequest(workspace.Write("a.md", "one\n"), workspace.Write("b.md", "two\n")));

        var buttons = Regex.Matches(await Html.PageAsync(session), "<button([^>]*)>(.*?)</button>", RegexOptions.Singleline)
            .Where(button => Regex.Replace(button.Groups[2].Value, "<[^>]*>", "").Trim().Length == 0).ToList();

        await Assert.That(buttons.Count).IsEqualTo(4);
        await Assert.That(buttons.All(button => button.Groups[1].Value.Contains("aria-label=", StringComparison.Ordinal) && button.Groups[1].Value.Contains("title=", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Without_an_agent_there_is_nothing_to_ask()
    {
        var view = View();
        var choice = Choice(view);
        choice.ChooseNext("i2");

        var cards = await Html.OfAsync<ReviewMargin>(("View", view), ("Choice", choice));
        var list = await Html.OfAsync<ReasonList>(("View", view), ("Choice", choice), ("HasCards", true));

        await Assert.That(string.Join(',', Actions(cards))).IsEqualTo("Accept,Reject");
        await Assert.That(cards + list).DoesNotContain("data-ask");
        await Assert.That(await Html.OfAsync<ReasonList>(("View", view), ("Choice", choice), ("HasCards", true), ("Asks", true))).Contains("data-ask=\"i2\"");
    }

    [Test]
    public async Task What_a_page_adds_comes_between_what_needs_attention_and_the_reasons()
    {
        var view = View();

        var html = await Html.OfAsync<ReasonList>(("View", view), ("Choice", Choice(view)), ("ChildContent", (RenderFragment)(builder => builder.AddContent(0, "NEXT ROUND"))));

        await Assert.That(html.IndexOf("NEXT ROUND", StringComparison.Ordinal)).IsGreaterThan(html.IndexOf("Needs attention", StringComparison.Ordinal)).And.IsLessThan(html.IndexOf(">Reasons<", StringComparison.Ordinal));
    }

    [Test]
    public async Task The_choice_has_the_reason_and_its_other_changes()
    {
        var view = View();
        var choice = Choice(view);

        choice.Choose("c2");

        await Assert.That(choice.Open).IsEqualTo("i1");
        await Assert.That(string.Join(',', choice.Related.Order(StringComparer.Ordinal))).IsEqualTo("c1,c2");
        choice.Choose(null);
        await Assert.That(choice.Open).IsNull();
        await Assert.That(choice.Related).IsEmpty();
    }

    [Test]
    public async Task Next_and_previous_go_around()
    {
        var view = View();
        var choice = Choice(view);

        await Assert.That(choice.Beside(1)).IsEqualTo(view.Order[0]);
        await Assert.That(choice.Beside(-1)).IsEqualTo(view.Order[^1]);
        choice.Choose(view.Order[^1]);
        await Assert.That(choice.Beside(1)).IsEqualTo(view.Order[0]);
        await Assert.That(choice.Beside(-1)).IsEqualTo(view.Order[^2]);
        await Assert.That(new ReviewChoice().Beside(1)).IsNull();
    }

    [Test]
    public async Task The_choice_stays_with_the_next_version_unless_the_change_is_gone()
    {
        var choice = Choice(View());
        choice.Choose("c3");

        choice.Follow(View(new ReviewAction(ReviewActionKind.Accept, "c3")));
        await Assert.That(choice.Current).IsEqualTo("c3");

        choice.Follow(View(ReviewAction.Rebase(Text.Replace("30 days", "two weeks", StringComparison.Ordinal))));
        await Assert.That(choice.Current).IsNull();
        await Assert.That(choice.Open).IsEqualTo("i2");
    }

    [Test]
    public async Task A_reason_without_a_change_in_the_text_is_only_opened()
    {
        var choice = Choice(View(ReviewAction.Rebase("Something else entirely.")));

        await Assert.That(choice.ChooseNext("i2")).IsNull();
        await Assert.That(choice.Open).IsEqualTo("i2");
    }

    private static ReviewChoice Choice(ReviewView view)
    {
        var choice = new ReviewChoice();
        choice.Follow(view);
        return choice;
    }

    private static Task<string> CardAsync(ReviewView view, string key, int index, bool chosen, ReviewDrafts? drafts = null)
    {
        var group = Group(view, key);
        var change = group.Changes[index];
        return Html.OfAsync<ChangeCard>(("View", view), ("Group", group), ("Change", change), ("Drafts", drafts ?? new ReviewDrafts()), ("Chosen", chosen), ("Asks", true), ("Position", chosen ? group.Where(change.Id, view.Order) : null));
    }

    private static Task<string> ListAsync(ReviewView view)
        => Html.OfAsync<ReasonList>(("View", view), ("Choice", Choice(view)), ("Asks", true), ("HasCards", true));
}
