import json
import os
import subprocess
import sys
import tempfile
import unittest

import board_only
from board_only import check_boards

HEADER = "# comment\n"
A = 'board\tNCT6798D\tASUS\t0\t"BOARD A"\nv\tVcore\t0\t0\t1\t0\t0\nt\tCPU\t1\n'
B = 'board\tNCT6798D\tASUS\t0\t"BOARD B"\nt\tCPU\t1\n'
MODEL = "board\tNCT6798D\tASUS\t0\tROG_STRIX_X670E_E_GAMING_WIFI\nt\tCPU\t1\n"
SHA = "920c78236589abfe7431eb077495ffc7603424bd"
CHANGELOG = "# Changelog\n\n## Unreleased\n\n## 0.9.7 (December 14, 2026)\n\n### Added\n\n- Old.\n"
README = (
    "# App\n\n## 🔀 Differences from upstream\n\n| Change | Upstream PR | Author |\n|---|---|---|\n"
    f"| Support the X | [1]({board_only.UPSTREAM_PULL}1) | someone |\n\n### Project\n\n- Text.\n\n## 🛠️ Development\n\nMore.\n"
)


class CheckBoards(unittest.TestCase):
    def test_new_board_passes(self):
        self.assertIsNone(check_boards(HEADER + A, HEADER + A + B))

    def test_new_board_in_the_middle_passes(self):
        self.assertIsNone(check_boards(HEADER + A + MODEL, HEADER + A + B + MODEL))

    def test_changed_board_fails(self):
        self.assertIn("changed", check_boards(HEADER + A, HEADER + A.replace("CPU", "Chipset") + B))

    def test_sensor_added_to_known_board_fails(self):
        self.assertIn("changed", check_boards(HEADER + A, HEADER + A + "f\tFan\t0\n" + B))

    def test_removed_board_fails(self):
        self.assertIn("changed", check_boards(HEADER + A + B, HEADER + B))

    def test_model_fails(self):
        self.assertIn("model", check_boards(HEADER + A, HEADER + A + MODEL))

    def test_known_name_fails(self):
        self.assertIn("already", check_boards(HEADER + A, HEADER + A + A.replace("BOARD A", "board a").replace("CPU", "X")))

    def test_gigabyte_prefix_counts_as_known(self):
        base = 'board\tIT8686E\tGigabyte\t0\t"GA-Z390 UD"\nt\tCPU\t0\n'
        self.assertIn("already", check_boards(base, base + 'board\tIT8686E\tGigabyte\t0\t"Z390 UD"\nt\tCPU\t1\n'))

    def test_header_change_fails(self):
        self.assertIn("before", check_boards(HEADER + A, "# other\n" + A + B))

    def test_comment_in_new_board_fails(self):
        self.assertIn("not a sensor", check_boards(HEADER + A, HEADER + A + B + "# note\n"))

    def test_nothing_added_fails(self):
        self.assertIn("no board", check_boards(HEADER + A, HEADER + A))

    def test_carriage_return_fails(self):
        self.assertIn("carriage return", check_boards(HEADER + A, HEADER + A.replace("CPU", "CP\rU") + B))


class Repository(unittest.TestCase):
    """Runs check and prepare on commits in a temporary repository."""

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.cwd = os.getcwd()
        self.script = os.path.abspath(board_only.__file__)
        os.makedirs(os.path.join(self.temp.name, "repo"))
        os.chdir(os.path.join(self.temp.name, "repo"))
        for args in (["init", "-q", "-b", "master"], ["config", "user.name", "t"], ["config", "user.email", "t@example.com"],
                     ["config", "core.autocrlf", "false"]):
            board_only.git(*args)
        self.files = {board_only.BOARDS: HEADER + A, board_only.CHECKED: SHA + "\n", "CHANGELOG.md": CHANGELOG,
                      "README.md": README, "Other.cs": "code\n"}
        self.commit(self.files)
        self.base = board_only.git("rev-parse", "HEAD").strip()

    def tearDown(self):
        os.chdir(self.cwd)
        self.temp.cleanup()

    def commit(self, files):
        for path, text in files.items():
            os.makedirs(os.path.dirname(path) or ".", exist_ok=True)
            with open(path, "w", encoding="utf-8", newline="") as file:
                file.write(text)
        board_only.git("add", "-A")
        board_only.git("commit", "-qm", "x")

    def check(self):
        return board_only.main(self.base, "HEAD")

    def prepare(self, sources, upstream_added='+    case "BOARD B": new Temperature("CPU", 1);\n'):
        with open("../sources.json", "w", encoding="utf-8") as file:
            json.dump(sources, file)
        with open("../added.txt", "w", encoding="utf-8") as file:
            file.write(upstream_added)
        return subprocess.run([sys.executable, self.script, "prepare", "../sources.json", "1" * 40, "../added.txt"],
                              capture_output=True, text=True)

    def test_prepared_board_passes(self):
        with open(board_only.BOARDS, "a", encoding="utf-8", newline="") as file:
            file.write(B)
        result = self.prepare({"BOARD B": {"pr": 2671, "author": "someone"}})
        self.assertEqual("Support the BOARD B", result.stdout.strip(), result.stderr)
        board_only.git("commit", "-qam", "x")
        self.assertEqual((None, "boards"), self.check())
        with open("CHANGELOG.md", encoding="utf-8") as file:
            self.assertIn("## Unreleased\n\n### Added\n\n- Sensor names for the BOARD B board, ported from upstream pull request 2671.\n\n## 0.9.7", file.read())

    def test_prepared_marker_passes(self):
        self.assertEqual("Mark upstream as checked for new boards up to 1111111", self.prepare({}).stdout.strip())
        board_only.git("commit", "-qam", "x")
        self.assertEqual((None, "checked"), self.check())

    def test_missing_source_stops(self):
        with open(board_only.BOARDS, "a", encoding="utf-8", newline="") as file:
            file.write(B)
        self.assertIn("Needs the owner", self.prepare({}).stderr)

    def test_name_upstream_did_not_add_stops(self):
        with open(board_only.BOARDS, "a", encoding="utf-8", newline="") as file:
            file.write(B.replace("CPU", "sk-secret"))
        self.assertIn("upstream did not add", self.prepare({"BOARD B": {"pr": 1, "author": "someone"}}).stderr)

    def test_carriage_return_in_readme_fails(self):
        self.commit({"README.md": README.replace("- Text.\n", "- Text.\r")})
        self.assertIsNotNone(self.check()[0])

    def test_other_file_fails(self):
        self.commit({"Other.cs": "changed\n"})
        self.assertIn("other than", self.check()[0])

    def test_new_file_fails(self):
        self.commit({"README.md LibreHardwareMonitorLib/Resources/SuperIOBoards.txt": "x\n"})
        self.assertIn("was added", self.check()[0])

    def test_free_text_in_readme_fails(self):
        self.commit({"README.md": README.replace("- Text.\n", "- Text.\n- Download from elsewhere.\n")})
        self.assertIn("does not belong", self.check()[0])

    def test_changelog_line_outside_unreleased_fails(self):
        line = "- Sensor names for the BOARD B board, ported from upstream pull request 1.\n"
        self.commit({board_only.BOARDS: HEADER + A + B, "CHANGELOG.md": CHANGELOG + line})
        self.assertIn("does not belong", self.check()[0])

    def test_marker_must_be_a_hash(self):
        self.commit({board_only.CHECKED: "main\n"})
        self.assertIn("commit hash", self.check()[0])


if __name__ == "__main__":
    unittest.main()
