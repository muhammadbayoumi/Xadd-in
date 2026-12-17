# W-S6 part 1, stage 6: the page put to the owner (2026-12-17)

The page the owner answered stage 6 on, kept here under the rule that every artifact is saved on GitHub. Record: #306.

- **Page:** https://claude.ai/artifact/QFck2nSfddcxaGspcHSHLT (the version shown to the owner: capture 9).
- **Files:** `index.html`, the 27 sheets in `sheets/`, and the two captures in `caps/` that the theme question puts beside Excel.
  The sheets and captures are copies from the mock branch `claude/ws6-p1-stage4-mock` at a97a84f (capture 9), which
  never merges.
- **Builder:** `build.py`, standard library only. It runs against a checkout of the mock branch, because it imports
  that branch's `docs/platform/pages/2026-12-16-ws6-p1-stage4/contrast.py` and reads the pinned Oxygen tokens
  (`platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs`, generated, not in git). Every colour and ratio the
  page shows is asserted against the code before the page is written.

  ```
  A22_BOX=1061,42,1240,102 python -I build.py <mock checkout> <mock checkout>/docs/platform/pages/2026-12-16-ws6-p1-stage4/captures <out>/index.html
  ```

  `A22_BOX` is A2.2's box in the 1040×640 dark captures at 150 % (its fill spans 1073-1228 × 54-90); the crop holds no
  marker pink.

## What the page asked, and the answers

Recorded word for word on #306 -7806971430.

1. **The window's theme when Office's and Windows' differ.** Recommended: follow Windows app mode. The owner chose
   neither option: «النافذة تتفتح ب DEFAULT الى هو مطابق الى OFFICE حتى يغيرها المستخدم يدوى من SETTINGS APPERANCE
   الموجودة فى النافذة». The window opens matching Office's theme and the user can change it in the window's
   Settings › Appearance, which does not exist yet: #717.
2. **The 27 sheets:** «اعتمدها كما هي (مُوصى به)».

Shown as already answered (#306 -7805365494), not asked again: the main action's pressed fill in Clay dark (hover's
0.9, #C76F52, 5.11:1; Fluent's 0.8 at 4.40:1 excluded by Oxygen decision 0008), Clay's skeleton and count sign, and
the switch's dark value.
