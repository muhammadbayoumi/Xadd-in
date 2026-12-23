**1299c, stage 5, round 8 at `0980c1f6` (page at `b37ac19e`): two independent reviewers found 0 must fix, 4 should fix and 5 optional. The proposal goes back to stage 4.** Round 9 also takes three answers that came while the reviewers ran: the merge order, the No. column, and the row with no type to show.

Each finding below was checked against the code, the issues and the page before it was recorded. The reviewers' briefs and reports go into the page's folder with round 9, under `docs/rebarx/pages/2026-12-23-1299c-pile-type-row/record/round8/`.

### Reviewer 1 (axes 1, 2, 5, 6, 7, 10)

**Round 7's points.**
- **Closed:**
  - section 8: it lists the refused block table and the drawing that throws;
  - the merge order's source;
  - the Issues tab;
  - the log comment;
  - the README's `record/` list;
  - the tooltip reason, on #296 -7976645524.
- **Half closed:** the No. column (should fix 2 below).

**The reviewer also checked:**
- **The concept v26 table:**
  - every length marked matched is within 1 px of the measured row, at both sizes;
  - the edge contrasts work out again to 1.35:1 and 3.23:1;
  - the sizes are `517b3b19`'s constants.
- **The docs folder:** it names no local user, path or address.
- **The rebuild, followed on paper:** it works, except for optional 2.

**Should fix 1: the page states a merge order whose condition failed.**
- **Confirmed.** Section 4 quotes the coordinator's rule (#1377 -7974259966): «If 1299c's stage 6 is approved before task 3 reaches its gate, task 3 yields». It concludes that this branch merges first. But #1665 reached its gate first, and stage 6 is not approved:
  - its code-quality gate at 01:30Z (-7975005165);
  - its tests gate at 01:50Z (-7975505681);
  - its fix at 02:35Z (-7976617679).
- **Decision:** #1665 merges first, and this branch merges main in after it. That is the other half of the same rule, «If it is at its gate, it merges first and you merge main in», which the coordinator also sent to this session.

**Should fix 2: section 4 says the coordinator was offered two ways, and leaves out the answer.**
- **Confirmed.** Round 7's record (-7975079537, optional 3) offered no ways. The coordinator answered at 01:34Z (#1289 -7975105301), and confirmed it to this session:
  - #1377's session adds a per-column alignment option to the grid, as its own PR right after #1665 merges;
  - one option decides the header, every cell and the editor of a column together, and the default keeps today's rules;
  - at stage 7, 1299c sets Cage's No. column to start through that option, and changes nothing else in the grid;
  - if the build reaches stage 7 before that PR merges, the coordinator is told, and the build does not work around it.
- **Also missing:** #1677 (open, rebarx-ui) asks the owner whether a column's side is set per column, as Supabase and v26 set it, or per value, as Excel does.
- **Decision:** section 4 records the answer and cites #1677.

**Should fix 3: the refused-table words have a recorded fault that the page does not show.**
- **Confirmed.** #1591 (open, rebarx-ui) finds fault with «Not drawn: the table … could not be read (Busy)»:
  - it shows the Excel table's name and the enum's «(Busy)»;
  - it gives no next step, though Recognize again exists (Supabase `copywriting.mdx@86c813ec:64-73`);
  - it names this branch's `NothingDrawn`, and asks for one change, with words the owner confirms, across the page, Cage's row and the Drawing pane.
- **Decision:** the page cites #1591 wherever it shows these words, and says they are the module's words today (`Unread`). The row takes #1591's words when it lands, and so does the banner that round 9 adds. They are not changed here, because #1591's words are the owner's to confirm.

**Should fix 4: five values are classed M with no row on the record.**
- **Confirmed.** M cites a row in the record of departures (mbi-design, stage 2). Xadd-in's profile keeps that record in Oxygen's `sources/mandates.json` (profile `:41-46`). It has no row for RebarX's content or for concept v26, and the profile still says the concept pages «govern nothing» (`:60-61`).
- **The values:**
  - the label's 12.5 DIP;
  - the wrap at the label's left;
  - look A's 12 DIP padding;
  - the 10 DIP gap from the label to the group;
  - the line's 12.5 DIP.
- **Decision:** the page classes them as departures that rest on the owner's rule (#1644 -7968946962), shown beside v26 in its concept check.
  - The rule's own row covers every RebarX piece, so it is filed as #1689: a rule row in Oxygen, as `app-window-follows-claude` (decision 0029) is for the window.
  - It lands before 1299c's build PR merges (profile `:51-52`).

