#!/usr/bin/env bash
# Builds the documentation site: publishes the playground (openspec/changes/add-playground) into <output>/playground,
# then builds the pages from docs/ with Net.Code.DiffMatchPatch.Site, which checks every link, including the links into
# the playground. Fails when the publish or a link fails. Needs no workload (the playground links no native code).
# Usage, from the repository root:
#
#   tools/build-site.sh [output folder, default _site]
set -euo pipefail

output="${1:-_site}"
mkdir -p "$output"

# The playground: the Blazor WebAssembly app, published into <output>/playground. Its base href is relative, so it
# works under any path.
publish=$(mktemp -d)
dotnet publish Net.Code.DiffMatchPatch.Playground/Net.Code.DiffMatchPatch.Playground.csproj -c Release -v q -nologo --output "$publish"
rm -rf "$output/playground"
mv "$publish/wwwroot" "$output/playground"
rm -rf "$publish"

dotnet run --project Net.Code.DiffMatchPatch.Site/Net.Code.DiffMatchPatch.Site.csproj -c Release -- docs "$output" --keep playground
