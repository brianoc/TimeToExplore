"""Tests for .githooks/commit-msg and its installer, the rule 8 review gate."""

import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
HOOK = REPO / ".githooks" / "commit-msg"
INSTALLER = REPO / "tools" / "install_git_hooks.sh"


def run_hook(message, merge_head=False):
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        subprocess.run(["git", "init", "-q", str(root)], check=True)
        msg = root / "msg"
        msg.write_text(message, encoding="utf-8")
        if merge_head:
            (root / ".git" / "MERGE_HEAD").write_text("0" * 40 + "\n", encoding="utf-8")
        return subprocess.run(
            ["sh", str(HOOK), str(msg)],
            cwd=root,
            capture_output=True,
            text=True,
        )


class CommitMsgHookTests(unittest.TestCase):
    def test_refuses_a_commit_without_a_review_line(self):
        result = run_hook("Add a thing\n")
        self.assertEqual(result.returncode, 1)
        self.assertIn("no Review: line", result.stderr)

    def test_refuses_an_empty_review_line(self):
        self.assertEqual(run_hook("Add a thing\n\nReview:\n").returncode, 1)

    def test_accepts_no_findings(self):
        self.assertEqual(run_hook("Add a thing\n\nReview: no findings\n").returncode, 0)

    def test_accepts_a_review_with_dispositions(self):
        message = "Add a thing\n\nReview: 4 findings — 3 fixed; 1 declined (why)\n"
        self.assertEqual(run_hook(message).returncode, 0)

    def test_refuses_a_merge_subject_that_is_not_a_merge(self):
        self.assertEqual(run_hook("Merge the two orbit loops\n").returncode, 1)

    def test_accepts_a_merge_in_progress(self):
        self.assertEqual(run_hook("Anything\n", merge_head=True).returncode, 0)

    def test_the_hook_executes(self):
        self.assertTrue(HOOK.stat().st_mode & 0o111)


class InstallGitHooksTests(unittest.TestCase):
    def test_installer_sets_hooks_path_and_makes_the_hook_executable(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            subprocess.run(["git", "init", "-q", str(root)], check=True)
            (root / "tools").mkdir()
            (root / ".githooks").mkdir()
            shutil.copy(INSTALLER, root / "tools" / "install_git_hooks.sh")
            shutil.copy(HOOK, root / ".githooks" / "commit-msg")
            (root / ".githooks" / "commit-msg").chmod(0o644)

            result = subprocess.run(
                ["sh", str(root / "tools" / "install_git_hooks.sh")],
                cwd=root,
                capture_output=True,
                text=True,
            )
            self.assertEqual(result.returncode, 0, result.stderr)

            config = subprocess.run(
                ["git", "config", "core.hooksPath"],
                cwd=root,
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertEqual(config.stdout.strip(), ".githooks")
            hook = root / ".githooks" / "commit-msg"
            self.assertTrue(hook.stat().st_mode & 0o111)


if __name__ == "__main__":
    unittest.main()
