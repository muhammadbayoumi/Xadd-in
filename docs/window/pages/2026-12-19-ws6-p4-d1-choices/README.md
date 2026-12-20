# W-S6 part 4: where D1 goes with the pane on the right (2026-12-19)

The pictures that put one question to the owner: where D1, the side pane's tabs, goes when the pane is on the right, where the top row's A3 and D1.end leave it about 113 logical pixels. Its record is #900 (issuecomment-7868179823). Kept here under the rule that every artifact is saved on GitHub.

- **Files:** `choices.md`, the three options as they were put, and the six `option-*.png`, one per option in Clay light and Clay dark (top: the pane on the right; bottom: on the left). The whole-window captures stay in the coordinator's notes folder.
- **How they were made:** drawn by the real window on the mock branch `claude/ws6-p4-stage4-mock` (7fcc0b66, which never merges) through its mock-only switch `MBI_D1_PLACE`, captured on a hidden desktop at 1100×600 at 150 %.

The owner's answer, word for word (#900 issuecomment-7868262610): «الخيار 1 (موصى به)». D1 lies in the pane, above D2, on both sides, and takes the pane's whole width. The core PR builds it as the only placement, with no switch.
