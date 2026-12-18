# #149, the canvas's keyboard focus: the window's ring or Windows' cue (2026-12-17)

This page put stage 5 item 3 of #149 to the owner (the critique is #149 issuecomment-7800130670): how the drawing canvas shows keyboard focus.
- A: the window's ring, 2 DIP in Oxygen's `ring`, over a 2 DIP halo. Recommended.
- B: Windows' own cue, `ControlPaint.DrawFocusRectangle`.

The owner's answer, 2026-12-17, recorded on #149 issuecomment-7800403240: «حلقة النافذة مع هالة (مُوصى به)». C2 builds it (`DrawingCanvas.ShowsFocusCue`, PR #819).

The page is the artifact "#149 · The canvas's keyboard focus: the window's ring or Windows' cue", https://claude.ai/artifact/QmtEkrWwtxMHd3W841x2oP. Its `index.html` is not committed: it embeds the renders and was built in a session's scratchpad. Rebuild it from the files here.

**Rebuilding it:**

    python -I build.py --repo <the Xadd-in repository root> --mock <a worktree of claude/canvas-149-stage4-mock-3 at fb679b9> --pics <the render folder> --out index.html > question.json

- **The mock branch** `claude/canvas-149-stage4-mock-3` never merges. It holds the mock's `DrawingPalettes.cs` and `DrawingCanvas.cs`, which the model reads.
- **The pictures** are sheets 18 and 19 of `mbi.gallery --render` on that branch, light and dark, at 100, 150 and 200 %. They are drawn off-screen.
- **`overlap.js`** is the `mbi-ask` skill's layout check, inlined into the page.
