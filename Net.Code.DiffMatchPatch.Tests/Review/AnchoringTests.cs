#nullable enable

using System;
using System.Linq;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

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

    [Fact]
    public void AUniqueExactEdit()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "45 days"));

        var change = Assert.Single(p.Changes);
        Assert.Equal(("c1", "i2", 27, 2, "45"), (change.Id, change.IntentId, change.Start, change.Length, change.NewText));
        Assert.Equal(ChangeState.Pending, change.State);
        var origin = Assert.IsType<AnchorOrigin>(change.Origin);
        Assert.Equal("e1", origin.EditId);
        Assert.Equal(AnchorMethod.Exact, origin.Method);
        Assert.Equal(0, origin.Score);
        Assert.Equal((27, 7), (origin.MatchStart, origin.MatchLength));
        Assert.Equal(1, origin.Occurrence);
        Assert.Empty(p.UnanchoredEdits);
    }

    [Fact]
    public void EveryOccurrence()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All });

        Assert.Equal([4, 40], p.Changes.Select(c => c.Start));
        Assert.All(p.Changes, c => Assert.Equal("i1", c.IntentId));
        Assert.Equal([1, 2], p.Changes.Select(c => c.Origin!.Occurrence));
        Assert.Equal("The Purchaser shall pay within 30 days. The Purchaser may terminate.", p.AcceptIntent("i1").Apply());
    }

    [Fact]
    public void TheNthOccurrence()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.Nth(2) });

        var change = Assert.Single(p.Changes);
        Assert.Equal(40, change.Start);
        Assert.Equal(2, change.Origin!.Occurrence);
    }

    [Fact]
    public void ContextSelectsThePlace()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Before = "The ", After = " may" });

        var change = Assert.Single(p.Changes);
        Assert.Equal(40, change.Start);
        Assert.Equal((36, 13), (change.Origin!.MatchStart, change.Origin.MatchLength));
    }

    [Fact]
    public void ChangesAreNarrowedToThePartThatDiffers()
    {
        var p = Anchor(new AgentEdit("i2", "pay within 30 days", "pay within 45 days"));

        var change = Assert.Single(p.Changes);
        Assert.Equal((27, 2, "45"), (change.Start, change.Length, change.NewText));
        Assert.Equal((16, 18), (change.Origin!.MatchStart, change.Origin.MatchLength));
    }

    [Fact]
    public void AnEditThatChangesNothingAnchorsWithoutAChange()
    {
        var p = Anchor(new AgentEdit("i2", "30 days", "30 days"));

        Assert.Empty(p.Changes);
        Assert.Empty(p.UnanchoredEdits);
    }

    [Fact]
    public void Ambiguous()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser"));

        Assert.Empty(p.Changes);
        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.Ambiguous, unanchored.Reason);
        Assert.Equal("e1", unanchored.Edit.Id);
        Assert.Equal(
            [(4, 5, 1, 5), (40, 5, 1, 41)],
            unanchored.Candidates.Select(c => (c.Start, c.Length, c.Line, c.Column)));
        Assert.All(unanchored.Candidates, c => Assert.Equal(0, c.Score));
    }

    [Fact]
    public void AmbiguousCandidatesAreCappedAtMaxCandidates()
    {
        var p = Anchor(new string('x', 10), new AnchorOptions { MaxCandidates = 3 }, new AgentEdit("i1", "x", "y"));

        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.Ambiguous, unanchored.Reason);
        Assert.Equal([0, 1, 2], unanchored.Candidates.Select(c => c.Start));
    }

    [Fact]
    public void NotFound()
    {
        var p = Anchor(new AgentEdit("i1", "Seller", "Purchaser"));

        Assert.Empty(p.Changes);
        Assert.Equal(UnanchoredReason.NotFound, Assert.Single(p.UnanchoredEdits).Reason);
    }

    [Fact]
    public void NotFoundHasTheClosestFuzzyPlacesAsCandidates()
    {
        var p = Anchor(new AgentEdit("i2", "within 31 days", "within 45 days"));

        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.NotFound, unanchored.Reason);
        var candidate = Assert.Single(unanchored.Candidates);
        Assert.Equal((20, 14, 1, 21), (candidate.Start, candidate.Length, candidate.Line, candidate.Column));
        Assert.Equal(1.0 / 14, candidate.Score!.Value, 6);
    }

    [Fact]
    public void OccurrenceOutOfRange()
    {
        var p = Anchor(new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.Nth(3) });

        Assert.Empty(p.Changes);
        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.OccurrenceOutOfRange, unanchored.Reason);
        Assert.Equal([4, 40], unanchored.Candidates.Select(c => c.Start));
    }

    [Fact]
    public void OverlappingEdits()
    {
        var p = Anchor(
            new AgentEdit("i1", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "45 days"));

        var change = Assert.Single(p.Changes);
        Assert.Equal("e1", change.Origin!.EditId);
        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(("e2", UnanchoredReason.Overlaps, "c1"), (unanchored.Edit.Id, unanchored.Reason, unanchored.OverlapsChangeId));
        Assert.Equal((27, 7), (Assert.Single(unanchored.Candidates).Start, unanchored.Candidates[0].Length));
    }

    [Fact]
    public void OverlappingEditsOfOneIntentAreRefusedToo()
    {
        var p = Anchor(
            new AgentEdit("i2", "pay within 30", "pay within 45"),
            new AgentEdit("i2", "30 days", "45 days"));

        Assert.Single(p.Changes);
        Assert.Equal(UnanchoredReason.Overlaps, Assert.Single(p.UnanchoredEdits).Reason);
    }

    [Fact]
    public void InsertionsAtOneOffsetOverlap()
    {
        var p = Anchor(
            new AgentEdit("i1", "30 days", "30 calendar days"),
            new AgentEdit("i2", "30 days", "30 business days"));

        Assert.Single(p.Changes);
        Assert.Equal(UnanchoredReason.Overlaps, Assert.Single(p.UnanchoredEdits).Reason);
    }

    [Fact]
    public void OverlappingEditsWithACommonChoiceKeyAreAlternatives()
    {
        var p = Anchor(
            new AgentEdit("i1", "30 days", "45 days") { ChoiceKey = "term" },
            new AgentEdit("i2", "30 days", "60 days") { ChoiceKey = "term" });

        Assert.Equal(2, p.Changes.Length);
        Assert.Empty(p.UnanchoredEdits);
        Assert.Equal(["c1", "c2"], Assert.Single(p.ChoiceGroups).ChangeIds.AsEnumerable());
    }

    [Fact]
    public void AChoiceKeyLeftWithOneChangeIsDropped()
    {
        var p = Anchor(
            new AgentEdit("i1", "30 days", "45 days") { ChoiceKey = "term" },
            new AgentEdit("i2", "31 days", "60 days") { ChoiceKey = "term" });

        Assert.Null(Assert.Single(p.Changes).ChoiceKey);
        Assert.Empty(p.ChoiceGroups);
        Assert.Equal("term", Assert.Single(p.UnanchoredEdits).Edit.ChoiceKey);
    }

    [Fact]
    public void UnknownIntent()
    {
        var p = Anchor(new AgentEdit("i9", "30 days", "45 days"));

        Assert.Empty(p.Changes);
        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.UnknownIntent, unanchored.Reason);
        Assert.Empty(unanchored.Candidates);
    }

    [Fact]
    public void IdsFollowInputOrderForEditsAndBaseOrderForChanges()
    {
        var p = Anchor(
            new AgentEdit("i2", "30 days", "45 days"),
            new AgentEdit("i1", "Buyer shall", "Purchaser shall"),
            new AgentEdit("i1", "Seller", "Purchaser") { Id = "mine" });

        Assert.Equal([("c1", "e2", 4), ("c2", "e1", 27)], p.Changes.Select(c => (c.Id, c.Origin!.EditId, c.Start)));
        Assert.Equal("mine", Assert.Single(p.UnanchoredEdits).Edit.Id);
    }

    [Fact]
    public void ReplaceIsInsertedAsGiven()
    {
        var p = Anchor(new AgentEdit("i2", "30 days.", "45 days;\r\n"));

        Assert.Equal("The Buyer shall pay within 45 days;\r\n The Buyer may terminate.", p.AcceptIntent("i2").Apply());
    }

    [Fact]
    public void LinesAndColumnsCountLineBreaks()
    {
        var p = Anchor("a\r\nb x\nc x\rd x", null, new AgentEdit("i1", "x", "y"));

        Assert.Equal([(2, 3), (3, 3), (4, 3)], p.UnanchoredEdits[0].Candidates.Select(c => (c.Line, c.Column)));
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        AgentEdit[] edits = [new AgentEdit("i1", "Buyer", "Purchaser")];
        Assert.Throws<ArgumentNullException>(() => Proposal.FromEdits((string)null!, [I1], edits));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromEdits(Base, null!, edits));
        Assert.Throws<ArgumentNullException>(() => Proposal.FromEdits(Base, [I1], null!));
        Assert.Throws<ArgumentException>(() => Proposal.FromEdits(Base, [I1], [null!]));
        Assert.Throws<ArgumentException>(() => Proposal.FromEdits(Base, [I1], [edits[0] with { Id = "e" }, edits[0] with { Id = "e" }]));
        Assert.Throws<ArgumentException>(() => new AgentEdit("i1", "", "x"));
        Assert.Throws<ArgumentNullException>(() => new AgentEdit("i1", "x", null!));
        Assert.Throws<ArgumentException>(() => new AgentEdit("", "x", "y"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Occurrence.Nth(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AnchorOptions { MatchThreshold = 1.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new AnchorOptions { MaxCandidates = -1 });
    }

    [Fact]
    public void OccurrenceValues()
    {
        Assert.Equal(Occurrence.One, default);
        Assert.Equal(OccurrenceKind.All, Occurrence.All.Kind);
        Assert.Equal((OccurrenceKind.Nth, 2), (Occurrence.Nth(2).Kind, Occurrence.Nth(2).N));
        Assert.Equal(["one", "all", "2"], new[] { Occurrence.One, Occurrence.All, Occurrence.Nth(2) }.Select(o => o.ToString()));
    }

    // 4.4: whitespace-normalised anchoring.

    [Fact]
    public void WhitespaceNormalized()
    {
        var p = Anchor("The Buyer shall pay\nwithin 30 days.", null, new AgentEdit("i2", "pay within 30", "pay within 45"));

        var origin = Assert.Single(p.Changes).Origin!;
        Assert.Equal(AnchorMethod.WhitespaceNormalized, origin.Method);
        Assert.Equal((16, 13), (origin.MatchStart, origin.MatchLength));
        Assert.Equal(0, origin.Score);
        Assert.Equal("The Buyer shall pay within 45 days.", p.AcceptIntent("i2").Apply());
    }

    [Fact]
    public void WhitespaceNormalizedTabsAsSpaces()
    {
        // The replacement is inserted as given, with the agent's indentation.
        var p = Anchor("class A\n{\n\tvoid M()\n\t{\n\t}\n}", null, new AgentEdit("i1", "void M()\n    {", "void N()\n    {"));

        var change = Assert.Single(p.Changes);
        Assert.Equal(AnchorMethod.WhitespaceNormalized, change.Origin!.Method);
        Assert.Equal((11, 11), (change.Origin.MatchStart, change.Origin.MatchLength));
        Assert.Equal((16, 5, "N()\n    "), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void WhitespaceNormalizedWhitespaceAtTheEdgeCoversTheWholeRun()
    {
        // A white space run at the edge of the pattern stands for the whole run of the base, line break included.
        var p = Anchor("class A\n{\n\tvoid M()\n\t{\n\t}\n}", null, new AgentEdit("i1", "    void M()", "    void N()"));

        var change = Assert.Single(p.Changes);
        Assert.Equal((9, 10), (change.Origin!.MatchStart, change.Origin.MatchLength));
        Assert.Equal((9, 8, "    void N"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void WhitespaceNormalizedLineEndings()
    {
        var p = Anchor("line one\r\nline two", null, new AgentEdit("i1", "one\nline", "1\nline"));

        var change = Assert.Single(p.Changes);
        Assert.Equal(AnchorMethod.WhitespaceNormalized, change.Origin!.Method);
        Assert.Equal((5, 9), (change.Origin.MatchStart, change.Origin.MatchLength));
        Assert.Equal((5, 4, "1"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void WhitespaceNormalizedLeadingAndTrailingWhitespace()
    {
        var p = Anchor(Base, null, new AgentEdit("i2", "\n 30 days.\t", " 45 days. "));

        var change = Assert.Single(p.Changes);
        Assert.Equal(AnchorMethod.WhitespaceNormalized, change.Origin!.Method);
        Assert.Equal((26, 10), (change.Origin.MatchStart, change.Origin.MatchLength));
        Assert.Equal((27, 2, "45"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void WhitespaceNormalizedContextIsMappedToo()
    {
        var p = Anchor("pay\n\nwithin  30\r\ndays", null, new AgentEdit("i2", "30", "45") { Before = "within ", After = " days" });

        var change = Assert.Single(p.Changes);
        Assert.Equal((5, 16), (change.Origin!.MatchStart, change.Origin.MatchLength));
        Assert.Equal((13, 2, "45"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void WhitespaceNormalizationCanBeTurnedOff()
    {
        var p = Anchor("The Buyer shall pay\nwithin 30 days.", new AnchorOptions { AllowWhitespaceNormalization = false }, new AgentEdit("i2", "pay within 30", "pay within 45"));

        Assert.Equal(UnanchoredReason.NotFound, Assert.Single(p.UnanchoredEdits).Reason);
    }

    [Fact]
    public void WhitespaceNormalizedAmbiguous()
    {
        var p = Anchor("a\nb, a\tb", null, new AgentEdit("i1", "a b", "c"));

        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.Ambiguous, unanchored.Reason);
        Assert.Equal([(0, 3), (5, 3)], unanchored.Candidates.Select(c => (c.Start, c.Length)));
    }

    [Fact]
    public void AnExactPlaceWinsOverWhitespaceNormalizedPlaces()
    {
        var p = Anchor("a\nb, a b", null, new AgentEdit("i1", "a b", "c"));

        var change = Assert.Single(p.Changes);
        Assert.Equal((AnchorMethod.Exact, 5), (change.Origin!.Method, change.Start));
    }

    // 4.5: fuzzy anchoring.

    [Fact]
    public void FuzzyIsOptIn()
    {
        var edit = new AgentEdit("i2", "within 31 days", "within 45 days");

        var unanchored = Assert.Single(Anchor(edit).UnanchoredEdits);
        Assert.Equal(UnanchoredReason.NotFound, unanchored.Reason);
        Assert.Equal(20, Assert.Single(unanchored.Candidates).Start);

        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true }, edit);
        var change = Assert.Single(p.Changes);
        Assert.Equal(AnchorMethod.Fuzzy, change.Origin!.Method);
        Assert.Equal((20, 14), (change.Origin.MatchStart, change.Origin.MatchLength));
        Assert.True(change.Origin.Score > 0);
        Assert.Equal(1.0 / 14, change.Origin.Score, 6);
        Assert.Equal((27, 2, "45"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void ExactWinsOverFuzzy()
    {
        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true }, new AgentEdit("i2", "30 days", "45 days"));

        Assert.Equal(AnchorMethod.Exact, Assert.Single(p.Changes).Origin!.Method);
    }

    [Fact]
    public void FuzzyAmbiguous()
    {
        var p = Anchor("within 30 days. within 32 days.", new AnchorOptions { AllowFuzzy = true }, new AgentEdit("i2", "within 31 days", "within 45 days"));

        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.Ambiguous, unanchored.Reason);
        Assert.Equal([0, 16], unanchored.Candidates.Select(c => c.Start));
        Assert.All(unanchored.Candidates, c => Assert.Equal(1.0 / 14, c.Score!.Value, 6));
    }

    [Fact]
    public void FuzzyOccurrence()
    {
        var p = Anchor("within 30 days. within 40 days.", new AnchorOptions { AllowFuzzy = true }, new AgentEdit("i2", "within 31 days", "within 45 days") { Occurrence = Occurrence.Nth(2) });

        var change = Assert.Single(p.Changes);
        Assert.Equal((AnchorMethod.Fuzzy, 16, 2), (change.Origin!.Method, change.Origin.MatchStart, change.Origin.Occurrence));
        Assert.Equal((24, 1, "5"), (change.Start, change.Length, change.NewText));
    }

    [Fact]
    public void FuzzyRespectsTheThreshold()
    {
        var p = Anchor(Base, new AnchorOptions { AllowFuzzy = true, MatchThreshold = 0.05 }, new AgentEdit("i2", "within 31 days", "within 45 days"));

        var unanchored = Assert.Single(p.UnanchoredEdits);
        Assert.Equal(UnanchoredReason.NotFound, unanchored.Reason);
        Assert.Empty(unanchored.Candidates);
    }

    [Fact]
    public void LongPatternFuzzy()
    {
        const string sentence = "The Supplier shall deliver the goods to the agreed address.";
        Assert.Equal(59, sentence.Length);
        var anchor = sentence + " ";
        var baseText = "Clause 4. " + anchor + "Clause 5. The Customer shall pay.";
        var options = new AnchorOptions { AllowFuzzy = true };

        var oneChanged = anchor.Replace("agreed", "agried");
        var p = Anchor(baseText, options, new AgentEdit("i1", oneChanged, "The Supplier shall deliver the goods to the address. "));
        var change = Assert.Single(p.Changes);
        Assert.Equal((AnchorMethod.Fuzzy, 10, 60), (change.Origin!.Method, change.Origin.MatchStart, change.Origin.MatchLength));
        Assert.Equal(1.0 / 60, change.Origin.Score, 6);
        Assert.Equal("Clause 4. The Supplier shall deliver the goods to the address. Clause 5. The Customer shall pay.", p.AcceptIntent("i1").Apply());

        var halfChanged = string.Concat(anchor.Select((c, i) => i % 2 == 1 ? 'x' : c));
        var q = Anchor(baseText, options, new AgentEdit("i1", halfChanged, "x"));
        Assert.Empty(q.Changes);
        Assert.Equal(UnanchoredReason.NotFound, Assert.Single(q.UnanchoredEdits).Reason);
    }

    // 4.6: insertion association.

    [Fact]
    public void InsertionAssociation()
    {
        var before = Assert.Single(Anchor(new AgentEdit("i2", "30 days", "30 calendar days")).Changes);
        Assert.Equal((30, 0, "calendar ", Association.Before), (before.Start, before.Length, before.NewText, before.Association));

        var after = Assert.Single(Anchor(new AgentEdit("i2", "days.", "calendar days.")).Changes);
        Assert.Equal((30, 0, "calendar ", Association.After), (after.Start, after.Length, after.NewText, after.Association));
    }

    [Fact]
    public void InsertionAssociationCountsTheContextBefore()
    {
        var change = Assert.Single(Anchor(new AgentEdit("i2", "30", "about 30") { Before = "within " }).Changes);

        Assert.Equal((27, 0, "about ", Association.Before), (change.Start, change.Length, change.NewText, change.Association));
    }
}
