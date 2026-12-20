using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;
using Net.Code.DiffMatchPatch.Review;

#pragma warning disable DMP0001 // The review types are experimental.

namespace Net.Code.DiffMatchPatch.Benchmark
{
    /// <summary>
    /// The review model on a generated text of about 1 MB: lines <c>"Line 000123 word: the quick brown fox ..."</c>, each
    /// with a number and a pseudo-word that are unique, so that edits anchor at one place.
    /// <list type="bullet">
    /// <item><c>FromEdits</c> with 1,000 exact, 1,000 whitespace-normalised and 100 fuzzy edits.</item>
    /// <item>On a proposal with 10,000 changes: <c>Render</c>, <c>Review()</c>, 1,000 decisions one after the other,
    /// <c>ProposalJson</c> serialize and deserialize.</item>
    /// <item><c>Rebase</c> after 100 small base changes (given as a change set) and after one rewrite of the middle third
    /// (a diff the rebase computes, at Line and at Word granularity; at the default Character granularity the diff of
    /// this rewrite takes longer than the in-process toolchain allows, because the rebase's diff has no time limit), and
    /// <c>Merge</c> of two proposals of 5,000 changes, half of which overlap.</item>
    /// </list>
    /// </summary>
    [MemoryDiagnoser]
    public class ReviewBenchmarks
    {
        private const int Lines = 16_000;

        private string _text = null!;
        private Intent[] _intents = null!;
        private AgentEdit[] _exactEdits = null!;
        private AgentEdit[] _whitespaceEdits = null!;
        private AgentEdit[] _fuzzyEdits = null!;
        // One wrong letter in 19 scores about 0.05; other lines score about 0.4, so a threshold of 0.2 picks one place.
        private static readonly AnchorOptions Fuzzy = new() { AllowFuzzy = true, MatchThreshold = 0.2 };

        private Proposal _large = null!;
        private string[] _decided = null!;
        private string _json = null!;
        private string _smallChanges = null!;
        private ChangeSet _smallChangeSet = null!;
        private string _rewrite = null!;
        private Proposal _first = null!;
        private Proposal _second = null!;

        [GlobalSetup]
        public void Setup()
        {
            _text = Text(Lines);
            _intents = [new Intent("i1", "Benchmark")];

            var rnd = new Random(1);
            var lines = Enumerable.Range(0, Lines).OrderBy(_ => rnd.Next()).ToArray();
            _exactEdits = lines.Take(1000).Select(i => new AgentEdit("i1", $"Line {i:D6} {Word(i)}:", $"Item {i:D6} {Word(i)}:")).ToArray();
            // The text has one space after the colon; the edit has three.
            _whitespaceEdits = lines.Skip(1000).Take(1000).Select(i => new AgentEdit("i1", $"{Word(i)}:   the quick", $"{Word(i)}: a quick")).ToArray();
            // One letter of the word is wrong: only the fuzzy method finds it.
            _fuzzyEdits = lines.Skip(2000).Take(100).Select(i => new AgentEdit("i1", $"Line {i:D6} {Typo(Word(i))}:", $"Item {i:D6} {Word(i)}:")).ToArray();

            // 10,000 changes, one every 100 characters, half of them in pairs of alternatives.
            var changes = new List<ProposedChange>();
            for (var c = 0; c < 10_000; c++)
                changes.Add(new ProposedChange("c" + c, "i1", c * 100 + 10, 5, "X" + c) { ChoiceKey = c % 4 == 1 ? "k" + c : null });
            for (var c = 1; c < 10_000; c += 4)
                changes.Add(new ProposedChange("a" + c, "i1", c * 100 + 10, 5, "Y" + c) { ChoiceKey = "k" + c });
            _large = Proposal.FromChanges(_text, [new Intent("i1", "Benchmark") { Cohesion = Cohesion.Divisible }], changes, new ProposalOptions { Id = "large" })
                .WithBrief(Brief.Empty with
                {
                    Protect = [new TextRange(0, 5), new TextRange(_text.Length / 2, 50)],
                    Preserve = [new PreservePattern("numbers", @"\b\d{6}\b")],
                });
            _decided = Enumerable.Range(0, 1000).Select(i => "c" + i * 10).ToArray();
            _json = ProposalJson.Serialize(_large);

            // 100 small changes spread over the base.
            var edits = Enumerable.Range(0, 100).Select(i => new TextEdit(i * (_text.Length / 100) + 50, 3, "zz")).ToList();
            _smallChangeSet = ChangeSet.Create(_text.Length, edits);
            _smallChanges = _smallChangeSet.Apply(_text);
            // The middle third rewritten.
            var third = _text.Length / 3;
            _rewrite = _text.Substring(0, third) + Text(Lines / 3, seed: 7, prefix: "Row") + _text.Substring(2 * third);

            // Two proposals of 5,000 changes; the second overlaps every other change of the first.
            _first = Proposal.FromChanges(_text, [new Intent("p", "first")],
                Enumerable.Range(0, 5000).Select(c => new ProposedChange("p" + c, "p", c * 200 + 10, 5, "P" + c)), new ProposalOptions { Id = "p" });
            _second = Proposal.FromChanges(_text, [new Intent("q", "second")],
                Enumerable.Range(0, 5000).Select(c => new ProposedChange("q" + c, "q", c * 200 + (c % 2 == 0 ? 12 : 100), 5, "Q" + c)), new ProposalOptions { Id = "q" });

        }

