#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

/// <summary>
/// Anchors the edits of every case of the agent-edit corpus (Corpus/AgentEdits, real answers of agents) and checks the
/// outcome against Corpus/AgentEdits/expected.json, which was derived independently from the spec's ladder before the
/// anchoring was written, for changes narrowed to characters; <see cref="WholeWords"/> compares the default with those. Whatever the method, no change may anchor outside the base lines the intended result changes.
/// </summary>
public class AgentEditCorpusTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Corpus", "AgentEdits");

    public static IEnumerable<string> Cases()
    {
        var data = new List<string>();
        foreach (var file in System.IO.Directory.GetFiles(Directory, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal))
        {
            if (file != "expected.json")
                data.Add(Path.GetFileNameWithoutExtension(file!));
        }
        return data;
    }

    [Test]
    public async Task TheCorpusHasEveryCaseOfTheExpectations()
    {
        using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "expected.json")));
        await Assert.That(Cases()).IsEquivalentTo(expected.RootElement.GetProperty("cases").EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal), CollectionOrdering.Matching);
        await Assert.That(Cases().Count()).IsEqualTo(48);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task DefaultOptions(string caseId) => await Check(caseId, "default", new AnchorOptions { Granularity = DiffGranularity.Character });

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task AllowFuzzy(string caseId) => await Check(caseId, "allowFuzzy", new AnchorOptions { AllowFuzzy = true, Granularity = DiffGranularity.Character });

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task WholeWords(string caseId)
    {
        using var corpusCase = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, caseId + ".json")));
        var baseText = corpusCase.RootElement.GetProperty("base").GetString()!;
        var parsed = AgentEditJson.Parse(corpusCase.RootElement.GetProperty("agentEdits").GetRawText());

        var characters = Proposal.FromEdits(baseText, parsed.Intents, parsed.Edits, new AnchorOptions { Granularity = DiffGranularity.Character });
        var words = Proposal.FromEdits(baseText, parsed.Intents, parsed.Edits);

        // The same places and the same text, with changes that hold those in characters and stay inside the match.
        await Assert.That(words.UnanchoredEdits.Select(u => u.Edit.Id)).IsEquivalentTo(characters.UnanchoredEdits.Select(u => u.Edit.Id), CollectionOrdering.Matching);
        await Assert.That(words.Preview()).IsEqualTo(characters.Preview());
        await Assert.That(words.Changes.Length).IsEqualTo(characters.Changes.Length);
        foreach (var (word, character) in words.Changes.Zip(characters.Changes))
        {
            await Assert.That(word.Origin).IsEqualTo(character.Origin);
            await Assert.That(word.Start <= character.Start && word.End >= character.End).IsTrue();
            await Assert.That(word.Start >= word.Origin!.MatchStart && word.End <= word.Origin.MatchStart + word.Origin.MatchLength).IsTrue();
        }
    }

    private static async Task Check(string caseId, string mode, AnchorOptions options)
    {
        using var corpusCase = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, caseId + ".json")));
        using var expectedDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "expected.json")));
        var root = corpusCase.RootElement;
        var expected = expectedDocument.RootElement.GetProperty("cases").GetProperty(caseId);
        var baseText = root.GetProperty("base").GetString()!;
        var document = root.GetProperty("agentEdits");

        var parsed = AgentEditJson.Parse(document.GetRawText());
        await Assert.That(parsed.Errors).IsEmpty();

        var p = Proposal.FromEdits(baseText, parsed.Intents, parsed.Edits, options, new ProposalOptions { Id = caseId });

        // The outcome of each edit, in input order.
        var outcomes = expected.GetProperty(mode).EnumerateArray().ToList();
        await Assert.That(document.GetProperty("edits").GetArrayLength()).IsEqualTo(outcomes.Count);
        for (var i = 0; i < outcomes.Count; i++)
        {
            var editId = "e" + (i + 1);
            var outcome = outcomes[i];
            if (outcome.TryGetProperty("reason", out var reason))
            {
                var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem(u => u.Edit.Id == editId);
                await Assert.That(unanchored.Reason.ToString()).IsEqualTo(reason.GetString());
                await Assert.That(p.Changes).DoesNotContain(c => c.Origin?.EditId == editId);
                continue;
            }

            await Assert.That(p.UnanchoredEdits).DoesNotContain(u => u.Edit.Id == editId);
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
            await Assert.That(actual).IsEquivalentTo(expectedAnchored, CollectionOrdering.Matching);
        }

        // No change lies outside the lines the intended result changes, whatever its method.
        var regions = expected.GetProperty("intendedRegions").EnumerateArray()
            .Select(r => (Start: r[0].GetInt32(), End: r[1].GetInt32()))
            .ToList();
        foreach (var c in p.Changes)
            await Assert.That(regions).Contains(r => c.Start <= r.End && c.End >= r.Start);
    }
}
