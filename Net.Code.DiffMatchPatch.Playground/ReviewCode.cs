using System.Globalization;
using System.Text;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>
/// The review as a C# program (review-tab-walkthrough, design D4): the same calls the tab makes, in order; it prints the
/// text the tab shows as the result.
/// </summary>
internal static class ReviewCode
{
    public static string Create(ReviewInput input, ReviewView view)
    {
        var code = new StringBuilder();
        code.Append("using Net.Code.DiffMatchPatch.Review;\n\n");
        code.Append("var text = ").Append(Literal(input.Base)).Append(";\n\n");
        code.Append("var answer = AgentEditJson.Parse(").Append(Literal(input.Edits)).Append(");\n\n");

        var defaults = new AnchorOptions();
        var options = new List<string>();
        if (input.WhitespaceNormalization != defaults.AllowWhitespaceNormalization)
        {
            options.Add("AllowWhitespaceNormalization = " + (input.WhitespaceNormalization ? "true" : "false"));
        }

        if (input.Fuzzy != defaults.AllowFuzzy)
        {
            options.Add("AllowFuzzy = " + (input.Fuzzy ? "true" : "false"));
        }

        if (input.FuzzyThreshold != defaults.MatchThreshold)
        {
            options.Add("MatchThreshold = " + input.FuzzyThreshold.ToString("R", CultureInfo.InvariantCulture));
        }

        code.Append("// Find the place of each edit in the text.\n");
        code.Append("var proposal = Proposal.FromEdits(text, answer.Intents, answer.Edits");
        code.Append(options.Count == 0 ? ");\n" : $", new AnchorOptions {{ {string.Join(", ", options)} }});\n");
        Brief(code, view.Proposal!.Brief, input);

        var prefix = 2;
        foreach (var step in view.Steps.Where(step => step.Problem is null))
        {
            var id = Quoted(step.Action.Id);
            var text = step.Action.Text;
            switch (step.Action.Kind)
            {
                case ReviewActionKind.Modify:
                    code.Append(CultureInfo.InvariantCulture, $"proposal = proposal.Modify({id}, {Literal(text)});\n");
                    break;
                case ReviewActionKind.Correct:
                    code.Append("\n// The agent's answer to proposal.AnchorReport.ToFeedback().\n");
                    code.Append(CultureInfo.InvariantCulture, $"proposal = proposal.Reanchor(AgentEditJson.Parse({Literal(text)}).Edits);\n");
                    break;
                case ReviewActionKind.Rebase:
                    code.Append("\n// The text changed in the meantime: decisions stay, changes move.\n");
                    code.Append(CultureInfo.InvariantCulture, $"proposal = proposal.Rebase({Literal(text)}).Proposal;\n");
                    break;
                case ReviewActionKind.SecondAgent:
                    SecondAgent(code, text, prefix++);
                    break;
                default:
                    code.Append(CultureInfo.InvariantCulture, $"proposal = proposal.{step.Action.Kind}({id});\n");
                    break;
            }
        }

        code.Append("\nConsole.WriteLine(proposal.Apply());\n");
        return code.ToString();
    }

    private static void SecondAgent(StringBuilder code, string document, int n)
        => code.Append($$"""

            // Another agent's answer on the same text. Both proposals number their changes c1, c2, ..., so this one gets a prefix.
            var answer{{n}} = AgentEditJson.Parse({{Literal(document)}});
            var placed{{n}} = Proposal.FromEdits(proposal.Base, answer{{n}}.Intents, answer{{n}}.Edits);
            var other{{n}} = Proposal.FromChanges(
                proposal.Base,
                placed{{n}}.Intents.Select(intent => intent with { Id = "a{{n}}-" + intent.Id, Requires = [.. intent.Requires.Select(id => "a{{n}}-" + id)] }),
                placed{{n}}.Changes.Select(change => change with { Id = "a{{n}}-" + change.Id, IntentId = "a{{n}}-" + change.IntentId }));
            proposal = proposal.Merge(other{{n}}).Proposal;

            """.ReplaceLineEndings("\n"));

    // The patterns the proposal took: one that is not a regular expression is not in its brief.
    private static void Brief(StringBuilder code, Brief brief, ReviewInput input)
    {
        if (brief.IsEmpty)
        {
            return;
        }

        code.Append("\n// What the changes may touch; proposal.Review() lists the violations.\n");
        code.Append("proposal = proposal.WithBrief(new Brief\n{\n");
        Ranges("Protect", input.Protect);
        Ranges("Scope", input.Scope);
        if (!brief.Preserve.IsEmpty)
        {
            code.Append("    Preserve = [").AppendJoin(", ", brief.Preserve.Select(p => $"new PreservePattern({Quoted(p.Name)}, {Quoted(p.Pattern)})")).Append("],\n");
        }

        code.Append("});\n");

        void Ranges(string name, IReadOnlyCollection<TextRange> ranges)
        {
            if (ranges.Count > 0)
            {
                code.Append(CultureInfo.InvariantCulture, $"    {name} = [").AppendJoin(", ", ranges.Select(r => string.Create(CultureInfo.InvariantCulture, $"new TextRange({r.Start}, {r.Length})"))).Append("],\n");
            }
        }
    }

    /// <summary>A raw string for a text of several lines, unless it holds characters a raw string would change or hide.</summary>
    internal static string Literal(string text)
    {
        if (!text.Contains('\n', StringComparison.Ordinal) || text.Any(c => (char.IsControl(c) && c is not ('\n' or '\t')) || c is '\u2028' or '\u2029' or '\uFEFF'))
        {
            return Quoted(text);
        }

        var quotes = 3;
        var run = 0;
        foreach (var c in text)
        {
            run = c == '"' ? run + 1 : 0;
            quotes = Math.Max(quotes, run + 1);
        }

        var fence = new string('"', quotes);
        return $"{fence}\n{text}\n{fence}";
    }

    private static string Quoted(string text)
    {
        var quoted = new StringBuilder("\"");
        foreach (var c in text)
        {
            _ = c switch
            {
                '"' => quoted.Append("\\\""),
                '\\' => quoted.Append("\\\\"),
                '\n' => quoted.Append("\\n"),
                '\r' => quoted.Append("\\r"),
                '\t' => quoted.Append("\\t"),
                _ when char.IsControl(c) || char.IsSurrogate(c) || c is '\u2028' or '\u2029' or '\uFEFF' => quoted.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}"),
                _ => quoted.Append(c),
            };
        }

        return quoted.Append('"').ToString();
    }
}
