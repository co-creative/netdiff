using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tool;

/// <summary>The views of the text on the page.</summary>
internal enum TextView
{
    InPlace,
    SideBySide,
    Result,
}

/// <summary>What the page shows: immutable, so every open page can read it while the session makes the next one.</summary>
internal sealed record ReviewState
{
    public required ReviewView View { get; init; }

    public required DocumentStatus Status { get; init; }

    /// <summary>What rebasing on the document would do to each change; null while the document matches.</summary>
    public RebaseResult? Rebase { get; init; }

    /// <summary>Why the document cannot be read.</summary>
    public string? DocumentProblem { get; init; }

    /// <summary>Why the last action did nothing.</summary>
    public string? Error { get; init; }

    /// <summary>What the last action did.</summary>
    public string? Notice { get; init; }

    /// <summary>The pending changes that arrived while the page was open and that the person has not looked at.</summary>
    public ImmutableHashSet<string> New { get; init; } = [];

    /// <summary>The intents with something to decide that got another reason while the page was open, not looked at yet.</summary>
    public ImmutableHashSet<string> NewReasons { get; init; } = [];
}

/// <summary>
/// A review while its page is open (add-review-app, design D3, D6, D8, D11): the proposal at the start and the steps since
/// then in memory, and the resulting proposal stored after every step. When another program stores the proposal, that one
/// becomes the start. Thread-safe: one action at a time.
/// </summary>
internal sealed class ReviewSession : IDisposable
{
    private readonly ProposalStore _store;
    private readonly string? _encoding;
    private readonly string _actor;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _turn = new(1);
    private Proposal _start;
    private ImmutableArray<ReviewAction> _actions = [];
    private string _stored;
    private ImmutableHashSet<string> _new = [];
    private ImmutableHashSet<string> _newReasons = [];
    private string _text = string.Empty;

    public ReviewSession(ProposalStore store, string? encoding, string actor, TextView view, TimeProvider? time = null)
    {
        _store = store;
        _encoding = encoding;
        _actor = actor;
        _time = time ?? TimeProvider.System;
        TextView = view;
        _start = store.Read();
        _stored = ProposalJson.Serialize(_start);
        State = Look(ReviewView.From(_start, [], applied: true), null);
    }

    public string Document => _store.Document;

    public string ProposalPath => _store.Path;

    public ReviewState State { get; private set; }

    /// <summary>The view the person chose; a page that opens again starts with it.</summary>
    public TextView TextView { get; set; }

    /// <summary>Whether the document is Markdown, so that the page can show it rendered.</summary>
    public bool IsMarkdown { get; init; }

    /// <summary>Whether the person reads a Markdown document rendered or its source.</summary>
    public bool Rendered { get; set; } = true;

    /// <summary>The state changed, by this page, another one or another program.</summary>
    public event Action? Changed;

    /// <summary>Takes a decision and stores it, with the person and the time.</summary>
    public Task DecideAsync(ReviewAction action)
        => StepAsync(() => _actions.Add(action with { Decision = new DecisionMetadata(_actor, _time.GetUtcNow()) }));

    public Task UndoAsync() => StepAsync(() => _actions.IsEmpty ? _actions : _actions[..^1], history: true);

    public Task StartOverAsync() => StepAsync(() => [], history: true);

    /// <summary>Moves the proposal to the text the document has now.</summary>
    public Task RebaseAsync() => StepAsync(() =>
    {
        _text = TextDocument.Read(_store.Document, _encoding).Text;
        return _actions.Add(ReviewAction.Rebase(_text));
    });

    /// <summary>Writes the document with the accepted changes.</summary>
    public Task ApplyAsync(bool partial) => TakeTurnAsync(() =>
    {
        // Only what the person saw is applied.
        if (Adopt(_store.ReadJson()) is { } adopted)
        {
            return adopted;
        }

        var message = ApplyOperation.Run(_store, _encoding, partial, output: null);
        return Look(State.View, null) with { Notice = message };
    });

