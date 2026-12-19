using static Net.Code.DiffMatchPatch.Operation;

namespace Net.Code.DiffMatchPatch;

/// <summary>
/// An immutable list of patches. Two lists are equal when they contain equal patches in the same order.
/// </summary>
public sealed class PatchList : IReadOnlyList<Patch>, IEquatable<PatchList>
{
    private readonly ImmutableArray<Patch> _patches;

    internal PatchList(ImmutableArray<Patch> patches) => _patches = patches;

    /// <summary>The empty list.</summary>
    public static PatchList Empty { get; } = new(ImmutableArray<Patch>.Empty);

    /// <summary>Create a list from a sequence of patches.</summary>
    /// <param name="patches">The patches, in order.</param>
    /// <returns>An immutable copy of <paramref name="patches"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="patches"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="patches"/> contains null.</exception>
    public static PatchList Create(IEnumerable<Patch> patches)
    {
        if (patches is null) throw new ArgumentNullException(nameof(patches));
        var array = patches.ToImmutableArray();
        foreach (var patch in array)
        {
            if (patch is null) throw new ArgumentException("The patches must not contain null.", nameof(patches));
        }
        return array.IsEmpty ? Empty : new PatchList(array);
    }

    /// <summary>The number of patches.</summary>
    public int Count => _patches.Length;

    /// <summary>The patch at <paramref name="index"/>.</summary>
    /// <param name="index">The zero-based index.</param>
    public Patch this[int index] => _patches[index];

    /// <summary>Enumerate the patches in order.</summary>
    public IEnumerator<Patch> GetEnumerator() => ((IEnumerable<Patch>)_patches).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether <paramref name="other"/> has equal patches in the same order.</summary>
    /// <param name="other">The list to compare with.</param>
    public bool Equals(PatchList? other)
        => other is not null && _patches.SequenceEqual(other._patches);

    /// <summary>Whether <paramref name="obj"/> is a <see cref="PatchList"/> with equal patches in the same order.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => Equals(obj as PatchList);

