Reviewer 1, stage 5 round 8 of 1299c (axes 1, 2, 5, 6, 7, 10). I only read: no file, commit or post. I checked the page at page/out/index.html and the docs folder at b37ac19e.

**1. Round 7's points on my axes**

- **R1-1 (should fix), section 8 out of date: closed.** Section 8 now lists the refused block table (the mass shown, no mark, «Not drawn: the table RebarX_Parties could not be read (Busy)») and the Drawing tab's drawing throwing. Round 5's row in section 9 says the dashes are gone. The code agrees:
  - RebarXContent.cs:1134 marks nothing unless the read is Complete;
  - RebarXContent.cs:1249-1254 takes the mass from the shared read, which needs no Complete;
  - RebarXDrawingTab.cs:203-207 draws inside the read, and :227-231 catches and logs the throw.
- **R1-2 (should fix), merge order: closed as asked.** The quote is word for word in #1377 -7974259966. What the page concludes from it is now out of date (S1).
- **R1-3, the Issues tab: closed.** The comment at RebarXContent.cs:1231 is right, and Checks counts Errors (RebarXResults.cs:108, 154-160).
- **R1-4, the log comment: closed.** RebarXContent.cs:1162-1168 matches :1145, RebarXResults.cs:87 and :312, and ShellHostServices.cs:52 always gives a hasher. The test rig claim also holds: `RebarXResults.Make` (:63) is a test seam (ResultColumnsTests.cs:435-486), but the content's `_results` (RebarXContent.cs:157) is private.
- **R1-5, the No. column ruling: half closed.** The ruling and where the alignment comes from are true: TableEditor.cs:486-489 and :524, the same at b37ac19e and at main 1d965897. What the page says the coordinator was asked is not true (S2).
- **R1-6, the README's record/ list: closed.** There is no stage5r5-comment.md, and save_docs-r8.py:119-136 stops on an unfilled placeholder. The only ones left are page.html's {{BODY}}/{{CHECK}} and two that records quote in backticks.
- **R2-8, the tooltip reason: closed.** #296 -7976645524 says it. R2-9 is the same point as R1-1.

**The brief's three checks**

- **The concept v26 table.**
  - Every length called matched is within 1 px of measured-row-r8.json at both sizes: label 68/69, caps 13/13, label to group 15/16, height 42/42, P1's padding 20/20 against 19/20.
  - The width claim adds up: 173−168 = 5 px, with the words' ink 52−49 = 3 px. The edge contrasts recompute to 1.351 and 3.231.
  - The «better» and «held with Q12» rows each say what the owner is asked.
  - The sizes match 517b3b19's constants: WordsText 12.5f, GroupPadding 12, ChoicePadding 8, ChoiceText 12, Radius 6, LabelGap 10.
  - One row does not hold (O1).
- **The docs folder's privacy:** no «<user>», no user path, no e-mail address, no picture, no client name. The scripts carry `<scratchpad>` and `<notes>` placeholders. The rebuild on paper is O2.
- **The No. column item:** S2.

**2. New findings**

**S1, should fix (axes 10, 6).**
- Section 4 quotes «If 1299c's stage 6 is approved before task 3 reaches its gate, task 3 yields» and concludes «this branch is built and merged first, and #1665 merges main after».
- Task 3 reached its gate first. #1665's code-quality gate was posted at 01:30Z (-7975005165), its tests gate at 01:50Z (-7975505681) and its fix at 02:35Z (-7976617679). Stage 6 is not approved.
- The coordinator's plan of 01:34Z (#1289 -7975105301) puts 1299c's No. column build after #1665 merges.
- The comment the page cites ends with #1377's own reading: «1299c's yield rule still holds until #1665 merges».
- So the page states an order as settled whose condition has failed and which the latest plan contradicts. A build session that follows the page would merge first.
- Fix: state where the condition stands and ask the coordinator.

**S2, should fix (axes 10, 5).**
- Section 4 says «the coordinator was told with round 7's record, with two ways: the grid's owner (#1665) adds the seam, or the coordinator lifts the bar».
- Round 7's record (#1299 -7975079537, optional 3) offers no ways. It says only «so the coordinator is told with this record».
- The coordinator has already answered (-7975105301):
  - a per-column alignment option comes in a small PR from #1377's session, after #1665 merges, and «It is not part of #1665»;
  - 1299c's build then sets the column through that option, or adds the option itself, also after #1665 merges.
- The page offers a way the coordinator ruled out and leaves out his answer. It also leaves out #1677 (open, rebarx-ui), which asks the owner whether a column's side is set per column (Supabase, v26) or per value (Excel).

**S3, should fix (axes 7, 10).**
- #1591 (open, rebarx-ui) finds fault with the row's words «Not drawn: the table … could not be read (Busy)»:
  - they show Excel's table name and the enum's «(Busy)»;
  - they give no next step, though Recognize again exists (copywriting.mdx@86c813ec:64-73);
  - it names 1299c's NothingDrawn as the source, and says one change should fix the page, the row and the Drawing pane.
- The page shows these words in section 3's refused Pile caps state, section 5's wrap test and section 8, and calls them «the page's own words». It cites #1464 but never #1591, so the owner would approve words with a recorded fault he is not shown.
- Fix: cite #1591 and say the row takes its words, or put the words to the owner.

**S4, should fix (axis 1).**
- These values are classed M «by the owner's rule (#1644 -7968946962)»: the label's 12.5 DIP (row 1), the wrap (row 12), A's 12 DIP padding and LabelGap 10 (Sizes), and the line's 12.5 DIP.
- M means «a mandate row in the record of departures … cite the row» (mbi-design SKILL.md:124-125). That record is Oxygen's mandates.json (profile:41-46).
- Its 10 mandates and 10 rules hold nothing for RebarX content or v26. The profile still says the concept pages «govern nothing» (:60-61), which row 12 says «no longer holds».
- Fix: class these as departures that rest on #1644, and file the Oxygen rule row, as `app-window-follows-claude` was. The profile has the owner merge that row before the build.

**O1, optional (axis 5).**
- The row «CG-09: the line's look | v26's sub line: 12.5 px, --fg2 | 12.5 DIP … | Matched» is not fully matched.
- The line's words are drawn in muted-foreground (ChoiceRow.cs:170-173, :206), #3D3D3A, not #5E5D59.
- The checklist's CG-C9 names this gap G1, and the label row in the same table says «The colour is G1, held with Q12».
- Fix: say the same in this row, and cite CG-C9 and CG-T30.

**O2, optional (axis 6).**
- Following the README alone, the rebuild stops at compose_v26.py. Its fourth argument is «the window's caption» (compose_v26.py:4, :18), drawn into every side-by-side picture (:96), and the README gives it nowhere. The step either raises a ValueError or draws different words from the page's pictures.
- capture_v26_cage.py needs Python Playwright with Edge (:21, :74), which the README does not name.
- The rest of the rebuild works on paper: build-r8.sh's defaults, the inputs it names, and commits 0980c1f6, e0dae5d1 and b37ac19e are all on origin.

Result: 0 must fix, 4 should fix, 2 optional.
