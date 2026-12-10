# Bridge Setting-Out Program: Alignment Module Specification

## 1. Purpose

A program that takes a road alignment (manually entered or read from a Civil 3D DWG file), lets the engineer define bridge axes and deck-slab sections along stations, and generates geometry and setting-out data with full calculation notes. Output can be exported to Civil 3D, CAD or Revit as sheets or 3D models.

**Core principle:** accuracy over speed. The manual calculation engine is the reference. Civil 3D reading is an optional data source and a cross-check, never the source of truth.

## 2. Project Settings (entered once)

| Item | Meaning | Saudi Arabia example | Why it matters |
| --- | --- | --- | --- |
| Coordinate system | Projection and zone | UTM zone 37, 38 or 39 depending on bridge location | Mixing systems shifts all coordinates |
| Datum and ellipsoid | Geodetic reference | WGS84 usually, or Ain el Abd on older projects | Differences can reach hundreds of metres |
| Grid or Ground | Whether a scale factor applies | Defined by the project | Affects distances and setting out |
| Combined Scale Factor | Distance conversion factor | Defined by the project | Centimetres per kilometre if ignored |
| Starting chainage | First station value | Defined by the project | Basis of all stations |
| Offset sign convention | Positive offset right or left | Defined by the project | Reversing it mirrors the bridge |
| Station equations | Chainage jumps | If present in the alignment | Breaks calculations if ignored |
| Vertical datum | Reference for the profile | Defined by the project | Basis of profile levels |
| Units | Metres or feet | Metres | Prevents unit mixing |
| Decimal places | Storage and output precision | For example 5 for coordinates, 3 for widths | Compute at full precision, round only at output |
| Tolerance | Allowed difference versus Civil 3D | Defined by the project | Raises a warning when exceeded |

Note: the UTM zone for Saudi Arabia must be chosen from the bridge location. Other Gulf countries and Egypt (UTM zones 35 and 36, Egyptian national belts on the Egypt 1907 datum) are to be added later.

## 3. Alignment Data

### 3.1 Identity

- Alignment name
- Start station and end station
- Total length
- Station equations, if any

### 3.2 Horizontal geometry elements (in order)

For each element:

- Type: straight, circular curve or spiral
- Start and end coordinates (E, N)
- Tangent direction at the start
- Length
- For a circular curve: radius and direction of curvature (left or right)
- For a spiral: radius at both ends and the clothoid constant

### 3.3 Vertical profile

- PVI stations and elevations
- Vertical curve lengths
- Grades between PVIs

### 3.4 Superelevation

For each horizontal curve:

- Maximum cross slope
- Start and end stations of the transitions
- Rotation method: about the centreline or about the pavement edge

### 3.5 Cross-section templates (optional, needed at the bridge stage)

## 4. Core Functions

