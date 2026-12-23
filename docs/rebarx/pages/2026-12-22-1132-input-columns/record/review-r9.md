## #1132 step 3, stage 5 round 9: independent review of the page's Q3 (pasting from Excel across Pile types' results)

I did not write this page. This review covers only Q3 and what it changed:
- the diff from round 8's builder, `page-1132/build.py` in the scratchpad, to `page-1132-r9/build.py`: Q3, the lead, the title, the v26 item's new sentence and question.json's fourth question;
- the page and the questions it writes, `dry1132r9/index.html` and `dry1132r9/question.json` in the scratchpad.

The rest of round 8's change is the other reviewer's. Below, `build.py` is `page-1132-r9/build.py` and `question.json` is `dry1132r9/question.json`, both in the scratchpad.

I read the brief, the `mbi-ask` skill, stage 5 of the `mbi-design` skill and `.claude/mbi-design-profile.md`. I used git and gh as the brief allows. I ran the builder once, on a copy of `page-1132-r9/` in a folder of my own outside the repository; the folder is now deleted. I ran no build, no test and no gallery, and posted nothing.

**Verdict: no must fix, five should fix, seven optional.** The ten outcomes, the counts and the four probes hold, and nothing about pasting is built. The should-fix findings are about what Q3 tells the owner:
- who decided the rule;
- which ways out it offers;
- the numbers its options carry;
- what else the rule reaches.

### What holds

