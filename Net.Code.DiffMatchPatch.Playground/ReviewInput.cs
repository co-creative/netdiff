using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>A preserve pattern of the brief as the reader typed it: a name and a regular expression.</summary>
public sealed record PreserveInput(string Name, string Pattern);

/// <summary>
/// The Review tab's inputs (design D8): the base text, the agent's edit document as JSON, the anchor options, the brief,
/// and the decisions in the order the reader took them (replayed on the anchored proposal, so a link restores them).
/// </summary>
public sealed record ReviewInput(string Base, string Edits)
{
    public bool WhitespaceNormalization { get; init; } = new AnchorOptions().AllowWhitespaceNormalization;

    public bool Fuzzy { get; init; } = new AnchorOptions().AllowFuzzy;

    public double FuzzyThreshold { get; init; } = new AnchorOptions().MatchThreshold;

    public ImmutableArray<TextRange> Protect { get; init; } = [];

    public ImmutableArray<TextRange> Scope { get; init; } = [];

    public ImmutableArray<PreserveInput> Preserve { get; init; } = [];

    public ImmutableArray<ReviewAction> Actions { get; init; } = [];

    /// <summary>Whether the text shows what accepting gives (pending changes as base) rather than the preview.</summary>
    public bool Applied { get; init; }

    /// <summary>The input a sample opens with: a scenario's comes with its brief.</summary>
    public static ReviewInput From(VisualSample sample)
    {
        var input = new ReviewInput(sample.A, sample.B);
        return ReviewScenarios.Matching(input) is { } scenario ? input with { Protect = scenario.Protect, Preserve = scenario.Preserve } : input;
    }
}

/// <summary>
/// The Review tab's source of a view (design D8): the document parsed with <see cref="AgentEditJson.Parse"/>, anchored with
/// <see cref="Proposal.FromEdits(string, IEnumerable{Intent}, IEnumerable{AgentEdit}, AnchorOptions?, ProposalOptions?)"/>
/// and the brief set; then <see cref="ReviewView.From"/> replays the steps.
/// </summary>
internal static class ReviewInputView
{
    /// <summary>The proposal's id: the origin of the rendered spans.</summary>
    private const string ProposalId = "playground";

    extension(ReviewView)
    {
        public static ReviewView Compute(ReviewInput input)
        {
            if (Limits.TooLarge(out var message, [input.Base, input.Edits, .. input.Actions.Select(action => action.Text)]))
            {
                return new ReviewView { TooLarge = true, Message = message };
            }

            var parsed = AgentEditJson.Parse(input.Edits);
            if (parsed.HasErrors)
            {
                return new ReviewView { ParseErrors = parsed.Errors };
            }

            Proposal proposal;
            try
            {
                var options = new AnchorOptions
                {
                    AllowWhitespaceNormalization = input.WhitespaceNormalization,
                    AllowFuzzy = input.Fuzzy,
                    MatchThreshold = input.FuzzyThreshold,
                };
                proposal = Proposal.FromEdits(input.Base, parsed.Intents, parsed.Edits, options, new ProposalOptions { Id = ProposalId });
            }
            catch (ArgumentException e)
            {
                return new ReviewView { Error = e.Message };
            }

            var (brief, error) = Brief(input);
            try
            {
                proposal = proposal.WithBrief(brief);
            }
            catch (ArgumentException e)
            {
                error = e.Message;
            }

            return ReviewView.From(proposal, input.Actions, input.Applied, error);
        }
    }

    private static (Brief Brief, string? Error) Brief(ReviewInput input)
    {
        var patterns = ImmutableArray.CreateBuilder<PreservePattern>();
        string? error = null;
        foreach (var pattern in input.Preserve)
        {
            try
            {
                patterns.Add(new PreservePattern(pattern.Name, pattern.Pattern));
            }
            catch (ArgumentException e)
            {
                error = $"The preserve pattern '{pattern.Name}' is not used: {e.Message}";
            }
        }

        return (new Brief { Protect = input.Protect, Scope = input.Scope, Preserve = patterns.ToImmutable() }, error);
    }
}
