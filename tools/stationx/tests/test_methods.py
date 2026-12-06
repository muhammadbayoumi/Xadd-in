"""The double-precision methods of sxgeom.py against the 60-digit reference of hiprec.py, and that reference on its own.

docs/stationx/facts-geometry.md 1.3 records the worst errors measured: 1.2e-15 for C and S by the chained series,
2.6e-14 m and 1.1e-13 m for a clothoid's end by the chained series and by the quadrature, and two reference
algorithms that agree to 1e-55 m. Each bound below is that figure with at most a factor of two to spare. Where a
method could be swapped for a more exact one unseen, a lower bound holds its own error too.
"""
import math
import unittest

import check_methods as CM
import hiprec as H
import sxgeom as G


class TheMeasuredPrecision(unittest.TestCase):

    @classmethod
    def setUpClass(cls):
        cls.m = CM.measure()

    def test_fresnel_by_the_chained_series(self):
        self.assertEqual(list(CM.FRESNEL_Z), [r.z for r in self.m.fresnel])
        self.assertLess(max(r.series for r in self.m.fresnel), 2e-15)

    def test_fresnel_by_the_asymptotic_series_where_it_is_measured(self):
        asymptotic = {r.z: r.asymptotic for r in self.m.fresnel if r.asymptotic is not None}
        self.assertEqual([4.0, 5.0, 6.0], sorted(asymptotic))
        self.assertLess(asymptotic[4.0], 1.5e-12)      # 7.3e-13: twelve terms are few at z = 4
        self.assertLess(asymptotic[5.0], 1e-16)
        self.assertLess(asymptotic[6.0], 2.5e-16)

    def test_a_clothoids_end_by_the_chained_series(self):
        self.assertEqual(11, len(self.m.clothoids))
        self.assertLess(max(r.series for r in self.m.clothoids), 5e-14)

    def test_a_clothoids_end_by_the_quadrature(self):
        worst = max(r.quadrature for r in self.m.clothoids)
        self.assertLess(worst, 2.5e-13)
        self.assertGreater(worst, 5e-14)        # the quadrature's own error: twice the chained series' at least

    def test_the_two_reference_algorithms_agree(self):
        worst = max(r.reference for r in self.m.clothoids)
        self.assertLess(worst, 1e-54)
        self.assertGreater(worst, 0.0)          # two algorithms, not one compared with itself

    def test_a_local_origin_keeps_survey_coordinates_exact(self):
        # 7e-11 m in double with the origin subtracted first; centimetres in single precision without it
        self.assertLess(max(self.m.origin["double"]), 1e-10)
        self.assertGreater(max(self.m.origin["single"]), 1e-2)
        self.assertLess(max(self.m.origin["single_local"]), 1e-5)

    def test_main_prints_the_three_measures(self):
        text = CM.report(self.m)
        for heading in ("1. Fresnel integrals", "2. Clothoid segments", "3. Local origin"):
            self.assertIn(heading, text)


class TheSecondMethods(unittest.TestCase):
    """The quadrature and the asymptotic series are independent of the chained series they check."""

    def test_the_quadrature_of_a_straight_and_of_an_arc(self):
        self.assertEqual((0.0, 0.0, 0.0), G.spiral_local_gl(0.01, 0.0, 0.0))
        x, y, phi = G.spiral_local_gl(0.0, 0.0, 50.0)
        self.assertAlmostEqual(50.0, x, delta=1e-12)
        self.assertEqual(0.0, y)
        x, y, phi = G.spiral_local_gl(0.01, 0.0, 50.0)        # an arc of R 100 m turning 0.5 rad
        self.assertAlmostEqual(100.0 * math.sin(0.5), x, delta=1e-12)
        self.assertAlmostEqual(100.0 * (1.0 - math.cos(0.5)), y, delta=1e-12)
        self.assertAlmostEqual(0.5, phi, delta=1e-15)

    def test_the_asymptotic_series_tends_to_one_half(self):
        c, s = G.fresnel_asymptotic(1000.0)
        self.assertAlmostEqual(0.5, c, delta=1e-3)
        self.assertAlmostEqual(0.5, s, delta=1e-3)


class TheReferenceOnItsOwn(unittest.TestCase):

    def test_a_double_keeps_its_decimal_writing(self):
        self.assertEqual(H.D("0.1"), H.dec(0.1))
        self.assertEqual(H.D("1e-06"), H.dec(1e-6))

    def test_pi_and_the_functions_at_60_digits(self):
        self.assertEqual("3.14159265358979323846264338327950288419716939937510582097494", str(H.PI))
        tiny = H.D("1e-58")
        self.assertLess(abs(H.cos(H.PI / 3) - H.D("0.5")), tiny)
        self.assertLess(abs(H.sin(H.PI / 6) - H.D("0.5")), tiny)
        self.assertLess(abs(H.atan(H.ONE) - H.PI / 4), tiny)
        self.assertLess(abs(H.atan2(-H.ONE, -H.ONE) + 3 * H.PI / 4), tiny)
        self.assertLess(abs(H.sin(H.PI + H.D("0.25")) + H.sin(H.D("0.25"))), tiny)

    def test_fresnel_at_one_is_the_value_section_1_3_gives(self):
        c, s = H.fresnel(1)
        self.assertEqual("0.7798934003768229", "%.16f" % float(c))      # as section 1.3 prints them
        self.assertEqual("0.4382591473903548", "%.16f" % float(s))

    def test_the_series_of_an_arc_is_the_closed_form(self):
        k, t = H.D(1) / 300, H.D(100)
        x, y, phi = H.spiral_local(k, 0, t)
        tiny = H.D("1e-50")
        self.assertLess(abs(x - H.sin(k * t) / k), tiny)
        self.assertLess(abs(y - (1 - H.cos(k * t)) / k), tiny)
        self.assertEqual(k * t, phi)

    def test_the_inverse_round_trips_at_60_digits(self):
        al = H.Alignment(500000, 2700000, 0.6, 1000, [("line", 40, 0, 0), ("clothoid", 60, 0, H.D(1) / 100),
                                                      ("arc", 100, H.D(1) / 100, H.D(1) / 100)])
        for s, v in (("1020", "-12"), ("1070", "7.5"), ("1150", "3")):
            e, n, _, _ = al.point(s, v)
            s2, v2 = H.station_offset(al, e, n, float(s) + 0.01)
            self.assertLess(abs(s2 - H.D(s)), H.D("1e-40"))
            self.assertLess(abs(v2 - H.D(v)), H.D("1e-40"))


if __name__ == "__main__":
    unittest.main()
