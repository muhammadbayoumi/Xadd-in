**Reviewer 1, stage 5 round 7 (axes 1, 2, 5, 6, 7, 10), at 647069a1, docs at 92f554c6.** Paths are repo-relative. "Page N" means line N of the page's text, r7-text.txt.

**1. Round 6's points on my axes**

- **R1 should fix 1 (the typed colour): closed.**
  - In ChoiceRow.cs:709-714 a typed value takes `_values.Foreground`. Words have no kind (Lay, lines 814 and 816), so they keep the line's colour.
  - The legend's «Typed» uses the same Foreground (TableView.cs, LookLegend).
  - ChoiceRowLookTests.cs:51-52 and :137 assert it. Breaks T1 to T3 fail 5, 5 and 4 of 10 (page 437-439).
  - §6's typed ratios (17.50, 14.39, 20.28 and 15.99:1) match tools/1299c-line-contrast.txt. The dash is words (RebarXContent.cs:1236).
- **R1 should fix 2 (the README): closed.** build-r7.sh changes to its own folder first. IN, REC and W (five folders up, the repo root) all resolve in a clone. Every file it names is in inputs/ or record/. README:47 says W is 647069a1 only on the study's branch. What is left is in O4.
- **R2 should fix 1, its words and honesty: closed.** The words a screen reader hears after each untyped value come from one place: RebarXDerived.cs:83 and :89, and the column's Description (RebarXContent.cs:1215). Page 350 now says marker 5 is the spoken text.
- **R2 optional 1 (the cost): closed.** §7 matches inputs/1299c-cost12.txt line 15 (21.6, 6.1, 4.8, 0.0, 133.9 and 1.0 ms), and its sums hold.

**Checked, with no finding:**
- **The row reads what the tab and the column read.** The marks use the Drawing tab's read (RebarXContent.cs:1134 against RebarXDrawingTab.cs:206; PileDrawings.cs:143). The mass uses the same IsWritten and KgPerPile as the Mass per pile column (RebarXContent.cs:1245-1247 against RebarXResults.cs:196-199).
- **The split between the two commits is sound.**
  - cap19 (at e0dae5d1) and cap20 (at 647069a1) are the same in all 175 pictures (inputs/1299c-cap19-cap20.txt).
  - #1626's edits to this branch's test files touch Settings' box and the rig's Cell type, not the row's tests or the line's.
  - The row's tests passed 57 of 57 at 647069a1.
- **Main 1d965897** adds pages and CodeRoundingTests.cs only, and `git merge-tree` shows no conflict.
- **#1665's head** moved from d4893af2 to 7f3c4f0e by one docs commit, so "apart" still holds. No other open PR shares a file with this branch.
- **The docs folder** names no Windows user or e-mail and holds no picture.

**2. New findings**

**S1, should fix (axis 5): §8 lists two defects the mock no longer has.**
- Page 562 still counts "the two cases where this mock shows the dash while Calculate prints a mass (section 4)" among its six states no picture draws. Page 360 says both went with the merge, and page 626 still says "Both listed … 4, 8".
- So the owner is told about two wrong dashes that are gone.
- Meanwhile the two states that replaced them are not listed, and no picture draws them:
  - A refused block table: the mass shows, no type is marked, and the line ends «Not drawn: the table RebarX_Parties could not be read (Busy)». Only the test at page 400 checks this.
  - A drawing that throws: the row marks types by LeftOutOf while the Drawing tab says nothing can be drawn (RebarXDrawingTab.cs:227-231).
- Fix: list those two states instead.

**S2, should fix (axes 10 and 6): the merge order is credited to the wrong record, and its condition is loosened.**
- Page 371 (builder/r7-page11.txt:368) says: "#328's ruling settles the order: if this page is answered before #1665 reaches its gate, this branch is built and merged first."
- #328 -7970533460 has no such rule. It lists the Window lane (#1607, then 1299c, then #1649) and lets #1377's work run in parallel where it stays off a lane's files.
- The rule is from the coordinator's start message for #1377 task 3, quoted on #1377 -7974259966 and in #1665's body: «If 1299c's stage 6 is approved before task 3 reaches its gate, task 3 yields».
- An answer that asks for changes is not an approval.
- Fix: cite that message and keep its word, "approved".

**O1, optional (axis 5): the page names a tab the product does not have.**
- Page 359 ("whose Errors the Issues tab lists") and the comment at RebarXContent.cs:1225 both name an Issues tab.
- Tree() makes one side tab, Drawing (RebarXContent.cs:1311). The Issues tab exists only in #1599's draft (RebarXIssuesTab at c57bc4af).
- Round 5 took out «Pile types' Checks» before #1654 brought Checks in. Checks now exists (RebarXResults.cs:108).
- Fix: "whose Errors Pile types' Checks counts".

**O2, optional (axes 7 and 5): this nothing-drawn line and the log say different things.**
- The comment at RebarXContent.cs:1164-1165 says the words «Not drawn: RebarX could not read which pile types it draws» (line 1170) match the log.
- That line shows when the core's read throws, or when there is no hasher. In both cases LeftOut returns at line 1134, before it writes its own log line.
- So the only log line is «RebarX could not work out the results (…)» (RebarXResults.cs:87), or none at all when there is no hasher.
- No test checks this line.

**O3, optional (axis 10): a newer ruling is missing from §4.** The coordinator's ruling #1289 -7974188884 came at 00:58Z, after the page's 00:52Z check. It puts Cage's No. column on the left and gives that work to 1299c's Cage build. §4 does not mention it, and Cage's tables in the pictures will change with it.

**O4, optional (axis 6): the README's description of record/ is wrong.**
- README:36 lists record/round7/ and review.md, which 92f554c6 does not hold.
- It says rounds 1 to 5 are "as posted on #1299", but record/stage5r5-comment.md line 1 holds an unfilled `{{VERDICT}}`. The round-5 comment actually posted (-7965373214) is round5-record.md.
- A clone still builds the page.

Result: 0 must fix, 2 should fix, 4 optional.
