#!/usr/bin/env bash
# Capture the actual CellPrototype player. Editor and activation logs are never uploaded.
set -euo pipefail
player=$(realpath "${1:?Linux Player executable required}")
destination=$(realpath -m "${2:?Capture output directory required}")
mkdir -p "$destination"
log=$(mktemp)
trap 'rm -f "$log"' EXIT
export LIBGL_ALWAYS_SOFTWARE=1
if ! timeout --kill-after=10s 180s xvfb-run -a -s '-screen 0 1920x1080x24 +extension GLX' \
        "$player" -force-glcore -popupwindow -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
        -evolution-morphology-preview "$destination" -logFile "$log"; then
    sed -n 's/^.*Visual Preview: /Capture validation: /p' "$log"
    exit 1
fi
if grep -Eiq 'NullReferenceException|ArgumentException|InvalidOperationException|DllNotFoundException|Shader error|shader.*not supported' "$log"; then
    echo '::error::Morphology player reported a runtime or shader error.'
    exit 1
fi
python3 - "$destination" <<'PY'
import json
import subprocess
import sys
from pathlib import Path

directory = Path(sys.argv[1])
evidence = json.loads((directory / "morphology.json").read_text())
frames = evidence["frames"]
assert evidence["overviewFamilies"] >= 5 and len(frames) == 18, evidence
assert (evidence["width"], evidence["height"]) == (1920, 1080), evidence
assert len({frame["tick"] for frame in frames[:-1]}) == 1, evidence
assert 0 < frames[0]["visibleBodies"] <= frames[0]["population"], frames[0]
assert len({frame["family"] for frame in frames[1:-1]}) == 8, frames
assert frames[-1]["file"] == "10-colony.png" and frames[-1]["colonyCells"] >= 4, frames[-1]
assert frames[-1]["tick"] > frames[0]["tick"] and evidence["liveFrameMsP95"] > 0, evidence
for index in range(1, len(frames) - 1, 2):
    overview, microscope = frames[index:index + 2]
    assert overview["id"] > 0 and overview["id"] == microscope["id"]
    assert overview["family"] == microscope["family"] and overview["file"] != microscope["file"]
    assert overview["pickOwner"] == microscope["pickOwner"] == overview["id"], (overview, microscope)
for frame in frames:
    png = directory / frame["file"]
    width, height, deviation = subprocess.check_output(
        ["identify", "-format", "%w %h %[fx:standard_deviation]", str(png)], text=True
    ).split()
    assert (int(width), int(height)) == (evidence["width"], evidence["height"]), png
    assert float(deviation) > .01, f"Insufficient rendered contrast: {png}"
print("Live Player rendered eight families in both camera modes at the same tick.")
PY
