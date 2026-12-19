namespace Net.Code.DiffMatchPatch.Review;

/// <summary>
/// Lookups over the intents and the changes of a <see cref="Proposal"/>, by position in their arrays. Built once when the
/// proposal is created, never changed afterwards, and shared by every proposal derived from it by decisions.
/// </summary>
internal sealed class ProposalIndex
{
    private ProposalIndex(
        Dictionary<string, int> changeIndex,
        Dictionary<string, int> intentIndex,
        int[] changeIntent,
        int[][] intentChanges,
        int[] changeGroup,
        int[][] groupChanges,
        int[][] intentRequires,
        int[][] intentDependants)
    {
        ChangeIndex = changeIndex;
        IntentIndex = intentIndex;
        ChangeIntent = changeIntent;
        IntentChanges = intentChanges;
        ChangeGroup = changeGroup;
        GroupChanges = groupChanges;
        IntentRequires = intentRequires;
        IntentDependants = intentDependants;
    }

    /// <summary>The position of each change, by id.</summary>
    public Dictionary<string, int> ChangeIndex { get; }

    /// <summary>The position of each intent, by id.</summary>
    public Dictionary<string, int> IntentIndex { get; }

    /// <summary>The intent of each change, or -1.</summary>
    public int[] ChangeIntent { get; }

    /// <summary>The changes of each intent, in base order.</summary>
    public int[][] IntentChanges { get; }

    /// <summary>The choice group of each change, or -1.</summary>
    public int[] ChangeGroup { get; }

    /// <summary>The changes of each choice group, in base order; the groups in the base order of their first change.</summary>
    public int[][] GroupChanges { get; }

    /// <summary>The intents each intent requires.</summary>
    public int[][] IntentRequires { get; }

    /// <summary>The intents that require each intent.</summary>
    public int[][] IntentDependants { get; }

    /// <summary>Validate the ids, intents, requirements and choice keys, and build the index.</summary>
    /// <exception cref="ArgumentException">An id is not unique or unknown, the requirements form a cycle, or a choice key has one change.</exception>
    public static ProposalIndex Create(ImmutableArray<Intent> intents, ImmutableArray<ProposedChange> changes)
    {
        var intentIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < intents.Length; i++)
        {
            if (intentIndex.ContainsKey(intents[i].Id))
                throw new ArgumentException($"Two intents have the id '{intents[i].Id}'.", nameof(intents));
            intentIndex.Add(intents[i].Id, i);
        }

        var intentRequires = new int[intents.Length][];
        var dependants = Enumerable.Range(0, intents.Length).Select(_ => new List<int>()).ToArray();
        for (var i = 0; i < intents.Length; i++)
        {
            intentRequires[i] = intents[i].Requires
                .Select(required => required is not null && intentIndex.TryGetValue(required, out var r)
                    ? r
                    : throw new ArgumentException($"The intent '{intents[i].Id}' requires an unknown intent '{required}'.", nameof(intents)))
                .Distinct()
                .ToArray();
            foreach (var r in intentRequires[i])
                dependants[r].Add(i);
        }
        CheckAcyclic(intents, intentRequires);

        var changeIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        var changeIntent = new int[changes.Length];
        var intentChanges = Enumerable.Range(0, intents.Length).Select(_ => new List<int>()).ToArray();
        var changeGroup = new int[changes.Length];
        var groupIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        var groupChanges = new List<List<int>>();
        for (var c = 0; c < changes.Length; c++)
        {
            var change = changes[c];
            if (changeIndex.ContainsKey(change.Id))
                throw new ArgumentException($"Two changes have the id '{change.Id}'.", nameof(changes));
            changeIndex.Add(change.Id, c);

            changeIntent[c] = -1;
            if (change.IntentId is not null)
            {
                if (!intentIndex.TryGetValue(change.IntentId, out var i))
                    throw new ArgumentException($"The change '{change.Id}' names an unknown intent '{change.IntentId}'.", nameof(changes));
                changeIntent[c] = i;
                intentChanges[i].Add(c);
            }

            changeGroup[c] = -1;
            if (change.ChoiceKey is not null)
            {
                if (!groupIndex.TryGetValue(change.ChoiceKey, out var g))
                {
                    g = groupChanges.Count;
                    groupIndex.Add(change.ChoiceKey, g);
                    groupChanges.Add([]);
                }
                changeGroup[c] = g;
                groupChanges[g].Add(c);
            }
        }
        foreach (var members in groupChanges.Where(members => members.Count < 2))
            throw new ArgumentException($"The choice key '{changes[members[0]].ChoiceKey}' has only the change '{changes[members[0]].Id}'; a choice group needs two.", nameof(changes));

        return new ProposalIndex(
            changeIndex,
            intentIndex,
            changeIntent,
            intentChanges.Select(list => list.ToArray()).ToArray(),
            changeGroup,
            groupChanges.Select(list => list.ToArray()).ToArray(),
            intentRequires,
            dependants.Select(list => list.ToArray()).ToArray());
    }

    private static void CheckAcyclic(ImmutableArray<Intent> intents, int[][] requires)
    {
        // 0: not visited, 1: on the current path, 2: done.
        var marks = new byte[intents.Length];
        for (var i = 0; i < intents.Length; i++)
            Visit(i);

        void Visit(int i)
        {
            if (marks[i] == 2) return;
            if (marks[i] == 1)
                throw new ArgumentException($"The requirements of the intents form a cycle through '{intents[i].Id}'.", nameof(intents));
            marks[i] = 1;
            foreach (var r in requires[i])
                Visit(r);
            marks[i] = 2;
        }
    }
}
