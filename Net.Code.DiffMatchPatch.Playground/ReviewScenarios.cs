using System.Collections.Immutable;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>The steps after the first round (design D1), as the Review tab offers them.</summary>
public enum NextStep
{
    None,
    Correct,
    Rebase,
    SecondAgent,
}

/// <summary>
/// A scenario of the Review tab (design D5): a base and an agent's answer that show one possibility, what to try, the
/// brief it starts with, and the text each next step starts with.
/// </summary>
/// <param name="Name">Stable name for share links.</param>
/// <param name="Title">What the scenario shows, for its button.</param>
/// <param name="About">What happened, and what to try.</param>
/// <param name="Edits">The agent's answer (JSON).</param>
public sealed record ReviewScenario(string Name, string Title, string About, string Edits)
{
    public string Base { get; init; } = ReviewScenarios.Agreement;

    /// <summary>The next step the scenario is about: its panel starts open.</summary>
    public NextStep Suggested { get; init; }

    public string? Correction { get; init; }

    public string? NewBase { get; init; }

    public string? SecondAgent { get; init; }

    public ImmutableArray<TextRange> Protect { get; init; } = [];

    public ImmutableArray<PreserveInput> Preserve { get; init; } = [];
}

/// <summary>The scenarios, in the order of their buttons; the first is what the tab opens with.</summary>
internal static class ReviewScenarios
{
    public const string Agreement = """
        SERVICES AGREEMENT

        1. Parties. This Agreement is between Northwind Ltd (the "Supplier") and Contoso NV (the "Buyer").

        2. Services. The Supplier shall deliver the services in Schedule 1. The Buyer shall give the Supplier access to its systems.

        3. Payment. The Buyer shall pay each invoice within 30 days. Late payments bear interest at 8% per year.

        4. Termination. Either party may terminate this Agreement with 30 days' notice.

        5. Liability. The Supplier's liability is limited to EUR 50,000 per year.

        """;

    private const string LiabilityClause = "5. Liability. The Supplier's liability is limited to EUR 50,000 per year.";

