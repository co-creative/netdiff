#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public partial class AnchoringTests
{
    // "Buyer" at 4 and 40, "30" at 27.
    internal const string Base = "The Buyer shall pay within 30 days. The Buyer may terminate.";

    internal static Intent I1 => new("i1", "Use the defined term Purchaser");
    internal static Intent I2 => new("i2", "Extend the payment term");

    internal static Proposal Anchor(params AgentEdit[] edits) => Anchor(Base, null, edits);

    internal static Proposal Anchor(string baseText, AnchorOptions? options, params AgentEdit[] edits)
        => Proposal.FromEdits(baseText, [I1, I2], edits, options, new ProposalOptions { Id = "p" });

    [Test]
    public async Task AUniqueExactEdit()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Id, change.IntentId, change.Start, change.Length, change.NewText)).IsEqualTo(("c1", "i2", 27, 2, "45"));
        await Assert.That(change.State).IsEqualTo(ChangeState.Pending);
        var origin = (await Assert.That(change.Origin).IsTypeOf<AnchorOrigin>())!;
        await Assert.That(origin.EditId).IsEqualTo("e1");
        await Assert.That(origin.Method).IsEqualTo(AnchorMethod.Exact);
        await Assert.That(origin.Score).IsEqualTo(0);
        await Assert.That((origin.MatchStart, origin.MatchLength)).IsEqualTo((27, 7));
        await Assert.That(origin.Occurrence).IsEqualTo(1);
        await Assert.That(p.UnanchoredEdits).IsEmpty();
    }

    [Test]
    public async Task EveryOccurrence()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All });

        await Assert.That(p.Changes.Select(c => c.Start)).IsEquivalentTo([4, 40], CollectionOrdering.Matching);
        foreach (var c in p.Changes)
            await Assert.That(c.IntentId).IsEqualTo("i1");
        await Assert.That(p.Changes.Select(c => c.Origin!.Occurrence)).IsEquivalentTo([1, 2], CollectionOrdering.Matching);
        await Assert.That(p.AcceptIntent("i1").Apply()).IsEqualTo("The Purchaser shall pay within 30 days. The Purchaser may terminate.");
    }

    [Test]
    public async Task TheNthOccurrence()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.Nth(2) });

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Start).IsEqualTo(40);
        await Assert.That(change.Origin!.Occurrence).IsEqualTo(2);
    }

    [Test]
    public async Task ContextSelectsThePlace()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Before = "The ", After = " may" });

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Start).IsEqualTo(40);
        await Assert.That((change.Origin!.MatchStart, change.Origin.MatchLength)).IsEqualTo((36, 13));
    }

    [Test]
    public async Task ChangesAreNarrowedToThePartThatDiffers()
    {
        var p = Anchor(new AgentEdit("i2", "pay within 30 days", "pay within 45 days"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((27, 2, "45"));
        await Assert.That((change.Origin!.MatchStart, change.Origin.MatchLength)).IsEqualTo((16, 18));
    }

    [Test]
    public async Task AnEditThatChangesNothingAnchorsWithoutAChange()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "30 days"));

        await Assert.That(p.Changes).IsEmpty();
        await Assert.That(p.UnanchoredEdits).IsEmpty();
    }

    [Test]
    public async Task Ambiguous()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser"));

        await Assert.That(p.Changes).IsEmpty();
        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(unanchored.Edit.Id).IsEqualTo("e1");
        await Assert.That(unanchored.Candidates.Select(c => (c.Start, c.Length, c.Line, c.Column))).IsEquivalentTo([(4, 5, 1, 5), (40, 5, 1, 41)], CollectionOrdering.Matching);
        foreach (var c in unanchored.Candidates)
            await Assert.That(c.Score).IsEqualTo(0);
    }

    [Test]
    public async Task AmbiguousCandidatesAreCappedAtMaxCandidates()
    {
        var p = Anchor(new string('x', 10), new AnchorOptions { MaxCandidates = 3 }, new AgentEdit("i1", "x", "y"));

        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(unanchored.Candidates.Select(c => c.Start)).IsEquivalentTo([0, 1, 2], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NotFound()
    {
        var p = Anchor(new AgentEdit("i1", "Seller", "Purchaser"));

        await Assert.That(p.Changes).IsEmpty();
        await Assert.That((await Assert.That(p.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.NotFound);
    }

    [Test]
    public async Task NotFoundHasTheClosestFuzzyPlacesAsCandidates()
    {
        var p = Anchor(new AgentEdit("i2", "within 31 days", "within 45 days"));

        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.NotFound);
        var candidate = await Assert.That(unanchored.Candidates).HasSingleItem();
        await Assert.That((candidate.Start, candidate.Length, candidate.Line, candidate.Column)).IsEqualTo((20, 14, 1, 21));
        await Assert.That(Math.Round(candidate.Score!.Value, 6)).IsEqualTo(Math.Round(1.0 / 14, 6));
    }

    [Test]
    public async Task OccurrenceOutOfRange()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.Nth(3) });

        await Assert.That(p.Changes).IsEmpty();
        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.OccurrenceOutOfRange);
        await Assert.That(unanchored.Candidates.Select(c => c.Start)).IsEquivalentTo([4, 40], CollectionOrdering.Matching);
    }

    [Test]
    public async Task OverlappingEdits()
    {
        var p = Anchor(
            new AgentEdit("i1", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "45 days"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Origin!.EditId).IsEqualTo("e1");
        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That((unanchored.Edit.Id, unanchored.Reason, unanchored.OverlapsChangeId)).IsEqualTo(("e2", UnanchoredReason.Overlaps, "c1"));
        await Assert.That(((await Assert.That(unanchored.Candidates).HasSingleItem()).Start, unanchored.Candidates[0].Length)).IsEqualTo((27, 7));
    }

    [Test]
    public async Task OverlappingEditsOfOneIntentAreRefusedToo()
    {
        var p = Anchor(
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "45 days"));

        await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((await Assert.That(p.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.Overlaps);
    }

    [Test]
    public async Task InsertionsAtOneOffsetOverlap()
    {
        var p = Anchor(
            new AgentEdit("i1", "30 days", "30 calendar days"),
            new AgentEdit("i2", "30 days", "30 business days"));

        await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((await Assert.That(p.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.Overlaps);
    }

    [Test]
    public async Task OverlappingEditsWithACommonChoiceKeyAreAlternatives()
    {
        var p = Anchor(
            new AgentEdit("i1", "30 days", "45 days") { ChoiceKey = "term" },
            new AgentEdit("i2", "30 days", "60 days") { ChoiceKey = "term" });

        await Assert.That(p.Changes.Length).IsEqualTo(2);
        await Assert.That(p.UnanchoredEdits).IsEmpty();
        await Assert.That((await Assert.That(p.ChoiceGroups).HasSingleItem()).ChangeIds.AsEnumerable()).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AChoiceKeyLeftWithOneChangeIsDropped()
    {
        var p = Anchor(
            new AgentEdit("i1", "30 days", "45 days") { ChoiceKey = "term" },
            new AgentEdit("i2", "31 days", "60 days") { ChoiceKey = "term" });

        await Assert.That((await Assert.That(p.Changes).HasSingleItem()).ChoiceKey).IsNull();
        await Assert.That(p.ChoiceGroups).IsEmpty();
        await Assert.That((await Assert.That(p.UnanchoredEdits).HasSingleItem()).Edit.ChoiceKey).IsEqualTo("term");
    }

    [Test]
    public async Task UnknownIntent()
    {
        var p = Anchor(new AgentEdit("i9", "30 days", "45 days"));

        await Assert.That(p.Changes).IsEmpty();
        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.UnknownIntent);
        await Assert.That(unanchored.Candidates).IsEmpty();
    }

    [Test]
    public async Task IdsFollowInputOrderForEditsAndBaseOrderForChanges()
    {
        var p = Anchor(
            new AgentEdit("i2", "30 days", "45 days"),
            new AgentEdit("i1", "Buyer shall", "Purchaser shall"),
            new AgentEdit("i1", "Seller", "Purchaser") { Id = "mine" });

        await Assert.That(p.Changes.Select(c => (c.Id, c.Origin!.EditId, c.Start))).IsEquivalentTo([("c1", "e2", 4), ("c2", "e1", 27)], CollectionOrdering.Matching);
        await Assert.That((await Assert.That(p.UnanchoredEdits).HasSingleItem()).Edit.Id).IsEqualTo("mine");
    }

    [Test]
    public async Task ReplaceIsInsertedAsGiven()
    {
        var p = Anchor(new AgentEdit("i2", "30 days.", "45 days;\r\n"));

        await Assert.That(p.AcceptIntent("i2").Apply()).IsEqualTo("The Buyer shall pay within 45 days;\r\n The Buyer may terminate.");
    }

    [Test]
    public async Task LinesAndColumnsCountLineBreaks()
    {
        var p = Anchor("a\r\nb x\nc x\rd x", null, new AgentEdit("i1", "x", "y"));

        await Assert.That(p.UnanchoredEdits[0].Candidates.Select(c => (c.Line, c.Column))).IsEquivalentTo([(2, 3), (3, 3), (4, 3)], CollectionOrdering.Matching);
    }

    [Test]
    public void ArgumentsAreValidated()
    {
        AgentEdit[] edits = [new AgentEdit("i1", "Buyer", "Purchaser")];
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromEdits((string)null!, [I1], edits));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromEdits(Base, null!, edits));
        Assert.ThrowsExactly<ArgumentNullException>(() => Proposal.FromEdits(Base, [I1], null!));
        Assert.ThrowsExactly<ArgumentException>(() => Proposal.FromEdits(Base, [I1], [null!]));
        Assert.ThrowsExactly<ArgumentException>(() => _ = Proposal.FromEdits(Base, [I1], [edits[0] with { Id = "e" }, edits[0] with { Id = "e" }]));
        Assert.ThrowsExactly<ArgumentException>(() => new AgentEdit("i1", "", "x"));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AgentEdit("i1", "x", null!));
        Assert.ThrowsExactly<ArgumentException>(() => new AgentEdit("", "x", "y"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Occurrence.Nth(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AnchorOptions { MatchThreshold = 1.5 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AnchorOptions { MaxCandidates = -1 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AnchorOptions { Granularity = (DiffGranularity)9 });
    }

    [Test]
    public async Task OccurrenceValues()
    {
        await Assert.That(default(Occurrence)).IsEqualTo(Occurrence.One);
        await Assert.That(Occurrence.All.Kind).IsEqualTo(OccurrenceKind.All);
        await Assert.That((Occurrence.Nth(2).Kind, Occurrence.Nth(2).N)).IsEqualTo((OccurrenceKind.Nth, 2));
        await Assert.That(new[] { Occurrence.One, Occurrence.All, Occurrence.Nth(2) }.Select(o => o.ToString())).IsEquivalentTo(["one", "all", "2"], CollectionOrdering.Matching);
    }

    // 4.4: whitespace-normalised anchoring.

    [Test]
    public async Task WhitespaceNormalized()
    {
        var p = Anchor("The Buyer shall pay\nwithin 30 days.", null, new AgentEdit("i2", "pay within 30", "pay within 45"));

        var origin = (await Assert.That(p.Changes).HasSingleItem()).Origin!;
        await Assert.That(origin.Method).IsEqualTo(AnchorMethod.WhitespaceNormalized);
        await Assert.That((origin.MatchStart, origin.MatchLength)).IsEqualTo((16, 13));
        await Assert.That(origin.Score).IsEqualTo(0);
        await Assert.That(p.AcceptIntent("i2").Apply()).IsEqualTo("The Buyer shall pay within 45 days.");
    }

    [Test]
    public async Task WhitespaceNormalizedTabsAsSpaces()
    {
        // The replacement is inserted as given, with the agent's indentation.
        var p = Anchor("class A\n{\n\tvoid M()\n\t{\n\t}\n}", null, new AgentEdit("i1", "void M()\n    {", "void N()\n    {"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Origin!.Method).IsEqualTo(AnchorMethod.WhitespaceNormalized);
        await Assert.That((change.Origin.MatchStart, change.Origin.MatchLength)).IsEqualTo((11, 11));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((16, 5, "N()\n    "));
    }

    [Test]
    public async Task WhitespaceNormalizedWhitespaceAtTheEdgeCoversTheWholeRun()
    {
        // A white space run at the edge of the pattern stands for the whole run of the base, line break included.
        var p = Anchor("class A\n{\n\tvoid M()\n\t{\n\t}\n}", null, new AgentEdit("i1", "    void M()", "    void N()"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Origin!.MatchStart, change.Origin.MatchLength)).IsEqualTo((9, 10));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((9, 8, "    void N"));
    }

    [Test]
    public async Task WhitespaceNormalizedLineEndings()
    {
        var p = Anchor("line one\r\nline two", null, new AgentEdit("i1", "one\nline", "1\nline"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Origin!.Method).IsEqualTo(AnchorMethod.WhitespaceNormalized);
        await Assert.That((change.Origin.MatchStart, change.Origin.MatchLength)).IsEqualTo((5, 9));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((5, 5, "1\n"));
    }

    [Test]
    [Arguments(DiffGranularity.Word, 4, 5, "Customer")]
    [Arguments(DiffGranularity.Character, 4, 3, "Custom")]
    [Arguments(DiffGranularity.Line, 0, 15, "The Customer pays.")]
    public async Task AChangeKeepsWholeTokens(DiffGranularity granularity, int start, int length, string newText)
    {
        var p = Anchor("The Buyer pays.", new AnchorOptions { Granularity = granularity }, new AgentEdit("i1", "The Buyer pays.", "The Customer pays."));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((start, length, newText));
        await Assert.That(p.Preview()).IsEqualTo("The Customer pays.");
    }

    [Test]
    public async Task AReviewerRewritesAWholeWord()
    {
        var p = Anchor("The Buyer pays.", null, new AgentEdit("i1", "Buyer", "Customer"));

        await Assert.That(p.Modify("c1", "Client").Apply()).IsEqualTo("The Client pays.");
    }

    [Test]
    [Arguments("a b a", "a a", 2, 2, "")]
    [Arguments("a a", "a b a", 2, 0, "b ")]
    [Arguments("x", "", 0, 1, "")]
    [Arguments("uy", "uys", 0, 2, "uys")]
    public async Task CommonWordsAtTheEndsAreLeftOut(string find, string replace, int start, int length, string newText)
    {
        var p = Anchor(find, null, new AgentEdit("i1", find, replace));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((start, length, newText));
        await Assert.That(p.Preview()).IsEqualTo(replace);
    }

    [Test]
    public async Task AChangeStaysInsideTheTextToFind()
    {
        var p = Anchor("The Buyers pay.", null, new AgentEdit("i1", "Buyer", "Customer"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Start, change.Length)).IsEqualTo((4, 5));
        await Assert.That(p.Preview()).IsEqualTo("The Customers pay.");
    }

    [Test]
    public async Task WhitespaceNormalizedLeadingAndTrailingWhitespace()
    {
        var p = Anchor(Base, null, new AgentEdit("i2", "\n 30 days.\t", " 45 days. "));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Origin!.Method).IsEqualTo(AnchorMethod.WhitespaceNormalized);
        await Assert.That((change.Origin.MatchStart, change.Origin.MatchLength)).IsEqualTo((26, 10));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((27, 2, "45"));
    }

    [Test]
    public async Task WhitespaceNormalizedContextIsMappedToo()
    {
        var p = Anchor("pay\n\nwithin  30\r\ndays", null, new AgentEdit("i2", "30", "45") { Before = "within ", After = " days" });

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Origin!.MatchStart, change.Origin.MatchLength)).IsEqualTo((5, 16));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((13, 2, "45"));
    }

    [Test]
    public async Task WhitespaceNormalizationCanBeTurnedOff()
    {
        var p = Anchor("The Buyer shall pay\nwithin 30 days.", new AnchorOptions { AllowWhitespaceNormalization = false }, new AgentEdit("i2", "pay within 30", "pay within 45"));

        await Assert.That((await Assert.That(p.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.NotFound);
    }

    [Test]
    public async Task WhitespaceNormalizedAmbiguous()
    {
        var p = Anchor("a\nb, a\tb", null, new AgentEdit("i1", "a b", "c"));

        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(unanchored.Candidates.Select(c => (c.Start, c.Length))).IsEquivalentTo([(0, 3), (5, 3)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnExactPlaceWinsOverWhitespaceNormalizedPlaces()
    {
        var p = Anchor("a\nb, a b", null, new AgentEdit("i1", "a b", "c"));

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Origin!.Method, change.Start)).IsEqualTo((AnchorMethod.Exact, 5));
    }

    // 4.5: fuzzy anchoring.

    [Test]
    public async Task FuzzyIsOptIn()
    {
        var edit = new AgentEdit("i2", "within 31 days", "within 45 days");

        var unanchored = await Assert.That(Anchor(edit).UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.NotFound);
        await Assert.That((await Assert.That(unanchored.Candidates).HasSingleItem()).Start).IsEqualTo(20);

        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true }, edit);
        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That(change.Origin!.Method).IsEqualTo(AnchorMethod.Fuzzy);
        await Assert.That((change.Origin.MatchStart, change.Origin.MatchLength)).IsEqualTo((20, 14));
        await Assert.That(change.Origin.Score > 0).IsTrue();
        await Assert.That(Math.Round(change.Origin.Score, 6)).IsEqualTo(Math.Round(1.0 / 14, 6));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((27, 2, "45"));
    }

    [Test]
    public async Task ExactWinsOverFuzzy()
    {
        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true }, new AgentEdit("i2", "30 days", "45 days"));

        await Assert.That((await Assert.That(p.Changes).HasSingleItem()).Origin!.Method).IsEqualTo(AnchorMethod.Exact);
    }

    [Test]
    public async Task FuzzyAmbiguous()
    {
        var p = Anchor("within 30 days. within 32 days.", new AnchorOptions { AllowFuzzy = true }, new AgentEdit("i2", "within 31 days", "within 45 days"));

        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.Ambiguous);
        await Assert.That(unanchored.Candidates.Select(c => c.Start)).IsEquivalentTo([0, 16], CollectionOrdering.Matching);
        foreach (var c in unanchored.Candidates)
            await Assert.That(Math.Round(c.Score!.Value, 6)).IsEqualTo(Math.Round(1.0 / 14, 6));
    }

    [Test]
    public async Task FuzzyOccurrence()
    {
        var p = Anchor("within 30 days. within 40 days.", new AnchorOptions { AllowFuzzy = true }, new AgentEdit("i2", "within 31 days", "within 45 days") { Occurrence = Occurrence.Nth(2) });

        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Origin!.Method, change.Origin.MatchStart, change.Origin.Occurrence)).IsEqualTo((AnchorMethod.Fuzzy, 16, 2));
        await Assert.That((change.Start, change.Length, change.NewText)).IsEqualTo((23, 2, "45"));
    }

    [Test]
    public async Task FuzzyRespectsTheThreshold()
    {
        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true, MatchThreshold = 0.05 }, new AgentEdit("i2", "within 31 days", "within 45 days"));

        var unanchored = await Assert.That(p.UnanchoredEdits).HasSingleItem();
        await Assert.That(unanchored.Reason).IsEqualTo(UnanchoredReason.NotFound);
        await Assert.That(unanchored.Candidates).IsEmpty();
    }

    [Test]
    public async Task LongPatternFuzzy()
    {
        const string sentence = "The Supplier shall deliver the goods to the agreed address.";
        await Assert.That(sentence.Length).IsEqualTo(59);
        var anchor = sentence + " ";
        var baseText = "Clause 4. " + anchor + "Clause 5. The Customer shall pay.";
        var options = new AnchorOptions { AllowFuzzy = true };

        var oneChanged = anchor.Replace("agreed", "agried");
        var p = Anchor(baseText, options, new AgentEdit("i1", oneChanged, "The Supplier shall deliver the goods to the address. "));
        var change = await Assert.That(p.Changes).HasSingleItem();
        await Assert.That((change.Origin!.Method, change.Origin.MatchStart, change.Origin.MatchLength)).IsEqualTo((AnchorMethod.Fuzzy, 10, 60));
        await Assert.That(Math.Round(change.Origin.Score, 6)).IsEqualTo(Math.Round(1.0 / 60, 6));
        await Assert.That(p.AcceptIntent("i1").Apply()).IsEqualTo("Clause 4. The Supplier shall deliver the goods to the address. Clause 5. The Customer shall pay.");

        var halfChanged = string.Concat(anchor.Select((c, i) => i % 2 == 1 ? 'x' : c));
        var q = Anchor(baseText, options, new AgentEdit("i1", halfChanged, "x"));
        await Assert.That(q.Changes).IsEmpty();
        await Assert.That((await Assert.That(q.UnanchoredEdits).HasSingleItem()).Reason).IsEqualTo(UnanchoredReason.NotFound);
    }

    // 4.6: insertion association.

    [Test]
    public async Task InsertionAssociation()
    {
        var before = await Assert.That(Anchor(new AgentEdit("i2", "30 days", "30 calendar days")).Changes).HasSingleItem();
        await Assert.That((before.Start, before.Length, before.NewText, before.Association)).IsEqualTo((30, 0, "calendar ", Association.Before));

        var after = await Assert.That(Anchor(new AgentEdit("i2", "days.", "calendar days.")).Changes).HasSingleItem();
        await Assert.That((after.Start, after.Length, after.NewText, after.Association)).IsEqualTo((30, 0, "calendar ", Association.After));
    }

    [Test]
    public async Task InsertionAssociationCountsTheContextBefore()
    {
        var change = await Assert.That(Anchor(new AgentEdit("i2", "30", "about 30") { Before = "within " }).Changes).HasSingleItem();

        await Assert.That((change.Start, change.Length, change.NewText, change.Association)).IsEqualTo((27, 0, "about ", Association.Before));
    }
}
