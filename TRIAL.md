# Trial code of the web window's phase 1 (#1969). Never merged

What the texts of #2021 to #2028, #1973, #1974, #2006 and #2007 were tried with. It is a reference: the task's text holds where the two differ, and the builder writes its own code and tests.

- `platform/mbi.window.webview`, `tests/Window.WebView.Tests`: #2021, #2022, #1974, #2023, #2024, #2025, all together in their last state.
- `platform/mbi.window.web/*Message*.cs` and their tests: #1973.
- `tools/gallery`, `tests/Gallery.Tests`: #2026 and #2027. `docs/rebarx/cases`: #2028.
- `platform/mbi.window.web/app/src/drawing`, `DrawingPane.tsx`, `drawing*.js` and `pick.test.js`: #2006 and #2007. `main.tsx` is #1970's with `failures.ts` and does not call them yet.
- The shared lists (`mbiXaddin.slnx`, `DependencyRuleTests.cs`, `TESTING.md`) are as on main.