**The outcomes.** I applied `PasteText` (`platform/mbi.platform/Window/Table/TableEditor.Input.cs:148-224`) by hand to each of the ten pastes, in both orders.
- As drawn, 5 are taken and 5 are refused. With the results after the inputs, all 10 are taken. Each cell of the table, the counts in Q3's text and #1643's four probes (-7970715628) agree.
- Every refusal falls on Mass per pile, the first read-only column the block reaches (`:167-176`). It shows in the block's first line, before the past-the-last-column check (`:177-181`). "Where Bottom cover's value would land" is right in all five.
- No case runs past the last column. The builder's `paste()` checks the two in the code's order (`build.py:484-489`).
- The paste skips the × (`:163-164`), so it changes no outcome.
- Pile types has no hidden column and no filled one. Only the zone tables call `SetFilled` (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:977-985`).
- On the new row, the block's first line fills the «*» row and later lines become inserted rows (`:188-189`, `:213-219`). So three rows pasted there are taken, with the results after the inputs.
- A's second paste goes into a new type whose insert may still wait. It is kept and sent when the insert ends (`platform/mbi.platform/Window/TableEdits.cs:188`, `:376-418`).
- In a release build under Q2's A, the two new inputs are absent. A whole row is then the older workbook's 6 values, and every outcome stays the same.
- A's cost is true. The refusal reads «Error: [words pending #296]», word for word as #1643's probe found it. That is `ErrorPrefix` and `PasteOverDerived`, which is `Pending` (`platform/mbi.platform/Window/Table/TableEditorParts.cs:15`, `:18`, `:33`; `TableProblemWords.cs:21`). RebarX gives its results no refusal of their own (`modules/rebarx/mbi.rebarx.ui/RebarXResults.cs:173`).

**The ruling's other points.**
- The set of pastes is a row copied whole, the common partial blocks, and whole rows of several types. The row copied whole has 8 values, or 6 from an older workbook. None of the ten is a block nobody would copy.
- "Both answers to To confirm keep this one order" is true. Neither "As drawn" nor "Keep today's two lines" touches Pile types' order (question.json's third question). R9-2 is about what the sentence leaves unsaid.
- A comes first and is marked recommended, on the page and in question.json, and the builder checks this.
  - A names its reason and its sources.
  - It marks as the session's own the weighing of a second paste against a study.
- B promises no design: the study "decides how such a block lands".
- The place is right:
  - Q3 follows To confirm in the nav (Q1, Q2, To confirm, Q3, Against v26, …), in the sections, and in question.json (Q1, Q2, The rest, Q3).
  - To confirm is the only question that holds Pile types' columns: their words, and the look of a blank CSL tube count.
- Nothing about pasting is built. The mock's only change to `TableEditor.Input.cs` makes `ReadClipboard` internal, for the record's editor (`git diff 4f2c125b 0e8f6afc`).

**The rest of the page.**
- The lead and the title say three questions.
- The v26 item's new sentence points at Q3 and agrees with it.
- No other text duplicates Q3. The page's other sentences on pasting are about the record's own editor, in the reference sheet and the review record.

**The builder.**
- Built from a copy, it writes a page and a question.json that are byte for byte the same as `dry1132r9`'s, and its checks pass.
- Q3's digits come from the model's Pile types columns (`build.py:470`) and from the cases' own rows (`:492-515`).
- A typed 7 or 11 in Q3 stops the build. A typed 4 would not, because the model allows 4 elsewhere. The code writes every count in Q3, so none is wrong today.

**Collisions.**
- Open PRs on the grid's files:
  - #1665 changes `TableEditor.Input.cs` only in `RoomForColumn`, in two hunks from line 841.
  - #1626 changes `TableEditor.cs` and `TableRecord.cs`.
  - #1599 changes `TableView.cs`.
  - None of them changes the paste rule.
- Open issues on pasting:
  - #1658 is Q3's own record.
  - #1664 is R9-5.
  - #1610 is on the page's list of filed issues.
  - #1441 and #1442 are about batches that wait. #1441 says no page reaches its case today.

**The other axes, on Q3.** Q3 draws nothing. So values, contrast, Native-first, Excel's thread and the smallest size do not arise. A costs nothing to build. B's cost is the subject of R9-3.

### Findings

**R9-1, should fix: Q3 tells the owner that he chose A on #147's row 28. The record shows that the study answered row 28 from the sources, and that he reviewed the answer.**
- Q3 says "your A on #147's row 28" twice: in its first paragraph and in A's source (`build.py:550`, `:524`). It also says "Your two decisions meet here" (`:555`).
- What the record on #147 holds:
  - **Stage 2's map** (-7747853481) gives row 28 class N, with options A and B, and says "Recommend A". That is the session's recommendation.
  - **Stage 3's answers** (-7748702806) hold three choices by the owner: the row mark, the row height and the loading state. The map's other N rows, 28 among them, "are answered from the sources".
  - **-7761004514** answers row 28 as class R, from design 3.6.4 step 1, 3.9 and SP-E2, and says "The owner reviews these answers".
  - **Stage 6** (-7768873517) records the owner's three choices: the row marks, the ×'s place and the ×'s look. Paste is not among them. The stage-6 page drew "paste refused over From" (`docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md:16`).
- The label began in #1643 -7970715628, as "#147's stage 3 row 28 (the owner's A)". From there it went into:
  - the coordinator's ruling (-7971711132);
  - #1658;
  - #1378's merge note (-7971580293);
  - this round's brief.
- `mbi-ask` cites each recommendation's source as it is, and a source and an earlier answer are not the same thing. Told that he chose it, the owner weighs as his own a choice he did not make.
- **Fix:**
  - Cite the rule as it is. For example: "#147's row 28, which W-S7's study settled from the sources (design 3.6.4 and 3.9) and you reviewed with its pictures (#147 -7768873517)".
  - Write "Two settled rules meet here" in place of "Your two decisions meet here".
  - Tell the coordinator, so that #1658 says the same.
- Axes 1 and 5.

**R9-2, should fix: Q3 asks which rule gives way, and shows Pile types' order giving way, with its numbers. Yet it offers no option for that, and does not say why.**
- Q3 says "No source says which gives way" (`build.py:556`).
  - A keeps both rules. B changes the paste rule.
  - Moving the results is shown in the table's last column ("10 of the 10 would be taken"). No option offers it.
- "Both answers to To confirm keep this one order" (`:547-548`) is true. But it points at a question that never names Pile types' order: "The rest" asks about "the placements, the words, the two section lines, the derived CSL count and the long-text wrap".
- The ruling speaks of "each column order it offers" and of "the order question" (-7971711132). The page has one order and no question on order. The owner meets the other order only as a column to compare.
- **Fix, either of:**
  - **Say why the order is not on offer,** in place of the To confirm sentence. The order is the coordinator's ruling, from v26 (#1132 -7970605970). The last column shows #1607's first order only for comparison.
  - **Or, with the coordinator's word, offer it as C:** the results after the inputs, and all 10 pastes taken. Its cost:
    - a departure from v26's order, which the owner judges under #1644;
    - one anchor in `RebarXResults.cs:169-171`, which places all three results;
    - the Pile types pictures, drawn again.

    At 600 × 400 the eight inputs would then open in view and the results would need the scroll. Round 8's R8-1 measured the inputs ending at x = 836 with nothing after them, 114 px inside the view.
- Axes 5 and 6.

**R9-3, should fix: option B gives no number, and the options in question.json give none of the table's counts.**
- By `mbi-ask`, each option says with numbers what the output becomes, and the options in the question tool carry their numbers.
- On the page, B (`build.py:528-533`) says what a study does and what it costs, but it gives no count.
- In question.json (`:684-687`):
  - A says "two pastes", but not that 5 of the 10 are refused.
  - B says nothing that can be counted.
  - Q1's options carry their numbers; Q1's B, for example, gives "28 px".
- **Fix:**
  - A: "5 of the 10 pastes in the table are refused. A type, or many, goes in as two copies and two pastes."
  - B: "Once the study lands, all 10 are taken. Until then, as A." Also name what B reaches (R9-4).
- Axis 7, and `mbi-ask`.

**R9-4, should fix: the zone tables are left out. Their rows are already refused in the same way, and B would change them too.**
- Each zone table's From–to sits after Length (`modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs:25`, `:42`). That puts it between Length and the table's last two inputs (`RebarXTables.cs:488-490`).
- Where a type is chosen (#1299 part b), Type and No. are "read-only and closed to a paste" (`RebarXContent.cs:977-985`).
- So all three zone tables already refuse a zone row copied whole from Excel.
- #1643 -7970715628 gives this as a reason that A breaks no source: "the zone tables already work this way around From–to". #1378's merge note says the same.
- Q3 narrows the rule to "a paste over a result" (`build.py:555`). The code refuses a paste at any read-only column (`TableEditor.Input.cs:169-176`).
- B says the rule "changes for every page" (`build.py:530`), without saying which pages.
- **Fix:**
  - In Q3, one sentence: the zone tables already refuse a zone row copied whole, at From–to.
  - The same fact beside A's source, as its precedent.
  - B's reach: Pile types and the three zone tables, including Type and No. where a type is chosen.
- Axes 5 and 10.

**R9-5, should fix: A's cost leaves out the window's own copy. Once #1664 lands, a row copied in the window cannot be pasted back whole.**
- #1664 (open, filed 2026-12-22 23:35Z) is done when "A copy of whole rows holds only the table's own columns, in Excel's order". It says it did not check what the window's own paste does with that copy.
- Under A, that copy pasted back on Pile types' new row is the "whole row" case, refused at Mass per pile.
- On a zone table it is refused at From–to, or at Type where a type is chosen.
- Today's copy is refused too. It begins with a blank field, and holds the ×'s text and the results' values.
- So under A, starting a new type from a copy of another takes two pastes, as one from another workbook does. With the results after the inputs, or after B's study, the copy would paste back whole.
- **Fix:** one sentence in A's cost, and #1664 named on the page as a collision.
- Axes 9 and 10.

**R9-6, optional: two details of the table.**
- **The ×.** The order sentence leaves out the × after Type (`TableEditor.cs:1157-1168`). The paste skips it (`TableEditor.Input.cs:163-164`). Saying so would stop a reader asking whether the × breaks a paste too.
- **A type's values without its name.** That row reads "Diameter to Bottom cover" (`build.py:499`), which is an older workbook's block, as probed on #1643. In a #1132 workbook, a type's values without its name are Diameter to Test pile, 7 values. The outcome is the same.

**R9-7, optional: what "Taken" rests on.**
- "Taken" means that the block reaches no read-only column. But:
  - each value is still checked against its column (`TableEditor.Input.cs:194-203`);
  - a new row's Type is judged with the whole batch (#555).

  One clause would say so.
- The window's order is typed (`build.py:474`), and the outcomes come from a Python copy of `PasteText` (`:479-490`).
  - Six of the ten pastes were never run in the window.
  - #1643's probe ran at #1607's head, which had six inputs.
  - I checked all ten by hand, and they agree.
- The gallery could dump the window's column order with the model, as it dumps the Excel columns. The table would then rest on the code.

**R9-8, optional: the builder does not check Q3's quoted words or its probe.**
- These are typed: «Error: [words pending #296]» and "Each did as the table says" (`build.py:526-527`, `:553-554`).
- #1643 is not in `RECORD` (`:35-36`), so no `page.quote` checks either one.
- The probe's count, "four", is written as a word, which the number check cannot see.
- The footer says two things that do not hold for Q3 (`:644-650`):
  - that the page's words are read from the code or quoted from the record;
  - that build.py checks every quote.

  Q3's words are right today (see What holds).
- **Fix:** read the prefix and `Pending` from `TableEditorParts.cs` at the mock, or copy #1643's comment into `record/` and quote it.

**R9-9, optional: words, against Supabase's copywriting guide (`apps/design-system/content/docs/copywriting.mdx@86c813ec`).**
- **"Both answers to To confirm"** uses a section's name as a noun. R9-2's fix replaces the sentence.
- **"10 of the 10 would be taken"** reads better as "all 10 would be taken".
- **"3 values, one a row"** (`build.py:513`) reads better as "3 rows of 1 value", as the row "3 rows of 8" does.
- **"#1643 probed four of them … Pile count and Bottom cover, and one value"** reads as five items. Write "Pile count to Bottom cover".
- **"on the cell where it stopped"** is vague. Write "on Mass per pile, in the paste's first row".
- **"outside the four lanes"** is not explained, and the guide's Voice and tone asks that a precise term be explained when needed. Say what it means for the owner: another session builds it, beside step 3.
- **"#1631 and the UI PR"**, in B's cost: #1631 is this page's docs PR. Q2 calls the two builds "the core PR" and "the UI PR".
- **The count sentence breaks at 1:** "1 of these 10 pastes … are taken". No case reaches it today, but axis 7 asks for 0, 1 and many.
- **The active voice** reads more plainly, as the guide prefers: "As drawn, the window takes 5 of these 10 pastes and refuses 5."

**R9-10, optional: A's cost could name three more facts.**
- The refusal says nothing to a screen reader. #1610, already on the page's list of filed issues, covers a pasted value.
- #296, whose words would say why a paste is refused, is paused by the owner (#1658). So "Until #296's words land" has no date.
- No picture shows the refusal on Pile types. W-S7's stage 6 drew one over From, and the gallery could draw this one too.

**R9-11, optional: some text around Q3 is out of date.**
- The page's `claude:search` description (`build.py:652-655`) does not mention Q3.
- The builder's docstring (`:1-2`) and the title of `page-1132-r9/README.md` in the scratchpad ("two questions and what to confirm") predate Q3. They go to the repository with the page.

**R9-12, optional: one sentence outside Q3 now contradicts it.**
- To confirm's CSL item says that a blank CSL tube count shows its count "as Pile count's beside it" (`build.py:404`).
- In Q3's order, Mass per pile, Mass, Checks and Bottom cover sit between Pile count and CSL tube count.
- The sentence predates round 9, so it belongs to the other reviewer. It is named here because Q3 now states the order outright.

### Not checked
- Whether a read that binds A's new row between its two pastes could drop the second one: the case #1441 describes. #1441 says no page reaches that case today, and I did not trace it further.
- What Excel itself does with a block pasted across a table's calculated column, which B's study would weigh. I did not open Excel.
- Anything outside Q3 and what it changed.

### Summary
- Must fix: 0.
- Should fix: 5 (R9-1 to R9-5).
- Optional: 7 (R9-6 to R9-12).
