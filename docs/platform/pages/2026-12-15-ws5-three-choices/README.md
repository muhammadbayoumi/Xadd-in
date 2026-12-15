# W-S5: three choices (2026-12-15)

The page that put the visible window's three remaining departures to the owner. Its study record is #181 (stage 3, issuecomment-7741202976), and its plan is #306 step 5. Published privately as the artifact "W-S5: ثلاثة اختيارات".

The owner's answers:
- loading: «هيكل رمادي (Supabase)»;
- the switch: «مفتاح مرسوم أزرق (مُوصى به)»;
- a row's count: «علامة في نهاية الصف (مُوصى به)».

Rebuild it from the repository root. The builder reads `platform/mbi.window.core/WindowSizes.cs` and asserts every number it shows:

    python -I docs/platform/pages/2026-12-15-ws5-three-choices/build.py . docs/platform/pages/2026-12-15-ws5-three-choices/index.html

`overlap.js` is the `mbi-ask` skill's layout check, inlined into the page.
