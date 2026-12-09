"""Offline check of six Windows Player PNGs and their capture manifest.

Usage: python Tools/ci/check_organic_slice.py CAPTURE_DIR EXPECTED_COMMIT
manifest.json contains platform ("WindowsPlayer"), revision (full Git SHA),
buildSha256 (SHA-256 of the source build archive), and frames.
Each frame records family (amoeba, ciliate, bacterium), view (2d, microscope),
organismId (positive integer), file (local PNG basename), sha256, revision,
and buildSha256. Record the same build identity for every frame.
"""
import argparse
import hashlib
import json
import re
from pathlib import Path

FAMILIES = ("amoeba", "ciliate", "bacterium")
VIEWS = ("2d", "microscope")


def check_manifest(data, revision):
    if not re.fullmatch(r"[0-9a-f]{40}", revision) or data.get("revision") != revision:
        raise ValueError("Wrong source commit")
    build = data["buildSha256"]
    if data.get("platform") != "WindowsPlayer" or not re.fullmatch(r"[0-9a-f]{64}", build):
        raise ValueError("Windows Player build identity required")
    frames = {}
    hashes = set()
    for row in data["frames"]:
        key = row["family"], row["view"]
        if key in frames or row["revision"] != revision or row["buildSha256"] != build:
            raise ValueError("Repeated view or mixed source builds")
        name, digest, organism = row["file"], row["sha256"], row["organismId"]
        if not re.fullmatch(r"[\w.-]+\.png", name, re.ASCII):
            raise ValueError("Expected a local PNG filename")
        if not re.fullmatch(r"[0-9a-f]{64}", digest) or digest in hashes:
            raise ValueError("Invalid or repeated PNG digest")
        if type(organism) is not int or organism <= 0:
            raise ValueError("Expected a positive organism ID")
        hashes.add(digest)
        frames[key] = row
    if frames.keys() != {(family, view) for family in FAMILIES for view in VIEWS}:
        raise ValueError("Expected exactly six family/view combinations")
    organisms = set()
    for family in FAMILIES:
        first, second = (frames[family, view]["organismId"] for view in VIEWS)
        if first != second or first in organisms:
            raise ValueError(f"Organism mismatch for {family}")
        organisms.add(first)
    return frames.values()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("directory", type=Path)
    parser.add_argument("revision")
    args = parser.parse_args()
    try:
        data = json.loads((args.directory / "manifest.json").read_text(encoding="utf-8"))
        for row in check_manifest(data, args.revision):
            path = args.directory / row["file"]
            if path.is_symlink():
                raise ValueError(f"Unexpected symbolic link: {path.name}")
            png = path.read_bytes()
            if not png.startswith(b"\x89PNG\r\n\x1a\n") or hashlib.sha256(png).hexdigest() != row["sha256"]:
                raise ValueError(f"PNG signature or digest mismatch: {path.name}")
    except (OSError, ValueError, KeyError, TypeError, AttributeError) as error:
        parser.exit(1, f"Organic slice: {error}\n")
    print("Six frame files match the declared commit, build and organism pairs.")


if __name__ == "__main__":
    main()
