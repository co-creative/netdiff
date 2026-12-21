#nullable enable

using System;
using System.Threading.Tasks;

namespace Net.Code.DiffMatchPatch.Tests;

public class MatchTests
{
    [Test]
    public async Task ExactMatch()
    {
        var result = Match.Find("abcdef", "de", 3);

        await Assert.That(result).IsEqualTo(new MatchResult(3, 0));
    }

    [Test]
    public async Task ExactMatchAwayFromTheExpectedLocation()
    {
        var result = Match.Find("abcdefghijk", "fgh", 0);

        await Assert.That(result).IsNotNull();
        await Assert.That(result.Value.Index).IsEqualTo(5);
        await Assert.That(result.Value.Score > 0).IsTrue();
    }

    [Test]
    public async Task TheOriginalsFuzzyExample()
    {
        var result = Match.Find("I am the very model of a modern major general.", " that berry ", 5, new MatchSettings(0.7f, 1000));

        await Assert.That(result).IsNotNull();
        await Assert.That(result.Value.Index).IsEqualTo(4);
        await Assert.That(result.Value.Score).IsBetween(double.Epsilon, 0.7).Inclusive();
    }

    [Test]
    public async Task NoMatchIsNull()
    {
        await Assert.That(Match.Find("abcdefghijk", "bxy", 1)).IsNull();
    }

    [Test]
    public void PatternsOver32CharactersThrow()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Match.Find("abc", new string('a', 33), 0));
    }

    [Test]
    public async Task A32CharacterPatternIsMatched()
    {
        var pattern = new string('a', 32);

        await Assert.That(Match.Find("b" + pattern, pattern, 1)).IsEqualTo(new MatchResult(1, 0));
    }

    [Test]
    public void ArgumentsAreValidated()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Match.Find(null!, "a", 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => Match.Find("a", null!, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Match.Find("a", "a", -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Match.Find("a", "a", 0, new MatchSettings(1.5f, 10)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Match.Find("a", "a", 0, new MatchSettings(0.5f, -1)));
    }
}
