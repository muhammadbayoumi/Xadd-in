# StationX geometry: the facts, the method and the test vectors

Status: complete (started 2026-12-01, interrupted, finished 2026-12-03). Sections 1 to 7 were written on
2026-12-01 and spot-checked again on 2026-12-03 (the SOFiSTiK quotes, the IFC 4.3 sign rule, the LandXML vertical
curves); sections 8 to 10 were written on 2026-12-03, after two corrections to the scripts: bridge 2's profile is
now read from its segments, which removes a 0.24 mm artefact, and a vertical curve may no longer pass a
neighbouring PVI.

Scope: the engineering geometry StationX computes, established from authoritative sources, with an independent
implementation and test vectors. Everything here is a study artefact for the design of `mbi.stationx.core`; no
code was written inside any repository.

- Implementation: `geometry/sxgeom.py` (double precision, the method proposed for C#), `geometry/hiprec.py` (a
  60-digit reference with different algorithms), `geometry/check_methods.py` (accuracy), `geometry/published.py`
  (published examples), `geometry/circle_vs_parabola.py`, `geometry/samples.py` (the two sample bridges; its full
  output is `geometry/samples_result.json`), `geometry/make_vectors.py`, `geometry/check_vectors.py` and
  `geometry/mutation_check.py` (the vectors). Run each as
  `python -I C:/Users/Muham/Desktop/mbi/out/stationx-design/geometry/<script>.py`; Python 3.14 here, pure Python,
  only openpyxl for the workbooks.
- Vectors: `geometry/vectors/*.json`, 10 files, 105 cases, all passing (section 9).
- Binding: the owner's 15 rulings (`docs/stationx/STATIONX-DECISIONS.md`) and the standing rules. Vocabulary
  is generic; SOFiSTiK is cited as a reference only. The two sample workbooks are test examples only (rulings 5 and
  7): nothing here proposes their layout, and their residuals are reported as test results, not as findings to fix.
- Not verified marks: anything I could not open or check is marked (unverified). Effort figures are marked
  (estimate).

---

## 1. Horizontal alignment

### 1.1 Conventions, and the sign of left and right curvature

The programs and standards StationX will meet disagree on signs. Measured facts:

