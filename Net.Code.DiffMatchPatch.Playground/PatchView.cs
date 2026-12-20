using System.Collections.Immutable;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>
/// The Patch tab's inputs: the patches go from <see cref="A"/> to <see cref="B"/> and are applied to <see cref="T"/>
/// (text 3, a copy of text 1 to begin with), with the granularity and thresholds the reader sets.
/// </summary>
public sealed record PatchInput(string A, string B, string T)
{
    public DiffGranularity Granularity { get; init; } = DiffGranularity.Character;

    public float MatchThreshold { get; init; } = MatchSettings.Default.MatchThreshold;

    public float DeleteThreshold { get; init; } = PatchSettings.Default.PatchDeleteThreshold;
}

/// <summary>A piece of the patched text: inside the result range of a patch, or not (<see cref="PatchIndex"/> null).</summary>
internal sealed record PatchSegment(string Text, int? PatchIndex);

/// <summary>
/// The Patch tab's view model (design D6): patches made with <see cref="Patch.Compute"/> at Character granularity, or
/// with <see cref="Patch.FromDiffs(string, IEnumerable{Diff}, int)"/> from a Word or Line diff, applied with
/// <see cref="PatchList.Apply"/>; the result split into segments by the result range of each patch.
/// </summary>
internal sealed record PatchView
{
    public bool TooLarge { get; private init; }

    public string? Message { get; private init; }

    public string PatchText { get; private init; } = string.Empty;

    public PatchApplyResult? Result { get; private init; }

    public ImmutableArray<PatchSegment> Segments { get; private init; } = [];

    public static PatchView Compute(PatchInput input)
    {
        if (Limits.TooLarge(out var message, input.A, input.B, input.T))
        {
            return new PatchView { TooLarge = true, Message = message };
        }

        var patches = input.Granularity == DiffGranularity.Character
            ? Patch.Compute(input.A, input.B, new PatchOptions { Timeout = Limits.Timeout })
            : Patch.FromDiffs(input.A, Diff.Compute(input.A, input.B, new DiffOptions { Granularity = input.Granularity, Timeout = Limits.Timeout }));
        var result = patches.Apply(
            input.T,
            MatchSettings.Default with { MatchThreshold = input.MatchThreshold },
            PatchSettings.Default with { PatchDeleteThreshold = input.DeleteThreshold });
        return new PatchView { PatchText = patches.ToText(), Result = result, Segments = Split(result) };
    }

    // Result ranges in text order; where two overlap, the later patch starts where the earlier ends.
    private static ImmutableArray<PatchSegment> Split(PatchApplyResult result)
    {
        var segments = ImmutableArray.CreateBuilder<PatchSegment>();
        var at = 0;
        foreach (var outcome in result.Patches.Where(p => p.ResultStart is not null).OrderBy(p => p.ResultStart))
        {
            var start = Math.Max(at, outcome.ResultStart!.Value);
            var end = Math.Min(result.Text.Length, outcome.ResultStart.Value + outcome.ResultLength!.Value);
            if (start > at)
            {
                segments.Add(new PatchSegment(result.Text[at..start], null));
            }

            if (end > start)
            {
                segments.Add(new PatchSegment(result.Text[start..end], outcome.PatchIndex));
                at = end;
            }
            else
            {
                at = start;
            }
        }

        if (at < result.Text.Length || segments.Count == 0)
        {
            segments.Add(new PatchSegment(result.Text[at..], null));
        }

        return segments.ToImmutable();
    }
}
