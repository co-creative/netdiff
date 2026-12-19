namespace Net.Code.DiffMatchPatch;

/// <summary>
/// The cleanup <see cref="Diff.Compute"/> runs on the diff before it returns it.
/// </summary>
public enum DiffCleanup
{
    /// <summary>No cleanup: the minimal diff. The default.</summary>
    None,

    /// <summary>
    /// Remove short coincidental equalities so the diff is easier to read,
    /// as <see cref="DiffList.MakeHumanReadable"/> does. For <see cref="DiffGranularity.Word"/> and
    /// <see cref="DiffGranularity.Line"/> it works on tokens and does not shift edits to word boundaries,
    /// since every edit already starts and ends on a token boundary.
    /// </summary>
    Semantic,

    /// <summary>
    /// Merge edits separated by short equalities when that makes the diff cheaper to process,
    /// as <see cref="DiffList.OptimizeForMachineProcessing"/> does, with <see cref="DiffOptions.EditCost"/>
    /// (in tokens for <see cref="DiffGranularity.Word"/> and <see cref="DiffGranularity.Line"/>).
    /// </summary>
    Efficiency,
}
