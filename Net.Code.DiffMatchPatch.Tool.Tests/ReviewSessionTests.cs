using System.Text;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool.Tests;

public sealed class ReviewSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 9, 30, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static ReviewSession Open(Workspace workspace, string? actor = "ann") => ReviewOperation.Open(new ReviewRequest(workspace.PathOf("a.md"), null) { Actor = actor }, new Clock());

    private static ReviewSession OpenExample(Workspace workspace, Cohesion cohesion = Cohesion.Divisible)
    {
        workspace.Write("a.md", "one two three four");
        workspace.Store("a.md", Workspace.Example(cohesion: cohesion));
        return Open(workspace);
    }

    private static Proposal Stored(Workspace workspace) => new ProposalStore(workspace.PathOf("a.md")).Read();

    [Test]
    public async Task Two_versions_make_every_difference_a_change_to_decide()
    {
        using var workspace = new Workspace();
        workspace.Write("a.md", "The cat sat.\r\nOn a mat.\r\n");
        workspace.Write("b.md", "The dog sat.\r\nOn the red mat.\r\n");

        using var session = ReviewOperation.Open(new ReviewRequest(workspace.PathOf("a.md"), workspace.PathOf("b.md")));

        await Assert.That(session.TextView).IsEqualTo(TextView.SideBySide);
        var proposal = Stored(workspace);
        await Assert.That(proposal.Changes.All(change => change.State == ChangeState.Pending && change.IntentId is null)).IsTrue();
        await session.DecideAsync(ReviewAction.Unexplained(ReviewActionKind.AcceptUnexplained));
        await Assert.That(Stored(workspace).Apply()).IsEqualTo(workspace.Read("b.md"));
        await Assert.That(workspace.Read("a.md")).IsEqualTo("The cat sat.\r\nOn a mat.\r\n");
    }

    [Test]
    public async Task Two_versions_do_not_replace_a_stored_proposal_unless_forced()
    {
        using var workspace = new Workspace();
        var (first, second) = (workspace.Write("a.md", "one two three four"), workspace.Write("b.md", "one two three FOUR"));
        workspace.Store("a.md", Workspace.Example().AcceptIntent("i1"));
        var before = workspace.Read("a.md.proposal.json");

        var (exitCode, _, error) = await Workspace.RunAsync("review", first, second, "--no-open");

        await Assert.That(exitCode).IsEqualTo(2);
        await Assert.That(error).Contains("a.md.proposal.json").And.Contains("--force");
        await Assert.That(workspace.Read("a.md.proposal.json")).IsEqualTo(before);

        using var session = ReviewOperation.Open(new ReviewRequest(first, second) { Force = true });
        await Assert.That(Stored(workspace).Changes).HasSingleItem();
    }

    [Test]
    public async Task A_decision_is_saved_with_the_name_and_the_time_and_is_there_later()
    {
        using var workspace = new Workspace();
        using (var session = OpenExample(workspace))
        {
            await Assert.That(session.TextView).IsEqualTo(TextView.InPlace);
            await session.DecideAsync(new ReviewAction(ReviewActionKind.AcceptIntent, "i1"));
        }

        using var later = Open(workspace);
        await Assert.That(later.State.View.Proposal!.GetIntentStatus("i1")).IsEqualTo(IntentStatus.Accepted);
        await Assert.That(later.State.View.Proposal.GetChange("c1").Decision).IsEqualTo(new DecisionMetadata("ann", Now));
        await Assert.That(workspace.Read("a.md")).IsEqualTo("one two three four");
    }

    [Test]
    public async Task Without_a_name_the_decision_has_the_user_name()
    {
        using var workspace = new Workspace();
        OpenExample(workspace).Dispose();
        using var session = Open(workspace, actor: null);

        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c3"));

        await Assert.That(Stored(workspace).GetChange("c3").Decision!.Actor).IsEqualTo(Environment.UserName);
    }

    [Test]
    public async Task Undo_and_start_over_are_saved_too()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        var start = Stored(workspace);
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c1"));
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Modify, "c2", "drie"));
        await Assert.That(Stored(workspace).Apply()).IsEqualTo("1 two drie four");

        await session.UndoAsync();
        await Assert.That(Stored(workspace).Apply()).IsEqualTo("1 two three four");

        await session.DecideAsync(new ReviewAction(ReviewActionKind.Reject, "c3"));
        await session.StartOverAsync();
        await Assert.That(Stored(workspace)).IsEqualTo(start);
        await session.UndoAsync();
        await Assert.That(Stored(workspace)).IsEqualTo(start);
    }

    [Test]
    public async Task Part_of_an_atomic_intent_is_refused_with_the_reason_and_nothing_is_saved()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace, Cohesion.Atomic);
        var before = workspace.Read("a.md.proposal.json");
        var accept = new ReviewAction(ReviewActionKind.Accept, "c1");
        await Assert.That(session.State.View.Refusal(accept)).Contains("atomic");

        await session.DecideAsync(accept);

        await Assert.That(session.State.Error).Contains("atomic");
        await Assert.That(session.State.View.Steps).IsEmpty();
        await Assert.That(workspace.Read("a.md.proposal.json")).IsEqualTo(before);
    }

    [Test]
    public async Task Two_writers_at_once_lose_no_decision()
    {
        using var workspace = new Workspace();
        var text = string.Join('\n', Enumerable.Range(0, 40).Select(n => $"w{n}"));
        workspace.Write("a.md", text);
        workspace.Store("a.md", Proposal.FromText(text, text.Replace("w", "W", StringComparison.Ordinal), [], []));
        using var first = Open(workspace, "ann");
        using var second = Open(workspace, "bob");
        var ids = Stored(workspace).Changes.Select(change => change.Id).ToList();
        await Assert.That(ids.Count).IsEqualTo(40);

        await Task.WhenAll(Take(first, 0), Take(second, 1));

        var stored = Stored(workspace);
        await Assert.That(stored.Changes.All(change => change.State == ChangeState.Accepted)).IsTrue();
        await Assert.That(stored.Changes.Count(change => change.Decision!.Actor == "bob")).IsEqualTo(20);

        async Task Take(ReviewSession session, int from)
        {
            await Task.Yield();
            for (var i = from; i < ids.Count; i += 2)
                await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, ids[i]));
        }
    }

    [Test]
    public async Task Decisions_of_another_program_are_kept_and_cannot_be_undone_here()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c1"));
        var store = new ProposalStore(workspace.PathOf("a.md"));
        store.Update(json => ProposalJson.Serialize(store.Parse(json!).Reject("c3")));

        await session.UndoAsync();

        await Assert.That(session.State.Notice).Contains("Another program");
        await Assert.That(Stored(workspace).GetChange("c1").State).IsEqualTo(ChangeState.Accepted);
        await Assert.That(Stored(workspace).GetChange("c3").State).IsEqualTo(ChangeState.Rejected);
        await Assert.That(session.State.View.Proposal).IsEqualTo(Stored(workspace));
    }

    [Test]
    public async Task A_decision_that_cannot_be_saved_is_not_shown_as_taken()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        File.Delete(workspace.PathOf("a.md.proposal.json"));

        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c1"));

        await Assert.That(session.State.Error).Contains("cannot be saved");
        await Assert.That(session.State.View.Proposal!.GetChange("c1").State).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task A_document_that_changes_is_reported_not_applied_and_rebased()
    {
        using var workspace = new Workspace();
        const string Between = "and then some text that stays the same";
        workspace.Write("a.md", $"one two three {Between} four");
        workspace.Store("a.md", Workspace.Example($"one two three {Between} four"));
        using var session = Open(workspace);
        await session.DecideAsync(new ReviewAction(ReviewActionKind.AcceptIntent, "i1"));
        var changed = 0;
        session.Changed += () => changed++;

        // "one" moves, "three" is already "3", "four" is gone.
        workspace.Write("a.md", $"zero one two 3 {Between} five");
        await session.RefreshAsync();

        await Assert.That(changed).IsEqualTo(1);
        await Assert.That(session.State.Status).IsEqualTo(DocumentStatus.Changed);
        var outcomes = session.State.Rebase!.Changes.ToDictionary(change => change.ChangeId, change => change.Outcome);
        await Assert.That(outcomes["c1"]).IsEqualTo(ChangeRebaseOutcome.Mapped);
        await Assert.That(outcomes["c2"]).IsEqualTo(ChangeRebaseOutcome.AlreadyApplied);
        await Assert.That(outcomes["c3"]).IsEqualTo(ChangeRebaseOutcome.Stale);

        await session.ApplyAsync(partial: true);
        await Assert.That(session.State.Error).Contains("rebase");
        await Assert.That(workspace.Read("a.md")).IsEqualTo($"zero one two 3 {Between} five");

        await session.RebaseAsync();
        await Assert.That(session.State.Status).IsEqualTo(DocumentStatus.Matches);
        await Assert.That(session.State.View.Proposal!.GetChange("c1").State).IsEqualTo(ChangeState.Accepted);
        await session.ApplyAsync(partial: false);
        await Assert.That(session.State.Error).IsNull();
        await Assert.That(workspace.Read("a.md")).IsEqualTo($"zero 1 two 3 {Between} five");
        await Assert.That(session.State.Status).IsEqualTo(DocumentStatus.Applied);
    }

    [Test]
    public async Task After_a_partial_apply_the_rest_can_be_decided()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c1"));
        await session.ApplyAsync(partial: true);
        await Assert.That(workspace.Read("a.md")).IsEqualTo("1 two three four");

        await session.RebaseAsync();
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c3"));
        await session.ApplyAsync(partial: true);

        await Assert.That(workspace.Read("a.md")).IsEqualTo("1 two three FOUR");
    }

    [Test]
    public async Task A_document_that_disappears_is_reported()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        File.Delete(workspace.PathOf("a.md"));
        await session.RefreshAsync();
        await Assert.That(session.State.DocumentProblem).Contains("does not exist");

        workspace.Write("a.md", Encoding.UTF8.GetBytes("one two three four"));
        await session.RefreshAsync();
        await Assert.That(session.State.DocumentProblem).IsNull();
        await Assert.That(session.State.Status).IsEqualTo(DocumentStatus.Matches);
    }

    private static ReviewAction Ask(string id, string comment = "Softer wording") => new(ReviewActionKind.RequestRevision, id, comment);

    private static void Revise(Workspace workspace, string target, params AgentEdit[] edits)
    {
        var store = new ProposalStore(workspace.PathOf("a.md"));
        store.Update(json => ProposalJson.Serialize(store.Parse(json!).Revise(target, edits)));
    }

    [Test]
    public async Task A_request_is_saved_with_the_name_and_can_be_withdrawn()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);

        await session.DecideAsync(Ask("i1"));
        var request = Stored(workspace).RevisionRequests.Single();
        await Assert.That((request.TargetId, request.Comment, request.Metadata)).IsEqualTo(("i1", "Softer wording", new DecisionMetadata("ann", Now)));
        await Assert.That(session.State.View.Steps.Single().Title).Contains("Asked for a revision");

        await session.DecideAsync(new ReviewAction(ReviewActionKind.WithdrawRevision, "i1"));
        await Assert.That(Stored(workspace).RevisionRequests).IsEmpty();

        await session.DecideAsync(Ask("c1", " "));
        await Assert.That(session.State.Error).Contains("Say what");
    }

    [Test]
    public async Task A_revision_arrives_marked_as_new_and_the_decisions_stay()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c3"));
        await session.DecideAsync(Ask("i1"));
        Revise(workspace, "i1", new AgentEdit("i1", "one", "uno"), new AgentEdit("i1", "three", "tre"));

        await session.RefreshAsync();

        var proposal = session.State.View.Proposal!;
        await Assert.That(proposal.GetChange("c3").Decision).IsEqualTo(new DecisionMetadata("ann", Now));
        await Assert.That(proposal.RevisionRequests).IsEmpty();
        var fresh = proposal.Changes.Where(change => change.IntentId == "i1").Select(change => change.Id).ToList();
        await Assert.That(session.State.New).IsEquivalentTo(fresh);
        await Assert.That(session.State.Notice).Contains("2 changes in it are new");

        // Marked until the person looks at a change or decides on it.
        await session.SeeAsync([fresh[0]]);
        await Assert.That(session.State.New).IsEquivalentTo([fresh[1]]);
        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, fresh[1]));
        await Assert.That(session.State.New).IsEmpty();
    }

    [Test]
    [Arguments(ReviewActionKind.AcceptIntent, "i1")]
    [Arguments(ReviewActionKind.RejectIntent, "i1")]
    [Arguments(ReviewActionKind.Accept, "c1")]
    [Arguments(ReviewActionKind.WithdrawRevision, "i1")]
    public async Task A_decision_on_what_was_revised_at_the_same_moment_is_refused_with_the_reason(ReviewActionKind kind, string id)
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        await session.DecideAsync(Ask("i1"));
        Revise(workspace, "i1", new AgentEdit("i1", "one", "uno"));
        var revised = workspace.Read("a.md.proposal.json");

        await session.DecideAsync(new ReviewAction(kind, id));

        await Assert.That(session.State.Error).Contains("same moment");
        await Assert.That(session.State.New).HasSingleItem();
        await Assert.That(workspace.Read("a.md.proposal.json")).IsEqualTo(revised);
        await Assert.That(session.State.View.Proposal).IsEqualTo(Stored(workspace));
    }

    private static void ReviseReason(Workspace workspace, string target, RevisedReason reason, params AgentEdit[] edits)
    {
        var store = new ProposalStore(workspace.PathOf("a.md"));
        store.Update(json => ProposalJson.Serialize(store.Parse(json!).Revise(target, edits, reason)));
    }

    [Test]
    public async Task A_new_reason_is_marked_until_the_person_looks_at_it()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        await session.DecideAsync(Ask("i1"));
        ReviseReason(workspace, "i1", new RevisedReason("Another reason"), new AgentEdit("i1", "one", "uno"), new AgentEdit("i1", "three", "tre"));

        await session.RefreshAsync();
        await Assert.That(session.State.NewReasons).IsEquivalentTo(["i1"]);
        await Assert.That(session.State.View.Proposal!.GetIntent("i1").EarlierReasons).HasSingleItem();

        await session.SeeAsync([session.State.New.First()]);
        await Assert.That(session.State.NewReasons).IsEmpty();
        await Assert.That(session.State.New).HasSingleItem();
    }

    [Test]
    public async Task A_decision_on_a_change_that_stayed_is_refused_when_its_reason_is_new()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        var (asked, stays) = (session.State.View.Proposal!.Changes.First(change => change.IntentId == "i1"), session.State.View.Proposal!.Changes.Last(change => change.IntentId == "i1"));
        await session.DecideAsync(Ask(asked.Id));
        ReviseReason(workspace, asked.Id, new RevisedReason("Another reason"), new AgentEdit("i1", "one", "uno"));

        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, stays.Id));

        await Assert.That(session.State.Error).Contains("same moment");
        await Assert.That(session.State.NewReasons).IsEquivalentTo(["i1"]);
        await Assert.That(Stored(workspace).GetChange(stays.Id).State).IsEqualTo(ChangeState.Pending);
    }

    [Test]
    public async Task A_decision_on_something_else_at_the_same_moment_is_taken_on_the_new_version()
    {
        using var workspace = new Workspace();
        using var session = OpenExample(workspace);
        await session.DecideAsync(Ask("i1"));
        Revise(workspace, "i1", new AgentEdit("i1", "one", "uno"));

        await session.DecideAsync(new ReviewAction(ReviewActionKind.Accept, "c3"));

        await Assert.That(session.State.Error).IsNull();
        await Assert.That(session.State.Notice).Contains("is new");
        await Assert.That(session.State.New).HasSingleItem();
        await Assert.That(Stored(workspace).GetChange("c3").State).IsEqualTo(ChangeState.Accepted);
        await Assert.That(Stored(workspace).Preview()).Contains("uno");
    }
}
