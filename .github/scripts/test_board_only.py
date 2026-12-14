import unittest

from board_only import check_boards

HEADER = "# comment\n"
A = 'board\tNCT6798D\tASUS\t0\t"BOARD A"\nv\tVcore\t0\t0\t1\t0\t0\nt\tCPU\t1\n'
B = 'board\tNCT6798D\tASUS\t0\t"BOARD B"\nt\tCPU\t1\n'
MODEL = "board\tNCT6798D\tASUS\t0\tROG_STRIX_X670E_E_GAMING_WIFI\nt\tCPU\t1\n"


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


if __name__ == "__main__":
    unittest.main()