| Source | Direction | Curvature or radius sign | Lateral offset | Infinite radius |
|---|---|---|---|---|
| SOFiSTiK axis dialog, "Horizontal Alignment" ([docs](https://docs.sofistik.com/2027/en/bridge_modeler/axis_dialog.html)) | start orientation by "Derivative at Start - X,Y lengths"; θ "the angle with respect to the x-axis" | "positive values indicate a curve to the right and negative values indicate a curve to the left" | secondary axes by "U (horizontal), V (vertical) Offset values" (sign not stated in the excerpt read) | not stated |
| IFC 4.3, IfcAlignmentHorizontalSegment ([buildingSMART IFC4.3.x-development source](https://raw.githubusercontent.com/buildingSMART/IFC4.3.x-development/master/docs/schemas/resource/IfcGeometricConstraintResource/Entities/IfcAlignmentHorizontalSegment.md), also [this RC page](https://bsi-infraroom.github.io/IFC-Documentation-Tunnel/4_4_0_0/general/HTML/schema/ifcgeometricconstraintresource/lexical/ifcalignmenthorizontalsegment.htm); attributes StartDirection, StartRadiusOfCurvature) | 0 = +x; "Values increases counter-clockwise" | "Positive values imply a CCW direction whereas negative CW" | (none) | "If the radius is 0 it shall be interpreted as INFINITE" |
| buildingSMART AL22 test dataset, RFI ([dataset page](https://bsi-infraroom.github.io/MVD-Infra-Test-Instructions/E2a-TRAS/AL22/Dataset), "Units") | radians from the x-axis, counter-clockwise (IFC) | "positive when the curve is to the right" (their "survey convention", opposite to IFC) | (none) | 0 |
| LandXML 1.2 (section 6) | `direction` "Assume 0 degrees = north"; `angle` "Assume 0 degrees = east" (sense of rotation not stated in the annotations: unverified) | unsigned `radius` plus `rot="cw"` or `"ccw"` | (none) | `"INF"` |
| Civil 3D API, CreateOffsetAlignment | | | "positive ... to the right side and negative to the left side" (seen in a search-result excerpt; page not opened: unverified) | |

So "positive radius" means right in SOFiSTiK and in the RFI file, and left in IFC. StationX needs one internal
convention and explicit conversions at every boundary.

Proposed for `mbi.stationx.core` (and used by every script and vector here), the right-handed "math frame":

- Plan coordinates E, N in metres; internally x = E - E0, y = N - N0 from a local origin (section 1.4).
- Heading φ in radians, counter-clockwise from +E. Azimuth from north, clockwise, is 90° - φ.
- Curvature κ = 1/R, positive when the axis turns left (counter-clockwise), as in IFC 4.3.
- Lateral offset v, positive to the left looking toward increasing stations; unit normal N = (-sin φ, cos φ).
- Conversions: SOFiSTiK or RFI radius R (+ right) gives κ = -1/R; LandXML `rot="ccw"` gives κ = +1/radius and
  `"cw"` gives -1/radius; IFC radius gives κ = 1/R directly (0 means a straight).

Open for the owner (one question, the presentation only): the sign of the stored signed offset and of a section
point's dX in the StationX tables. Ruling 13 keeps both the side and the signed offset, and the default already says
left and right are judged looking toward increasing stations. Recommended: positive to the right, because a
cross-section is drawn looking toward increasing stations with the right side on the right of the drawing, and the
second sample workbook works that way; the table layer then maps v = -offset once. The alternative, positive to the
left, matches the core with no mapping and the first workbook. The core and the vectors stay in the math frame
either way.

Start direction input: SOFiSTiK's "Derivative at Start" (an X and a Y length) avoids angle conventions entirely and
is a good input form; an azimuth or a heading can be offered beside it.

### 1.2 Station to (E, N, heading) for each element

Every element starts with the position and heading where the previous one ends (G1 continuity). An element of
length L at distance t from its start, with start state (x0, y0, φ0):

- Straight: x = x0 + t cos φ0, y = y0 + t sin φ0, φ = φ0.
- Arc, curvature κ ≠ 0: chord c = 2 sin(κt/2) / κ; x = x0 + c cos(φ0 + κt/2), y = y0 + c sin(φ0 + κt/2),
  φ = φ0 + κt. The chord form has no 1 - cos cancellation for small κt.
- Clothoid: curvature varies linearly, κ(t) = κ1 + c t with c = (κ2 - κ1) / L. Then
  φ(t) = φ0 + κ1 t + c t²/2 and (x, y)(t) = (x0, y0) + Rot(φ0) ∫0^t (cos θ(u), sin θ(u)) du with
  θ(u) = κ1 u + c u²/2. This one formula covers the clothoid out of a straight (κ1 = 0), into a straight (κ2 = 0),
  between two finite radii of the same sense (an egg-shaped transition) and between radii of opposite sense (a
  reverse curve through an inflection). The clothoid parameter is A = sqrt(L / |κ2 - κ1|); for the standard case
  A² = R·L.

Standard clothoid quantities (from a straight to radius R over L; used to compare with published values): spiral
angle τ = L/(2R); end coordinates in the tangent frame X, Y; shift p = Y - R(1 - cos τ) (WSDOT "Q"); abscissa of the
shifted circle's start k = X - R sin τ (WSDOT "t"); long tangent X - Y / tan τ; short tangent Y / sin τ. The classic
series X = L(1 - τ²/10 + τ⁴/216 - ...), Y = L(τ/3 - τ³/42 + τ⁵/1320 - ...) is printed in German Wikipedia
["Klothoide", section "Moderne Berechnungsverfahren"](https://de.wikipedia.org/wiki/Klothoide) as
X = L(1 - T²/(2!·5) + T⁴/(4!·9) - ...), Y = L(T/3 - T³/(3!·7) + ...); it is the Fresnel series of DLMF 7.6.4 and
7.6.6 rewritten (next section).

### 1.3 The Fresnel integrals: numerical method and precision

Definitions: C(z) = ∫0^z cos(πt²/2) dt and S(z) = ∫0^z sin(πt²/2) dt ([DLMF 7.2.7, 7.2.8](https://dlmf.nist.gov/7.2)),
with C(∞) = S(∞) = 1/2 (7.2.9). Power series ([DLMF 7.6.4 and 7.6.6](https://dlmf.nist.gov/7.6)):
C(z) = Σ (-1)^n (π/2)^(2n) z^(4n+1) / ((2n)! (4n+1)), S(z) = Σ (-1)^n (π/2)^(2n+1) z^(4n+3) / ((2n+1)! (4n+3)),
convergent for every z. For large z, the auxiliary functions f, g (7.2.10, 7.2.11) have the asymptotic expansions
[7.12.2 and 7.12.3](https://dlmf.nist.gov/7.12), and C = 1/2 + f sin(πz²/2) - g cos(πz²/2),
S = 1/2 - f cos(πz²/2) - g sin(πz²/2) (my inversion of 7.2.10, 7.2.11).

SOFiSTiK states: "There is no analytical solution of the (Fresnel) integrals" and "the numerical integration is
carried out with the Runge-Kutta-Fehlberg method or Gauss quadrature" (axis dialog, Transition curves).

Proposed method (sxgeom.py `spiral_local`): evaluate each clothoid in its own local frame, never through a "parent"
unit clothoid. The integral ∫0^h exp(i(k u + c u²/2)) du is h · Σn iⁿ/n! · qn with
qn = ∫0^1 (a w + b w²)ⁿ dw = Σj C(n, j) a^(n-j) b^j / (n + j + 1), a = k h, b = c h²/2. The segment is cut into
equal pieces with |a| + |b| ≤ 1; each piece is about 20 terms; each piece's start heading is computed directly from
κ1 and c, never accumulated. Why not the parent clothoid (complete the square and difference two Fresnel values):
it divides by c, so it breaks down as κ2 → κ1 (a nearly circular transition), and it loses digits when |κ1/c| is
large. The local series has neither problem and has no branch to tune.

Measured precision (check_methods.py, against hiprec.py at 60 digits, where the reference itself was cross-checked
by two independent algorithms agreeing to 1e-55 m):

| Quantity | Range tested | Worst error, double |
|---|---|---|
| C(z), S(z) by the chained local series | 0.1 ≤ z ≤ 6 | 1.2e-15 |
| C(z), S(z) by the asymptotic expansion (12 terms) | z = 4, 5, 6 | 7.3e-13, 4.4e-17, 1.1e-16 |
| Clothoid end point, chained local series | 11 cases: τ up to π, egg-shaped, reverse, R 5000 to 4999, 200 m at R 100 | 2.5e-14 m |
| The same by 10-point Gauss-Legendre (independent cross-check) | same 11 cases | 1.2e-13 m |

For example C(1) = 0.7798934003768229 and S(1) = 0.4382591473903548. Road clothoids keep τ ≤ π (German Wikipedia,
above, asks programs to allow T up to π), that is z ≤ √2, so no asymptotic branch is needed; chaining also handles
any length. Precision target in the product: 1e-9 m on element ends is ample against the vectors' 1e-6 m.

### 1.4 Double precision and a local origin

- Store world coordinates as double. A double near N = 2,705,983 m has a spacing of 2^-31 m ≈ 4.7e-10 m, so storage
  is not the problem; the problem is subtracting such numbers and feeding them to trigonometric functions. Compute
  in x = E - E0, y = N - N0 with (E0, N0) the alignment start (or any project origin) and add the origin back only
  when a result leaves the core. Measured: a clothoid end at UTM size came out within 1.1e-10 m of the 60-digit
  value (check_methods.py, part 3).
- GDI+ draws in single precision: `PointF(Single, Single)` ([Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/api/system.drawing.pointf?view=netframework-4.8)).
  A float near 2.7e6 m has a spacing of 0.25 m (near 663,000 m, 0.0625 m). The test point drawn without a local
  origin was 19 mm and 27 mm off; with the origin subtracted in double first, 1.5e-6 m. So the renderer-neutral
  scene holds double coordinates relative to its local origin, and converts to float only after subtracting it.

### 1.5 A point at a lateral offset; the bridge axis

- Offset point: P(s, v) = C(s) + v N(s), N = (-sin φ, cos φ).
- A parallel at constant v has curvature κ / (1 - κv) and length element (1 - κv) ds, valid while 1 - κv > 0. Road
  stations therefore do not measure length along the bridge axis: on the second sample (R 300 m, bridge axis 4.25 m
  outside) the factor is 1 + 4.25/300 = 1.01417, so 14.30 m of stations is 14.50 m along the bridge axis, as the
  decisions file found.
- Bridge axis with an offset d(s) (constant, or linear between stations in phase 1): B(s) = C(s) + d(s) N(s); its
  tangent is (1 - κd) T + d' N, so it is turned from the road tangent by ψ = atan2(d', 1 - κd). SOFiSTiK's secondary
  axes use the same idea: "Offset values can vary along an axis with individual transition type between the
  stations", and "all stations of the main axis will be automatically generated" (axis dialog, Secondary Axis tab).
  Smooth offset transitions can be added later without changing the model.

### 1.6 The inverse: a point to station and offset

For a point P, g(s) = (P - C(s)) · T(s) is continuous along a G1 alignment, and g'(s) = -(1 - κ(s) v(s)) where v is
the point's offset at s. Every local minimum of the distance is a root where g falls through zero, and the foot is
unique on an element while |κ v| < 1. Method (sxgeom.py `station_offset`):

1. Scan the axis in steps of at most 10 m and 0.05 rad of heading change; collect every interval where g goes from
   ≥ 0 to < 0.
2. Refine each by Newton's method on g with g' above, safeguarded by bisection inside the bracket; stop at
   |g| < 1e-10 m.
3. Keep the root with the smallest |v|. Two roots with equal |v| (a point on a centre of curvature, or between two
   curves) are reported as ambiguous; no root means the point lies before the start or after the end, which is an
   Error, never an extrapolation.

The inverse vectors are generated from forward points, so their expected answers are exact by construction
(section 9).

## 2. Vertical profile

### 2.1 Input

PVI-based, as in SOFiSTiK: "Define vertical alignment of an axis along stations using z-coordinates of the
tangential intersection points"; "The curves follow a quadratic parabolic, circular or unsymmertic curve" (their
spelling); for the unsymmetric curve "Distance to Left and Distance to Right" set L1 and L2 "from Intersection
Point" (axis dialog, Vertical Alignment). LandXML has the same four forms (section 6). A profile is a list of PVIs
(station, elevation); every interior PVI carries no curve, a symmetric parabola (L), an unsymmetric parabola
(L1, L2) or a circular arc (R). Grades are the straight lines between PVIs: g = Δz/Δs. Placement rules (enforced by
`sxgeom.Profile` and tested by `vertical.json`): PVI stations increase; the first and last PVI carry no curve; a
curve lies on its own two grade lines, so it may end at a neighbouring PVI but never pass it; two curves may not
overlap. An interior PVI with no curve is an angle point, where the grade changes with no curve (section 8.1).

All lengths are horizontal: "All measurements for a vertical curve are made on the horizontal or vertical plane,
not along the profile grade" ([INDOT Design Manual, Chapter 44 (2012)](https://secure.in.gov/indot/design-manual/files/Ch44_2012.pdf), 44-3.03 item 2).

### 2.2 Elevation and grade

With x measured from the start of the curve (PVC), grades g1 in and g2 out, PVI at (sV, zV):

- Symmetric parabola, length L (INDOT Figure 44-3F): PVC at sV - L/2;
  z = zPVC + g1 x + (g2 - g1) x² / (2L); grade = g1 + (g2 - g1) x / L; high or low point at x = L g1 / (g1 - g2);
  K = L / |A| with A = g2 - g1 in percent.
- Unsymmetric parabola, L1 before and L2 after the PVI (INDOT Figure 44-3H): two parabolas joined at the PVI
  station with a common tangent of grade gm = (g1 L1 + g2 L2) / (L1 + L2). First part:
  z = zPVC + g1 x + (gm - g1) x² / (2 L1); second part, with y measured back from the PVT:
  z = zPVT - g2 y + (g2 - gm) y² / (2 L2). The offset at the PVI is M = L1 L2 (g2 - g1) / (2 (L1 + L2)), INDOT's
  M = L1 L2 (G2 - G1) / (200 L) with grades in percent. Civil 3D's asymmetric parabola is likewise given by a length
  before and a length after the PVI ([To Add Free Vertical Curves to a Profile](https://help.autodesk.com/cloudhelp/2024/ENG/Civil3D-UserGuide/files/GUID-092AA0AE-8219-43D4-89B4-BD126596B10D.htm), seen through a search-result excerpt: unverified).
- Circular arc, radius R, computed exactly: α1 = atan g1, α2 = atan g2, Δ = α2 - α1 (sag if Δ > 0). Tangent length
  along the grade lines T = R tan(|Δ|/2); BVC = (sV - T cos α1, zV - T sin α1); EVC = (sV + T cos α2,
  zV + T sin α2); centre at R from the BVC perpendicular to the first grade line, above for a sag and below for a
  crest; horizontal length Lh = R |sin α2 - sin α1|; arc length R |Δ|. Elevation at h = s - s_centre:
  z = z_apex ± h² / (R + sqrt(R² - h²)) (+ for a sag, - for a crest; z_apex = z_centre ∓ R), which avoids the
  cancellation of z_centre ± sqrt(R² - h²); grade = ± h / sqrt(R² - h²).

A slip worth knowing: INDOT Example 44-3.1 prints the low point as 581.875 - 1.545 = 580.33, but its own formula
gives 500 × 1.75² / (200 × 4) = 1.914, so 579.961. The example is not used as a vector.

### 2.3 The circle computed exactly, and how far the parabola departs from it

Evidence that published data use exact circles: the AL22 dataset (RFI) gives a crest R 5000 from 0 to -1 % a
horizontal length of 49.9975 m; the exact circle gives 49.9975002 m, a parabola with the same K would be 50.0000 m
(published.py, part A'). Its alignment 2 prints 49.8646 m with a grade of -0.009973; the circle gives 49.8625 m for
that grade, and 49.8646 m implies a grade of -0.0099734, so that grade is printed rounded.

The usual approximation replaces the circle by a symmetric parabola on the same PVI with L = R |g2 - g1| (same
curvature at the vertex). Its departure, from circle_vs_parabola.py (circle minus parabola, same PVI):

| Case | R (m) | g1 | g2 | Largest dz (mm) | Lh circle (m) | L parabola (m) | R g⁴/8 (mm) |
|---|---|---|---|---|---|---|---|
| AL22 crest | 5000 | 0 | -1 % | 0.003 | 49.9975 | 50.0000 | 0.006 |
| second sample's grades as a circle | 2800 | +5 % | -3 % | 1.455 | 223.7876 | 224.0000 | 2.188 |
| crest | 10000 | +4 % | -4 % | 3.197 | 799.3608 | 800.0000 | 3.200 |
| crest | 10000 | +5 % | -3 % | 5.195 | 799.2413 | 800.0000 | 7.813 |
| sag | 3000 | -6 % | +6 % | -4.851 | 359.3537 | 360.0000 | 4.860 |
| sag | 20000 | -2 % | +1 % | -0.251 | 599.9100 | 600.0000 | 0.400 |

For equal grades ±g the departure is R(sqrt(1 + g²) - 1) - R g²/2 ≈ -R g⁴/8, which the table confirms (3.197 against
3.200 mm). So the two differ by millimetres at road grades: invisible against the 0.030 m "matches the drawing"
default, but a thousand times the vectors' 1e-6 m. StationX computes each curve as the type the designer gave and
never substitutes one for the other.

LandXML's CircCurve carries both `length` and `radius`, documented only as "Curve length"; whether that length is
horizontal or along the arc is not stated (unverified). For AL22 the two differ by 0.8 mm (49.99750 against
49.99833 m), so an importer takes R as the definition and uses the length only as a check with a stated tolerance.

## 3. Crossfall and crown

### 3.1 The model (ruling 12)

Rows at stations, linear between rows. Each row is either one slope (a plane through the road axis) or two slopes
about a crown point. Stored per row: station, left slope qL, right slope qR, crown offset c. A one-slope row is the
special case qR = -qL (c is then irrelevant).

- Sign: each slope is measured outward from the crown, positive when the surface rises away from the crown. This is
  Civil 3D's sign: its tutorial enters a normal crown as "Left Outside Lane: -2.00%", "Right Outside Lane: -2.00%"
  ([Civil 3D tutorial, superelevation stations](https://help.autodesk.com/cloudhelp/2026/ENG/Civil3D-Tutorials/files/GUID-53B257E3-D572-407F-8582-96B731644DEE.htm));
  the page does not state the rule in words, so the reading "negative falls away from the crown" is inferred from
  the normal-crown values. A deck rising to the left at 2.5 % is qL = +0.025, qR = -0.025. The SOFiSTiK pages read
  do not cover superelevation or its sign (unverified).
- Where the crown sits: at offset c from the road axis (c = 0 on the axis). The profile gives the elevation of the
  road axis (v = 0); therefore the crown lies at z_c = qL c when c ≤ 0 and z_c = -qR c when c > 0, relative to the
  axis.
- Elevation of any point across the deck at offset v: z(s, v) = z_profile(s) + rise(s, v) with
  rise = z_c + qL (v - c) for v ≥ c and rise = z_c + qR (c - v) for v < c.
- Interpolation: qL, qR and c each linear in station between consecutive rows; a one-slope row next to a two-slope
  row interpolates as two slopes. No extrapolation: a station outside the table is an Error for the results that
  need the crossfall (ruling 4), not a held value.
- Transitions (runout, runoff, where rotation starts) are design rules outside StationX: the rows are given. A
  linear change of slope between critical stations is how a superelevation transition is tabulated (critical
  stations in the Civil 3D tutorial above; LandXML's critical stations in section 6).

### 3.2 Reading the crossfall from Civil 3D later

LandXML 1.2 stores superelevation as critical stations with one full rate (`FullSuperelev`, a `slope` whose "Unit of
measure for this item is PERCENT %", J-LandXML p.133), not as left and right slopes at every station (section 6).
Turning that into StationX rows needs the attainment rules Civil 3D applied; a direct table of per-lane slopes at
stations is simpler. Which of the two Civil 3D can export is open until the owner's export arrives (unverified).

## 4. Placing a section

### 4.1 From a road station to the section's frame

1. Bridge-axis point at road station s: B(s) = C(s) + d(s) N(s) (section 1.5).
2. Section line: by default orthogonal to the road axis, i.e. along N(s), which on an arc is the radial direction;
   or turned by an explicit skew angle σ (the default "never typed per support" stays: the direction is computed and
   only a skew is entered). Unit vector of the local +dX axis: u = (cos ψ, sin ψ), ψ = φ + π/2 + σ, so +dX points
   left when σ = 0 and a positive σ turns the section line counter-clockwise seen from above. This skew sign is our
   choice; SOFiSTiK allows "the rotation of a placement in local X, Y, Z direction of the placement's plane or in
   global direction" (axis dialog, Placements) without a sign in the excerpt read (unverified).
3. Local dY is vertical, positive up.
4. With a varying offset, "orthogonal" means orthogonal to the road axis; the section line then makes the angle ψ_B
   = atan2(d', 1 - κd) with the bridge-axis normal, reported as information.

### 4.2 Local (dX, dY) to world (E, N, Z)

- Plan: P = B + dX u, so E = E_B + dX cos ψ, N = N_B + dX sin ψ.
- The point's road station and offset: for an orthogonal section exactly s and d + dX, on any element, because the
  section line is the road normal; for a skewed section from the inverse (section 1.6); on a straight
  s - dX sin σ and d + dX cos σ.
- Elevation (shear, recommended): Z = Z_ref + dY + [surface(P) - surface(B)], where surface = profile + rise and
  Z_ref = profile(s) + rise(s, d) - surfacing is the structure elevation at the bridge axis. Every point keeps its
  vertical distance to the deck reference surface above it. With one slope and an orthogonal section this is
  Z = Z_ref + dY + q dX, q the slope along +dX; the two sample workbooks compute exactly this (their points sheets,
  section 8.1), which is consistent but not the reason for the choice. On a skewed section the points sit at other
  stations, so the profile grade enters as well; the workbooks' rule leaves it out (section 8.4).

### 4.3 Shear or rotation, and why

Rotation turns the section rigidly about the longitudinal axis through B by α = atan q: horizontal position
B + (dX cos α - dY sin α) u and Z = Z_ref + dX sin α + dY cos α. Shear (above) keeps dX horizontal and dY vertical.

Recommended: shear, because

1. crossfall is a slope, rise over horizontal run (the Civil 3D values above are percent slopes), so the deck
   surface is z = z_axis + q·v in horizontal offset; under shear a deck point at dX lands on that surface at
   horizontal offset dX, under rotation it lands at dX cos α;
2. drawings dimension cross-sections horizontally and vertically, and dY is read as a vertical distance;
3. the level comparison subtracts depth and bearing height vertically (section 5), which is consistent only with
   vertical dY;
4. webs, piers and bearings stay vertical; under rotation every point below the deck moves sideways by dY sin α.

The difference is not small: on the samples, rotation would move points by up to 89 mm in plan (bridge 1: 2.5 %,
3.5 m deep) and 94 mm (bridge 2: 5.75 %, 1.5 m deep), and by up to 1.1 and 2.9 mm in Z (samples.py). Rotation is
right only for a structure built perpendicular to its deck (for example girders set square to a superelevated
deck); that is a property of the section type, so it belongs to the section (a later template option), not to the
crossfall.

Open point for the template design (not decided here): under shear with two slopes, points below the deck follow
the crown kink too (a roof-shaped soffit). A box under a crowned deck usually has a flat bottom slab; templates will
need to say which points follow the surface and which follow the axis level.

The section plane itself is vertical: it contains the section line and the vertical, so dY stays vertical along the
grade too. SOFiSTiK offers both for a placement, "Orthogonal to Axis" and "Vertical" (axis dialog, Placements,
"Placement's Orientation"). A plane orthogonal to the 3D axis leans by the grade: a point 1.5 m below the deck moves
1.5 m × g along the axis, 75 mm at 5 %, and rises by about 1.5 m × g²/2, 1.9 mm. Recommended: vertical, for the
reasons above (vertical piers, vertical levels); the leaning plane, like rotation, would belong to a section type if
it is ever needed.

## 5. Level comparison at a support

Ruling 14: information, never pass or fail. The quantities, with the names the sample workbooks use (their
formulas, read from the "Level Verification Calculations" table, hidden in the second workbook, are the test oracle
only):

| Quantity | Definition in StationX | Sample workbook column and formula |
|---|---|---|
| Road profile elevation | z_road = profile(s) at the support station, on the road axis | Alignment Elevation |
| Structure elevation (top of structure at the bridge axis) | z_str = z_road + rise(s, d) - surfacing | Structure Elevation = offset × e + Alignment Elevation - Asphalt Thickness |
| Pier top elevation | z_pier = z_str - depth - bearing height (0 at a fixed axis) | Pier Elevation = Structure Elevation - Superstructure Depth - Bearing Height; Bearing Height = 0 if "Fixed axis" |
| Top of foundation | z_ftop = founding level + foundation thickness | Top of Foundation Concrete = Foundation Level + Foundation Depth |
| Height from current levels | h_cur = z_pier - z_ftop | Pier Height (Calculated) |
| Designer's height | h_des, typed from the drawing | Pier Height (IFC DWG) |
| Difference | Δh = h_cur - h_des (recommended display) | Height Difference = Pier Height (IFC DWG) - Pier Height (Calculated), the opposite sign |

Notes:

- The workbooks always add offset × e, whatever side the bridge axis is on; StationX uses rise(s, d) with the side,
  which gives the same values on both samples under the reading of section 8.
- Open for the owner (one question): the sign of the difference. Recommended "current minus designer" (positive:
  the pier must be taller than drawn), because the phrase "difference from the designer's height" reads that way;
  the alternative keeps the workbooks' "designer minus current", which the decisions file quoted (A1 -0.872 m).
- These are values at the bridge-axis point. Bearing-specific levels (each bearing at its own offset, with the
  crossfall) come from section points later.

## 6. LandXML 1.2

The official schema host (landxml.org) refused every connection during this study (again on 2026-12-03), so the
element definitions below are taken from two documents that reproduce LandXML 1.2: J-LandXML Ver.1.8 (MLIT and OCF,
"LandXML1.2"-based, [PDF](https://www.mlit.go.jp/tec/content/J-LandXML_schema_v18.pdf), page numbers are PDF pages)
and the InfraModel
schema ("Inframodel, subset of LandXML 1.2", [XSD](https://raw.githubusercontent.com/buildingSMART-Finland/InfraModel/main/schema/inframodel-raw.xsd)).
Both are subsets; anything they omit is marked.

Alignment, `Alignments/Alignment/CoordGeom` (a sequence of):

- `Line`: children `Start`, `End`; attributes include `length`, `dir`, `staStart`.
- `Curve`: required `rot` (`cw`/`ccw`; "defines whether the arc travels clockwise or counter-clockwise from the
  Start to End point", J-LandXML p.123); `radius`, `length`, `chord`, `crvType` (arc or chord), `dirStart`,
  `dirEnd`, `staStart`; children `Start`, `Center`, `End` (and `PI`).
- `Spiral`: required `length`, `radiusStart`, `radiusEnd`, `rot`, `spiType`; "An "infinite" spiral radius is
  denoted by the value "INF"" (InfraModel annotation); optional (LandXML 1.1 mirror and InfraModel) `constant`,
  `theta`, `totalX`, `totalY`, `tanLong`, `tanShort`, `chord`, `dirStart`, `dirEnd`, `staStart`; children `Start`,
  `PI`, `End`. `spiType` enumeration (J-LandXML p.119): biquadratic, bloss, clothoid, cosine, cubic, sinusoid,
  revBiquadratic, revBloss, revCosine, revSinusoid, sineHalfWave, biquadraticParabola, cubicParabola, japaneseCubic,
  radioid, weinerBogen.
- Points are "northing easting" or "northing easting elevation" (`Point` type, J-LandXML p.120): north first.
- `station`: "the actual measured distance along the geometry ... where no station equations are applied"
  (J-LandXML p.117).

Profile, `Alignment/Profile/ProfAlign` ("will typically represent a proposed vertical alignment"), a sequence of
(InfraModel annotations):

- `PVI`: "station elevation".
- `ParaCurve`: a PVI "and a parabolic vertical curve defined by the "length" attribute".
- `UnsymParaCurve`: a PVI "with an unsymetrical parabolic vertical curve defined by "lengthIn and "lengthOut"".
- `CircCurve`: a PVI "with a circular vertical curve defined by "length and "radius" attributes" (length meaning
  unstated, section 2.3).
- The same three annotations, with `length` and `radius` (CircCurve), `length` (ParaCurve) and `lengthIn`,
  `lengthOut` (UnsymParaCurve) as required doubles, appear in a mirror of the LandXML 1.1 schema
  ([Liquid Technologies, LandXML-1.1.xsd](https://schemas.liquid-technologies.com/NIEM/2.0/landxml-1_1_xsd.html));
  the 1.2 file itself could not be opened (unverified that 1.2 changed nothing here).
- `ProfSurf` holds a ground profile (J-LandXML p.77 example).

Superelevation, `Alignment/Superelevation` (J-LandXML pp.70, 128): attributes `staStart`, `staEnd`; children
`BeginRunoutSta`, `BeginRunoffSta`, `FullSuperSta`, `FullSuperelev` (a slope in percent), `RunoffSta`,
`StartofRunoutSta`, `EndofRunoutSta`, `AdverseSE`, `Feature`. The J-LandXML example writes `FullSuperelev` 6. and
critical stations; per-lane cross slopes are not elements of it.

What Civil 3D writes, from Autodesk's table ([About Supported LandXML Data for Import and Export, 2026](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-UserGuide/files/GUID-4D10ABA5-5EA0-41A8-BB61-C3F446CE7C6B.htm)):

- CoordGeom: "As lines, curves, and spirals" (import also reads irregular lines).
- ProfAlign: "Design profiles with lines, circular vertical curves, parabolic, symmetric, and asymmetric vertical
  curves".
- Superelevation: listed for import and export without detail.
- Station equations are imported and exported but "used only for display and reporting purposes" (2015 edition of
  the same page).
- Which `spiType` values and which superelevation children Civil 3D actually writes: unverified until the owner's
  export with a coordinate table arrives (ruling 15 and the owner's to-do list).

How a clothoid looks in a file (J-LandXML p.63): `<Spiral length="37.5" radiusEnd="150." radiusStart="INF"
rot="ccw" spiType="clothoid">` with `Start`, `PI`, `End` coordinates; section 7 shows these numbers reproduce to
1 µm.

Import rules this implies for StationX: read `rot` into the curvature sign; read `INF`; swap the coordinate order;
take the radii and lengths as the definition and use every printed coordinate, direction and station as a check
with a stated tolerance (the AL22 file below shows that a published dataset can carry a wrong column); accept
`spiType="clothoid"` in phase 1 and report any other type as an Error naming the type.

## 7. Published clothoid examples, and our results against them

`geometry/published.py` computes every case from the published inputs only.

### 7.1 J-LandXML Ver.1.8, PDF p.63 (a clothoid written in LandXML)

Line BP to KA1-1 (printed length 94.906), Spiral KA1-1 to KE1-1 (L 37.5, R ∞ to 150, ccw), Curve R 150 ccw with its
centre, coordinates to 1e-6 m. Starting at KA1-1 with the line's direction:

| Check | Result (model minus printed) |
|---|---|
| Spiral end KE1-1 | dE 0.000 mm, dN 0.000 mm |
| Spiral PI (start + long tangent 25.020492 m) | 0.000 mm, -0.000 mm |
| Curve centre (KE1-1 + 150 m on the left normal) | -0.001 mm, 0.000 mm |
| Curve end KE1-2, distance from the centre minus 150 | 0.001 mm |
| Heading KA1-1 to printed PI against the line; PI to KE1-1 against the spiral end | 5.6e-9 rad; -2.7e-8 rad |

A = 75, τ = 0.125, X = 37.441449, Y = 1.560757. The printed example is exact to its last digit.

### 7.2 buildingSMART AL22 (RFI), alignment 1

Each segment computed from its own published start (X to 0.1 mm, Y printed to 1 mm, direction to 1e-9 rad) and
compared with the next segment's published start:

| Segment | Type | dX (mm) | dY (mm) | d direction (rad) |
|---|---|---|---|---|
| 1 | line 234.719412 | 0.015 | 0.047 | 0 |
| 2 | clothoid ∞ to R 1000 left, 40 | 0.028 | 0.013 | -7.0e-9 |
| 3 | arc R 1000 left, 193.464471 | -0.045 | -0.489 | 1.2e-8 |
| 4 | clothoid R 1000 left to ∞, 40 | -0.012 | -0.226 | -7.0e-9 |
| 5 | line 38.981516 | 0.005 | 0.172 | 0 |
| 6 | clothoid ∞ to R 1000 right, 40 | -0.013 | 0.774 | 7.0e-9 |
| 7 | arc R 1000 right, 109.431750 | -0.003 | -0.307 | -9.0e-9 |
| 8 | clothoid R 1000 right to ∞, 40 | -0.007 | -0.163 | 7.0e-9 |

All within the printing precision (Y to the millimetre; the published end directions differ from start + L/(2R) by
7e-9 rad, their rounding).

Alignment 2 of the same dataset is internally inconsistent: its "Start Direction" column disagrees with the
direction of its own straight segments' coordinates by 0.07 to 0.30 rad, while lengths, radii and coordinates agree
with each other (propagating from the coordinate direction of line 3 through clothoid, arc, clothoid reproduces the
start of line 7 within 1.2 mm and 3.2 mm, and 4e-6 rad). It is excluded from the vectors and kept as a reminder that
imports must check consistency.

### 7.3 WSDOT Highway Surveying Manual M 22-97, Chapter 11 (January 2005), pages 11-14 to 11-16

D = 6°00', Ls = 3.6 stations (360 ft), Δ = 100°. The manual's values come from "Field Tables for Engineers, Spirals
1984" and its own approximate formulas (R = 5730/D, Q = 0.0727 a Ls³). With the exact US arc definition
R = 18000/(πD) = 954.9297 ft:

| Quantity | Published | Clothoid (this implementation) | Difference (ft) |
|---|---|---|---|
| spiral angle DE | 10°48' = 10.8° | 10.800000° | 0.0000 |
| t (k, abscissa of the shifted PC) | 179.787 | 179.787027 | +0.0000 |
| chord CS | 359.432 | 359.431831 | -0.0002 |
| x (X) | 358.718 | 358.723002 | +0.0050 |
| y (Y) | 22.570 | 22.562126 | -0.0079 |
| Q (shift p) | 5.645 | 5.647696 | +0.0027 |
| DF (chord deflection) | 3°36' | 3.598916° | -0.0011° |

The published x and y are not consistent with the published chord (sqrt(358.718² + 22.570²) = 359.427, not
359.432), while the clothoid matches the published chord and t; and the manual's own Q is 5.6532 by its formula
against 5.645 from its table. This example therefore documents the size of legacy table approximations (about
0.01 ft) and is a loose check only (tolerance 0.01 ft), not a precision vector. The manual's T = 1324.65 ft is
reproduced as 1324.6419 ft with the exact Q.

## 8. The two sample bridges (test examples only)

Ruling 7 lets the two bridges' numbers serve as test examples; ruling 5 forbids importing them or copying their
layout. So each bridge is defined here in the StationX model by hand, the way a user would type it, then computed,
and the workbooks' values are compared as test results. No residual below is a finding to fix in the old files.

- Script: `geometry/samples.py` (prints the tables of this section); full results with every residual:
  `geometry/samples_result.json` (written by `samples.py --json`); vectors: `geometry/vectors/sample_bridge1.json`
  and `sample_bridge2.json` (section 9).
- Reading: openpyxl 3.1.5, `data_only=True` (the values Excel cached at the last save), read-only; table headers
  normalised by collapsing whitespace (they contain line breaks). Tables read: `PROFILE_DATA`, `SECTION_DATA`,
  `AXIS_DATA`, `COORDINATE_DATA`, `SECTION_PROPERTY`, `Level_Verification_Calculations` (hidden in bridge 2) and the
  `Points` sheet (values only, no formulas; bridge 1 holds SEC06 only, bridge 2 all 11 axes).

### 8.1 How the workbook values map onto the model

What the workbooks type and what they compute (read from their formulas):

- Profile: segments typed as PVC, PVI and PVT (station, elevation). "Alignment Elevation" is a `LET` array formula:
  a (s - PVC)² + G1 (s - PVC) + z_PVC on a "Vertical Curve" segment, with a = (G2 - G1) / (2L) and L = PVT - PVC,
  and G1 (s - PVC) + z_PVC on a "Straight". This is the symmetric parabola of section 2.2 when the PVI is centred,
  which it is in both files.
- Levels: Structure Elevation = offset × e + Alignment Elevation - Asphalt Thickness; Pier Elevation = Structure
  Elevation - Superstructure Depth - Bearing Height (0 at a "Fixed axis"); Top of Foundation Concrete = Foundation
  Level + Foundation Depth; Pier Height (Calculated) = Pier Elevation - Top of Foundation Concrete; Height
  Difference = Pier Height (IFC DWG) - Pier Height (Calculated).
- Plan: every axis has typed X, Y (to 1 mm) and θ. The Points sheets follow E = X + ΔX cos θ, N = Y + ΔX sin θ,
  Z = Structure Elevation + ΔY + e·ΔX exactly (0.0 m difference over the 33 + 102 points whose side agrees; checked
  in this study with the typed X, Y, θ). That is the shear rule of section 4.2 for an orthogonal section.

Model choices (each one is an input a user would type; the numbers are in 8.2 and 8.3):

1. Road axis. Neither workbook stores it. It is reconstructed by least squares from the typed bridge-axis points,
   keeping the station spacing, because the stations are road stations (ruling 8): bridge 1 a line,
   P_i = P0 + (s_i - s_ref) u; bridge 2 an arc whose parallel 4.25 m outside passes the points,
   B_i = C + (R + 4.25)(cos λ_i, sin λ_i) with λ_i = λ0 + (s_i - s_ref) / R (Gauss-Newton from an algebraic circle).
   The start point is then rounded to 0.1 mm and taken as exact input.
2. Side of the bridge axis: the workbook's +ΔX side in both files, left in bridge 1 and right in bridge 2. Reason:
   each workbook adds offset × e to the road elevation and its Points rise toward +ΔX; one plane through the road
   axis allows both only when the bridge axis is on the rising +ΔX side. Bridge 2 confirms it independently: its
   points lie on a radius 4.25 m larger than the road arc, and the outside of a left curve is on the right.
3. θ is the direction of the workbook's +ΔX axis, degrees counter-clockwise from +E: θ = ψ in bridge 1 and
   θ = ψ - 180° in bridge 2, where ψ is the direction of the model's +dX (left) axis (section 4.1).
4. Crossfall: one slope through the road axis, rising toward the bridge axis (bridge 1 qL = +0.025, qR = -0.025;
   bridge 2 qL = -0.0575, qR = +0.0575), given at both ends of the modelled range.
5. Profile: the `PROFILE_DATA` segments turned into a PVI list (`samples.py`, `profile_from_segments`): every segment
   end becomes a PVI. In bridge 2 the straight after the curve runs at (784.75 - 788.102) / 111.75 = -0.0299955,
   while the curve ends at -0.03, so the curve's PVT becomes an angle point (a grade change of 4.5e-6 with no curve).
   Reading the profile as three PVIs instead (the curve's -3 % carried to the last typed point) moves the road
   elevation by up to 0.241 mm. At an angle point the grade has two values; the core should report the grade behind
   and the grade ahead, and the vectors test only the elevation there.
6. Supports: depth and bearing height from each axis's section, bearing height 0 at a "Fixed axis", as the
   workbooks do; founding level, foundation thickness and the designer's height from `AXIS_DATA`.

### 8.2 Bridge 1: straight road axis, bridge axis 9.425 m left

| Input | Value |
|---|---|
| Road axis | start E 666918.7164, N 2704842.4782 at station 2400.000; heading -0.184186489690 rad (azimuth 100.553109°); one straight of 250 m (to 2650.000) |
| Bridge axis | constant offset +9.425 m (left) |
| Profile | PVIs (1605.370, 732.402) and (4050.829, 718.218): one grade, -0.00580013813 |
| Crossfall | one slope rising to the left at 2.5 %: rows (2400, +0.025, -0.025, 0) and (2650, +0.025, -0.025, 0) |
| Section data | surfacing 0.06 m, superstructure depth 3.5 m, bearing height 0 |

The line is the least-squares fit through the 33 typed bridge-axis points (4 supports, 29 coordinate axes); the
road-axis start is the fitted bridge-axis point at station 2400 moved 9.425 m to the right.

Supports, plan (residual = model minus workbook; "along" and "across" are the residual resolved on the road axis,
across positive to the left):

| Axis | Type | Station | E | N | θ (deg) | dE (mm) | dN (mm) | along (mm) | across (mm) | dθ (deg) |
|---|---|---|---|---|---|---|---|---|---|---|
| A1 | Bearing | 2429.020 | 666948.9717 | 2704846.4289 | 79.446891 | -0.30 | -0.14 | -0.27 | -0.19 | +0.00001 |
| P1 | Fixed | 2485.020 | 667004.0245 | 2704836.1726 | 79.446891 | +0.49 | -0.36 | +0.55 | -0.27 | +0.00001 |
| P2 | Fixed | 2561.020 | 667078.7390 | 2704822.2535 | 79.446891 | -0.00 | +0.48 | -0.09 | +0.47 | +0.00001 |
| A2 | Bearing | 2617.020 | 667133.7918 | 2704811.9973 | 79.446891 | -0.21 | +0.25 | -0.25 | +0.21 | +0.00001 |

The 29 coordinate axes: worst plan residual 0.74 mm, |dθ| ≤ 0.00001°. The typed X, Y are rounded to 1 mm, so a
line fitted through them leaves residuals of this size.

Supports, levels (StationX's level comparison, ruling 14; Δh with the sign recommended in section 5):

| Axis | Station | z road | grade | z structure | z pier top | z top of foundation | h current | h designer | Δh = current - designer |
|---|---|---|---|---|---|---|---|---|---|
| A1 | 2429.020 | 727.624716 | -0.005800 | 727.800341 | 724.300341 | 716.400 | 7.900341 | 7.300 | +0.600341 |
| P1 | 2485.020 | 727.299908 | -0.005800 | 727.475533 | 723.975533 | 687.500 | 36.475533 | 36.477 | -0.001467 |
| P2 | 2561.020 | 726.859098 | -0.005800 | 727.034723 | 723.534723 | 688.200 | 35.334723 | 35.336 | -0.001277 |
| A2 | 2617.020 | 726.534290 | -0.005800 | 726.709915 | 723.209915 | 719.900 | 3.309915 | 2.710 | +0.599915 |

Every elevation and height, at the supports and at the 29 coordinate axes, equals the workbook's value (largest
difference 0.0 m in double). The workbook shows Δh with the opposite sign (designer minus current).

### 8.3 Bridge 2: left arc R 300 m, bridge axis 4.25 m right (outside)

| Input | Value |
|---|---|
| Road axis | start E 663427.6015, N 2705982.9897 at station 1100.000; heading 3.194822413057 rad (azimuth 266.950159°); one arc of 160 m (to 1260.000), curvature +1/300 (left) |
| Bridge axis | constant offset -4.25 m (right, the outside of the curve) |
| Profile | PVIs (970.982, 785.862); (1082.982, 791.462) with a symmetric parabola L = 224; (1194.982, 788.102) an angle point; (1306.732, 784.750) |
| Crossfall | one slope rising to the right at 5.75 %: rows (1100, -0.0575, +0.0575, 0) and (1260, -0.0575, +0.0575, 0) |
| Section data | surfacing 0.06 m, superstructure depth 1.5 m, bearing height 0.4 m (Abutment, Bearing Pier), 0 (Fixed Pier) |

The arc (centre E 663443.5629, N 2705683.4146) is fitted to 10 of the 11 typed bridge-axis points, with R fixed:

| Fit | R (m) | rms (mm) | worst plan residual without P3 (mm) | P3 along / across (mm) |
|---|---|---|---|---|
| R free, all 11 points | 299.9975 | 12.7 | 10.4 | +38.9 / -0.9 |
| R free, P3 left out | 299.9176 | 3.3 | 7.1 | +42.9 / -1.1 |
| R = 300 m, P3 left out (the model) | 300 | 3.4 | 7.6 | +42.8 / -0.8 |

P3's typed point lies about 43 mm along the axis from where its station puts it on the arc through the other ten,
so it is left out of the fit (one point would otherwise pull the arc) and its residual is reported. Fixing R at the
round 300 m raises the rms only from 3.3 to 3.4 mm: the typed points do not tell the two radii apart.

All axes, plan:

| Axis | Type | Station | E | N | θ (deg) | dE (mm) | dN (mm) | along (mm) | across (mm) | dθ (deg) |
|---|---|---|---|---|---|---|---|---|---|---|
| A1 | Bearing | 1132.600 | 663394.5208 | 2705983.6860 | 99.275982 | +2.79 | +7.05 | -3.89 | -6.50 | -0.00302 |
| P1 | Bearing | 1156.270 | 663371.0065 | 2705978.8865 | 103.796619 | -1.48 | -2.50 | +2.03 | +2.08 | -0.00208 |
| P2 | Fixed | 1184.860 | 663343.2199 | 2705970.6416 | 109.256907 | +2.88 | +0.60 | -2.92 | +0.38 | -0.00299 |
| P3 | Bearing | 1213.500 | 663316.2978 | 2705959.7689 | 114.726744 | -39.18 | -17.15 | +42.76 | -0.81 | +0.00564 |
| A2 | Bearing | 1237.120 | 663294.9563 | 2705948.9031 | 119.237832 | +1.26 | +3.09 | -2.60 | -2.08 | +0.07123 |
| S1 | Coordinate | 1144.440 | 663382.7113 | 2705981.5172 | 101.537255 | -0.65 | -1.80 | +1.00 | +1.64 | -0.76644 |
| S2 | Coordinate | 1170.570 | 663357.0101 | 2705975.0937 | 106.527718 | -1.90 | -1.32 | +2.19 | +0.73 | -0.00188 |
| S3 | Coordinate | 1199.160 | 663329.6479 | 2705965.5342 | 111.988006 | -1.11 | +0.15 | +0.97 | -0.56 | -0.00229 |
| S4 | Coordinate | 1225.290 | 663305.5382 | 2705954.5552 | 116.978468 | -1.84 | +0.24 | +1.53 | -1.04 | +0.62307 |
| E1 | Coordinate | 1131.810 | 663395.3117 | 2705983.8141 | 99.125103 | -0.32 | -2.85 | +0.77 | +2.76 | +0.20310 |
| E2 | Coordinate | 1237.910 | 663294.2577 | 2705948.5108 | 119.388710 | +0.65 | -2.16 | +0.49 | +2.20 | -0.42519 |

In the model every direction is computed (orthogonal to the road axis, i.e. radial) and a deviation is an explicit
skew (the decisions file's default). A1 to P3 are radial within 0.006°; A2, S1, S4, E1 and E2 are not. Entered as
skews (typed θ minus the orthogonal direction: A2 -0.07123°, S1 +0.76644°, S4 -0.62307°, E1 -0.20310°,
E2 +0.42519°), they reproduce the workbook's section points (8.4).

Supports, levels:

| Axis | Station | z road | grade | z structure | z pier top | z top of foundation | h current | h designer | Δh = current - designer |
|---|---|---|---|---|---|---|---|---|---|
| A1 | 1132.600 | 789.278547 | -0.007721 | 789.462922 | 787.562922 | 776.591 | 10.971922 | 10.100 | +0.871922 |
| P1 | 1156.270 | 788.995749 | -0.016174 | 789.180124 | 787.280124 | 777.191 | 10.089124 | 10.100 | -0.010876 |
| P2 | 1184.860 | 788.387364 | -0.026385 | 788.571739 | 787.071739 | 777.583 | 9.488739 | 9.500 | -0.011261 |
| P3 | 1213.500 | 787.546543 | -0.029996 | 787.730918 | 785.830918 | 776.744 | 9.086918 | 9.100 | -0.013082 |
| A2 | 1237.120 | 786.838049 | -0.029996 | 787.022424 | 785.122424 | 776.408 | 8.714424 | 8.100 | +0.614424 |

Every elevation and height, at the supports and at the 6 coordinate axes, equals the workbook's within 1.1e-13 m.
The workbook's own differences (designer minus current) are the same numbers with the opposite sign: A1 -0.872 m,
A2 -0.614 m, P1 to P3 +0.011 to +0.013 m, as the decisions file recorded.

### 8.4 Section points

Shear (section 4.2) against the workbooks' Points sheets, worst residual over the points of the section:

| Bridge | Axis | Station | Section | Points | Side disagrees (ruling 13) | Orthogonal: plan (mm) | Orthogonal: Z (mm) | With the skew: plan (mm) | With the skew: Z (mm) | Rotation instead of shear: plan (mm) | Rotation: Z (mm) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | SEC06 | 2463.020 | SEC06 | 34 | point 38 | 0.4 (the other 33) | 0.00 | - | - | 89.0 | 1.1 |
| 2 | A1 | 1132.600 | Abutment | 8 | none | 7.7 | 0.00 | - | - | 93.9 | 2.9 |
| 2 | A2 | 1237.120 | Abutment | 8 | none | 10.2 | 0.00 | 3.3 | 0.22 | 93.9 | 2.9 |
| 2 | E1 | 1131.810 | Abutment | 8 | none | 22.0 | 0.00 | 2.9 | 0.16 | 93.9 | 2.9 |
| 2 | E2 | 1237.910 | Abutment | 8 | none | 44.7 | 0.00 | 2.3 | 1.34 | 93.9 | 2.9 |
| 2 | P1 | 1156.270 | Bearing Pier | 10 | none | 3.1 | 0.00 | - | - | 89.0 | 2.6 |
| 2 | P2 | 1184.860 | Fixed Pier | 10 | none | 3.3 | 0.00 | - | - | 89.0 | 2.6 |
| 2 | P3 | 1213.500 | Bearing Pier | 10 | none | 43.4 | 0.00 | - | - | 89.0 | 2.6 |
| 2 | S1 | 1144.440 | Coordinate | 10 | none | 80.6 | 0.00 | 1.9 | 0.99 | 89.0 | 2.6 |
| 2 | S2 | 1170.570 | Coordinate | 10 | none | 2.5 | 0.00 | - | - | 89.0 | 2.6 |
| 2 | S3 | 1199.160 | Coordinate | 10 | none | 1.3 | 0.00 | - | - | 89.0 | 2.6 |
| 2 | S4 | 1225.290 | Coordinate | 10 | none | 66.2 | 0.00 | 1.9 | 1.93 | 89.0 | 2.6 |

- Ruling 13 at work: SEC06 point 38 is typed ΔX = +0.25 with side "S". The workbook placed it at -0.25 m in plan
  (from the side) but computed its Z from +0.25 m (from the signed offset), 0.50 m apart. StationX blocks such a
  section and everything that depends on it; SEC01 to SEC08 carry the same point 38, SECA and SECD do not. Points
  with ΔX = 0 (point 6 typed "S", point 14 typed "N") agree with either side. The other 33 points of SEC06, computed
  for this test anyway, match within 0.4 mm in plan and 0.00 mm in Z.
- Sample 1's workbook as the owner has it on 2026-12-14 holds the Points of 33 sections, not SEC06 alone: 27 of
  SEC01 to SEC08, each blocked at point 38 as above, and A1, A2, P1, P2 and SECD twice, none blocked. With point 38
  left out, every one matches within 0.7 mm in plan and 0.00 mm in Z. `samples.py` prints them all; the table
  above keeps SEC06 for them, and `sample_bridge1.json` carries SEC06 and A1.
- Orthogonal sections of bridge 2: the plan residual is the axis point's residual plus the θ deviation times the
  offset (S1: 0.766° at 5.95 m is 79.6 mm; P3 carries its own 43 mm). Z equals the workbook's, because for an
  orthogonal section the shear rule is the workbook's rule.
- With the explicit skews the plan residuals fall to 1.9 to 3.3 mm, and Z now differs from the workbook by up to
  1.93 mm (S4). This is the method, not the data: on a skewed section line the points sit at other stations, and
  StationX evaluates the deck surface at each point's own station (section 4.2), so the grade enters
  (S4: 5.95 m × sin 0.623° × 3 % = 1.9 mm), while the workbook's Z = Z_ref + dY + e·dX leaves it out. At larger
  skews it matters: 30° and 6 m at 3 % is 90 mm.
- Rotation instead of shear would move the points by up to 94 mm in plan and 2.9 mm in Z (section 4.3).

### 8.5 What the samples cover, and what they do not

- Covered: a straight and a left arc road axis; constant offsets to the left and to the right; a symmetric crest
  parabola, an angle point and straight grades; one-slope crossfall rising left and rising right; orthogonal and
  slightly skewed sections; the level comparison at 9 supports, bearing and fixed; the ruling-13 block.
- Not covered, and therefore in the analytic and published vectors (section 9): clothoids, arcs to the right,
  unsymmetric and circular vertical curves, two slopes about a crown, crossfall changing along the stations, a
  varying offset, large skews, and the inverse (point to station and offset).

## 9. Test vectors

`geometry/vectors/`: 10 JSON files (UTF-8), 105 cases, 1906 comparisons; `check_vectors.py` passes all of them.

### 9.1 The files

| File | Cases | Source | What it tests |
|---|---|---|---|
| `fresnel.json` | 9 | analytic | C(z), S(z) for z = 0.1 to 6 (DLMF 7.2.7, 7.2.8) |
| `horizontal_elements.json` | 11 | analytic | one element starting at (500000, 2700000) with heading 0.6 rad: a straight; arcs left and right; clothoids out of and into a straight (left and right), egg-shaped both ways (R 300 to R 250 and back), reverse through an inflection (R 400 right to R 600 left), R 5000 to R 4999, a spiral angle of π/2; E, N, heading and curvature at 0, L/3, L/2 and L, and for the clothoids next to a straight the standard quantities A, τ, X, Y, p, k and the long and short tangents |
| `alignment.json` | 4 | analytic | an 11-element road axis at UTM size (station 1000 to 1970: a left curve R 300 with clothoids, then a right compound curve R 450 and R 300 joined by an egg-shaped clothoid): every element end; 69 forward points at offsets 0, +7.5 and -12 m; the same 69 points inverted to station and offset; 2 points with no perpendicular foot (an Error) |
| `vertical.json` | 9 | analytic 7, published 2 | profile A (symmetric, unsymmetric and circular curves), B (a circular sag), C (a curve that fills its two grade lines, an angle point, a circular sag); for each circle also T, BVC, EVC, the horizontal and arc lengths and its departure from the same-K parabola at the PVI; the AL22 crest and sag horizontal lengths; three invalid profiles and stations outside the profile (Errors) |
| `crossfall.json` | 2 | analytic | five rows (one slope each way, a normal crown, a crown 1.5 m left, a crown 2 m right): qL, qR, crown offset and rise at 9 stations × 7 offsets; stations outside the table (an Error) |
| `section_placement.json` | 9 | analytic | on the road axis of `alignment.json`: bridge-axis point, ψ, ψ_bridge, Z_ref and the 8 points of a box section placed on a straight, an arc and a clothoid; skews of +20° and -15° (the second across an element end); a varying offset; two slopes about a moving crown; rotation for comparison |
| `level_comparison.json` | 3 | analytic | the quantities of section 5 at a bearing axis, a fixed axis and a bearing of 0.4 m |
| `published_clothoids.json` | 10 | published | J-LandXML p.63 (spiral end, PI and curve centre); AL22 alignment 1, segments 1 to 8; WSDOT M 22-97 (loose) |
| `sample_bridge1.json` | 35 | sample bridge | the 4 supports and 29 coordinate axes of 8.2; SEC06 (blocked by ruling 13) and the SECA points at A1 |
| `sample_bridge2.json` | 13 | sample bridge | the 5 supports and 6 coordinate axes of 8.3; the Abutment points at A1; the Coordinate points at S1 with the skew +0.76644° |

### 9.2 Format

```json
{ "schema": "stationx-geometry-vectors/1", "file": "alignment.json", "title": "...", "generated": "2026-12-03",
  "generator": "geometry/make_vectors.py (expected values: geometry/hiprec.py, 60 digits)",
  "conventions": { "heading": "...", "curvature": "...", "offset": "...", "crossfall": "...", "section": "..." },
  "tolerances": { "length": { "abs": 1e-6 }, "angle": { "abs": 1e-9 }, "grade": { "rel": 1e-9, "floor": 1e-3 } },
  "cases": [ { "id": "AL-INVERSE", "source": "analytic", "ref": "facts-geometry.md 1.6",
               "inputs": { }, "expected": { }, "tolerance": { } } ] }
```

- `id` is unique within its file. `source` is `analytic`, `published` or `sample-bridge`; `ref` names the section of
  this document or the published page, and published cases add the `url`.
- `conventions` restates the math frame of 1.1 in every file, so that one file can be read alone: heading in radians
  counter-clockwise from +E, curvature and offsets positive to the left, crossfall rows (station, qL, qR, crown
  offset) with each slope measured outward from the crown, section dX positive to the left at zero skew, skew
  counter-clockwise seen from above.
- `expected` holds values, or `{"result": "error: ..."}` for an input StationX must refuse. An implementation passes
  such a case by raising or reporting an Error, never by extrapolating or clamping.
- A case may replace a tolerance with its own (`tolerance`, with a `why`); the published cases do, from their
  printing precision.
- The sample-bridge files carry the whole model (`model`) and, per case, the workbook's values and the residuals as
  information (`workbook`, `residual_model_minus_workbook`, `residual_mm`). Those are not expected values.

### 9.3 Expected values and tolerances

- Analytic cases: expected values from `hiprec.py` at 60 significant digits with its own algorithms (the clothoid
  series in one piece, cross-checked by the parent-clothoid Fresnel formula; the exact circle with a 60-digit square
  root; Newton's method at 60 digits for the inverse), written as the nearest double. The double implementation
  agrees to 5.8e-10 m in lengths (most of it is the spacing of doubles near 2.7e6 m), 1e-15 rad in angles,
  4.4e-17 in grades and 1.2e-15 in Fresnel values; `make_vectors.py` prints these per file.
- Published cases: the printed numbers, each with a tolerance set by its printing precision: J-LandXML 5e-6 m;
  AL22 1 mm and 2e-8 rad; AL22 vertical 5e-5 m; WSDOT 0.01 ft, a loose check (section 7.3).
- Sample-bridge cases: the model's own exact values for the inputs in `model`, computed like the analytic ones. The
  workbooks are compared in section 8, not here.

Tolerance kinds (every expected field has one; `check_vectors.py` holds the map from field name to kind):

| Kind | Rule | Fields |
|---|---|---|
| length | abs 1e-6 m | coordinates, stations, offsets, lengths, elevations, heights |
| angle | abs 1e-9 rad (1e-6 m at 1 km; added by this study) | headings, ψ, ψ_bridge, spiral angles |
| angle_deg | abs 5.7e-8° (the same 1e-9 rad) | the workbooks' θ |
| grade | rel 1e-9: abs(actual - expected) ≤ 1e-9 × max(abs(expected), 1e-3) | grades, slopes qL and qR |
| curvature | rel 1e-9, floor 1e-6 1/m | curvature |
| coefficient | rel 1e-9, floor 1e-3 | Fresnel values |

The floors keep a relative tolerance meaningful at zero: a grade of 0 is tested to 1e-12, the curvature of a
straight to 1e-15 1/m.

### 9.4 How the vectors are checked, here and in C#

- `check_vectors.py` re-reads every file and recomputes each case from its inputs only, as a C# test would:
  TOTAL 1906 comparisons, 0 failures. It exits with 1 on any failure.
- The vectors catch real faults (`mutation_check.py` injects one fault at a time, in memory): the crossfall side
  flipped, 317 failures; the clothoid's lateral ordinate scaled by 1 + 1e-6, 242; the skew sign flipped, 80; the
  unsymmetric parabola replaced by a symmetric one, 6; the circular vertical curve replaced by the parabola with the
  same K, 27; a skewed section's deck surface taken at the section's own station (the workbooks' rule, 8.4), 26;
  no fault, 0.
- In Xadd-in the tests use xUnit 2.9.2 (`tests/Core.Tests/Core.Tests.csproj:13`); most test projects target net8.0
  (`tests/Core.Tests/Core.Tests.csproj:4`) and one targets net48 (`tests/SyncDb.Tests/SyncDb.Tests.csproj:4`). The
  add-in itself targets .NET Framework 4.8 (`mbiXaddin/mbiXaddin.csproj:29`) and references Newtonsoft.Json 13
  (`mbiXaddin/mbiXaddin.csproj:144`), which can read these files. A data-driven test per file (one theory whose data
  source enumerates the cases) maps each field to its kind and applies the tolerance.
- Run the geometry vectors on net48 as well, in x86 and x64. The add-in runs in 32-bit and 64-bit Excel, and "for
  32-bit .NET Core still uses RyuJIT, but .NET Framework uses the legacy JIT"
  ([Microsoft Q&A answer](https://learn.microsoft.com/answers/questions/369940/net-framework-472-to-net-core-31-identical-code-10.html));
  when RyuJIT replaced JIT32 on x86 in .NET Core 2.0, Microsoft listed "floating-point precision" among the
  possible compatibility differences ([dotnet/announcements#10](https://github.com/dotnet/announcements/issues/10)).
  The size of such differences on these computations was not measured (unverified). Differences in the last digit
  (about 5e-10 m near 2.7e6 m) would stay three orders of magnitude inside the 1e-6 m tolerance, but a net8.0 run
  alone never executes the 32-bit code path.

### 9.5 Regenerating

`python -I C:/Users/Muham/Desktop/mbi/out/stationx-design/geometry/make_vectors.py` (about 4 s; it needs openpyxl
and the two sample workbooks) writes every file, then `check_vectors.py` and `mutation_check.py` confirm them. The
expected values change only when an input changes. Porting `sxgeom.py` (614 lines) to C# in `mbi.stationx.core`
with the data-driven tests: 3 to 5 working days (estimate), most of it in the inverse and the profile rules.

## 10. Open points

### 10.1 For the owner (two separate questions; the recommended option first)

1. The sign of the stored signed offset and of a section point's dX in the StationX tables (section 1.1).
   Recommended: positive to the right, because a cross-section is drawn looking toward increasing stations with the
   right side on the right. Alternative: positive to the left, as in the core, with no mapping. The core and the
   vectors stay in the math frame either way.
2. The sign of the level difference (section 5). Recommended: current minus designer (positive means the pier must
   be taller than drawn). Alternative: designer minus current, the sign the sample workbooks show.

### 10.2 Not verified

- The LandXML 1.2 schema file itself (landxml.org unreachable); the 1.2 facts come from J-LandXML 1.8 and InfraModel,
  and a LandXML 1.1 mirror confirms the vertical-curve attributes. The meaning of CircCurve's `length` (horizontal or
  along the arc) and the sense of rotation of `direction` remain open.
- What Civil 3D actually writes: which `spiType` values and which superelevation children. This waits for the
  owner's LandXML export (ruling 15 and the owner's to-do list).
- SOFiSTiK's sign for secondary-axis offsets, placement rotation and superelevation: not stated in the pages read.
- The Civil 3D offset-alignment sign and the free asymmetric parabola page: seen only in search-result excerpts.
- The floating-point difference between net48 x86, net48 x64 and net8.0 on these computations: not measured
  (section 9.4).

### 10.3 Left for later phases (not gaps in phase 1's geometry)

- The owner's Civil 3D alignment with clothoids and a coordinate table: the published examples stand in until it
  arrives, and the import rules of section 6 are ready to be tested on it.
- Offset transitions other than linear, and what happens between two section placements (deferred with 3D and IFC).
- Templates: which points follow the crown kink (section 4.3).
- Station equations (Civil 3D uses them for display only; StationX stations are measured distances).
- Spiral types other than the clothoid (an Error naming the type in phase 1, section 6).
- At an angle point of the profile the grade has two values; the core reports the grade behind and the grade ahead
  (section 8.1, item 5).