    /// <summary>Looks at the files again; the state changes only when they did.</summary>
    public Task RefreshAsync() => TakeTurnAsync(() =>
    {
        if (_store.ReadJson() is { } json && Adopt(json) is { } adopted)
        {
            return adopted;
        }

        var (text, problem) = ReadDocument();
        return (text ?? _text) == _text && problem == State.DocumentProblem ? State : Look(State.View, State);
    });

    /// <summary>The person looked at these changes: they, and the reasons beside them, are no longer new.</summary>
    public Task SeeAsync(ImmutableHashSet<string> ids) => !State.New.Overlaps(ids) && !State.NewReasons.Overlaps(IntentsOf(ids)) ? Task.CompletedTask : TakeTurnAsync(() =>
    {
        _new = _new.Except(ids);
        _newReasons = _newReasons.Except(IntentsOf(ids));
        return State with { New = _new, NewReasons = _newReasons };
    });

    private IEnumerable<string> IntentsOf(ImmutableHashSet<string> changes)
        => State.View.Proposal!.Changes.Where(change => changes.Contains(change.Id)).Select(change => change.IntentId).OfType<string>();

    public void Dispose() => _turn.Dispose();

    private Task StepAsync(Func<ImmutableArray<ReviewAction>> next, bool history = false) => TakeTurnAsync(() =>
    {
        ReviewState? state = null;
        string? notice = null;
        _store.Update(json =>
        {
            // Another program stored decisions since: they stay, and this step is taken on them. There is nothing of this
            // session left to undo then.
            var seen = State.View.Proposal!;
            var adopted = Adopt(json);
            if (adopted is not null && history)
            {
                state = adopted;
                return null;
            }

            var actions = next();
            if (adopted is not null && IsRevised(seen, _start, actions[^1]))
            {
                // Nobody accepts, rejects or comments on a text they have not read.
                state = adopted with { Error = "This changed at the same moment, so nothing was decided: read the new version, then decide." };
                return null;
            }

            notice = adopted?.Notice;
            var view = ReviewView.From(_start, actions, applied: true);
            if (actions.Length > _actions.Length && view.Steps[^1].Problem is { } problem)
            {
                state = Look(ReviewView.From(_start, _actions, applied: true), null) with { Error = $"{view.Steps[^1].Title}: {problem}", Notice = notice };
                return null;
            }

            _pending = (actions, view);
            return ProposalJson.Serialize(view.Proposal!);
        });

        // Only now is the decision in the file.
        if (_pending is var (taken, shown))
        {
            _pending = null;
            _actions = taken;
            _stored = ProposalJson.Serialize(shown.Proposal!);
            state = Look(shown, null) with { Notice = notice };
        }

        return state!;
    });

    private (ImmutableArray<ReviewAction> Actions, ReviewView View)? _pending;

    // The state of a proposal another program stored, or null when it is the one this session stored.
    private ReviewState? Adopt(string? json)
    {
        if (json is null)
        {
            throw new ToolException($"{_store.Path} is gone: the decisions cannot be saved. Start 'netdiff review' again.");
        }

        if (json == _stored)
        {
            return null;
        }

        var proposal = _store.Parse(json);
        var canonical = ProposalJson.Serialize(proposal);
        if (canonical == _stored)
        {
            return null; // the same proposal, written with other white space
        }

        var arrived = Unread(State.View.Proposal!, proposal);
        _new = _new.Union(arrived);
        _newReasons = _newReasons.Union(ChangedReasons(State.View.Proposal!, proposal));
        (_start, _actions, _stored) = (proposal, [], canonical);
        return Look(ReviewView.From(_start, [], applied: true), null) with
        {
            Notice = "Another program changed the proposal; this is the newest version."
                + (arrived.Count == 0 ? "" : $" {ReviewWords.Plural(arrived.Count, "change")} in it {(arrived.Count == 1 ? "is" : "are")} new, and marked."),
        };
    }

