#nullable enable

using System;

using Xunit;

namespace Net.Code.DiffMatchPatch.Tests;

public class MatchTests
{
    [Fact]
    public void ExactMatch()
    {
        var result = Match.Find("abcdef", "de", 3);

        Assert.Equal(new MatchResult(3, 0), result);
    }

    [Fact]
    public void ExactMatchAwayFromTheExpectedLocation()
    {
        var result = Match.Find("abcdefghijk", "fgh", 0);

        Assert.NotNull(result);
        Assert.Equal(5, result.Value.Index);
        Assert.True(result.Value.Score > 0);
    }

    [Fact]
    public void TheOriginalsFuzzyExample()
    {
        var result = Match.Find("I am the very model of a modern major general.", " that berry ", 5, new MatchSettings(0.7f, 1000));

        Assert.NotNull(result);
        Assert.Equal(4, result.Value.Index);
        Assert.InRange(result.Value.Score, double.Epsilon, 0.7);
    }

    [Fact]
    public void NoMatchIsNull()
    {
        Assert.Null(Match.Find("abcdefghijk", "bxy", 1));
    }

    [Fact]
    public void PatternsOver32CharactersThrow()
    {
        Assert.Throws<ArgumentException>(() => Match.Find("abc", new string('a', 33), 0));
    }

    [Fact]
    public void A32CharacterPatternIsMatched()
    {
        var pattern = new string('a', 32);

        Assert.Equal(new MatchResult(1, 0), Match.Find("b" + pattern, pattern, 1));
    }

    [Fact]
    public void ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => Match.Find(null!, "a", 0));
        Assert.Throws<ArgumentNullException>(() => Match.Find("a", null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Match.Find("a", "a", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Match.Find("a", "a", 0, new MatchSettings(1.5f, 10)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Match.Find("a", "a", 0, new MatchSettings(0.5f, -1)));
    }
}
