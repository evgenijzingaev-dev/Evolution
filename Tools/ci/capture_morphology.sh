#!/usr/bin/env bash
# Capture the actual CellPrototype player. Editor and activation logs are never uploaded.
set -euo pipefail
player=$(realpath "${1:?Linux Player executable required}")
destination=$(realpath -m "${2:?Capture output directory required}")
mkdir -p "$destination"
log=$(mktemp)
trap 'rm -f "$log"' EXIT
export LIBGL_ALWAYS_SOFTWARE=1
# Twenty 1080p frames plus colony growth are slow on a software renderer.
if ! timeout --kill-after=10s 900s xvfb-run -a -s '-screen 0 1920x1080x24 +extension GLX' \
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
import os
import subprocess
import sys
from pathlib import Path

directory = Path(sys.argv[1])
evidence = json.loads((directory / "morphology.json").read_text())
expected_commit = os.environ.get("EVOLUTION_PREVIEW_SHA")
if expected_commit:
    assert evidence["commit"] == expected_commit, evidence
for variable, field in (("EVOLUTION_BUILD_COMMIT", "sourceCommit"), ("EVOLUTION_BUILD_TREE", "sourceTree")):
    expected = os.environ.get(variable)
    if expected:
        assert evidence[field] == expected, evidence
frames = evidence["frames"]
assert evidence["overviewFamilies"] >= 5 and len(frames) == 20, evidence
assert (evidence["width"], evidence["height"]) == (1920, 1080), evidence
assert len({frame["tick"] for frame in frames[:17]}) == 1, evidence
assert 0 < frames[0]["visibleBodies"] <= frames[0]["population"], frames[0]
assert len({frame["family"] for frame in frames[1:17]}) == 8, frames
colony, rosette_top, rosette_close = frames[17:]
assert colony["file"] == "10-colony.png" and colony["colonyCells"] >= 4, colony
assert colony["tick"] > frames[0]["tick"] and evidence["liveFrameMsP95"] > 0, evidence
assert rosette_top["file"] == "11-rosette-overview.png" and rosette_close["file"] == "11-rosette-microscope.png", evidence
assert rosette_close["tick"] == rosette_top["tick"] > colony["tick"], evidence
assert rosette_close["colonyId"] == rosette_top["colonyId"] > 0, evidence
assert rosette_close["id"] == rosette_top["id"] > 0, evidence
for rosette in (rosette_top, rosette_close):
    assert rosette["colonyCells"] >= 4 and 120 <= rosette["largestBondGapDegrees"] <= 155, rosette
for index in range(1, 17, 2):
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