    /// <summary>A hash code computed from the patches.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var patch in _patches)
            hash.Add(patch);
        return hash.ToHashCode();
    }

    /// <summary>Whether two lists have equal patches in the same order.</summary>
    /// <param name="left">The first list.</param>
    /// <param name="right">The second list.</param>
    public static bool operator ==(PatchList? left, PatchList? right)
        => left is null ? right is null : left.Equals(right);

    /// <summary>Whether two lists differ.</summary>
    /// <param name="left">The first list.</param>
    /// <param name="right">The second list.</param>
    public static bool operator !=(PatchList? left, PatchList? right) => !(left == right);

    private static readonly DiffOptions CharacterDiffWithoutLineSpeedup = new() { LineSpeedup = false };

    internal static readonly string NullPadding = CreateNullPadding(PatchSettings.Default.PatchMargin);

    /// <summary>The characters 1, 2, ... up to <paramref name="length"/>, used to pad the text in <see cref="Apply"/>.</summary>
    internal static string CreateNullPadding(int length)
    {
        var padding = new char[Math.Max(0, length)];
        for (var i = 0; i < padding.Length; i++)
            padding[i] = (char)(i + 1);
        return new string(padding);
    }

    /// <summary>
    /// Write the patches in the patch text format of the original's <c>patch_toText</c>.
    /// </summary>
    /// <returns>The patch text; <c>""</c> for an empty list.</returns>
    public string ToText()
    {
        var sb = new StringBuilder();
        foreach (var patch in _patches)
            sb.Append(patch);
        return sb.ToString();
    }

    static readonly Regex PatchHeader = new("^@@ -(\\d+),?(\\d*) \\+(\\d+),?(\\d*) @@$");

    /// <summary>
    /// Read patches written in the patch text format, as the original's <c>patch_fromText</c>.
    /// </summary>
    /// <param name="text">The patch text.</param>
    /// <returns>The patches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="text"/> is not valid patch text.</exception>
    public static PatchList Parse(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        return Create(ParseImpl(text));
    }
    static IEnumerable<Patch> ParseImpl(string text)
    {
        if (text.Length == 0)
        {
            yield break;
        }

        var lines = text.SplitBy('\n').ToArray();
        var index = 0;
        while (index < lines.Length)
        {
            var line = lines[index];
            var m = PatchHeader.Match(line);
            if (!m.Success)
            {
                throw new ArgumentException("Invalid patch string: " + line);
            }

            (var start1, var length1) = GetStartAndLength(m, 1, 2);
            (var start2, var length2) = GetStartAndLength(m, 3, 4);

            index++;

            IEnumerable<Diff> CreateDiffs()
            {
                while (index < lines.Length)
                {
                    line = lines[index];
                    if (!string.IsNullOrEmpty(line))
                    {
                        var sign = line[0];
                        if (sign == '@') // Start of next patch.
                            break;
                        yield return sign switch
                        {
                            '+' => Diff.Insert(line[1..].Replace("+", "%2b").UrlDecoded()),
                            '-' => Diff.Delete(line[1..].Replace("+", "%2b").UrlDecoded()),
                            ' ' => Diff.Equal(line[1..].Replace("+", "%2b").UrlDecoded()),
                            _ => throw new ArgumentException($"Invalid patch mode '{sign}' in: {line}")
                        };

                    }
                    index++;
                }
            }


            yield return new Patch
            (
                start1,
                length1,
                start2,
                length2,
                CreateDiffs().ToImmutableArray()
            );
        }
    }


    static (int start, int length) GetStartAndLength(Match m, int startIndex, int lengthIndex)
    {
        var lengthStr = m.Groups[lengthIndex].Value;
        var value = Convert.ToInt32(m.Groups[startIndex].Value);
        return lengthStr switch
        {
            "0" => (value, 0),
            "" => (value - 1, 1),
            _ => (value - 1, Convert.ToInt32(lengthStr))
        };
    }

    /// <summary>The largest <see cref="PatchSettings.PatchMargin"/> <see cref="Apply"/> accepts: less than half the Bitap width.</summary>
    internal const int MaxPatchMargin = Constants.MatchMaxBits / 2 - 1;

    /// <summary>
    /// Apply the patches to a text, as the original's <c>patch_apply</c>: each patch is looked for near its
    /// expected location, and applied where its text is found exactly or closely enough.
    /// </summary>
    /// <param name="text">The text to patch.</param>
    /// <param name="matchSettings">How closely and how near a patch must match; <see langword="null"/> for <see cref="MatchSettings.Default"/>.</param>
    /// <param name="patchSettings">The delete threshold and margin; <see langword="null"/> for <see cref="PatchSettings.Default"/>.</param>
    /// <returns>The patched text, and for each patch after the internal splitting of patches longer than 32
    /// characters, whether it was applied.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A threshold is outside [0, 1], the distance is negative, or the margin is negative or 16 or more
    /// (half the 32-bit width of the fuzzy match; with such a margin, the original's <c>patch_apply</c> does not return).
    /// </exception>
    public (string newText, bool[] results) Apply(string text, MatchSettings? matchSettings = null, PatchSettings? patchSettings = null)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        var settings = patchSettings ?? PatchSettings.Default;
        var match = matchSettings ?? MatchSettings.Default;
        if (!(match.MatchThreshold >= 0 && match.MatchThreshold <= 1))
            throw new ArgumentOutOfRangeException(nameof(matchSettings), match.MatchThreshold, $"{nameof(MatchSettings.MatchThreshold)} must be between 0 and 1.");
        if (match.MatchDistance < 0)
            throw new ArgumentOutOfRangeException(nameof(matchSettings), match.MatchDistance, $"{nameof(MatchSettings.MatchDistance)} must not be negative.");
        if (!(settings.PatchDeleteThreshold >= 0 && settings.PatchDeleteThreshold <= 1))
            throw new ArgumentOutOfRangeException(nameof(patchSettings), settings.PatchDeleteThreshold, $"{nameof(PatchSettings.PatchDeleteThreshold)} must be between 0 and 1.");
        if (settings.PatchMargin < 0)
            throw new ArgumentOutOfRangeException(nameof(patchSettings), settings.PatchMargin, $"{nameof(PatchSettings.PatchMargin)} must not be negative.");
        // With a margin of half the Bitap width or more, SplitMax makes no progress (divergence V8).
        if (settings.PatchMargin > MaxPatchMargin)
            throw new ArgumentOutOfRangeException(nameof(patchSettings), settings.PatchMargin, $"{nameof(PatchSettings.PatchMargin)} must not be more than {MaxPatchMargin}.");
        if (_patches.IsEmpty)
        {
            return (text, Array.Empty<bool>());
        }

        var nullPadding = settings.PatchMargin == PatchSettings.Default.PatchMargin
            ? NullPadding
            : CreateNullPadding(settings.PatchMargin);
        text = nullPadding + text + nullPadding;

        var patches = _patches.AddPadding(nullPadding).SplitMax(settings.PatchMargin).ToList();

        var x = 0;
        // delta keeps track of the offset between the expected and actual
        // location of the previous patch.  If there are patches expected at
        // positions 10 and 20, but the first patch was found at 12, delta is 2
        // and the second patch has an effective expected position of 22.
        var delta = 0;
        var results = new bool[patches.Count];
        foreach (var aPatch in patches)
        {
            var expectedLoc = aPatch.Start2 + delta;
            var text1 = aPatch.Diffs.Text1();
            int startLoc;
            var endLoc = -1;
            if (text1.Length > Constants.MatchMaxBits)
            {
                // patch_splitMax will only provide an oversized pattern
                // in the case of a monster delete.
                startLoc = text.FindBestMatch(text1[..Constants.MatchMaxBits], expectedLoc, match).Index;

                if (startLoc != -1)
                {
                    endLoc = text.FindBestMatch(
                        text1[^Constants.MatchMaxBits..], expectedLoc + text1.Length - Constants.MatchMaxBits, match
                        ).Index;

                    if (endLoc == -1 || startLoc >= endLoc)
                    {
                        // Can't find valid trailing context.  Drop this patch.
                        startLoc = -1;
                    }
                }
            }
            else
            {
                startLoc = text.FindBestMatch(text1, expectedLoc, match).Index;
            }
            if (startLoc == -1)
            {
                // No match found.  :(
                results[x] = false;
                // Subtract the delta for this failed patch from subsequent patches.
                delta -= aPatch.Length2 - aPatch.Length1;
            }
            else
            {
                // Found a match.  :)
                results[x] = true;
                delta = startLoc - expectedLoc;
                int actualEndLoc;
                if (endLoc == -1)
                {
                    actualEndLoc = Math.Min(startLoc + text1.Length, text.Length);
                }
                else
                {
                    actualEndLoc = Math.Min(endLoc + Constants.MatchMaxBits, text.Length);
                }
                var text2 = text[startLoc..actualEndLoc];
                if (text1 == text2)
                {
                    // Perfect match, just shove the Replacement text in.
                    text = text[..startLoc] + aPatch.Diffs.Text2()
                           + text[(startLoc + text1.Length)..];
                }
                else
                {
                    // Imperfect match.  Run a diff to get a framework of equivalent
                    // indices.
                    var diffs = Diff.Compute(text1, text2, CharacterDiffWithoutLineSpeedup).ToImmutableList();
                    if (text1.Length > Constants.MatchMaxBits
                        && diffs.Levenshtein() / (float)text1.Length
                        > settings.PatchDeleteThreshold)
                    {
                        // The end points match, but the content is unacceptably bad.
                        results[x] = false;
                    }
                    else
                    {
                        diffs = diffs.CleanupSemanticLossless().ToImmutableList();
                        var index1 = 0;
                        foreach (var aDiff in aPatch.Diffs)
                        {
                            if (aDiff.Operation != Equal)
                            {
                                var index2 = diffs.FindEquivalentLocation2(index1);
                                if (aDiff.Operation == Insert)
                                {
                                    // Insertion
                                    text = text.Insert(startLoc + index2, aDiff.Text);
                                }
                                else if (aDiff.Operation == Delete)
                                {
                                    // Deletion
                                    text = text.Remove(startLoc + index2, diffs.FindEquivalentLocation2(index1 + aDiff.Text.Length) - index2);
                                }
                            }
                            if (aDiff.Operation != Delete)
                            {
                                index1 += aDiff.Text.Length;
                            }
                        }
                    }
                }
            }
            x++;
        }
        // Strip the padding off.
        text = text.Substring(nullPadding.Length, text.Length - 2 * nullPadding.Length);
        return (text, results);
    }
}

