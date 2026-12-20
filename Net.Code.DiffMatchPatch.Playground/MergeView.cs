using System.Collections.Immutable;

namespace Net.Code.DiffMatchPatch.Playground;

/// <summary>How the reader resolves a conflict.</summary>
public enum ConflictChoice
{
    Ours,
    Theirs,
    OursThenTheirs,
    TheirsThenOurs,

    /// <summary>The text the reader typed.</summary>
    Text,
}

/// <summary>A conflict's resolution: a choice, and for <see cref="ConflictChoice.Text"/> the typed text.</summary>
public sealed record ConflictResolution(ConflictChoice Choice, string Text = "");

/// <summary>
/// The Merge tab's inputs: base, ours and theirs, the options, and the resolutions by conflict index (the conflict's
/// place in <see cref="MergeResult.Conflicts"/>).
/// </summary>
public sealed record MergeInput(string Base, string Ours, string Theirs)
{
    public DiffGranularity Granularity { get; init; } = new MergeOptions().Granularity;

    public bool AdjacentChangesConflict { get; init; } = new MergeOptions().AdjacentChangesConflict;

    public ImmutableDictionary<int, ConflictResolution> Resolutions { get; init; } = ImmutableDictionary<int, ConflictResolution>.Empty;
}

/// <summary>
/// The Merge tab's view model (design D6): the regions of <see cref="Merge.Compute"/> in base order, and the merged text
/// from <see cref="MergeResult.Resolve"/> once every conflict is resolved; null while one is open.
/// </summary>
internal sealed record MergeView
{
    public bool TooLarge { get; private init; }

    public string? Message { get; private init; }

    public MergeResult? Result { get; private init; }

    /// <summary>The merged text, or null while a conflict is open.</summary>
    public string? Merged { get; private init; }

    public int OpenConflicts { get; private init; }

    public ImmutableDictionary<int, ConflictResolution> Resolutions { get; private init; } = ImmutableDictionary<int, ConflictResolution>.Empty;

    /// <summary>The index of a conflict region in <see cref="MergeResult.Conflicts"/>, or -1.</summary>
    public int ConflictIndex(MergeRegion region) => Result?.Conflicts.IndexOf(region, ReferenceEqualityComparer.Instance) ?? -1;

    public static MergeView Compute(MergeInput input)
    {
        if (Limits.TooLarge(out var message, input.Base, input.Ours, input.Theirs))
        {
            return new MergeView { TooLarge = true, Message = message };
        }

        var result = Merge.Compute(input.Base, input.Ours, input.Theirs, new MergeOptions
        {
            Granularity = input.Granularity,
            AdjacentChangesConflict = input.AdjacentChangesConflict,
        });
        var resolutions = input.Resolutions.Where(pair => pair.Key >= 0 && pair.Key < result.Conflicts.Length).ToImmutableDictionary();
        var open = result.Conflicts.Length - resolutions.Count;
        string? merged = null;
        if (open == 0)
        {
            merged = result.Resolve(region => Resolve(region, resolutions[result.Conflicts.IndexOf(region, ReferenceEqualityComparer.Instance)]));
        }

        return new MergeView { Result = result, Merged = merged, OpenConflicts = open, Resolutions = resolutions };
    }

    private static string Resolve(MergeRegion region, ConflictResolution resolution) => resolution.Choice switch
    {
        ConflictChoice.Ours => region.OursText,
        ConflictChoice.Theirs => region.TheirsText,
        ConflictChoice.OursThenTheirs => region.OursText + region.TheirsText,
        ConflictChoice.TheirsThenOurs => region.TheirsText + region.OursText,
        _ => resolution.Text,
    };
}