**Optional 1: the line's colour is marked matched.**
- **Confirmed.** The line is drawn in `muted-foreground` (`ChoiceRow.cs:170-173`, `:206`): #3D3D3A in Clay light, not v26's #5E5D59.
- **Decision:** the row says what the label's row says, «the colour is G1, held with Q12», and cites CG-C9 and CG-T30.

**Optional 2: following the README alone, the rebuild stops at the concept pictures.**
- **Confirmed.**
  - `compose_v26.py` takes the window's caption as its fourth argument (`:4`, `:18`) and draws it into each side-by-side picture (`:96`). The README does not give it; round 8 used «The window at 0980c1f6».
  - `capture_v26_cage.py` drives Edge through Python Playwright (`:21`, `:74`), which the README does not name.
- **Decision:** the README gives both.

### Reviewer 2 (axes 3, 4, 8, 9, 11)

**Round 7's points.**
- **Closed:**
  - the reason cut at the floor: a part wider than the line wraps by its words, a value is never split, and the row takes the height it needs. The breaks V3 and V7 turn the tests red;
  - the tooltip reason;
  - section 8's list.

**The reviewer also checked:**
- the contrast, which is unchanged: the lowest is the inherited value in Clay light, #73726C at 4.58:1;
- the accessibility tree and the reading order, which are unchanged;
- that round 8 adds no thread, timer or control.

**Optional 1: the nothing-drawn test is put off for a reason the rig does not bear out.**
- **Confirmed.**
  - All three causes of «Not drawn: RebarX could not read which pile types it draws» go through one branch (`RebarXContent.cs:1173`).
  - The editing rig already builds a content with no hasher (`RebarXEditingTests.cs:280-289`).
  - The least-page test lays out that very line on every run but asserts nothing about it (`PageBodyTests.cs:1055-1056`).
  - In two of the three causes, the core failing and no hasher, the mass shows «–» (`RebarXResults.ReadOf`, `RebarXRead.Of`).
- **Decision:** round 9 asserts the words with no hasher, and section 8 says when the mass shows «–».

**Optional 2: section 7 has no number for the wrap, and does not say so.**
- **Confirmed.**
  - The cost probe runs in the editing rig's 800 × 600 form (`RebarXEditingTests.cs:620`) with every table read, so the word loop (`ChoiceRow.cs:836-848`) never runs.
  - The header's «main 2cbdb4b7 merged in» is out of date: `0980c1f6` merges `1d965897`, which adds only a test and a page.
- **Decision:** round 9 times a refused line laid out at the page's least width, and corrects the header.

**Optional 3: round 8's word wrap is in no picture.**
- **Confirmed.**
  - The row states open no side pane (`RebarXScenarios.cs:193-202`), so at 600 × 400 the page is about 600 DIP wide.
  - With the Drawing pane open, as Calculate opens it (`:318-320`), the page is at its least width, 320 DIP (`WindowSizes.PageFloor`).
- **Decision:** round 9 adds look A at 600 × 400 with the Drawing pane open, with the normal line and with a refused table. Section 3's sentence says which width it holds for.

### Taken into round 9 besides the findings

**The row with no type to show** (ruling 6, #1644 -7973764542).
- **What the coordinator ruled.** This session asked at 03:01Z. The coordinator answered at 03:04Z, «build A, as you recommend»:
  - the row is not drawn;
  - the page's shared banner says why, in the module's existing words;
  - the tables keep their own empty states.
- **A correction to the question, sent at 03:25Z.** With no types, Cage's body is already Pile types' own table, with no row (#1364 rule 5). That table's empty state says «No pile types yet.».
  - So the only case that changes is "not read": a Warning banner with `Unread`'s words.
  - Unless the coordinator rules otherwise, "no types" keeps today's page, with no banner.
- **Where it is recorded:** round 9's stage-4 record gives the whole answer, as the coordinator asked.

### Next step

1. **Tests first, at the mock:**
   - Pile types not read: no row, and the Warning with `Unread`'s words;
   - no types: Pile types' table and no row;
   - the switch back to a read table with types;
   - the Warning with the undo notice, in the banners' own order;
   - the user's × on the Warning;
   - the nothing-drawn words with no hasher.
2. **The change:**
   - `ChoiceRow` loses its note;
   - `RebarXContent` makes the row only where Pile types holds types, and shows or closes the banner.
   - Then break the change and watch the tests fail.
3. **Everything again:**
   - the row's tests, every RebarX window test and the repeated runs;
   - the cost, with the wrap timed;
   - all the pictures, with the banner states and look A beside the open Drawing pane.
4. **The page,** with every decision above.
5. **Round 9,** with two new reviewers.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
