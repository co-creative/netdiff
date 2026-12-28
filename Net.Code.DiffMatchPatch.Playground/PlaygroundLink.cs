using System.Collections.Immutable;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using Net.Code.DiffMatchPatch.Components;
using Net.Code.DiffMatchPatch.Review;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>The playground's two modes (design D1).</summary>
internal enum PlaygroundMode
{
    Visual,
    Code,
}

/// <summary>
/// What the playground shows: the mode, the Visual tab, and each tab's inputs. Only the shown mode and tab go into the
/// address; the others keep their inputs while the page is open.
/// </summary>
internal sealed record PlaygroundState(
    PlaygroundMode Mode,
    VisualTab Tab,
    CodeState Code,
    DiffInput Diff,
    PatchInput Patch,
    MergeInput Merge,
    ReviewInput Review)
{
    /// <summary>The Visual mode's Diff tab, every tab and the Code mode on its default sample.</summary>
    public static PlaygroundState Default => new(
        PlaygroundMode.Visual,
        VisualTab.Diff,
        new CodeState(Samples.Default.Name, Samples.Default.Code),
        DefaultDiff,
        DefaultPatch,
        DefaultMerge,
        DefaultReview);

    internal static DiffInput DefaultDiff => FromSample(Samples.DefaultFor(VisualTab.Diff), static s => new DiffInput(s.A, s.B));

    internal static PatchInput DefaultPatch => FromSample(Samples.DefaultFor(VisualTab.Patch), static s => new PatchInput(s.A, s.B, s.C));

    internal static ReviewInput DefaultReview => FromSample(Samples.DefaultFor(VisualTab.Review), ReviewInput.From);

    internal static MergeInput DefaultMerge => FromSample(Samples.DefaultFor(VisualTab.Merge), static s => new MergeInput(s.A, s.B, s.C));

    private static T FromSample<T>(VisualSample sample, Func<VisualSample, T> create) => create(sample);
}

/// <summary>
/// The playground's state in its address (design D10). Code mode: <c>?mode=code&amp;sample=…</c> while the code is an
/// unchanged sample, else <c>?mode=code&amp;code=…</c> (<c>code=</c> alone opens the Code mode too: the site's "Try it"
/// links). Visual mode: <c>tab=</c> (omitted for Diff), then <c>sample=</c> for an unchanged sample (nothing for the tab's default sample) or the tab's texts,
/// then the options that differ from their defaults. Texts are UTF-8, raw deflate, base64url. Unknown parameters are
/// ignored; a text that cannot be decoded or a sample that does not exist opens the default.
/// </summary>
internal static class PlaygroundLink
{
    /// <summary>Links longer than this are cut by some chat tools and servers; the page warns.</summary>
    public const int LongLink = 8000;

    private static readonly string[] Granularities = ["character", "word", "line"];
    private static readonly string[] Cleanups = ["none", "semantic", "efficiency"];
    private static readonly string[] Tabs = ["diff", "patch", "merge", "review"];
    private static readonly string[] Choices = ["o", "t", "ot", "to", "x"];

    // ReviewActionKind, in order.
    private static readonly string[] Actions = ["a", "r", "m", "o", "c", "ai", "ri", "oi", "s", "f", "b", "g", "au", "ru", "ou", "rr", "wr"];

    public static bool IsLong(string query) => query.Length > LongLink;

