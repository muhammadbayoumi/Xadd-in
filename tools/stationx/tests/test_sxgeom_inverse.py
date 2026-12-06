"""The inverse keeps only the roots where g falls through 0 (#100, item 13).

g(s) = (P - C(s)) . T(s) falls through 0 at a nearest foot and rises through 0 at a farthest point. A point on an end
normal beyond the centre of curvature has only the farthest kind there, so it has no foot on the axis.
"""
import math
import unittest

import sxgeom as G

R = 100.0          # one arc turning left, 100 m long: 1 rad, centre 100 m left of every point of it
LENGTH = 100.0


def axis():
    return G.Alignment(0.0, 0.0, 0.0, 0.0, [G.arc(LENGTH, R)])


def on_the_normal(al, s, v):
    """The world point at station s and offset v (+ left), from the forward computation."""
    e, n, _, _ = al.point(s, v)
    return e, n


class TheInverseAtTheEnds(unittest.TestCase):

    def test_a_point_beyond_the_centre_on_the_end_normal_has_no_foot(self):
        al = axis()
        s, v, info = al.station_offset(*on_the_normal(al, LENGTH, 1.5 * R))
        self.assertIsNone(s, "a farthest point came back as a foot: %r" % ((s, v, info),))

    def test_a_point_beyond_the_centre_on_the_start_normal_has_no_foot(self):
        al = axis()
        s, v, info = al.station_offset(*on_the_normal(al, 0.0, 1.5 * R))
        self.assertIsNone(s, "a farthest point came back as a foot: %r" % ((s, v, info),))

    def test_a_point_inside_the_curve_on_an_end_normal_keeps_its_foot_at_that_end(self):
        al = axis()
        for station in (0.0, LENGTH):
            s, v, _ = al.station_offset(*on_the_normal(al, station, 0.3 * R))
            self.assertAlmostEqual(station, s, delta=1e-9)
            self.assertAlmostEqual(0.3 * R, v, delta=1e-9)

    def test_a_point_outside_the_curve_on_an_end_normal_keeps_its_foot_at_that_end(self):
        al = axis()
        for station in (0.0, LENGTH):
            s, v, _ = al.station_offset(*on_the_normal(al, station, -0.3 * R))
            self.assertAlmostEqual(station, s, delta=1e-9)
            self.assertAlmostEqual(-0.3 * R, v, delta=1e-9)

    def test_a_point_beyond_the_centre_at_mid_arc_has_no_foot_on_the_arc(self):
        # 1.5 R on the left normal at mid-arc is 0.5 R past the centre: its nearest point of the circle is at the
        # opposite angle, off this 1 rad arc, so no station of the arc is a foot
        al = axis()
        s, v, info = al.station_offset(*on_the_normal(al, 0.5 * LENGTH, 1.5 * R))
        self.assertIsNone(s, "a farthest point came back as a foot: %r" % ((s, v, info),))

    def test_a_root_at_a_grid_node_where_g_rises_is_not_the_foot(self):
        # a clothoid from R 20 m to a straight, the point on its start normal 0.02 m beyond the centre of curvature:
        # g is 0 at the start node but rises there, and falls through 0 at s = 0.1998 (#106, item 6)
        al = G.Alignment(0.0, 0.0, 0.0, 0.0, [G.clothoid(100.0, 20.0, math.inf)])
        s, v, _ = al.station_offset(0.0, 20.02)
        self.assertAlmostEqual(0.199799, s, delta=1e-6)
        self.assertAlmostEqual(20.019999668, v, delta=1e-9)

    def test_an_alignment_point_round_trips(self):
        al = G.Alignment(500000.0, 2700000.0, 0.6, 1000.0,
                         [G.line(40.0), G.clothoid(60.0, math.inf, R), G.arc(LENGTH, R)])
        for station in (1000.0, 1020.0, 1040.0, 1070.0, 1100.0, 1150.0, 1200.0):
            for offset in (-12.0, 0.0, 7.5):
                s, v, _ = al.station_offset(*on_the_normal(al, station, offset))
                self.assertAlmostEqual(station, s, delta=1e-9)
                self.assertAlmostEqual(offset, v, delta=1e-9)


if __name__ == "__main__":
    unittest.main()
