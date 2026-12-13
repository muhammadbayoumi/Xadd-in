# RebarX · Pile head and toe inputs

[Open the study](index.html) · Design proposal · December 13, 2026

**Ask for a value only when it changes the requested result.** Set project rules once, enter reinforcement by pile type, then add individual pile data where it differs. A user can prepare a cage schedule before receiving cap details. Label that output **Cage only** and identify the missing checks.

**Owner decision, December 13, 2026.** Each project selects its own reference. ACI 318-19 is the working example. No governing edition has been confirmed for a live project.

This proposal follows the [minimum-input brief](https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7507302329). It leaves the [current implementation and review assignments](https://github.com/muhammadbayoumi/Xadd-in/issues/328#issuecomment-7668340851) unchanged.

## What exists today

The [R1 input definitions](https://github.com/muhammadbayoumi/Xadd-in/blob/34d21a2c28ad270918b8dd16e65b82b7eb023e74/modules/rebarx/mbi.rebarx.ui/RebarXTables.cs#L41-L90) describe six tables. The [first-run decision](https://github.com/muhammadbayoumi/Xadd-in/issues/310#issuecomment-7584260191) supplies a 12,000 mm stock length, 100 mm minimum clear spacing and six editable choices. All three lap cells start blank and are required. The other tables start empty. The example’s 60 bar diameters belong only to the test data.

The [current level check](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L312-L341) assumes the [cage starts at cut-off](https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7541901359). P-05 warns if the toe is above cut-off or the cage exceeds the available length. Missing levels skip this check. The [current longitudinal runs](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L734-L751) stop at the cage limits. Head projection and toe setback are proposed additions.

## Proposed entry sequence

| When | Required from the user | What RebarX supplies or defers |
|---|---|---|
| Once per project | Select the project’s governing documents, editions and revision. Confirm unresolved project values. | Prefill sourced settings. Keep advanced options collapsed and show overrides. Never infer a governing code from location. |
| Per pile type | Type, quantity, diameter, radial cover and cage length, or the approved levels and offsets that determine it. | Reuse a shared detail for matching piles. Show a calculated length once. If a second length is supplied, compare it and surface conflicts. |
| Per reinforcement run | Longitudinal count and diameter, spiral diameter and pitch. Add interval boundaries only where values change. | Offer a full-length first zone. Each subsequent start follows the prior end. Add ring size and spacing only for rings. The [core requires longitudinal and spiral zones](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L372-L386). Deferring the ring lap when rings are absent would change R1. |
| Per pile or elevation group | Pile ID and type for individual records. Supply cut-off and toe for elevation checks. | Request coordinates for location drawings. Keep the [entered type count](https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7516569156) for the BBS. Without both levels show **Not checked**. |
| For a head and toe detail | Cap top and soffit, or one level and depth. Supply the approved termination detail, critical section, required development length (Ld), bar-end limits and toe setback. | Derive the remaining cap level or depth. Ask for exceptions only. Flag different cut lengths within one pile type for separate marks and quantities. |

## Keep geometry separate from cutting

Use one elevation datum, meters for levels and millimeters for lengths. For a vertical straight bar, measure available anchorage from the specified critical section to the highest permitted bar end. Compare the **provided** length from that section to the actual bar end with both the required Ld and available space. The cut-off and critical section may differ. Never infer Ld from cap depth or a splice lap. Require an approved engineering source for the critical section, Ld and toe setback. Missing values leave the detail unresolved.

Compute the bar’s bottom elevation from toe plus its specified setback. The vertical run spans the actual top and bottom ends. Reapply the [stock and lap cutting rules](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/Results.cs#L56-L78) to each affected run. A longer run can add a piece and a splice. Bent bars, heads and separate dowels need their own approved geometry. Keep unresolved details out of final fabrication totals.

## Six editable settings

The first choice in each row is the [current default](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/Inputs.cs#L112-L191). These are project choices. A standard becomes authoritative only after its edition, clause and applicability are verified.

| Setting | Default | Other choices | Source and test |
|---|---|---|---|
| Size change lap bar | Larger | Smaller | [Decision 1][size]. Change diameters and confirm which bar sets the lap. |
| Size change lap position | Upper bars run down | Lower bars run up | [Decision 2][size]. Check which end extends across the boundary. |
| Added bars start | One lap above | At zone top | [Decision 3][size]. Raise the count and compare start levels. |
| Lap clear spacing | Pair as one bar | Each bar alone | [Decision 2][options]. Compare the spacing check at the same lap. |
| Ring distribution | From top with bottom ring | Even with both ends, From top | [Decision 5][options]. Use uneven spacing and check for a duplicate boundary ring. |
| Spiral end turns | One and a half | None | [Decision 6][options]. Check both outer ends and a pitch change. [Zero turns reproduces the workbook][turns]. |

## Source and override policy

Give each [project profile](https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7494277697) a name, revision and scope. Keep design, scheduling and project specifications separate. For every value show its units, origin, formula or decision, applicability and governing revision. Beside each choice show a short source label. The arrow opens the exact permitted clause and page, or a clearly labeled summary and source link if text is unavailable. The [current spiral rule](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs#L30-L32) cites ACI 318-19 §25.7.3.4 indirectly. Flag that distinction.

Record each override’s previous value, replacement, reason, author and supporting reference. Test reset, reopening a saved revision and switching profiles. Preserve prior results and flag changed assumptions before recalculation. For [bar mass](https://github.com/muhammadbayoumi/Xadd-in/blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/Results.cs#L43-L48), distinguish the workbook shortcut from a sourced density-and-area calculation or a published mass table.

## Acceptance checks for the proposal

1. Remove the profile and verify that unsourced fields remain unresolved. Omit the pile count and confirm the type cannot contribute a total.
2. Keep the head fixed and change the toe setback. Only runs ending there should change. Remove one elevation and confirm that the level check becomes unavailable.
3. Move the critical section while holding both bar ends fixed. The provided anchorage changes, while the physical cut length stays constant.
4. Cross the stock-length threshold and confirm new quantities, lap allowance and mass. Repeat with an unresolved Ld and confirm that final fabrication output stays blocked for that detail.

[size]: https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7517656844
[options]: https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7550283817
[turns]: https://github.com/muhammadbayoumi/Xadd-in/issues/231#issuecomment-7552065003