    public static string ToQuery(PlaygroundState state)
    {
        var query = new List<string>();
        if (state.Mode == PlaygroundMode.Code)
        {
            query.Add("mode=code");
            var sample = Samples.Find(state.Code.Sample);
            query.Add(sample is not null && sample.Code == Samples.Normalize(state.Code.Code)
                ? "sample=" + Uri.EscapeDataString(sample.Name)
                : "code=" + Encode(state.Code.Code));
            return Join(query);
        }

        if (state.Tab != VisualTab.Diff)
        {
            query.Add("tab=" + Tabs[(int)state.Tab]);
        }

        switch (state.Tab)
        {
            case VisualTab.Diff:
                Texts(query, VisualTab.Diff, ("a", state.Diff.A), ("b", state.Diff.B));
                Option(query, "g", state.Diff.Granularity, DiffGranularity.Character, Granularities);
                Option(query, "c", state.Diff.Cleanup, DiffCleanup.Semantic, Cleanups);
                break;
            case VisualTab.Patch:
                Texts(query, VisualTab.Patch, ("a", state.Patch.A), ("b", state.Patch.B), ("t", state.Patch.T));
                Option(query, "g", state.Patch.Granularity, DiffGranularity.Character, Granularities);
                Number(query, "mt", state.Patch.MatchThreshold, MatchSettings.Default.MatchThreshold);
                Number(query, "dt", state.Patch.DeleteThreshold, PatchSettings.Default.PatchDeleteThreshold);
                break;
            case VisualTab.Merge:
                var merge = state.Merge;
                Texts(query, VisualTab.Merge, ("base", merge.Base), ("ours", merge.Ours), ("theirs", merge.Theirs));
                Option(query, "g", merge.Granularity, DiffGranularity.Line, Granularities);
                if (!merge.AdjacentChangesConflict)
                {
                    query.Add("adj=0");
                }

                if (!merge.Resolutions.IsEmpty)
                {
                    var ordered = merge.Resolutions.OrderBy(pair => pair.Key).ToList();
                    query.Add("r=" + string.Join(',', ordered.Select(pair => string.Create(CultureInfo.InvariantCulture, $"{pair.Key}:{Choices[(int)pair.Value.Choice]}"))));
                    query.AddRange(ordered.Where(pair => pair.Value.Choice == ConflictChoice.Text)
                        .Select(pair => string.Create(CultureInfo.InvariantCulture, $"r{pair.Key}={Encode(pair.Value.Text)}")));
                }

                break;
            case VisualTab.Review:
                WriteReview(query, state.Review);
                break;
        }

        return Join(query);
    }

    private static void WriteReview(List<string> query, ReviewInput review)
    {
        // A scenario's brief is its default (review-tab-walkthrough, design D5).
        var defaults = ReviewInput.From(new VisualSample(VisualTab.Review, string.Empty, string.Empty, review.Base, review.Edits));
        Texts(query, VisualTab.Review, ("base", review.Base), ("edits", review.Edits));
        if (review.WhitespaceNormalization != defaults.WhitespaceNormalization)
        {
            query.Add("ws=" + (review.WhitespaceNormalization ? "1" : "0"));
        }

        if (review.Fuzzy != defaults.Fuzzy)
        {
            query.Add("fuzzy=" + (review.Fuzzy ? "1" : "0"));
        }

        if (review.FuzzyThreshold != defaults.FuzzyThreshold)
        {
            query.Add("ft=" + review.FuzzyThreshold.ToString("R", CultureInfo.InvariantCulture));
        }

        Ranges(query, "protect", review.Protect, defaults.Protect);
        Ranges(query, "scope", review.Scope, defaults.Scope);
        if (!review.Preserve.SequenceEqual(defaults.Preserve))
        {
            // One pattern per line, name and expression separated by a tab; a name has neither.
            query.Add("p=" + Encode(string.Join("\n", review.Preserve.Select(p => p.Name.Replace('\t', ' ').Replace('\n', ' ') + "\t" + p.Pattern.Replace('\n', ' ')))));
        }

        if (!review.Actions.IsEmpty)
        {
            query.Add("d=" + string.Join(',', review.Actions.Select(a => Actions[(int)a.Kind] + ":" + Uri.EscapeDataString(a.Id))));
            query.AddRange(review.Actions
                .Select((action, index) => (action, index))
                .Where(x => ReviewAction.HasText(x.action.Kind))
                .Select(x => string.Create(CultureInfo.InvariantCulture, $"d{x.index}={Encode(x.action.Text)}")));
        }

        if (review.Applied)
        {
            query.Add("applied=1");
        }
    }

