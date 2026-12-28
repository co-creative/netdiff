#!/usr/bin/env bash
# The checks of this repository that the library kit's CI does not run; ci.yml and release.yml run it after the build
# and the tests (see the kit's RELEASING.md). Run it from the repository root: bash tools/ci-extra.sh
set -euo pipefail

# The tests against the library's netstandard2.1 build (the playground tests are left out: see the test project).
dotnet test --project Net.Code.DiffMatchPatch.Tests/Net.Code.DiffMatchPatch.Tests.csproj -c Release -p:LibraryTargetFramework=netstandard2.1

# Native AOT: publishing fails on any trim or AOT warning, and the program runs the library's main paths.
dotnet publish Net.Code.DiffMatchPatch.AotSmokeTest/Net.Code.DiffMatchPatch.AotSmokeTest.csproj -c Release -o aot
./aot/Net.Code.DiffMatchPatch.AotSmokeTest

# The netdiff tool as a person gets it: packed, installed from a local feed and run from another folder. Its page needs
# the static files in the package (openspec/changes/archive/2026-12-28-add-review-app, design D1).
work=$(mktemp -d)
page=
# Leave the folder and wait for the page to stop first: Windows does not delete a folder that is in use.
trap 'cd /; [ -z "$page" ] || { kill "$page"; wait "$page"; } 2>/dev/null || true; rm -rf "$work"' EXIT
dotnet pack Net.Code.DiffMatchPatch.Tool/Net.Code.DiffMatchPatch.Tool.csproj -c Release -o "$work/feed"
printf '<configuration><packageSources><clear /><add key="local" value="feed" /></packageSources></configuration>' > "$work/nuget.config"
cd "$work"
# A cache of its own: the version is the same as that of an earlier build.
NUGET_PACKAGES="$work/cache" dotnet tool install Net.Code.DiffMatchPatch.Tool --tool-path tool --configfile nuget.config
printf 'The Buyer pays.\n' > a.md
printf 'The Customer pays.\n' > b.md
./tool/netdiff review a.md b.md --no-open > page.log &
page=$!
for _ in $(seq 100); do
  address=$(sed -n 's/.* at \(http:.*\)$/\1/p' page.log | tr -d '\r')
  [ -z "$address" ] || break
  sleep 0.1
done
[ -n "$address" ] || { echo "netdiff review printed no address" >&2; exit 1; }
curl -sSf "$address" | grep -q '<title>a.md'
for file in app.css app.js _content/Net.Code.DiffMatchPatch.Components/review.css _content/Net.Code.DiffMatchPatch.Components/review.js _framework/blazor.web.js; do
  curl -sSf -o /dev/null "$address$file"
done
# One change to decide: exit code 1, and the change in the JSON.
status=0
./tool/netdiff show a.md --json > report.json || status=$?
[ "$status" -eq 1 ] && grep -q '"new": "Customer"' report.json
# An agent's edits from standard input, and the MCP server: it answers on standard output with nothing but the protocol.
printf 'The Buyer signs.\n' > c.md
printf '{"intents":[{"id":"i1","description":"Rename"}],"edits":[{"intentId":"i1","find":"Buyer","replace":"Customer"}]}' | ./tool/netdiff propose c.md --as ci > /dev/null
grep -q '"producer":"ci"' c.md.proposal.json
{
  printf '%s\n' '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"ci","version":"1"}}}'
  printf '%s\n' '{"jsonrpc":"2.0","method":"notifications/initialized"}'
  printf '%s\n' '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"status","arguments":{"document":"c.md"}}}'
  sleep 5
} | ./tool/netdiff mcp > mcp.log
grep '"id":2' mcp.log | grep -q '"pending":1'
if grep -qv '^{"' mcp.log; then echo "netdiff mcp wrote something else than the protocol" >&2; exit 1; fi
echo "The netdiff tool installs, serves its page, reports, and answers an agent."
