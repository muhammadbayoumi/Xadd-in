
YOUR AXES (the skill's stage 5 numbering):
- 3 Accessibility, measured:
  - contrast from the drawn colours: 4.5:1 for text, 3:1 for icons, borders, states and focus;
  - the keyboard path and focus order;
  - how overlays such as the tooltip close;
  - live regions, or UI Automation notifications for changes;
  - touch targets.
- 4 States: is any state that the skill's stage 4 list or the profile asks for missing or wrong?
- 8 The smallest size and every script: nothing that identifies a row is cut at the smallest size the profile names.
- 9 Cost: what each change and each choice costs, measured at the largest real list; anything needing a backend change or a release.
- 11 The project's own axes: every check the profile adds.

Where to look:
- The key route the tests use is mbiXaddin/PlatformBridge/NativeKeyRoute.cs.
- WindowView.cs's CreateChoiceRow gives the row the window's theme seam.

Four checks for this round:
- **Axis 8.** At `WindowSizes.PageFloor` (320 DIP), does every piece of a long part now show whole, at 96 and 144 DPI, and does the wrap keep each value after its words? Does a value that does not fit start the next line rather than being cut? Check the wrap in `Lay` and `PlaceWords` against the two least-page tests, and against MaxLines and the row's height.
- **Axis 3.** The label and the line are now 12.5 DIP, which GDI draws at 13 px at 96 DPI. Is each colour on them still at 4.5:1 in every pack (1299c-line-contrast.txt, the pictures)? Does the line's new start, at the label's left, change the reading order or what UI Automation reports?
- **Axis 9.** What does the wrap add to the row's layout on each change (1299c-cost13.txt)? Round 6 left one item for the build: laying out only the line when the choices are unchanged.
- **Axis 4.** The nothing-drawn line with no table refused has no test yet: the rig reaches it only through a host with no hasher. Is the page honest about that (sections 8 and 9)?

Another reviewer has axes 1, 2, 5, 6, 7 and 10; leave those to them.

Rules:
- Do not edit, create or delete any file in the worktree or the scratchpad.
- Do not commit, push or post anything, GitHub included.
- Do not run builds or tests. Read the test code and the measured files instead.
- Read-only commands and small read-only Python checks on the JSON and pictures are fine. Run Python with -I; Pillow is installed.
- Look at a picture only when the page's text, the code or the measured files cannot answer your question, and name that question first.

Report, under about 800 words:
1. For each round-7 point on your axes: closed or not closed, with the evidence (file:line, picture name, number).
2. New findings, each with its evidence and a concrete failure: what a user would hit, or what the owner would be misled by. Mark each must fix, should fix or optional, as the mbi-review skill grades them.

End with one line: «Result: N must fix, N should fix, N optional.»
