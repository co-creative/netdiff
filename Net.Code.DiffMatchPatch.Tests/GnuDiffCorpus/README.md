# GNU diff corpus

Input pairs (`<name>.old`, `<name>.new`) and the unified diffs GNU diff wrote for them (`<name>.U<n>.diff`).
`cases.txt` lists each case with its number of context lines. `UnifiedDiffTests.HunkHeadersMatchGnuDiff` checks that
`UnifiedDiff.Create(old, new, new UnifiedDiffOptions { ContextLines = n }).ToText("old", "new")` gives the same text.

The expected outputs come from GNU diffutils 3.12 (`/usr/bin/diff` in Git Bash). Never edit them by hand. To regenerate
them, run this in Git Bash from this folder (diff exits with 1 when the files differ):

```sh
while read name n; do
  diff -U"$n" --label old --label new "$name.old" "$name.new" > "$name.U$n.diff"
  [ $? -le 1 ] || echo "diff failed for $name"
done < cases.txt
```

The files are checked in byte for byte (`.gitattributes` turns off line-ending conversion here), so CRLF input and
missing final newlines survive a checkout. Each input pair has a unique minimal line diff, so GNU diff and the
library's Myers line diff align the lines the same way.
