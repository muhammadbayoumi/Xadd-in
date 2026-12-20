# W-S6 part 5b, D2: the colour of Mint's switch when on (2026-12-20)

The page that put D2 to the owner: which colour fills the Settings switch (F3) in the Mint look when it is on. Supabase's own green, brandDefault, fails WCAG 1.4.11's 3:1 on Mint light, so the page drew three options with their measured ratios: A, Supabase's darker green brand600 #097C4F in both modes (recommended); B, brandDefault as it is; C, Clay's blue #257DE0. Its record is #961. Published privately as the artifact https://claude.ai/artifact/7eUhBHA5XzXzvn1XfM4wJ4. Kept here under the rule that every artifact is saved on GitHub.

The owner's answer, word for word (#961 issuecomment-7884984977): «Use the darker green». So A applies: Mint's on-fill is #097C4F in both modes (Mint light: track 5.15:1, knob 5.24:1; Mint dark: track 3.52:1, knob 5.24:1). It is built by #1076.

Rebuild it from the repository root:

    python -I docs/window/pages/2026-12-20-ws6-p5-d2-switch-green/build.py --model docs/window/pages/2026-12-20-ws6-p5-d2-switch-green/model.py --out index.html

`model.py` reads the packs from `platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs` and computes WCAG 2.2's contrast ratio; no colour is typed in it. Rebuilt on main with Oxygen v0.1.0's tokens, the page is byte for byte the one shown to the owner. `question_part.py` and `question.json` are the decision's part and the question the build printed; `page.html` is the template; `overlap.js` is the `mbi-ask` skill's layout check, inlined into the page.
