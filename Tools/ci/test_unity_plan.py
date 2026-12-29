import unittest
from unity_plan import WORKFLOW, fingerprint, verified_run


def tree(**changes):
    files = {"Assets/A.cs": "1", "docs/A.md": "1", "README.md": "1", "Assets/Notes.md": "1", ".github/workflows/unity.yml": "1"}
    files.update(changes.get("files", {}))
    return "".join(f"100644 blob {value}\t{path}\0" for path, value in files.items())


class PlanTests(unittest.TestCase):
    def test_only_documentation_keeps_the_fingerprint(self):
        base = fingerprint(tree())
        for path in ("docs/A.md", "docs/new.md", "README.md", ".agents/x.ts", "mini-games/x.js"):
            self.assertEqual(base, fingerprint(tree(files={path: "2"})), path)
        for path in ("Assets/A.cs", "Assets/Notes.md", ".github/workflows/unity.yml", "Tools/ci/x.sh", "docsX/a"):
            self.assertNotEqual(base, fingerprint(tree(files={path: "2"})), path)

    def find(self, artifact=None, run=None):
        item = {"name": "m", "expired": False, "workflow_run": {"id": 5, "head_repository_id": 1}, **(artifact or {})}
        result = {"path": WORKFLOW, "conclusion": "success", "html_url": "url", **(run or {})}
        return verified_run("m", 1, lambda path: {"artifacts": [item]} if "artifacts" in path else result)

    def test_accepts_only_a_successful_run_of_this_repository_and_workflow(self):
        self.assertEqual("url", self.find())
        self.assertIsNone(self.find({"expired": True}))
        self.assertIsNone(self.find({"name": "other"}))
        self.assertIsNone(self.find({"workflow_run": {"id": 5, "head_repository_id": 2}}))
        self.assertIsNone(self.find(run={"conclusion": "failure"}))
        self.assertIsNone(self.find(run={"conclusion": None}))
        self.assertIsNone(self.find(run={"path": ".github/workflows/other.yml"}))


if __name__ == "__main__":
    unittest.main()
