#!/usr/bin/env bash
# The checks of this repository that the library kit's CI does not run; ci.yml and release.yml run it after the build
# and the tests (see the kit's RELEASING.md). Run it from the repository root: bash tools/ci-extra.sh
set -euo pipefail

# The tests against the library's netstandard2.1 build (the playground tests are left out: see the test project).
dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release -p:LibraryTargetFramework=netstandard2.1

# Native AOT: publishing fails on any trim or AOT warning, and the program runs the library's main paths.
dotnet publish Net.Code.DiffMatchPatch.AotSmokeTest/Net.Code.DiffMatchPatch.AotSmokeTest.csproj -c Release -o aot
./aot/Net.Code.DiffMatchPatch.AotSmokeTest
