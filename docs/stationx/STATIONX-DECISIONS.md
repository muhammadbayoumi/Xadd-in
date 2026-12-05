# StationX: the owner's decisions

Recorded on 2026-12-01 from the owner's answers to four rounds of questions in the main Xadd-in session. The owner
writes Arabic. Their words are paraphrased here in English, and quoted where the wording matters. The recommended
option was always offered first; where the owner chose another, the row says so.

StationX is the first module of Xadd-in's module system: bridge geometry (profile, axis, supports, sections, level
comparison, points), later drawings and exports. These decisions supersede the premise of
`out/geometry-app-study/GEOMETRY-APP-VISION.md`, which assumed parity with the old workbook and a legacy importer.

## Where things live

| # | Question | Ruling | Recommended? |
|---|---|---|---|
| 1 | Where are the inputs saved? | Inside the same workbook, in StationX tables on a sheet. Mailing the file mails the project, and it reads without the tool. | yes |
| 2 | Where are the inputs edited? | The StationX window is the editor, like the axis dialog the owner sent, and the tables are the single truth. The owner's condition: saved data must read normally on another machine, and a manual edit in the tables must be read too. So the window keeps no private copy; it writes each edit to its table at once; it re-reads the tables, at once when one changes while the window is open; manual edits go through the same checks; the sheet is not locked. Undo is the window's own for its edits and Excel's for manual ones. | yes, with the owner's condition |
| 3 | Where do results go? | StationX-owned sheets (Report, Points), written as values with a calculation stamp and an input fingerprint, rewritten whole on Write; also shown in the window. | yes |
| 4 | What happens on a data error? | Calculate what can be calculated. An Error blocks only the results it feeds, and every finding carries the control that fixes it. | yes |

## Scope and starting point

| # | Question | Ruling | Recommended? |
|---|---|---|---|
| 5 | How do old workbooks come in? | **They do not. Build from scratch.** The owner sent the workbook only to study what to build: "do not take it into account in anything; build from scratch what is needed". No importer, no legacy layout, no parity goal, no findings about the old data. | no (recommended: a one-click importer) |
| 6 | Is "Check Clearance" in phase 1? | No. It is a later, separate piece, once the owner sends a workbook version that has its sheet; neither file received so far has one. | yes |
| 7 | May the two bridges' numbers be used as test data? | Yes, as test examples only. They are typed into StationX as two sample projects, and its results are compared with an independent calculation. The design never depends on them. | yes |

## The engineering model

| # | Question | Ruling | Recommended? |
|---|---|---|---|
| 8 | Which line is the main axis? | The road alignment carries the stations and the profile. The bridge (structure) axis is a secondary axis at a lateral offset, constant or varying with station. Supports are placed by road stations. The second bridge confirms it (see below). | yes |
| 9 | Which horizontal elements are in phase 1? | Straight, arc and clothoid, all in phase 1. | no (recommended: straight and arc first, clothoid next) |
| 10 | Which vertical curves are in phase 1? | Symmetric parabola, unsymmetric parabola and circular arc, all in phase 1. | yes |
| 11 | How is a cross-section defined? | Both ways, built to grow: points in ordered loops (an outer loop and voids) typed by the user, and ready parametric templates (box girder, slab, I-girder...) that generate those points. New templates are added without changing the core. In the owner's words: "make both available ... make it extensible". Which templates come first is decided when that piece is designed. | no (recommended: points first, templates later) |
| 12 | How is the crossfall defined? | Values given at stations and linear between them, either one slope or two slopes about a crown point. A future direction from the owner: read the crossfall from Civil 3D. | yes |
| 13 | How is the side of a section point recorded? | Both fields are kept: the side and the signed offset. A disagreement is an Error that stops the calculation of that section and of everything depending on it until they agree; the rest of the project still computes (ruling 4). | no (recommended: the signed offset only) |
| 14 | How does the level comparison at supports behave? | It is **not a pass/fail check**. In the owner's words, the difference is "between what came from the designer and the actual in the drawings, or after a change in the project, such as a different foundation level". StationX shows the designer's height, the height computed from the current levels, and their difference, as information to act on. | answered outside the offered options |
| 15 | What tests the clothoid? | Published examples first, plus a road alignment with clothoids that the owner exports from Civil 3D as LandXML, with a coordinate table at stations. | yes |

## Defaults set in the same session (the owner may change any of them)

- **Side convention:** left and right of the axis, looking toward increasing stations. N/S suits the orientation of one
  bridge only, and the two workbooks even define θ in opposite senses (+ΔX is left of the axis in the first, right in
  the second).
- **Support direction:** computed from the axis (orthogonal), with an explicit skew angle when one is needed; never typed
  per support. In the second workbook the typed θ of four coordinate axes deviates 0.20°-0.77° from the radial direction.
- **"Matches the drawing" tolerance:** one project setting, default 0.030 m. A difference beyond it is labelled
  "differs", never "fail", and is not counted as an error.
- **Coordinate system:** a text field in the project settings, used by the exports later; no transformation.

## Deferred to their phase

