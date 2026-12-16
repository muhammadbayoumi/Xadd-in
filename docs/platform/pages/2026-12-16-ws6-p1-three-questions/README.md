# W-S6 part 1: three questions (2026-12-16)

The page that put part 1's three stage-3 questions to the owner: what minimise does, whether A draws the product's and the workbook's names, and the window's edge in a dark theme. Its record is #306 (stage 3, issuecomment-7769626550). Published privately as the artifact "W-S6 الجزء 1: ثلاثة أسئلة".

The owner's answers:
- minimise: «تختفي، وزر RebarX يرجعها (مُوصى به)»;
- the names in A: «لا يُرسمان (مُوصى به)»;
- the dark edge: «لون الحافة من Oxygen» (not the recommended option).

Rebuild it from the repository root. The builder reads `platform/mbi.window.core/WindowSizes.cs` and Oxygen's generated `OxygenTokens.g.cs` (the unpinned d242716c copy, on `claude/ws7-stage4-mock:tools/gallery/Oxygen/` until the pin lands), and asserts every number it shows:

    python -I docs/platform/pages/2026-12-16-ws6-p1-three-questions/build.py . <OxygenTokens.g.cs> docs/platform/pages/2026-12-16-ws6-p1-three-questions/index.html

`overlap.js` is the `mbi-ask` skill's layout check, inlined into the page.
