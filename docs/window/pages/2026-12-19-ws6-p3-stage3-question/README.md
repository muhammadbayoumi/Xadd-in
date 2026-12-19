# W-S6 part 3: one question (2026-12-19)

The page that put part 3's one stage-3 question to the owner: the layout of a page's empty state in Clay, which none of Clay's sources gives (Claude's own empty pages are not measured, Fluent has no empty-state pattern, Supabase has one). Its record is #903 (stages 2 and 3, issuecomment-7863016354). Published privately as the artifact "W-S6 الجزء 3: سؤال واحد" (https://claude.ai/artifact/RDs23Rj3HesLP9Pqrw6UcS).

The owner's answer (#903 issuecomment-7863303737): «في المنتصف (مُوصى به)». The empty state is centred in the page, as Supabase's presentational empty state draws it (`empty-states.mdx@86c813ec:6-58`).

Rebuild it from the repository root. First the widths, from the project's own `WidthShare`:

    dotnet run --project docs/window/pages/2026-12-19-ws6-p3-stage3-question/probe -- 1040 701 > probe.json

Then the page. The builder reads `platform/mbi.window.core/WindowSizes.cs`, Oxygen's generated `OxygenTokens.g.cs` and RebarX's words in `tests/Window.Core.Tests/RebarXFirstVersionTests.cs`, and asserts every number it shows:

    python -I docs/window/pages/2026-12-19-ws6-p3-stage3-question/build.py . docs/window/pages/2026-12-19-ws6-p3-stage3-question/probe.json docs/window/pages/2026-12-19-ws6-p3-stage3-question/index.html

`probe.json` is the probe's output when the page was built; it is unchanged on main at 3e4f51f0. `overlap.js` is the `mbi-ask` skill's layout check, inlined into the page.