    private static void Ranges(List<string> query, string name, ImmutableArray<TextRange> ranges, ImmutableArray<TextRange> defaults)
    {
        if (!ranges.SequenceEqual(defaults))
        {
            query.Add(name + "=" + string.Join(',', ranges.Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.Start}+{r.Length}"))));
        }
    }

    public static PlaygroundState Parse(string? query)
    {
        var values = Values(query);
        var state = PlaygroundState.Default;
        values.TryGetValue("sample", out var sampleName);

        if (values.TryGetValue("mode", out var mode) ? mode == "code" : values.ContainsKey("code"))
        {
            var code = Samples.Find(sampleName) is { } sample
                ? new CodeState(sample.Name, sample.Code)
                : values.TryGetValue("code", out var encoded) && TryDecode(encoded, out var text) && text.Length > 0
                    ? new CodeState(Samples.Matching(text)?.Name, Samples.Normalize(text))
                    : state.Code;
            return state with { Mode = PlaygroundMode.Code, Code = code };
        }

        var tab = values.TryGetValue("tab", out var tabName) && Array.IndexOf(Tabs, tabName) is var t and >= 0 ? (VisualTab)t : VisualTab.Diff;
        state = state with { Tab = tab };
        var visual = Samples.FindVisual(tab, sampleName);
        switch (tab)
        {
            case VisualTab.Diff:
                var diff = visual is not null ? new DiffInput(visual.A, visual.B)
                    : TryTexts(values, out var d, "a", "b") ? new DiffInput(d[0], d[1])
                    : PlaygroundState.DefaultDiff;
                return state with
                {
                    Diff = diff with
                    {
                        Granularity = Read(values, "g", Granularities, diff.Granularity),
                        Cleanup = Read(values, "c", Cleanups, diff.Cleanup),
                    },
                };
            case VisualTab.Patch:
                var patch = visual is not null ? new PatchInput(visual.A, visual.B, visual.C)
                    : TryTexts(values, out var p, "a", "b", "t") ? new PatchInput(p[0], p[1], p[2])
                    : PlaygroundState.DefaultPatch;
                return state with
                {
                    Patch = patch with
                    {
                        Granularity = Read(values, "g", Granularities, patch.Granularity),
                        MatchThreshold = ReadNumber(values, "mt", patch.MatchThreshold),
                        DeleteThreshold = ReadNumber(values, "dt", patch.DeleteThreshold),
                    },
                };
            case VisualTab.Merge:
                var merge = visual is not null ? new MergeInput(visual.A, visual.B, visual.C)
                    : TryTexts(values, out var m, "base", "ours", "theirs") ? new MergeInput(m[0], m[1], m[2])
                    : PlaygroundState.DefaultMerge;
                return state with
                {
                    Merge = merge with
                    {
                        Granularity = Read(values, "g", Granularities, merge.Granularity),
                        AdjacentChangesConflict = !(values.TryGetValue("adj", out var adjacent) && adjacent == "0"),
                        Resolutions = ReadResolutions(values),
                    },
                };
            case VisualTab.Review:
                var review = visual is not null ? ReviewInput.From(visual)
                    : TryTexts(values, out var r, "base", "edits") ? ReviewInput.From(new VisualSample(tab, string.Empty, string.Empty, r[0], r[1]))
                    : PlaygroundState.DefaultReview;
                return state with
                {
                    Review = review with
                    {
                        WhitespaceNormalization = Flag(values, "ws", review.WhitespaceNormalization),
                        Fuzzy = Flag(values, "fuzzy", review.Fuzzy),
                        FuzzyThreshold = values.TryGetValue("ft", out var ft)
                            && double.TryParse(ft, NumberStyles.Float, CultureInfo.InvariantCulture, out var threshold) && threshold is >= 0 and <= 1
                                ? threshold
                                : review.FuzzyThreshold,
                        Protect = values.ContainsKey("protect") ? ReadRanges(values, "protect") : review.Protect,
                        Scope = values.ContainsKey("scope") ? ReadRanges(values, "scope") : review.Scope,
                        Preserve = values.ContainsKey("p") ? ReadPreserve(values) : review.Preserve,
                        Actions = ReadActions(values),
                        Applied = Flag(values, "applied", false),
                    },
                };
            default:
                return state;
        }
    }

    private static bool Flag(Dictionary<string, string> values, string name, bool fallback)
        => values.TryGetValue(name, out var value) ? value switch { "1" => true, "0" => false, _ => fallback } : fallback;

    private static ImmutableArray<TextRange> ReadRanges(Dictionary<string, string> values, string name)
    {
        if (!values.TryGetValue(name, out var list))
        {
            return [];
        }

        var ranges = ImmutableArray.CreateBuilder<TextRange>();
        foreach (var item in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split('+');
            if (parts.Length == 2
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var start)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var length))
            {
                ranges.Add(new TextRange(start, length));
            }
        }