    // The pending changes of the next version that say something the person has not read.
    private static HashSet<string> Unread(Proposal seen, Proposal next)
    {
        var before = seen.Changes.ToDictionary(change => change.Id, StringComparer.Ordinal);
        return [.. next.Changes
            .Where(change => change.State == ChangeState.Pending
                && !(before.TryGetValue(change.Id, out var old) && old.IntentId == change.IntentId && seen.Base[old.Start..old.End] == next.Base[change.Start..change.End] && old.NewText == change.NewText))
            .Select(change => change.Id)];
    }

    // The intents the person knows by another reason than the next version gives.
    private static HashSet<string> ChangedReasons(Proposal seen, Proposal next)
    {
        var before = seen.Intents.ToDictionary(intent => intent.Id, StringComparer.Ordinal);
        return [.. next.Intents
            .Where(intent => before.TryGetValue(intent.Id, out var old) && (old.Description, old.Rationale) != (intent.Description, intent.Rationale))
            .Select(intent => intent.Id)];
    }

    // Whether the step is about something that is not what the person had in front of them.
    private static bool IsRevised(Proposal seen, Proposal next, ReviewAction action)
    {
        if (action.Kind == ReviewActionKind.Rebase)
        {
            return false;
        }

        var unread = Unread(seen, next);
        var (before, now) = (Targets(seen), Targets(next));
        var reasons = ChangedReasons(seen, next);
        return now.Any(unread.Contains) || before.Except(now).Any() || next.Changes.Any(change => now.Contains(change.Id) && change.IntentId is { } intent && reasons.Contains(intent));

        List<string> Targets(Proposal proposal) => [.. proposal.Changes
            .Where(change => action.Kind is ReviewActionKind.AcceptUnexplained or ReviewActionKind.RejectUnexplained or ReviewActionKind.ReopenUnexplained
                ? change.IntentId is null
                : proposal.Intents.Any(intent => intent.Id == action.Id) && IsAboutIntent(action.Kind) ? change.IntentId == action.Id : change.Id == action.Id)
            .Select(change => change.Id)];

        static bool IsAboutIntent(ReviewActionKind kind) => kind is ReviewActionKind.AcceptIntent or ReviewActionKind.RejectIntent or ReviewActionKind.ReopenIntent
            or ReviewActionKind.Split or ReviewActionKind.RequestRevision or ReviewActionKind.WithdrawRevision;
    }

    // The state of a view and of the document as it is now.
    private ReviewState Look(ReviewView view, ReviewState? previous)
    {
        var (text, problem) = ReadDocument();
        _new = _new.Intersect(view.Proposal!.Changes.Where(change => change.State == ChangeState.Pending).Select(change => change.Id));
        _newReasons = _newReasons.Intersect(view.Proposal!.Changes.Where(change => change.State == ChangeState.Pending).Select(change => change.IntentId).OfType<string>());
        if (text is null)
        {
            return new ReviewState { View = view, New = _new, NewReasons = _newReasons, Status = DocumentStatus.Changed, DocumentProblem = problem, Error = previous?.Error, Notice = previous?.Notice };
        }

        _text = text;
        var status = DocumentStatuses.Of(view.Proposal!, text);
        return new ReviewState
        {
            View = view,
            New = _new,
            NewReasons = _newReasons,
            Status = status,
            Rebase = status == DocumentStatus.Matches ? null : view.Proposal!.Rebase(text),
            Error = previous?.Error,
            Notice = previous?.Notice,
        };
    }

    private (string? Text, string? Problem) ReadDocument()
    {
        try
        {
            return (TextDocument.Read(_store.Document, _encoding).Text, null);
        }
        catch (ToolException e)
        {
            return (null, e.Message);
        }
    }

    private async Task TakeTurnAsync(Func<ReviewState> action)
    {
        await _turn.WaitAsync();
        bool changed;
        try
        {
            var next = await Task.Run(() =>
            {
                try
                {
                    return action();
                }
                catch (ToolException e)
                {
                    return Look(ReviewView.From(_start, _actions, applied: true), null) with { Error = e.Message };
                }
                finally
                {
                    _pending = null;
                }
            });
            changed = next != State;
            State = next;
        }
        finally
        {
            _turn.Release();
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }
}
