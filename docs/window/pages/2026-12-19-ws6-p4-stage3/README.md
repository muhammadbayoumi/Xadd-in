# W-S6 part 4, stage 3: three questions (2026-12-19)

The page that put part 4's three stage-3 questions to the owner, drawn as windows to scale: G6.1 (where the side pane can go), G6.3 (Move to new window) and #810 (what the sidebar leaves at 701). Its record is #900. Published privately as the artifact «W-S6 الجزء 4: ثلاثة أسئلة» (https://claude.ai/artifact/KZyMdCQNo8CTes5KT7AoBu). Kept here under the rule that every artifact is saved on GitHub.

The owner's answers, word for word (#900 issuecomment-7862747012):

1. **G6.1:** «يمين ويسار (مُوصى به)». The pane goes left or right; top and bottom are drawn inactive.
2. **G6.3:** «غير مفعّل الآن (مُوصى به)». Move to new window is drawn inactive.
3. **#810:** «يختفي الشريط (مُوصى به)». The sidebar hides: the page is 381 at 701 and 580 at 900.

Rebuild it from the repository root. First the widths, from the project's own `WidthShare`:

    dotnet run --project docs/window/pages/2026-12-19-ws6-p4-stage3/probe -- 600 701 900 1040 > probe.json

Then the page. The builder reads `platform/mbi.window.core/WindowSizes.cs` and Oxygen's generated `OxygenTokens.g.cs`, and asserts every number it shows:

    python -I docs/window/pages/2026-12-19-ws6-p4-stage3/build.py . docs/window/pages/2026-12-19-ws6-p4-stage3/probe.json docs/window/pages/2026-12-19-ws6-p4-stage3/index.html

`probe.json` is the probe's output; rebuilt on the core PR's branch, the page is byte for byte the one shown to the owner. `overlap.js` is the `mbi-ask` skill's layout check, inlined into the page.