/// <summary>
/// Preparation steps of <see cref="PatchList.Apply"/>, as in the original's patch_apply.
/// </summary>
internal static class PatchListExtensions
{
    /// <summary>
    /// Add some padding on text start and end so that edges can match something.
    /// Intended to be called only from within patch_apply.
    /// </summary>
    /// <param name="patches">The patches.</param>
    /// <param name="padding">The padding added to each side of the text.</param>
    /// <returns>The patches, shifted by the padding, with the first and last one extended into it.</returns>
    internal static IEnumerable<Patch> AddPadding(this IEnumerable<Patch> patches, string padding)
    {
        var paddingLength = padding.Length;

        var enumerator = patches.GetEnumerator();

        if (!enumerator.MoveNext())
            yield break;

        Patch current = enumerator.Current.Bump(paddingLength);
        Patch next = current;
        bool isfirst = true;
        while (true)
        {
            var hasnext = enumerator.MoveNext();
            if (hasnext)
                next = enumerator.Current.Bump(paddingLength);

            yield return (isfirst, hasnext) switch
            {
                (true, false) => current.AddPadding(padding), // list has only one patch
                (true, true) => current.AddPaddingInFront(padding),
                (false, true) => current,
                (false, false) => current.AddPaddingAtEnd(padding)
            };

            isfirst = false;
            if (!hasnext) yield break;

            current = next;
        }
    }


