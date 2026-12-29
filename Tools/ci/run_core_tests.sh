#!/usr/bin/env bash
# Every core test in one process; test classes run in parallel (Tools/CoreTests/Parallel.cs).
set -euo pipefail
cd "$(dirname "$0")/../.."
log=$(mktemp)
trap 'rm -f "$log"' EXIT
dotnet test Tools/CoreTests/CoreTests.csproj --configuration Release --nologo 2>&1 | tee "$log"
# dotnet test exits 0 when it finds no tests; that would hide lost tests.
grep -q '^Passed!' "$log"
