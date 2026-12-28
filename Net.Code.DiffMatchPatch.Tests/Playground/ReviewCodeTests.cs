#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Playground;
using Net.Code.DiffMatchPatch.Review;

#pragma warning disable DMP0001

namespace Net.Code.DiffMatchPatch.Tests.Playground;

/// <summary>The Review tab's C# program prints the text the tab shows as the result (review-tab-walkthrough, design D4).</summary>
// Redirects the console: runs on its own.
[NotInParallel]
public sealed class ReviewCodeTests
{
    public static IEnumerable<string> ScenarioNames() => ReviewScenarios.All.Select(scenario => scenario.Name);

    [Test]
    [MethodDataSource(nameof(ScenarioNames))]
    public async Task The_program_of_a_scenario_with_every_step_gives_the_same_text(string name)
    {
        var scenario = ReviewScenarios.All.Single(s => s.Name == name);
        var input = ReviewInput.From(Samples.FindVisual(VisualTab.Review, name)!);
        var steps = new List<ReviewAction>();
        if (scenario.Correction is not null) steps.Add(ReviewAction.Correct(scenario.Correction));
        if (scenario.SecondAgent is not null) steps.Add(ReviewAction.SecondAgent(scenario.SecondAgent));
        steps.AddRange(ReviewView.Compute(input with { Actions = [.. steps] }).Proposal!.Intents.Select(intent => new ReviewAction(ReviewActionKind.AcceptIntent, intent.Id)));
        if (name == "decide") steps.AddRange([new ReviewAction(ReviewActionKind.Choose, "c5"), new ReviewAction(ReviewActionKind.Modify, "c4", "\"4\"\\")]);
        if (scenario.NewBase is not null) steps.Add(ReviewAction.Rebase(scenario.NewBase));

        await PrintsItsResult(input with { Actions = [.. steps] });
    }

    [Test]
    public async Task The_program_has_the_options_the_brief_and_texts_that_need_escapes()
    {
        await PrintsItsResult(new ReviewInput("a \"\"\"quoted\"\"\" word\r\nand\ta \\ line\u0085", """
            { "intents": [{ "id": "i1", "description": "x" }], "edits": [{ "intentId": "i1", "find": "quotd\"\"\" word", "replace": "plain word" }] }
            """)
        {
            Fuzzy = true,
            FuzzyThreshold = 0.4,
            WhitespaceNormalization = false,
            Protect = [new TextRange(0, 1)],
            Scope = [new TextRange(0, 20)],
            Preserve = [new PreserveInput("digits", @"\d+"), new PreserveInput("bad", "(")],
            Actions = [new ReviewAction(ReviewActionKind.Accept, "c1"), new ReviewAction(ReviewActionKind.Accept, "c9")],
        });
    }

    private static async Task PrintsItsResult(ReviewInput input)
    {
        var view = ReviewView.Compute(input);

        var compiled = SnippetCompiler.Shared.Compile(Samples.Normalize(ReviewCode.Create(input, view)));

        await Assert.That(compiled.Diagnostics).IsEmpty();
        var run = await SnippetRunner.RunAsync(compiled.Image!);
        await Assert.That(run.Exception).IsNull();
        await Assert.That(run.Output.ReplaceLineEndings("\n")).IsEqualTo((view.Proposal!.Apply() + "\n").ReplaceLineEndings("\n"));
        await Assert.That(view.Proposal.Apply()).IsNotEqualTo(input.Base);
    }
}
