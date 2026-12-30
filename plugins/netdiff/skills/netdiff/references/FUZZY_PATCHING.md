<!-- Generated from docs/FUZZY_PATCHING.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# Patching text that has changed

A patch does not say "replace line 12". It says "find this context, near this position, and change it". `Apply` looks for each patch's context in the text by fuzzy matching, so a patch can still be applied after other parts of the text have changed, or even when the context itself has changed a little. It then reports, per patch, whether and how it applied.

## How a patch is placed

For each patch, `Apply`:

1. Expects the context at the position the patch records, moved by the amount earlier patches made the text longer or shorter.
2. Looks for the best match of the context near that position with the [Bitap algorithm](https://en.wikipedia.org/wiki/Bitap_algorithm), which allows for errors. A match scores worse for each character that differs and for each character it lies away from the expected position.
3. Applies the patch where the score is good enough, and reports it as failed otherwise.

The Bitap algorithm matches at most 32 characters. A patch whose context and deleted text are longer is split into fragments, which are placed one by one. A deletion longer than 32 characters is matched by its first and its last 32 characters.

The resulting text is the one the original diff-match-patch's `patch_apply` gives.

## The result

`Apply` returns a `PatchApplyResult`:

| Property | Meaning |
|---|---|
| `Text` | The text with the patches applied. |
| `Patches` | One `PatchOutcome` per patch of the list, in list order. |
| `AllApplied` | `true` when every patch applied, exactly or fuzzily. `true` for an empty list. |

Each `PatchOutcome` describes one patch of your list:

| Property | Meaning |
|---|---|
| `PatchIndex` | The index of the patch in the list. |
| `Status` | `Exact`, `Fuzzy`, `Partial` or `Failed`. See [Statuses](#statuses). |
| `FailureReason` | `None` when the patch applied; otherwise `NoMatch` or `ContentMismatch`. |
| `ExpectedStart` | Where the patch was expected: its `Start2`, moved by the patches applied before it. |
| `ActualStart` | Where its text was found. `null` when it failed. |
| `Drift` | `ActualStart` minus `ExpectedStart`. `null` when it failed. |
| `MatchScore` | The Bitap score of the chosen place, from 0.0 (exact, at the expected place) up to `MatchThreshold`. `null` when it failed. |
| `EditDistance` | 0 for an exact match; for a fuzzy one, the edit distance used to place the edits (see [below](#match-score-and-edit-distance)). `null` when it failed. |
| `ResultStart`, `ResultLength` | The range of `Text` that the patch's matched text became. `null` when it failed. |
| `Fragments` | One `PatchFragmentOutcome` per fragment, with the same values; one entry for a patch that was not split. |

All positions are 0-based UTF-16 offsets. `ExpectedStart` and `ActualStart` are offsets in the working text: the input with the earlier patches applied. `ResultStart` is an offset in the final `Text`, adjusted for the edits of later patches.

For a patch that was split, `ActualStart` is that of its first applied fragment, and the result range covers the ranges of all its applied fragments. A patch whose context alone is longer than 32 characters and that changes nothing has no fragments: it is `Exact`, and its `ActualStart`, `Drift`, `MatchScore`, `EditDistance` and result range are `null`.

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute("Hello world.", "Hello brave world.");

// Someone added a word in front of the text.
var result = patches.Apply("Preface. Hello world.");
var outcome = result.Patches[0];

Console.WriteLine(result.Text); // Preface. Hello brave world.
Console.WriteLine(outcome.Status); // Exact
Console.WriteLine(outcome.ExpectedStart); // 0
Console.WriteLine(outcome.ActualStart); // 9
Console.WriteLine(outcome.Drift); // 9
Console.WriteLine(outcome.EditDistance); // 0
Console.WriteLine(result.Text.Substring(outcome.ResultStart!.Value, outcome.ResultLength!.Value)); // Hello brave world.
```

## Statuses

| Status | Meaning |
|---|---|
| `Exact` | Every fragment applied, and the text the patch expects (its context and deletions) was found unchanged. It may have been found away from the expected place: see `Drift`. |
| `Fuzzy` | Every fragment applied, and at least one was applied to text that differs from what the patch expects. |
| `Partial` | The patch was split into fragments and some, but not all, applied. |
| `Failed` | Nothing of the patch applied. |

Exact and fuzzy are about the content of the matched text, not its place. A patch found unchanged 9 characters further on is `Exact` with a `Drift` of 9.

A patch can only be `Partial` when it was split, so when its context and deletions are longer than 32 characters. `FailureReason` gives the reason of its first failed fragment: `NoMatch` when no place scored within `MatchThreshold`, or `ContentMismatch` when the two ends of a large deletion were found but the text between them differs too much from the text to delete (see `PatchDeleteThreshold` below).

A program that reviews patches handles each status:

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute(
    "The quick brown fox jumps over the lazy dog.",
    "That quick brown fox jumped over a lazy dog.");

var result = patches.Apply("The quick red rabbit jumps over the tired tiger.");
Console.WriteLine(result.Text); // That quick red rabbit jumped over a tired tiger.

foreach (var outcome in result.Patches)
{
    var message = outcome.Status switch
    {
        PatchApplyStatus.Exact => $"applied at {outcome.ActualStart}",
        PatchApplyStatus.Fuzzy => $"applied at {outcome.ActualStart}, edit distance {outcome.EditDistance}",
        PatchApplyStatus.Partial => $"partly applied: {outcome.FailureReason}",
        PatchApplyStatus.Failed => $"not applied: {outcome.FailureReason}",
        _ => throw new InvalidOperationException(),
    };
    Console.WriteLine($"Patch {outcome.PatchIndex}: {message}");
}
// Patch 0: applied at 0, edit distance 1
// Patch 1: applied at 22, edit distance 3
```

## Match score and edit distance

`MatchScore` combines how many characters differ and how far the match lies from the expected place. 0.0 is an exact match at the expected place; a match is accepted up to `MatchThreshold`. For a large deletion, whose ends are matched separately, it is the higher of the two scores. A patch's score is the highest score of its fragments.

`EditDistance` is 0 when the patch's text was found unchanged. For a fuzzy match it is the Levenshtein distance that `Apply` computes to place the edits: between the patch's text and the text of the same length at the match. That text can include characters outside the true match, so the value can be higher than the smallest number of edits between the two. A patch's edit distance is the sum over its fragments.

## Padding

To give patches at the start and end of the text context to match, `Apply` adds a few characters of padding around the text internally. No reported value includes them. A patch near the start of the text whose own text is found unchanged is `Exact`, even where the original's `patch_apply` takes its path for imperfect matches because the padded context does not match. The text and which fragments apply are the same.

## Settings

`MatchSettings` sets how loose the match may be:

| Setting | Default | Meaning |
|---|---|---|
| `MatchThreshold` | 0.5 | The worst score that still counts as a match, from 0.0 (only an exact match at the expected position) to 1.0 (almost anything). |
| `MatchDistance` | 1000 | How fast distance from the expected position adds to the score. A match this many characters away adds 1.0. 0 accepts only the expected position. |

`PatchSettings` sets how patches are prepared for matching:

| Setting | Default | Meaning |
|---|---|---|
| `PatchDeleteThreshold` | 0.5 | For patches that delete more than 32 characters. Their context is matched by its ends only, so `Apply` also compares the text to delete with what the patch expects, and refuses the patch when they differ by more than this fraction. |
| `PatchMargin` | 4 | The number of characters of context kept when `Apply` splits a patch that is too long to match in one piece, and the length of the padding it adds around the text so that patches at its start and end have context too. Use the same value as when the patches were made. Must be less than 16. |

`MatchSettings.Default` and `PatchSettings.Default` hold the defaults. `Apply` throws an `ArgumentOutOfRangeException` for a threshold outside [0, 1], a negative distance, or a margin that is negative or 16 or more. With a margin of 16 or more, splitting a long patch makes no progress, and the original's `patch_apply` does not return.

Pass the settings to `Apply`:

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute(
    "The quick brown fox jumps over the lazy dog.",
    "The quick brown fox leaps over the lazy dog.");

// The text around the change has been edited too: "fox" became "fax".
var changed = "The quick brown fax jumps over the lazy dog.";

var loose = patches.Apply(changed);
Console.WriteLine(loose.Text); // The quick brown fax leaps over the lazy dog.
Console.WriteLine(loose.Patches[0].Status); // Fuzzy

var exact = new MatchSettings(MatchThreshold: 0f, MatchDistance: 1000);
var strict = patches.Apply(changed, exact);
Console.WriteLine(strict.Text); // The quick brown fax jumps over the lazy dog.
Console.WriteLine(strict.Patches[0].Status); // Failed
Console.WriteLine(strict.Patches[0].FailureReason); // NoMatch
```

## When a patch does not apply

A patch that does not apply leaves the text as it was at that place. The patches after it are still tried. `Apply` never throws because a patch did not match; check the outcomes to find out which changes were lost.

## Finding a pattern

`Match.Find(text, pattern, expectedLocation)` is the fuzzy search `Apply` uses, the original's `match_main`: the best place of a pattern of at most 32 characters, near the place it is expected, with errors allowed up to the `MatchSettings` threshold. It returns a `MatchResult` with the `Index` and the `Score` (0 is a perfect match), or `null` when no place is close enough:

```csharp
using Net.Code.DiffMatchPatch;

var match = Match.Find("The quick brown fox jumps over the lazy dog.", "quikc brown", 0);

Console.WriteLine(match?.Index); // 4
Console.WriteLine(Match.Find("The quick brown fox", "purple", 0) is null); // True
```