- Licensing tiers (who may use what): before release.
- The separate-add-in spike and the hardening of delivery channels: with the module system's detailed design. The
  spike is now decided: during phase 1 (D-M10, below).
- What happens between two section placements (a step, or a linear transition): with 3D and IFC.
- Export order, target programs and versions, Arabic text in drawings: phase 3.
- Editing inside the drawings: later.

## The owner's to-do list

- Export one road alignment with clothoids from Civil 3D as LandXML, with a coordinate table at stations.
- When it is available, send the workbook version that has the Check Clearance sheet.

## Findings from the second bridge (study only)

Source: `C:\Users\Muham\Desktop\Copy of Station, Elevation and Coordinates.xlsx`, read from a copy without changing it.
The scripts are in `tools/` beside this file: `scan_wb.py` (structure) and `curve_check.py` (geometry; run with the
offset as the second argument, `4.25`).

- The road alignment is a circular arc of R ≈ 300 m, turning left as stations increase. A least-squares circle through
  the 11 typed structure-axis points gives R = 304.172 m; minus the 4.25 m offset that is 299.922 m. Every point lies
  within 6 mm of the arc. No clothoid falls within the bridge.
- The structure axis lies 4.25 m outside the road alignment, so its arc length is 1.4 % longer than the station
  difference: 14.30 m of stations is 14.50 m along the structure axis. Taking the bridge axis as the main axis would be
  wrong by that much; this is the evidence for ruling 8.
- The crossfall is 5.75 %, rising to the outside of the curve. The profile is a crest parabola from +5 % to −3 % over
  224 m, then a −3 % straight.
- θ at A1, P1, P2 and P3 is radial within 0.005°, and A2 is off by 0.074°. The coordinate axes deviate more: S1 +0.77°,
  S4 −0.62°, E1 −0.20°, E2 +0.42°. At a 5.95 m offset that moves the section points by up to about 80 mm.
- Level differences: A1 −0.872 m, A2 −0.614 m; P1 to P3 between +0.011 and +0.013 m. By ruling 14 these are
  differences to act on, not failures.

## Answers to the detailed design's questions (2026-12-03)

The detailed design (`docs/stationx/STATIONX-DESIGN.md`, section 6) put 23 questions. The owner answered 16 of
them on 2026-12-03, in four rounds, with the recommended option offered first each time. Where the owner chose another,
the row says so.

| Id | Question | Answer |
|---|---|---|
| D-P1 | How do the two bridges' real coordinates enter the repository? | **As they are**, not the recommended synthetic origin. The repository is private; the owner accepts that the coordinates stay in its history (risk RK27). |
| D-X5 | Which section templates come first? | A solid slab deck with cantilevers, and a box girder of one or more cells (recommended). |
| D-X7 | May a section carry loose points beside its outline? | Yes: a "Point set" role, placed like section points, with no outline checks (recommended). |
| D-X3 | The sign of a lateral offset in the tables | Positive to the right, looking toward increasing stations (recommended). |
| D-X4 | The sign of the level difference | Current minus drawing (recommended). |
| D-X6 | Does ruling 13 apply to other offsets? | Also to secondary-axis offsets; not to the crown offset (recommended). |
| D-X8 | Projects per workbook | One (recommended). |
| D-M6 | An older project opened by a newer Xadd-in | Read and calculated; edited only after a confirmed "Upgrade tables" (recommended). |
| D-S7 | Where the code that talks to Excel lives | In the add-in, under `mbiXaddin/PlatformBridge/` (recommended). |
| D-X1 | Where the input tables sit | One sheet per table (recommended). |
| D-P2 | Are the drawings part of phase 1? | Yes, on screen; printing and exports later (recommended). |
| D-S1 | Windows | One per module and workbook, owned by that workbook's window (recommended). |
| D-X2 | LandXML import in phase 1 | **No.** Answered outside the offered options: the point "has not been agreed or decided yet; I want to start now by building only what the sheet provides, then we add to it." |
| D-M1 | What per-user enablement means | Per plan and per region now; grants to individual accounts later, through the signed licence answer (recommended). |
| D-M10 | When the separate-add-in spike runs | During phase 1, after the first module pieces (recommended). |
| D-M11 | The updater's purge rules under test | Yes, now (recommended). |

**The owner's rule, from D-X2.** Phase 1 builds what the sheet provides. Anything beyond it is added afterwards, and
only once the owner has agreed to it.

**Ruling 15 still stands.** Its second test, against a Civil 3D export, needs no LandXML reader in the product. The
study's vector generator (`out/stationx-design/geometry/`) converts the owner's export and its coordinate table into a
vector file, and the core's tests read that file like the others. The to-do item above is unchanged.

**Not asked yet.** Each is asked before the piece it blocks, as the design orders them:
- D-M12, the RSA verifier: before U-2.
- D-S3, an edit Excel refuses: before SH-2.
- D-S4, files that cannot keep a write: before SH-4.
- D-P4 and D-P5, the gallery's displays and where it lives: before G-1.

Two wait for a spike: D-S5 (Excel's undo history) after SP-E1, and D-S2 (per-monitor sharpness) after SP-S. The
design's eight defaults (its section 6.2) are built as written unless the owner changes one.
