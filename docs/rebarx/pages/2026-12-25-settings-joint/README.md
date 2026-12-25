# RebarX Settings · Joint detail

[Delivery plan #1948](https://github.com/muhammadbayoumi/Xadd-in/issues/1948) starts with the approved dropdown layout and two views of one joint. The isolated WinForms control below reads the embedded [approved catalog](../../../../modules/rebarx/mbi.rebarx.ui/Settings/Approved.xml). It has no workbook binding. The existing Settings page remains in place until the window integration is ready.

![Six native states in two columns, with the elevation on the left of each detail and its enlargement on the right](joint-native.png)

The left column uses Clay and the right column uses Mint. The first two rows use light themes. The last row uses dark themes. The blank state has no selected detail. Mechanical and Welded carry the applicability reminder.

## Publishing a reviewed UI change

1. Record the decision ID and which display entries it covers. Leave unanswered questions out of the catalog.
2. Update the affected field in `Settings/Approved.xml` and its expected data in `tests/RebarX.UI.Tests/ApprovedFieldTests.cs` together. Keep field IDs and option IDs stable through a rename or reordering. Preserve the separate applicability flag on every option. Keep project values and default selection out of this file.
3. If the decision needs new geometry, add a drawing and a test in the same change. The drawing is selected by ID. A new, unrecognized ID shows the unresolved marker until its drawing exists.
4. Review the pull request and merge after its checks pass. The interactive study checks the public catalog on main. Every native build embeds the revision it was built from, including offline. Existing Excel sessions do not download changes.

The drawing is schematic. It supplies no dimensions, compliance judgment, continuity rule or automatic choice of lap.