1. **Alignment data model:** an ordered list of elements, each storing its start station, length, type, start coordinates and start tangent direction.
2. **Main function:** input a station and an offset, output E, N and azimuth. Straights use sine and cosine. Circular curves use the turning angle from arc length over radius. Spirals use clothoid equations, with the method (series approximation or numerical integration) chosen explicitly and documented.
3. **Calculation notes:** every function returns the result together with the ordered list of steps: the equation, the substituted values and the intermediate results. These feed a printable calculation report.
4. **Precision rule:** full precision through all calculations, rounding only in final outputs.
5. **Civil 3D cross-check:** when a DWG is selected, read the alignment through the Civil 3D .NET API (C#), compare against the manual engine, and flag any difference beyond the tolerance.

## 5. Data Sources

- **Manual entry** or CSV import (the reference path).
- **Civil 3D DWG reading** as an additional option so users do not type data by hand, plus cross-check.

## 6. Later Stages (not in this module)

- Bridge definition: station range, axes (A1, B1, B2 and so on) at given stations
- Deck-slab cross-sections and interpolation between them
- Geometry and setting-out shop drawing generation
- Export to Civil 3D, CAD (DXF) and Revit (Dynamo, Revit API or IFC)

## 7. Suggested Build Order

1. Project settings and the identity data model
2. Horizontal geometry elements and the straight-line equations
3. Circular curves
4. Spirals (clothoid)
5. Station and offset to coordinates function with calculation notes
6. Profile and superelevation
7. Civil 3D reading and cross-check

## 8. Alignment Element Data Model

Every element stores the common fields below, and each type adds its own. Entered values are the original inputs (length, radius). End coordinates and centre coordinates are always computed and stored separately.

| Element | Stored inputs | Computed values |
| --- | --- | --- |
| All elements (common) | Sequence number, type, start station, length, start E and N (m), start tangent azimuth | End station, end E and N, end tangent azimuth |
| Straight | Common fields only | End coordinates |
| Circular curve | Common fields plus radius and curvature direction (left or right) | Curve deflection angle, centre E and N |
| Spiral | Common fields plus start radius, end radius, curvature direction and clothoid constant A | End coordinates, deflection angle |

Notes:

- An infinite radius at the straight end of a spiral is stored as a special value.
- Continuity check: the end of each element must equal the start of the next within the project tolerance, in position and in tangent direction.

## 9. Straight Element Equations

Given: start coordinates E0 and N0, start azimuth α measured from north clockwise, element length L, start station S0.

1. Distance along the element: s = S − S0, with 0 ≤ s ≤ L.
2. Point on the centreline: E = E0 + s · sin α, and N = N0 + s · cos α. Sine goes with E and cosine with N because the azimuth is measured from north.
3. Point at offset d (positive to the right): the right-hand perpendicular direction is α + 90°. Then E = E(centreline) + d · cos α, and N = N(centreline) − d · sin α.
4. End of element: apply step 2 with s = L. The tangent azimuth at the end equals α because a straight has no curvature.

Each step is stored with its substituted values in the calculation note.

Check: with α = 90° (heading east), E increases by s and N stays constant.

## 10. Alignment and Profile Summary

**Horizontal alignment needs:**

- A start reference: start station, E, N and start tangent direction
- The ordered element list, each with type and length, curves with radius and direction, spirals with both radii and the clothoid constant
- Station equations, if any

**Profile needs:**

- PVI points, each with station and elevation
- Vertical curve length at each PVI
- From these: grades between points. Elevation is a straight-line equation on tangent grades and a parabola inside vertical curves.

**Superelevation needs:**

- Cross slope at each station, with the start and end of each transition
- It gives the slope of the section around the centreline.

Summary: the horizontal alignment fixes where a point is on the plan, the profile fixes its elevation, and the superelevation fixes the cross slope around it.

## 11. Column Data Model (Basics Now, Extensions Later)

**Basic stage:** each column is defined by section type (square, rectangular, circular or oval), the section dimensions, the station and offset of its centre, and the skew angle relative to the alignment. An oval section is defined by major and minor axes, or as a rectangle with semicircular ends. A free polygon is a list of points in local coordinates relative to the column centre.

**Planned for a later stage:**

- A column as an ordered list of segments from bottom to top, each with a start level, an end level, a start section and an end section. Equal sections give a prismatic column, and different sections are interpolated.
- The crown (pier cap) as its own segment with its own dimensions.
- Crown top level as a per-column option: a fixed value for the whole project, a per-column value, or computed from the profile plus deck thickness and bearings. The column body height is then the crown level minus the footing top level, so it varies from column to column.
- A branching column: a trunk up to a branching level, then one or more branches, each with its own section type, dimensions, axis and start offset from the trunk axis. A branch can be vertical, a cone or inclined. A cylinder is the special case where the start and end sections are equal.

## 12. Technology Choices for Input and Reports

- Desktop program on Windows in C#: WPF or WinForms for the interface, with a DataGrid for entering column dimensions.
- Excel import and export with ClosedXML or EPPlus, which read and write xlsx files without Excel installed.
- Excel as the interface through a VSTO or Office.js add-in is possible but not the recommended base. Office Interop is not recommended as a foundation.
- Word calculation reports with the Open XML SDK from Microsoft, or DocX.

## 13. Deck Branching and Merging (Later Stage)

A deck that splits into two branches, or two bridges that merge at a point, is modelled as several alignments linked at a connection point, not as one strip on one alignment. This is deferred until the basics are complete.

- **One alignment per branch:** the main bridge has its own alignment and stations, and each ramp or branch has another alignment with its own stations.
- **Connection point:** defined by a station on the first alignment and a station on the second.
- **Deck segments:** the deck is divided into consecutive segments, each with its own width and section. Before the split the deck has one width. In the split zone it widens gradually.
- **Edge curves:** the outer boundary on each side is defined as an independent curve, for example the main bridge edge and the ramp edge. Each edge is computed by station and offset on its own alignment, so the precision stays the same as elsewhere.
- **Gore point:** the point where the two edges separate. After it, each branch is a separate deck on its own alignment.
- **Merge:** the same model in reverse.
- **Shared zone:** represented as a closed polygon bounded by the edge curves. Axes and columns in this zone are each assigned to the alignment that governs them.

## 14. Importing Column and Abutment Shapes

Shapes drawn in CAD or Revit can be imported so they are placed correctly on the drawings. Each shape needs a clear insertion point (the column centre) and an axis direction, so the program can place it at the right station and offset.

- **From CAD:** export the section as DXF. The program reads it and converts it to a closed polyline of points in local coordinates around the column centre, the same as the free polygon definition. Arcs are kept as arcs or split into short segments at a defined accuracy.
- **From Revit, through IFC:** export the family shape as IFC and read its geometry with an IFC library.
- **From Revit, directly:** read the family with the Revit API. This needs Revit installed, so it is built as a plugin.
- **Direct DWG reading:** needs a dedicated library, because DXF is simpler to read than DWG.

## 15. Open-Source Library Options and Selection Criteria

The program may use Autodesk libraries where needed, but the core should not depend on paid Autodesk libraries. These candidates come from general knowledge, not from a fresh search, so the programmer must verify the current version, licence and maintenance status before adopting any of them.

| Purpose | Candidate | Language | Notes |
| --- | --- | --- | --- |
| DXF read and write | netDxf, ACadSharp | C# | MIT licence. ACadSharp can read DWG in some versions, but support is weaker than Autodesk or ODA libraries, so test on real files. |
| IFC read | xBIM Toolkit | C# | Reads geometry and properties. Suited to exchange with Revit. |
| IFC read and write | IfcOpenShell | Python, C++ | Open source alternative to xBIM. |
| Polygon and spatial operations | NetTopologySuite | C# | Area, perimeter, intersection and buffer, useful for free-form column sections. |
| Linear algebra, numerical integration, interpolation | Math.NET Numerics | C# | MIT licence. Numerical integration applies to spirals if computed by integration. |
| Excel import and export | ClosedXML, EPPlus | C# | Read and write xlsx without Excel installed. Check the licence terms of each. |
| Word reports | Open XML SDK | C# | Microsoft's official library for calculation reports as docx. |

### Selection criteria

Every library must be chosen deliberately and meet these conditions:

1. **Correct results:** it must produce accurate results. Test it on examples with known answers before using it as a calculation reference.
2. **High sustainability:** it has an active community or maintainers, a clear release history and a reasonable chance of lasting for years.
3. **Continuous development:** the library keeps evolving to follow new standards, file versions and platform releases. Active development is judged by the pace of keeping up with new requirements, not by the number of bug fixes.
4. **Suitable licence:** the licence allows the intended commercial or internal use, checked for each library.
5. **Documentation and support:** clear documentation, a good level of testing and a responsive issue tracker.
6. **Replaceability:** wrap each library behind the program's own interface so it can be replaced without rewriting the calculation core.
