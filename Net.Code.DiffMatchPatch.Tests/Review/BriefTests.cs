#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using Net.Code.DiffMatchPatch.Review;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests.Review;

public class BriefTests
{
    private static Proposal P => ProposalTests.Example(new ProposalOptions { Id = "p" });

    private static IEnumerable<(ViolationKind Kind, string Ids, string Rule)> Violations(Proposal p, BriefOptions? options = null)
        => p.Review(options).Violations.Select(v => (v.Kind, string.Join(",", v.ChangeIds), v.RuleName));

    [Fact]
    public void AnEmptyBrief()
    {
        Assert.Same(Brief.Empty, P.Brief);
        Assert.Empty(P.WithBrief(Brief.Empty).Review().Violations);
    }

    [Fact]
    public void OutOfScope()
    {
        var p = P.WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] });

        Assert.Equal([(ViolationKind.OutOfScope, "c1", "scope")], Violations(p));
    }

    [Fact]
    public void AnInsertionAtTheEdgeOfTheScopeIsInside()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("x", null, 20, 0, "a"), new ProposedChange("y", null, 34, 0, "b")])
            .WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] });

        Assert.Empty(p.Review().Violations);
    }

    [Fact]
    public void ProtectedText()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5)] });

        Assert.Equal([(ViolationKind.Protected, "c1", "protect")], Violations(p));
    }

    [Fact]
    public void AnInsertionStrictlyInsideProtectedTextIsProtected()
    {
        var brief = Brief.Empty with { Protect = [new TextRange(4, 5)] };
        var inside = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("x", null, 6, 0, "a")]).WithBrief(brief);
        var atEdge = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("x", null, 9, 0, "a")]).WithBrief(brief);

        Assert.Equal([(ViolationKind.Protected, "x", "protect")], Violations(inside));
        Assert.Empty(Violations(atEdge));
    }

    [Fact]
    public void APreservedPatternIsAltered()
    {
        var p = P.WithBrief(Brief.Empty with { Preserve = [new PreservePattern("amounts", @"\d+")] });

        Assert.Equal([(ViolationKind.PatternChanged, "c2", "amounts")], Violations(p));
    }

    [Fact]
    public void APreservedPatternIsIntroduced()
    {
        var p = Proposal.FromChanges(ProposalTests.Base, [], [new ProposedChange("c3", null, 35, 0, " Interest of 5% applies.")])
            .WithBrief(Brief.Empty with { Preserve = [new PreservePattern("amounts", @"\d+")] });

        var violation = Assert.Single(p.Review().Violations);
        Assert.Equal((ViolationKind.PatternChanged, "c3", "amounts"), (violation.Kind, string.Join(",", violation.ChangeIds), violation.RuleName));
        Assert.Contains("amounts", violation.Message);
    }

    [Fact]
    public void ARejectedChangeIsNotChecked()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5)] }).Reject("c1");

        Assert.Empty(p.Review().Violations);
    }

    [Fact]
    public void AcceptedAndModifiedChangesAreChecked()
    {
        var p = P.WithBrief(Brief.Empty with { Protect = [new TextRange(4, 5), new TextRange(27, 2)] }).Accept("c1").Modify("c2", "60");

        Assert.Equal(["c1", "c2"], p.Review().Violations.Select(v => v.ChangeIds.Single()));
    }

    [Fact]
    public void AFailingInvariant()
    {
        var p = P.WithBrief(Brief.Empty with
        {
            Protect = [new TextRange(4, 5)],
            Invariants = [new ThrowingInvariant("explodes")],
        });

        var violations = Violations(p).ToList();
        Assert.Contains((ViolationKind.Protected, "c1", "protect"), violations);
        Assert.Contains((ViolationKind.CheckFailed, "", "explodes"), violations);
        Assert.Contains("boom", p.Review().Violations.Single(v => v.Kind == ViolationKind.CheckFailed).Message);
    }

    [Fact]
    public void AnApplicationRule()
    {
        var invariant = new Invariant("no-new-parties", context =>
            context.Changes.Where(c => c.NewText == "Purchaser").Select(c => new InvariantViolation(c.Id, "Introduces a new party name")));
        var p = P.WithBrief(Brief.Empty with { Invariants = [invariant] });

        var violation = Assert.Single(p.Review().Violations);
        Assert.Equal((ViolationKind.Invariant, "c1", "no-new-parties", "Introduces a new party name"),
            (violation.Kind, violation.ChangeIds.Single(), violation.RuleName, violation.Message));
    }

    [Fact]
    public void TheInvariantContextHoldsTheChangesUnderReviewAndThePreview()
    {
        InvariantContext? seen = null;
        var p = P.Reject("c1").WithBrief(Brief.Empty with { Invariants = [new Invariant("look", c => { seen = c; return []; })] });

        p.Review();

        Assert.NotNull(seen);
        Assert.Same(p, seen.Proposal);
        Assert.Equal(["c2"], seen.Changes.Select(c => c.Id));
        Assert.Equal("The Buyer shall pay within 45 days.", seen.Preview.Text);
    }

    [Fact]
    public void AnInvariantNamingAnUnknownChange()
    {
        var p = P.WithBrief(Brief.Empty with { Invariants = [new Invariant("bad", _ => [new InvariantViolation("c9", "?")])] });

        var violation = Assert.Single(p.Review().Violations);
        Assert.Equal((ViolationKind.CheckFailed, "bad"), (violation.Kind, violation.RuleName));
        Assert.Contains("c9", violation.Message);
    }

    [Fact]
    public void ARegexTimeout()
    {
        var p = Proposal.FromChanges(new string('a', 5000) + "!", [], [new ProposedChange("x", null, 0, 1, "b")])
            .WithBrief(Brief.Empty with
            {
                Preserve = [new PreservePattern("catastrophic", "(a+)+$"), new PreservePattern("bees", "b")],
                Protect = [new TextRange(0, 1)],
            });

        var violations = Violations(p, new BriefOptions { RegexTimeout = TimeSpan.FromMilliseconds(5) }).ToList();

        Assert.Contains((ViolationKind.CheckFailed, "", "catastrophic"), violations);
        Assert.Contains((ViolationKind.PatternChanged, "x", "bees"), violations);
        Assert.Contains((ViolationKind.Protected, "x", "protect"), violations);
    }

    [Fact]
    public void PatternOptionsApply()
    {
        var p = P.WithBrief(Brief.Empty with { Preserve = [new PreservePattern("buyer", "buyer", RegexOptions.IgnoreCase)] });

        Assert.Equal([(ViolationKind.PatternChanged, "c1", "buyer")], Violations(p));
    }

    [Fact]
    public void WithBriefValidatesRanges()
    {
        Assert.Throws<ArgumentNullException>(() => P.WithBrief(null!));
        Assert.Throws<ArgumentException>(() => P.WithBrief(Brief.Empty with { Scope = [new TextRange(30, 6)] }));
        Assert.Throws<ArgumentException>(() => P.WithBrief(Brief.Empty with { Protect = [new TextRange(36, 0)] }));
    }

    [Fact]
    public void BriefPartsAreValidated()
    {
        Assert.ThrowsAny<ArgumentException>(() => new PreservePattern("x", "("));
        Assert.Throws<ArgumentNullException>(() => new PreservePattern(null!, "a"));
        Assert.Throws<ArgumentNullException>(() => new PreservePattern("x", null!));
        Assert.Throws<ArgumentException>(() => Brief.Empty with { Invariants = [null!] });
        Assert.Throws<ArgumentException>(() => Brief.Empty with { Preserve = [null!] });
        Assert.Throws<ArgumentOutOfRangeException>(() => new BriefOptions { RegexTimeout = TimeSpan.Zero });
        Assert.Throws<ArgumentNullException>(() => new InvariantViolation((string)null!, "m"));
        Assert.Throws<ArgumentNullException>(() => new InvariantViolation("c1", null!));
    }

    [Fact]
    public void TheBriefSurvivesDecisionsAndIsPartOfEquality()
    {
        var brief = Brief.Empty with { Scope = [new TextRange(20, 14)] };
        var p = P.WithBrief(brief);

        Assert.Equal(brief, p.Accept("c1").Brief);
        Assert.NotEqual(P, p);
        Assert.Equal(P.WithBrief(Brief.Empty with { Scope = [new TextRange(20, 14)] }), p);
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