    public static ImmutableArray<ReviewScenario> All { get; } =
    [
        new("decide", "Decide on changes",
            "You asked an agent to make this agreement friendlier to the customer. Its changes come grouped by reason. Accept or reject a whole reason or one change, write your own wording, or pick one of two alternatives.",
            """
            {
              "intents": [
                { "id": "rename", "description": "Call the Buyer the Customer", "rationale": "Schedule 1 already says Customer.", "cohesion": "atomic" },
                { "id": "terms", "description": "Give the Customer better payment terms", "cohesion": "divisible", "requires": ["rename"] },
                { "id": "cap", "description": "Raise the liability cap", "rationale": "Two options: choose one, or neither.", "cohesion": "divisible" }
              ],
              "edits": [
                { "intentId": "rename", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
                { "intentId": "terms", "before": "each invoice within ", "find": "30 days", "replace": "60 days" },
                { "intentId": "terms", "find": "8% per year", "replace": "5% per year" },
                { "intentId": "cap", "find": "EUR 50,000", "replace": "EUR 100,000", "choiceKey": "cap" },
                { "intentId": "cap", "find": "EUR 50,000", "replace": "EUR 250,000", "choiceKey": "cap" }
              ]
            }

            """),
        new("correct", "Correct the agent",
            "Agents misquote. One edit here matches two places, and one quotes a sentence that is not in the text. They are not placed by guesswork: the agent gets feedback it can act on. Send its correction under Next round.",
            """
            {
              "intents": [
                { "id": "pay", "description": "Give the Buyer more time to pay" },
                { "id": "interest", "description": "Lower the interest on late payments" },
                { "id": "cap", "description": "Raise the liability cap" }
              ],
              "edits": [
                { "id": "e1", "intentId": "pay", "find": "30 days", "replace": "60 days" },
                { "id": "e2", "intentId": "interest", "find": "Late invoices carry 8% interest", "replace": "Late invoices carry 5% interest" },
                { "id": "e3", "intentId": "cap", "find": "EUR 50,000", "replace": "EUR 100,000" }
              ]
            }

            """)
        {
            Suggested = NextStep.Correct,
            Correction = """
                {
                  "edits": [
                    { "id": "e1", "intentId": "pay", "before": "each invoice within ", "find": "30 days", "replace": "60 days" },
                    { "id": "e2", "intentId": "interest", "find": "interest at 8% per year", "replace": "interest at 5% per year" }
                  ]
                }

                """,
        },
        new("text-changed", "The text changes",
            "While you review, a colleague edits the agreement. Accept a change first, then apply the colleague's version under Next round: your decisions stay, and every change is moved, recognised as already made, or marked as out of date.",
            """
            {
              "intents": [
                { "id": "rename", "description": "Call the Buyer the Customer" },
                { "id": "pay", "description": "Give the Buyer more time to pay" },
                { "id": "interest", "description": "Lower the interest on late payments" }
              ],
              "edits": [
                { "intentId": "rename", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
                { "intentId": "pay", "before": "each invoice within ", "find": "30 days", "replace": "45 days" },
                { "intentId": "interest", "find": "at 8% per year", "replace": "at 5% per year" }
              ]
            }

            """)
        {
            Suggested = NextStep.Rebase,
            NewBase = Agreement
                .Replace("SERVICES AGREEMENT\n", "SERVICES AGREEMENT\nSecond draft, after the call with Legal.\n", StringComparison.Ordinal)
                .Replace("each invoice within 30 days", "each invoice within 45 days", StringComparison.Ordinal)
                .Replace("Late payments bear interest at 8% per year.", "The statutory interest applies to late payments.", StringComparison.Ordinal),
        },
        new("two-agents", "Two agents",
            "Two agents got the same task. Add the second one's answer under Next round: what both propose is kept once, and where they disagree you choose.",
            """
            {
              "intents": [
                { "id": "rename", "description": "Call the Buyer the Customer", "producer": "Agent A" },
                { "id": "pay", "description": "Give the Buyer more time to pay", "producer": "Agent A" }
              ],
              "edits": [
                { "intentId": "rename", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
                { "intentId": "pay", "before": "each invoice within ", "find": "30 days", "replace": "45 days" }
              ]
            }

            """)
        {
            Suggested = NextStep.SecondAgent,
            SecondAgent = """
                {
                  "intents": [
                    { "id": "rename", "description": "Use the term Customer", "producer": "Agent B" },
                    { "id": "pay", "description": "Double the payment term", "producer": "Agent B" },
                    { "id": "notice", "description": "Give both parties a longer notice period", "producer": "Agent B" }
                  ],
                  "edits": [
                    { "intentId": "rename", "find": "Buyer", "replace": "Customer", "occurrence": "all" },
                    { "intentId": "pay", "before": "each invoice within ", "find": "30 days", "replace": "60 days" },
                    { "intentId": "notice", "find": "30 days' notice", "replace": "90 days' notice" }
                  ]
                }

                """,
        },
        new("brief", "Set limits",
            "You asked for a longer payment term and said: leave the liability clause and the company names alone. The agent did more than that. Its changes are checked against your brief, and what breaks a rule comes first. The rules are under Input.",
            """
            {
              "intents": [
                { "id": "pay", "description": "Give the Buyer more time to pay" },
                { "id": "tidy", "description": "Tidy up", "cohesion": "divisible" }
              ],
              "edits": [
                { "intentId": "pay", "before": "each invoice within ", "find": "30 days", "replace": "45 days" },
                { "intentId": "tidy", "find": "Northwind Ltd", "replace": "Northwind Limited" },
                { "intentId": "tidy", "find": "is limited to EUR 50,000 per year", "replace": "is limited to EUR 5,000 per year" }
              ]
            }

            """)
        {
            Protect = [new TextRange(Agreement.IndexOf(LiabilityClause, StringComparison.Ordinal), LiabilityClause.Length)],
            Preserve = [new PreserveInput("company names", "Northwind Ltd|Contoso NV")],
        },
    ];

    /// <summary>The scenario these inputs are, unedited, if any.</summary>
    public static ReviewScenario? Matching(ReviewInput input)
        => All.FirstOrDefault(scenario => scenario.Base == input.Base && scenario.Edits == input.Edits);
}