        // Each anchoring benchmark checks once that its edits anchor as intended.
        [GlobalSetup(Target = nameof(FromEditsExact))]
        public void SetupExact()
        {
            Setup();
            Check(FromEditsExact(), 1000, AnchorMethod.Exact);
        }

        [GlobalSetup(Target = nameof(FromEditsWhitespaceNormalized))]
        public void SetupWhitespaceNormalized()
        {
            Setup();
            Check(FromEditsWhitespaceNormalized(), 1000, AnchorMethod.WhitespaceNormalized);
        }

        [GlobalSetup(Target = nameof(FromEditsFuzzy))]
        public void SetupFuzzy()
        {
            Setup();
            Check(FromEditsFuzzy(), 100, AnchorMethod.Fuzzy);
        }

        private static void Check(Proposal proposal, int count, AnchorMethod method)
        {
            if (proposal.Changes.Length != count || proposal.Changes.Any(c => c.Origin!.Method != method))
                throw new InvalidOperationException($"Expected {count} changes anchored {method}, got {proposal.Changes.Length} and {proposal.UnanchoredEdits.Length} unanchored"
                    + (proposal.UnanchoredEdits.Length > 0 ? $", the first {proposal.UnanchoredEdits[0].Reason} with candidates {string.Join(", ", proposal.UnanchoredEdits[0].Candidates.Select(c => $"{c.Start}:{c.Score}"))} for {proposal.UnanchoredEdits[0].Edit.Find}." : "."));
        }

        private static string Text(int lines, int seed = 0, string prefix = "Line")
        {
            var text = new StringBuilder(lines * 70);
            for (var i = 0; i < lines; i++)
                text.Append(prefix).Append(' ').Append(i.ToString("D6")).Append(' ').Append(Word(i + seed * 1_000_000))
                    .Append(": the quick brown fox jumps over the lazy dog.\n");
            return text.ToString();
        }

        // A pseudo-word of six letters, unique for each number below 26^6.
        private static string Word(int n)
        {
            var x = (uint)n * 2654435761u % 308_915_776u;
            var word = new char[6];
            for (var i = 0; i < 6; i++, x /= 26)
                word[i] = (char)('a' + x % 26);
            return new string(word);
        }

        private static string Typo(string word) => word.Substring(0, 3) + (word[3] == 'q' ? 'r' : 'q') + word.Substring(4);

        [Benchmark]
        public Proposal FromEditsExact() => Proposal.FromEdits(_text, _intents, _exactEdits);

        [Benchmark]
        public Proposal FromEditsWhitespaceNormalized() => Proposal.FromEdits(_text, _intents, _whitespaceEdits);

        [Benchmark]
        public Proposal FromEditsFuzzy() => Proposal.FromEdits(_text, _intents, _fuzzyEdits, Fuzzy);

        [Benchmark]
        public AttributedText Render() => _large.Render(PendingPolicy.AsProposed);

        [Benchmark]
        public ReviewReport Review() => _large.Review();

        [Benchmark]
        public Proposal ThousandDecisions()
        {
            var proposal = _large;
            foreach (var id in _decided)
                proposal = proposal.Accept(id);
            return proposal;
        }

        [Benchmark]
        public RebaseResult RebaseSmallChanges() => _large.Rebase(_smallChanges, _smallChangeSet);

        [Benchmark]
        public RebaseResult RebaseRewriteLine() => _large.Rebase(_rewrite, new RebaseOptions { Granularity = DiffGranularity.Line });

        [Benchmark]
        public RebaseResult RebaseRewriteWord() => _large.Rebase(_rewrite, new RebaseOptions { Granularity = DiffGranularity.Word });

        [Benchmark]
        public ProposalMergeResult Merge() => _first.Merge(_second);

        [Benchmark]
        public string Serialize() => ProposalJson.Serialize(_large);

        [Benchmark]
        public Proposal Deserialize() => ProposalJson.Deserialize(_json);
    }
}
