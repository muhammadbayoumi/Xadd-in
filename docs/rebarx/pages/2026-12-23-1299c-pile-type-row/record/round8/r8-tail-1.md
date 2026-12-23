
YOUR AXES (the skill's stage 5 numbering):
- 1 References: is each class true; is anything claimed as S or T really the study's own idea?
- 2 Values: do sizes, colours, radii and type come from the shared components and tokens, or were they typed?
- 5 Honesty of the data: does every sentence and number on the page exist in what the code and the measured files say; does a state claim a cause it cannot know?
- 6 The project's rules: no control without its capability, one feature in one place, no silent failure, a plan is not an approval.
- 7 Words: every string against the writing guide the profile names; counts at 0, 1 and many.
- 10 Collisions: open PRs, studies and issues on the same files or decision. Use `gh pr list` and `gh issue list` on muhammadbayoumi/Xadd-in, read-only.

Three checks for this round:
- **Axis 5, the «Against concept v26» table.** Check:
  - that each value the table calls matched is within ±1 px of v26's in measured-row-r8.json;
  - that each row the page calls better, or holds, says what the owner is asked;
  - that the table's words match the code's constants and the commits.

  You may check `measure_row.py` against two or three of the pictures. Name the question first.
- **Axis 6, the page's folder in docs at b37ac19e.**
  - The repository is public, so no file there may name this machine's Windows user (the name in the paths above), an e-mail address, a screenshot of the owner's, or a client's name.
  - Its README, with build-r8.sh, must be enough to make the page again. Follow them on paper, from a clone, and say where they would fail.
- **Axis 10:** does the No. column's item in section 4 say honestly where the alignment comes from, and what the coordinator was asked?

Another reviewer has axes 3, 4, 8, 9 and 11; leave those to them.

Rules:
- Do not edit, create or delete any file in the worktree or the scratchpad.
- Do not commit, push or post anything, GitHub included.
- Do not run builds or tests. Read the test code and the measured files instead.
- Read-only commands and small read-only Python checks on the JSON and pictures are fine. Run Python with -I; Pillow is installed.
- Look at a picture only when the page's text, the code or the measured files cannot answer your question, and name that question first.

Report, under about 800 words:
1. For each round-7 point on your axes: closed or not closed, with the evidence (file:line, picture name, number).
2. New findings, each with its evidence and a concrete failure: what the owner or a user would be misled by, or would hit. Mark each must fix, should fix or optional, as the mbi-review skill grades them.

End with one line: «Result: N must fix, N should fix, N optional.»