    /// <summary>
    /// Look through the patches and break up any which are longer than the
    /// maximum limit of the match algorithm.
    /// Intended to be called only from within patch_apply.
    ///  </summary>
    /// <param name="patches"></param>
    /// <param name="patchMargin"></param>
    internal static IEnumerable<Patch> SplitMax(this IEnumerable<Patch> patches, int patchMargin = 4)
    {
        var patchSize = Constants.MatchMaxBits;
        foreach (var patch in patches)
        {
            if (patch.Length1 <= patchSize)
            {
                yield return patch;
                continue;
            }

            var bigpatch = patch;
            // Remove the big old patch.
            (var start1, _, var start2, _, _) = bigpatch;
            var diffs = bigpatch.Diffs.ToImmutableList();

            var precontext = string.Empty;
            while (diffs.Any())
            {
                // Create one of several smaller patches.
                (int s1, int l1, int s2, int l2, List<Diff> thediffs)
                    = (start1 - precontext.Length, precontext.Length, start2 - precontext.Length, precontext.Length, new List<Diff>());

                var empty = true;

                if (precontext.Length != 0)
                {
                    thediffs.Add(Diff.Equal(precontext));
                }
                while (diffs.Any() && l1 < patchSize - patchMargin)
                {
                    var first = diffs[0];
                    var diffType = diffs[0].Operation;
                    var diffText = diffs[0].Text;

                    if (first.Operation == Insert)
                    {
                        // Insertions are harmless.
                        l2 += diffText.Length;
                        start2 += diffText.Length;
                        thediffs.Add(Diff.Insert(diffText));
                        diffs = diffs.RemoveAt(0);
                        empty = false;
                    }
                    else if (first.IsLargeDelete(2 * patchSize) && thediffs.Count == 1 && thediffs[0].Operation == Equal)
                    {
                        // This is a large deletion.  Let it pass in one chunk.
                        l1 += diffText.Length;
                        start1 += diffText.Length;
                        thediffs.Add(Diff.Delete(diffText));
                        diffs = diffs.RemoveAt(0);
                        empty = false;
                    }
                    else
                    {
                        // Deletion or equality.  Only take as much as we can stomach.
                        var cutoff = diffText[..Math.Min(diffText.Length, patchSize - l1 - patchMargin)];
                        l1 += cutoff.Length;
                        start1 += cutoff.Length;
                        if (diffType == Equal)
                        {
                            l2 += cutoff.Length;
                            start2 += cutoff.Length;
                        }
                        else
                        {
                            empty = false;
                        }
                        thediffs.Add(Diff.Create(diffType, cutoff));
                        if (cutoff == first.Text)
                        {
                            diffs = diffs.RemoveAt(0);
                        }
                        else
                        {
                            diffs = diffs.RemoveAt(0).Insert(0, first.Replace(first.Text[cutoff.Length..]));
                        }
                    }
                }
                
                // Compute the head context for the next patch.
                precontext = thediffs.Text2();
                
                // if (thediffs.Text2() != precontext) throw new E
                precontext = precontext[Math.Max(0, precontext.Length - patchMargin)..];

                // Append the end context for this patch.
                var text1 = diffs.Text1();
                var postcontext = text1.Length > patchMargin ? text1[..patchMargin] : text1;

                if (postcontext.Length != 0)
                {
                    l1 += postcontext.Length;
                    l2 += postcontext.Length;
                    var lastDiff = thediffs.Last();
                    if (thediffs.Count > 0 && lastDiff.Operation == Equal)
                        thediffs[^1] = lastDiff.Append(postcontext);
                    else
                        thediffs.Add(Diff.Equal(postcontext));
                }
                if (!empty)
                {
                    yield return new Patch(s1, l1, s2, l2, thediffs.ToImmutableArray());
                }
            }
        }
    }
}
