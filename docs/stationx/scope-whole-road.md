# StationX is for the whole road

Written 2 January 2027, against `main`. The owner's words that day, passed on by the coordinating session:

> «هو هيكون للطريق كامل الطريق دا هيكون فيه اجزاء كبارىى اجزاء انافق اجزء بيعدى من تحت culvert لذلك لا يجب ربطه ب bridges فقط»

So a project is a road. Parts of it are bridges, parts are tunnels, and culverts pass under it. This replaces
"StationX phase 1 is bridge geometry" in [the design](STATIONX-DESIGN.md) (section 4) and "bridge geometry" in
[the decisions](STATIONX-DECISIONS.md). Both keep their text.

## What is tied to bridges today

| Part | Today | Change |
|---|---|---|
| The road axis, what an Error blocks (#3230), the road axis from typed input (#3231) | the road's line only | none |
| The settings and alignment tables (#3255), the project file (#3256) | no bridge word or column | changed for several alignments, as below; still no bridge word |
| Profile, road surface, offsets | the whole road, by station. "Bridge axis" is only an example of a name the user types | none |
| Section points and templates | a shape placed on an axis, measured from the structure's level under the surfacing | the names stay; whether a tunnel's shape fits is part of its own study |
| **`StationX_Placements`** | **tied to bridges:** Support (Abutment, Pier), Connection, Superstructure depth, Bearing height, Founding level, Foundation thickness, Height in drawing | split, as below |
| Calculation of levels at supports (`SupportLevels`, `LevelComparer`) | a bridge's supports | stays, used for bridges only |
| The Report sheet and the page for supports | a bridge's supports | belong to a bridge, not to the project |
| The line users see: "Opens StationX, for bridge geometry along a road." (`ModuleCatalog.cs`) | says bridge | the owner's new line, below |

No StationX file exists yet, and no table in the waiting tasks is tied to bridges.

## Several alignments in one project

The owner's answer on 2 January 2027 to "What does one project hold?": «كذا محور», several alignments in one project,
such as a road with its ramps. So a station means a place only together with its alignment.

| Table | Holds |
|---|---|
| `StationX_Settings` | one row for the whole project: Project name; Coordinate system; Matching tolerance |
| `StationX_Alignments` | one row for each alignment: Name; Start station; Start E; Start N; Start azimuth |
| `StationX_AlignmentElements` | Alignment; No.; Type; Length; Start radius; End radius; Turn. No. counts inside its alignment. |

- Each later table placed by station (profile, road surface, offsets, structures) begins with an Alignment column.
- The core calculates each alignment by itself. An error in one stops that one only (#3231).
- #3230 does not change: it already tells results apart by name.
- Not in the first version: ties between alignments, such as the point where a ramp leaves the road.

## The road and its structures

One new table, and one table split in two. Headers are drafts until each screen is designed.

| Table | Holds |
|---|---|
| `StationX_Structures` (new) | Alignment; Name; Kind (Bridge, Tunnel, Culvert); From station; To station. A culvert crosses at one station. |
| `StationX_Placements` | Name; Structure, which gives the alignment; Station; Axis; Skew; Section |
| `StationX_BridgeSupports` (from Placements) | the seven bridge columns above, one row for each support |

**The rule:** a column that only one kind needs goes in a table named after that kind. Tunnels and culverts then add
tables of their own later, and the bridge's tables do not change for them.

**Not studied yet:** a culvert runs across the road, so its section is square to its own line, not to the road's.
Today's placement does not cover that. It needs its own study, and so do a tunnel's clearances and lining.

## The first version

The alignments, and the profile and road surface of each. Then the list of structures, then a bridge's axes,
supports, levels and sections. Tunnels and culverts follow, each with its own study and screens.

## Question for the owner

**What can the first version do with tunnels and culverts?** Not urgent: it is needed when the list of structures
is designed.
- **List all three kinds, and calculate bridges only (recommended).** The road is complete from the start. A tunnel or
  a culvert has its name, kind and stations, and the page says that it is not calculated yet.
- Bridges only. The other kinds appear when they can be calculated.

## Answered

**What does one project hold?** Several alignments, «كذا محور»: see above.

**Which line describes StationX?** On 2 January 2027 the owner chose "Geometry of roads and their structures"
(«الطريق ومنشآته»), and for the mark a road's axis with its stations («محور طريق عليه محطات»). The record is in
[#3248](https://github.com/muhammadbayoumi/Xadd-in/issues/3248). The phrase in `ModuleCatalog.cs` changes when
StationX's definition is built, not before.
