#!/usr/bin/env bash
# Every GameCI step starts Unity in a new container, where process ids start again from 1.
# Unity projects outlive the container, and so do the pid files of Unity's helper servers.
# At startup Unity stops the "old" helper by its recorded id. In a new container that id can
# belong to the Editor itself or one of its threads: "Killed", exit code 137.
# Run this between containers only, while no Unity process is alive.
set -euo pipefail
actions="${RUNNER_WORKSPACE:?}/../_actions/game-ci"
found=0
while IFS= read -r -d '' file; do
  found=$((found + 1))
  echo "Stale pid file: ${file} = $(sudo head -c 40 "$file" | tr -cd '0-9A-Za-z .:-')"
  sudo rm -f -- "$file"
done < <(
  for project in "${GITHUB_WORKSPACE:?}" "$actions"/*/*/dist/BlankProject; do
    [[ -d "$project/Library" ]] || continue
    sudo find "$project/Library" -name PackageCache -prune -o -type f -name '*.pid' -print0
  done
)
echo "Removed $found stale Unity pid file(s)."
