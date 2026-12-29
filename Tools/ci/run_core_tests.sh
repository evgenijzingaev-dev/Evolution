#!/usr/bin/env bash
# Every core test, split into independent processes that run at the same time.
# "rest" is the exact complement of the named groups, so a new test always runs.
set -uo pipefail
cd "$(dirname "$0")/../.."
project=Tools/CoreTests/CoreTests.csproj
dotnet build "$project" --configuration Release --nologo --verbosity quiet || exit 1

balance=Evolution.Tests.VolumeBalanceTests
names=(replay seeds-a seeds-b niches rest)
filters=(
  "FullyQualifiedName~$balance.FullReplay"
  "FullyQualifiedName~$balance.FixedSeeds&(Name~42|Name~2026)"
  "FullyQualifiedName~$balance.FixedSeeds&Name!~42&Name!~2026"
  "FullyQualifiedName~Evolution.Tests.NicheSelectionTests"
  "FullyQualifiedName!~$balance.FullReplay&FullyQualifiedName!~$balance.FixedSeeds&FullyQualifiedName!~Evolution.Tests.NicheSelectionTests"
)
logs=$(mktemp -d)
trap 'rm -rf "$logs"' EXIT
pids=()
for i in "${!names[@]}"; do
  dotnet test "$project" --configuration Release --no-build --nologo --filter "${filters[$i]}" > "$logs/$i" 2>&1 &
  pids+=("$!")
done
status=0
for i in "${!names[@]}"; do
  result=0; wait "${pids[$i]}" || result=1
  # dotnet test exits 0 when a filter matches nothing; that would hide lost tests.
  grep -q '^Passed!' "$logs/$i" || result=1
  if (( result )); then
    status=1; echo "::error::Core tests failed: ${names[$i]}"; cat "$logs/$i"
  else
    echo "${names[$i]}: $(grep '^Passed!' "$logs/$i")"
  fi
done
exit "$status"
