"""hiprec.place_point in rotate mode matches sxgeom.place_point at a crown, off the crown, and on skew refusal."""
import unittest

import hiprec as H
import sxgeom as G

POINTS = ((6, 0), (-6, 0), (6, -3.5), (-6, -3.5))


def _build(crown_v):
    h_al = H.Alignment(0, 0, 0, 0, [("line", 200, 0, 0)])
    h_law = [(0, 0), (200, 0)]
    h_prof = [(0, 0, None), (200, 0, None)]
    h_xf = [(0, -0.025, -0.025, crown_v), (200, -0.025, -0.025, crown_v)]

    g_al = G.Alignment(0.0, 0.0, 0.0, 0.0, [G.line(200.0)])
    g_law = G.OffsetLaw([(0.0, 0.0), (200.0, 0.0)])
    g_prof = G.Profile([(0.0, 0.0, None), (200.0, 0.0, None)])
    g_xf = G.Crossfall([(0.0, -0.025, -0.025, crown_v), (200.0, -0.025, -0.025, crown_v)])
    return (h_al, h_law, h_prof, h_xf), (g_al, g_law, g_prof, g_xf)


class HiprecRotateMode(unittest.TestCase):

    def _check_points(self, crown_v):
        h_args, g_args = _build(crown_v)
        for dx, dy in POINTS:
            he, hn, hz = H.place_point(*h_args, 100, dx, dy, mode="rotate")
            ge, gn, gz = G.place_point(*g_args, 100.0, dx, dy, mode="rotate")
            self.assertAlmostEqual(float(he), ge, delta=1e-9)
            self.assertAlmostEqual(float(hn), gn, delta=1e-9)
            self.assertAlmostEqual(float(hz), gz, delta=1e-9)

    def test_at_a_crown(self):
        self._check_points(0)

    def test_off_the_crown(self):
        self._check_points(2)

    def test_skewed_section_in_rotate_mode_raises(self):
        h_args, _ = _build(0)
        with self.assertRaises(NotImplementedError):
            H.place_point(*h_args, 100, 6, 0, skew=0.1, mode="rotate")


if __name__ == "__main__":
    unittest.main()
