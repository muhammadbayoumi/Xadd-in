"""circle_vs_parabola.py against the table of docs/stationx/facts-geometry.md 2.3."""
import contextlib
import io
import unittest

import circle_vs_parabola as CP

# facts-geometry.md 2.3, row by row: R (m), g1, g2, largest dz (mm, circle minus parabola), Lh of the circle (m),
# L of the parabola (m), R g^4 / 8 (mm); each printed to the digits kept here
TABLE = [
    (5000, 0.0, -0.01, 0.003, 49.9975, 50.0000, 0.006),
    (2800, 0.05, -0.03, 1.455, 223.7876, 224.0000, 2.188),
    (10000, 0.04, -0.04, 3.197, 799.3608, 800.0000, 3.200),
    (10000, 0.05, -0.03, 5.195, 799.2413, 800.0000, 7.813),
    (3000, -0.06, 0.06, -4.851, 359.3537, 360.0000, 4.860),
    (20000, -0.02, 0.01, -0.251, 599.9100, 600.0000, 0.400),
]


class TheTableOfSection23(unittest.TestCase):

    def test_the_cases_are_the_tables_rows(self):
        self.assertEqual([row[:3] for row in TABLE], [(R, g1, g2) for _, R, g1, g2 in CP.CASES])

    def test_each_row_to_its_last_printed_digit(self):
        half_mm, half_m = 5e-4 + 1e-12, 5e-5 + 1e-12      # half a unit of the last digit (2.1875 prints as 2.188)
        for R, g1, g2, dz_mm, lh, length, estimate_mm in TABLE:
            worst, at, lh_circle, l_parabola, s_a, s_e = CP.run(R, g1, g2)
            where = "R %d, %g to %g" % (R, g1, g2)
            self.assertAlmostEqual(dz_mm, worst * 1000, delta=half_mm, msg=where)
            self.assertAlmostEqual(lh, lh_circle, delta=half_m, msg=where)
            self.assertAlmostEqual(length, l_parabola, delta=1e-9, msg=where)
            self.assertAlmostEqual(estimate_mm, CP.estimate(R, g1, g2) * 1000, delta=half_mm, msg=where)

    def test_equal_grades_depart_most_at_the_pvi(self):
        worst, at, *_ = CP.run(10000, 0.04, -0.04)
        self.assertEqual(0.0, at)

    def test_main_prints_one_line_per_case(self):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            CP.main()
        self.assertEqual(len(TABLE) + 2, len(out.getvalue().splitlines()))


if __name__ == "__main__":
    unittest.main()
