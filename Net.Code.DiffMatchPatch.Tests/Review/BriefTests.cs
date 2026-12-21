#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class BriefTests
{
    private static Proposal P => ProposalTests.Example(new ProposalOptions { Id = "p" });

    private static IEnumerable<(ViolationKind Kind, string Ids, string Rule)> Violations(Proposal p, BriefOptions? options = null)
        => p.Review(options).Violations.Select(v => (v.Kind, string.Join(",", v.ChangeIds), v.RuleName));

    [Test]
    public async Task AnEmptyBrief()
    {
        await Assert.That(P.Brief).IsSameReferenceAs(Brief.Empty);
        await Assert.That(P.WithBrief(Brief.Empty).Review().Violations).IsEmpty();
    }

    [Test]
    public async Task OutOfScope()
    {
        var p = P.WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] });

        await Assert.That(Violations(p)).IsEquivalentTo([(ViolationKind.OutOfScope, "c1", "scope")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnInsertionAtTheEdgeOfTheScopeIsInside()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("x", null, 20, 0, "a"), new ProposedChange("y", null, 34, 0, "b")])
            .WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] });

        await Assert.That(p.Review().Violations).IsEmpty();
    }

    [Test]
    public async Task ProtectedText()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5)] });

        await Assert.That(Violations(p)).IsEquivalentTo([(ViolationKind.Protected, "c1", "protect")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AnInsertionStrictlyInsideProtectedTextIsProtected()
    {
        var brief = Brief.Empty with { Protect = [new TextRange(4, 5)] };
        var inside = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("x", null, 6, 0, "a")]).WithBrief(brief);
        var atEdge = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("x", null, 9, 0, "a")]).WithBrief(brief);

        await Assert.That(Violations(inside)).IsEquivalentTo([(ViolationKind.Protected, "x", "protect")], CollectionOrdering.Matching);
        await Assert.That(Violations(atEdge)).IsEmpty();
    }

    [Test]
    public async Task APreservedPatternIsAltered()
    {
        var p = P.WithBrief(Brief.Empty with { Preserve = [new PreservePattern("amounts", @"\d+")] });

        await Assert.That(Violations(p)).IsEquivalentTo([(ViolationKind.PatternChanged, "c2", "amounts")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task APreservedPatternIsIntroduced()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("c3", null, 35, 0, " Interest of 5% applies.")])
            .WithBrief(Brief.Empty with { Preserve = [new PreservePattern("amounts", @"\d+")] });

        var violation = await Assert.That(p.Review().Violations).HasSingleItem();
        await Assert.That((violation.Kind, string.Join(",", violation.ChangeIds), violation.RuleName)).IsEqualTo((ViolationKind.PatternChanged, "c3", "amounts"));
        await Assert.That(violation.Message).Contains("amounts");
    }

    [Test]
    public async Task ARejectedChangeIsNotChecked()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5)] }).Reject("c1");

        await Assert.That(p.Review().Violations).IsEmpty();
    }

    [Test]
    public async Task AcceptedAndModifiedChangesAreChecked()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5), new TextRange(27, 2)] }).Accept("c1").Modify("c2", "60");

        await Assert.That(p.Review().Violations.Select(v => v.ChangeIds.Single())).IsEquivalentTo(["c1", "c2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AFailingInvariant()
    {
        var p = P.WithBrief(Brief.Empty with
        {
            Protect = [new TextRange(4, 5)],
            Invariants = [new ThrowingInvariant("explodes")],
        });

        var violations = Violations(p).ToList();
        await Assert.That(violations).Contains((ViolationKind.Protected, "c1", "protect"));
        await Assert.That(violations).Contains((ViolationKind.CheckFailed, "", "explodes"));
        await Assert.That(p.Review().Violations.Single(v => v.Kind == ViolationKind.CheckFailed).Message).Contains("boom");
    }

    [Test]
    public async Task AnApplicationRule()
    {
        var invariant = new Invariant("no-new-parties", context =>
            context.Changes.Where(c => c.NewText == "Purchaser").Select(c => new InvariantViolation(c.Id, "Introduces a new party name")));
        var p = P.WithBrief(Brief.Empty with { Invariants = [invariant] });

        var violation = await Assert.That(p.Review().Violations).HasSingleItem();
        await Assert.That((violation.Kind, violation.ChangeIds.Single(), violation.RuleName, violation.Message)).IsEqualTo((ViolationKind.Invariant, "c1", "no-new-parties", "Introduces a new party name"));
    }

    [Test]
    public async Task TheInvariantContextHoldsTheChangesUnderReviewAndThePreview()
    {
        InvariantContext? seen = null;
        var p = P.Reject("c1").WithBrief(Brief.Empty with { Invariants = [new Invariant("look", c => { seen = c; return []; })] });

        p.Review();

        await Assert.That(seen).IsNotNull();
        await Assert.That(seen.Proposal).IsSameReferenceAs(p);
        await Assert.That(seen.Changes.Select(c => c.Id)).IsEquivalentTo(["c2"], CollectionOrdering.Matching);
        await Assert.That(seen.Preview.Text).IsEqualTo("The Buyer shall pay within 45 days.");
    }

    [Test]
    public async Task AnInvariantNamingAnUnknownChange()
    {
        var p = P.WithBrief(Brief.Empty with { Invariants = [new Invariant("bad", _ => [new InvariantViolation("c9", "?")])] });

        var violation = await Assert.That(p.Review().Violations).HasSingleItem();
        await Assert.That((violation.Kind, violation.RuleName)).IsEqualTo((ViolationKind.CheckFailed, "bad"));
        await Assert.That(violation.Message).Contains("c9");
    }

    [Test]
    public async Task ARegexTimeout()
    {
        var p = Proposal.FromChanges(new string('a', 5000) + "!", [], [new ProposedChange("x", null, 0, 1, "b")])
            .WithBrief(Brief.Empty with
            {
                Preserve = [new PreservePattern("catastrophic", "(a+)+$"), new PreservePattern("bees", "b")],
                Protect = [new TextRange(0, 1)],
            });

        var violations = Violations(p, new BriefOptions { RegexTimeout = TimeSpan.FromMilliseconds(5) }).ToList();

        await Assert.That(violations).Contains((ViolationKind.CheckFailed, "", "catastrophic"));
        await Assert.That(violations).Contains((ViolationKind.PatternChanged, "x", "bees"));
        await Assert.That(violations).Contains((ViolationKind.Protected, "x", "protect"));
    }

    [Test]
    public async Task PatternOptionsApply()
    {
        var p = P.WithBrief(Brief.Empty with { Preserve = [new PreservePattern("buyer", "buyer", RegexOptions.IgnoreCase)] });

        await Assert.That(Violations(p)).IsEquivalentTo([(ViolationKind.PatternChanged, "c1", "buyer")], CollectionOrdering.Matching);
    }

    [Test]
    public void WithBriefValidatesRanges()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => P.WithBrief(null!));
        Assert.ThrowsExactly<ArgumentException>(() => _ = P.WithBrief(Brief.Empty with { Scope = [new TextRange(30, 6)] }));
        Assert.ThrowsExactly<ArgumentException>(() => _ = P.WithBrief(Brief.Empty with { Protect = [new TextRange(36, 0)] }));
    }

    [Test]
    public async Task BriefPartsAreValidated()
    {
        await Assert.That(() => new PreservePattern("x", "(")).Throws<ArgumentException>();
        Assert.ThrowsExactly<ArgumentNullException>(() => new PreservePattern(null!, "a"));
        Assert.ThrowsExactly<ArgumentNullException>(() => new PreservePattern("x", null!));
        Assert.ThrowsExactly<ArgumentException>(() => _ = Brief.Empty with { Invariants = [null!] });
        Assert.ThrowsExactly<ArgumentException>(() => _ = Brief.Empty with { Preserve = [null!] });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BriefOptions { RegexTimeout = TimeSpan.Zero });
        Assert.ThrowsExactly<ArgumentNullException>(() => new InvariantViolation((string)null!, "m"));
        Assert.ThrowsExactly<ArgumentNullException>(() => new InvariantViolation("c1", null!));
    }

    [Test]
    public async Task TheBriefSurvivesDecisionsAndIsPartOfEquality()
    {
        var brief = Brief.Empty with { Scope = [new TextRange(20, 14)] };
        var p = P.WithBrief(brief);

        await Assert.That(p.Accept("c1").Brief).IsEqualTo(brief);
        await Assert.That(p).IsNotEqualTo(P);
        await Assert.That(p).IsEqualTo(P.WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] }));
    }

    private sealed class ThrowingInvariant(string name) : IInvariant
    {
        public string Name => name;

        public IEnumerable<InvariantViolation> Check(InvariantContext context) => throw new InvalidOperationException("boom");
    }

    internal sealed class Invariant(string name, Func<InvariantContext, IEnumerable<InvariantViolation>> check) : IInvariant
    {
        public string Name => name;

        public IEnumerable<InvariantViolation> Check(InvariantContext context) => check(context);
    }
}
