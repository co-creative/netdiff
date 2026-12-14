# Patching text that has changed

A patch does not say "replace line 12". It says "find this context, near this position, and change it". `Apply` looks for each patch's context in the text by fuzzy matching, so a patch can still be applied after other parts of the text have changed, or even when the context itself has changed a little.

## How a patch is placed

For each patch, `Apply`:

1. Expects the context at the position the patch records, moved by the amount earlier patches made the text longer or shorter.
2. Looks for the best match of the context near that position with the [Bitap algorithm](https://en.wikipedia.org/wiki/Bitap_algorithm), which allows for errors. A match scores worse for each character that differs and for each character it lies away from the expected position.
3. Applies the patch where the score is good enough, and reports `false` for it otherwise.

Context longer than 32 characters is matched by its first and its last 32 characters.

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
| `PatchMargin` | 4 | The number of characters of context kept when `Apply` splits a patch that is too long to match in one piece, and the length of the padding it adds around the text so that patches at its start and end have context too. Use the same value as when the patches were made. |

Pass the settings to `Apply`:

```csharp
using Net.Code.DiffMatchPatch;

var patches = Patch.Compute(
    "The quick brown fox jumps over the lazy dog.",
    "The quick brown fox leaps over the lazy dog.");

// The text around the change has been edited too: "fox" became "fax".
var changed = "The quick brown fax jumps over the lazy dog.";

var (loose, looseApplied) = patches.Apply(changed);
Console.WriteLine(loose); // The quick brown fax leaps over the lazy dog.
Console.WriteLine(looseApplied[0]); // True

var exact = new MatchSettings(MatchThreshold: 0f, MatchDistance: 1000);
var (strict, strictApplied) = patches.Apply(changed, exact);
Console.WriteLine(strict); // The quick brown fax jumps over the lazy dog.
Console.WriteLine(strictApplied[0]); // False
```

## When a patch does not apply

A patch that does not apply leaves the text as it was at that place. The patches after it are still tried. `Apply` never throws because a patch did not match; check the returned array to find out which changes were lost.