        return ranges.ToImmutable();
    }

    private static ImmutableArray<PreserveInput> ReadPreserve(Dictionary<string, string> values)
        => values.TryGetValue("p", out var encoded) && TryDecode(encoded, out var text)
            ? [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split('\t', 2))
                .Where(parts => parts.Length == 2)
                .Select(parts => new PreserveInput(parts[0], parts[1]))]
            : [];

    private static ImmutableArray<ReviewAction> ReadActions(Dictionary<string, string> values)
    {
        if (!values.TryGetValue("d", out var list))
        {
            return [];
        }

        var actions = ImmutableArray.CreateBuilder<ReviewAction>();
        foreach (var item in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = item.IndexOf(':');
            if (separator <= 0 || Array.IndexOf(Actions, item[..separator]) is not (var kind and >= 0) || separator == item.Length - 1)
            {
                continue;
            }

            var id = Uri.UnescapeDataString(item[(separator + 1)..]);
            if (!ReviewAction.HasText((ReviewActionKind)kind))
            {
                actions.Add(new ReviewAction((ReviewActionKind)kind, id));
            }
            else if (values.TryGetValue("d" + actions.Count.ToString(CultureInfo.InvariantCulture), out var encoded) && TryDecode(encoded, out var text))
            {
                actions.Add(new ReviewAction((ReviewActionKind)kind, id, text));
            }
        }

        return actions.ToImmutable();
    }

    /// <summary>UTF-8, raw deflate, base64url without padding.</summary>
    public static string Encode(string text)
    {
        using var buffer = new MemoryStream();
        using (var deflate = new DeflateStream(buffer, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflate.Write(Encoding.UTF8.GetBytes(text));
        }

        return Convert.ToBase64String(buffer.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool TryDecode(string encoded, out string text)
    {
        text = string.Empty;
        try
        {
            var base64 = encoded.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
            using var deflate = new DeflateStream(new MemoryStream(Convert.FromBase64String(base64)), CompressionMode.Decompress);
            using var reader = new StreamReader(deflate, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true));
            text = reader.ReadToEnd();
            return true;
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or DecoderFallbackException)
        {
            return false;
        }
    }

    private static string Join(List<string> query) => query.Count == 0 ? string.Empty : "?" + string.Join('&', query);

    // The sample's name when the texts are an unchanged sample of the tab, else every text.
    private static void Texts(List<string> query, VisualTab tab, params (string Name, string Text)[] texts)
    {
        var sample = Samples.VisualFor(tab).FirstOrDefault(s => texts.Select(t => t.Text).SequenceEqual(new[] { s.A, s.B, s.C }.Take(texts.Length)));
        if (sample is not null)
        {
            // The tab's default sample is what the tab opens with: no parameter needed.
            if (sample != Samples.DefaultFor(tab))
            {
                query.Add("sample=" + Uri.EscapeDataString(sample.Name));
            }

            return;
        }

        query.AddRange(texts.Select(t => t.Name + "=" + Encode(t.Text)));
    }

    private static void Option<T>(List<string> query, string name, T value, T defaultValue, string[] names)
        where T : struct, Enum
    {
        if (!EqualityComparer<T>.Default.Equals(value, defaultValue))
        {
            query.Add(name + "=" + names[Convert.ToInt32(value, CultureInfo.InvariantCulture)]);
        }
    }

    private static void Number(List<string> query, string name, float value, float defaultValue)
    {
        if (value != defaultValue)
        {
            query.Add(name + "=" + value.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    private static Dictionary<string, string> Values(string? query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in (query ?? string.Empty).TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                values.TryAdd(pair[..separator], Uri.UnescapeDataString(pair[(separator + 1)..]));
            }
        }

        return values;
    }

    private static bool TryTexts(Dictionary<string, string> values, out string[] texts, params string[] names)
    {
        texts = new string[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            if (!values.TryGetValue(names[i], out var encoded) || !TryDecode(encoded, out texts[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static T Read<T>(Dictionary<string, string> values, string name, string[] names, T fallback)
        where T : struct, Enum
        => values.TryGetValue(name, out var value) && Array.IndexOf(names, value) is var i and >= 0 ? (T)Enum.ToObject(typeof(T), i) : fallback;

    private static float ReadNumber(Dictionary<string, string> values, string name, float fallback)
        => values.TryGetValue(name, out var value)
            && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number is >= 0 and <= 1
                ? number
                : fallback;

    private static ImmutableDictionary<int, ConflictResolution> ReadResolutions(Dictionary<string, string> values)
    {
        var resolutions = ImmutableDictionary.CreateBuilder<int, ConflictResolution>();
        if (!values.TryGetValue("r", out var list))
        {
            return resolutions.ToImmutable();
        }

        foreach (var item in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split(':');
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                || Array.IndexOf(Choices, parts[1]) is not (var choice and >= 0))
            {
                continue;
            }

            if ((ConflictChoice)choice != ConflictChoice.Text)
            {
                resolutions[index] = new ConflictResolution((ConflictChoice)choice);
            }
            else if (values.TryGetValue("r" + parts[0], out var encoded) && TryDecode(encoded, out var text))
            {
                resolutions[index] = new ConflictResolution(ConflictChoice.Text, text);
            }
        }

        return resolutions.ToImmutable();
    }
}
