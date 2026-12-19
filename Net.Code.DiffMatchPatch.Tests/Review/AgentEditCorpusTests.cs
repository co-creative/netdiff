#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

/// <summary>
/// Anchors the edits of every case of the agent-edit corpus (Corpus/AgentEdits, real answers of agents) and checks the
/// outcome against Corpus/AgentEdits/expected.json, which was derived independently from the spec's ladder before the
/// anchoring was written. Whatever the method, no change may anchor outside the base lines the intended result changes.
/// </summary>
public class AgentEditCorpusTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Corpus", "AgentEdits");

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var file in System.IO.Directory.GetFiles(Directory, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal))
        {
            if (file != "expected.json")
                data.Add(Path.GetFileNameWithoutExtension(file!));
        }
        return data;
    }

    [Fact]
    public void TheCorpusHasEveryCaseOfTheExpectations()
    {
        using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "expected.json")));
        Assert.Equal(
            expected.RootElement.GetProperty("cases").EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal),
            ((IEnumerable<object[]>)Cases()).Select(row => (string)row[0]));
        Assert.Equal(48, Cases().Count);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void DefaultOptions(string caseId) => Check(caseId, "default", new AnchorOptions());

    [Theory]
    [MemberData(nameof(Cases))]
    public void AllowFuzzy(string caseId) => Check(caseId, "allowFuzzy", new AnchorOptions { AllowFuzzy = true });

    private static void Check(string caseId, string mode, AnchorOptions options)
    {
        using var corpusCase = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, caseId + ".json")));
        using var expectedDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "expected.json")));
        var root = corpusCase.RootElement;
        var expected = expectedDocument.RootElement.GetProperty("cases").GetProperty(caseId);
        var baseText = root.GetProperty("base").GetString()!;
        var document = root.GetProperty("agentEdits");

        var p = Proposal.FromEdits(baseText, ReadIntents(document), ReadEdits(document), options, new ProposalOptions { Id = caseId });

        // The outcome of each edit, in input order.
        var outcomes = expected.GetProperty(mode).EnumerateArray().ToList();
        Assert.Equal(outcomes.Count, document.GetProperty("edits").GetArrayLength());
        for (var i = 0; i < outcomes.Count; i++)
        {
            var editId = "e" + (i + 1);
            var outcome = outcomes[i];
            if (outcome.TryGetProperty("reason", out var reason))
            {
                var unanchored = Assert.Single(p.UnanchoredEdits, u => u.Edit.Id == editId);
                Assert.Equal(reason.GetString(), unanchored.Reason.ToString());
                Assert.DoesNotContain(p.Changes, c => c.Origin?.EditId == editId);
                continue;
            }

            Assert.DoesNotContain(p.UnanchoredEdits, u => u.Edit.Id == editId);
            var method = Enum.Parse<AnchorMethod>(outcome.GetProperty("method").GetString()!);
            var places = outcome.GetProperty("places").EnumerateArray().ToList();
            var expectedChanges = outcome.GetProperty("changes").EnumerateArray().ToList();
            var expectedAnchored = places.Zip(expectedChanges)
                .Where(x => x.Second.ValueKind != JsonValueKind.Null)
                .Select(x => (
                    method,
                    x.First.GetProperty("matchStart").GetInt32(),
                    x.First.GetProperty("matchLength").GetInt32(),
                    x.Second.GetProperty("start").GetInt32(),
                    x.Second.GetProperty("length").GetInt32(),
                    x.Second.GetProperty("newText").GetString(),
                    Enum.Parse<Association>(x.Second.GetProperty("association").GetString()!)));
            var actual = p.Changes
                .Where(c => c.Origin!.EditId == editId)
                .OrderBy(c => c.Origin!.MatchStart)
                .Select(c => (c.Origin!.Method, c.Origin.MatchStart, c.Origin.MatchLength, c.Start, c.Length, (string?)c.NewText, c.Association));
            Assert.Equal(expectedAnchored, actual);
        }

        // No change lies outside the lines the intended result changes, whatever its method.
        var regions = expected.GetProperty("intendedRegions").EnumerateArray()
            .Select(r => (Start: r[0].GetInt32(), End: r[1].GetInt32()))
            .ToList();
        Assert.All(p.Changes, c => Assert.Contains(regions, r => c.Start <= r.End && c.End >= r.Start));
    }

    private static IEnumerable<Intent> ReadIntents(JsonElement document)
        => document.GetProperty("intents").EnumerateArray().Select(intent => new Intent(
            intent.GetProperty("id").GetString()!,
            intent.TryGetProperty("description", out var description) ? description.GetString()! : "")
        {
            Rationale = intent.TryGetProperty("rationale", out var rationale) ? rationale.GetString() : null,
            Cohesion = intent.TryGetProperty("cohesion", out var cohesion) && cohesion.GetString() == "divisible" ? Cohesion.Divisible : Cohesion.Atomic,
        }).ToList();

    private static IEnumerable<AgentEdit> ReadEdits(JsonElement document)
        => document.GetProperty("edits").EnumerateArray().Select(edit => new AgentEdit(
            edit.GetProperty("intentId").GetString()!,
            edit.GetProperty("find").GetString()!,
            edit.GetProperty("replace").GetString()!)
        {
            Before = edit.TryGetProperty("before", out var before) ? before.GetString() : null,
            After = edit.TryGetProperty("after", out var after) ? after.GetString() : null,
            Occurrence = !edit.TryGetProperty("occurrence", out var occurrence) ? Occurrence.One
                : occurrence.ValueKind == JsonValueKind.Number ? Occurrence.Nth(occurrence.GetInt32())
                : occurrence.GetString() == "all" ? Occurrence.All
                : Occurrence.One,
        }).ToList();
}
