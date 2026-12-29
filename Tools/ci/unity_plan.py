"""Decide whether Unity must run, by the exact content Unity would receive.

The fingerprint covers every tracked file except documentation-only paths. A full
green run records it as an artifact name; the same content is not tested twice.
A second, narrower fingerprint also leaves out simulation rules and tests: player
captures repeat only when something that shapes the picture has changed.
Any doubt (API error, expired or foreign marker) means Unity runs.
"""
import hashlib
import json
import os
import subprocess
import urllib.request

# Not read by the Editor, the tests, the player build or the captures.
IGNORED_DIRECTORIES = ("docs/", ".agents/", "mini-games/", "Reference/")
# Rules and tests, not drawing. Everything else counts as visual, so an unlisted path captures.
NOT_VISUAL = ("Assets/Evolution/Core/", "Assets/Evolution/Volume/", "Assets/Evolution/Tests/",
              "Tools/CoreTests/", ".github/", "Tools/ci/unity_plan.py", "Tools/ci/test_unity_plan.py",
              "Tools/ci/run_core_tests.sh", "Tools/ci/disable_test_coverage.sh", "Tools/ci/prepare_unity_runner.sh",
              "Tools/ci/clear_stale_unity_pids.sh")
MARKER = "unity-verified-"
CAPTURE_MARKER = "unity-captured-"
WORKFLOW = ".github/workflows/unity.yml"


def ignored(path):
    return path.startswith(IGNORED_DIRECTORIES) or ("/" not in path and path.endswith(".md"))


def fingerprint(listing, skip=()):
    """Hash `git ls-tree -r -z` records: mode, type, object id and path."""
    kept = [record for record in listing.split("\0") if record
            and not ignored(record.split("\t", 1)[1]) and not record.split("\t", 1)[1].startswith(skip)]
    if not kept:
        raise RuntimeError("No Unity inputs in the checkout")
    return hashlib.sha256("\0".join(sorted(kept)).encode()).hexdigest()


def verified_run(name, repository_id, get):
    """URL of a completed, successful run of this workflow in this repository, or None."""
    for artifact in get("actions/artifacts?per_page=100&name=" + name)["artifacts"]:
        source = artifact.get("workflow_run") or {}
        # A fork can upload an artifact with any name; never trust it.
        if artifact["name"] != name or artifact["expired"] or source.get("head_repository_id") != repository_id:
            continue
        run = get(f"actions/runs/{source['id']}")
        if run["path"].split("@")[0] == WORKFLOW and run["conclusion"] == "success":
            return run["html_url"]
    return None


def main():
    listing = subprocess.check_output(["git", "ls-tree", "-r", "-z", "HEAD"], text=True)
    name = MARKER + fingerprint(listing)
    capture_name = CAPTURE_MARKER + fingerprint(listing, NOT_VISUAL)
    root = f"{os.environ['GITHUB_API_URL']}/repos/{os.environ['GITHUB_REPOSITORY']}/"

    def get(path):
        request = urllib.request.Request(root + path, headers={
            "Authorization": "Bearer " + os.environ["GH_TOKEN"], "Accept": "application/vnd.github+json"})
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.load(response)

    url = captured = None
    # Manual and weekly runs always do everything.
    if os.environ["GITHUB_EVENT_NAME"] not in ("workflow_dispatch", "schedule"):
        try:
            url = verified_run(name, int(os.environ["GITHUB_REPOSITORY_ID"]), get)
            captured = verified_run(capture_name, int(os.environ["GITHUB_REPOSITORY_ID"]), get)
        except (OSError, KeyError, ValueError) as error:
            print(f"::warning::Cannot look up earlier results ({type(error).__name__}); running Unity.")
    message = f"Unity NOT RUN again: identical content already passed in {url}" if url else "Unity runs: this content has no full green run yet."
    if captured and not url:
        message += f" Morphology captures skipped: nothing visual changed since {captured}"
    print(message)
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as summary:
        summary.write(message + "\n")
    with open(os.environ["GITHUB_OUTPUT"], "a") as output:
        output.write(f"run={str(url is None).lower()}\nmarker={name}\n"
                     f"capture={str(captured is None).lower()}\ncapture_marker={capture_name}\n")


if __name__ == "__main__":
    main()
