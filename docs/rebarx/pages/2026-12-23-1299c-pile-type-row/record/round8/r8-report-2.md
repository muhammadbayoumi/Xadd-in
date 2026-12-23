**Reviewer 2, stage 5 round 8 (axes 3, 4, 8, 9, 11): mock at 0980c1f6, page at b37ac19e. I only read: nothing was edited, built, run or posted.**

**1. Round 7's points on my axes**

- **Should fix 1, the reason cut at the floor: closed.**
  - A part that does not fit starts the next line at the label's left (ChoiceRow.cs:815-820).
  - A part wider than a line wraps by its words. Each piece is measured with its spaces and boxed at its measure (:836-848, PlaceWords :1055).
  - A value is never split. When it does not fit after its words, it starts the next line (:854-858).
  - The row takes the height Lay works out (:863, :749-750). MaxLines bounds only the choices (:773-779), so no line is clipped.
  - The tests' width is the row's real width. The body has no padding, the row docks in it (RebarXContent.cs:350, :1086), and PageBodyTests.cs:310 asserts the body is 320 × 315 DIP.
  - The tests catch breakage. ChoiceRowConceptTests.cs:112-143 tests the reason at 96 and 192 DPI, and :145-173 tests 1 to 40 words then «512.3 kg» at 96 and 144. Break V3 turned 4 of 71 red and V7 turned 2 of 71 (1299c-break11.txt). At 0980c1f6, 71/71, 744/744 and 18 repeated runs pass.
  - The longest real word, «RebarX_References», takes about a third of the 317 DIP of room, so the documented one-word cut is never reached.
- **Optional 1, the tooltip reason: closed.** Section 5 says the legend names a value's kind, not its source, and that nobody types Mass per pile. #296 -7976645524 records the rejudge.
- **Optional 2 (reviewer 1's should fix 1), section 8: closed.** It counts seven states with no picture and lists seven, including the refused block table, the drawing that throws and the nothing-drawn line. The departures row no longer claims the two dashes.

**Other checks, nothing found:**
- **Axis 3, contrast:** the colours are unchanged and all at least 4.5:1 (1299c-line-contrast.txt). The lowest is Clay light's inherited #73726C at 4.58:1. Label and words are 8.31 to 10.34:1, and the contrast theme's GrayText is 5.17:1 (section 6). Text at 13 px is still normal text, so the bar stays 4.5:1.
- **Axis 3, UIA and reading order:** round 8's ChoiceRow.cs diff touches no description, notification, tab or focus code, and the line's pieces are only painted. So UIA is unchanged (a group «Pile type» whose description is the line), and so is the order label, then choices, then line. I needed no picture for this.
- **Axis 11:** round 8 adds no thread, task, timer or Invoke, and no new control.

**2. New findings**

**Optional 1 (axis 4): the nothing-drawn test is put off for a reason that undersells the rig.**
- Section 9 says the rig "reaches the same words only through a host that gives no hasher, which Excel always gives", so the test comes with the build.
- But all three causes print through one branch (RebarXContent.cs:1173).
- The editing rig already builds a content with no hasher (RebarXEditingTests.cs:280-289).
- The least-page test lays out this very line on every run, because its rig has no hasher (PageBodyTests.cs:1055-1056), but asserts nothing about it.
- No test asserts «could not read which pile types it draws» (grep of tests/). The core-failure log is already tested (ResultColumnsTests.cs:460-475).
- Failure: a change that loses these words, or makes the branch name a table, passes every test, and the owner reads "comes with the build" as "cannot be tested yet".
- Section 8 also leaves out that in two of the three causes the mass shows «–».
- Fix: assert the words in a rig with no hasher now.

**Optional 2 (axis 9): section 7 has no number for the wrap, and does not say so.**
- cost13's header lists "a part wider than the line wrapped" among what it costs.
- But the probe runs in the editing rig's 800 × 600 form (RebarXEditingTests.cs:620), with every table read and nothing left out, so the word loop (ChoiceRow.cs:836-848) never runs.
- From the code, the loop adds one measure per word of an over-wide part, about a dozen, and only on pages narrower than about 400 DIP. That is small beside 12.0 ms per choice at 100 types, but it is not measured.
- The header's "main 2cbdb4b7 merged in" is also out of date: 0980c1f6 merges 1d965897. That merge adds only a test and a page, so the numbers still hold.
- Fix: say the wrap is not timed, or time one refused state at PageFloor, and correct the header. Laying out only the line stays with the build, as the page says.

**Optional 3 (axis 8): round 8's word wrap is in no picture, and section 3 reads as if the narrowest case were shown.**
- Section 3 says "In the narrowest window nothing is cut, and the row is as tall as in the wide one". That holds for the 600 × 400 pictures. Their row states open no side pane (RebarXScenarios.cs:193-202), so the page there is about 600 DIP wide.
- In the same minimum window with the Drawing pane open, which Calculate opens (:318), the page is PageFloor, 320 DIP (WindowSizes.cs:15-17, 53, 56).
- By my estimate, the normal line takes two lines there and a refused-table line takes three or four. Its reason is about 356 DIP at 13 px (scaled from round 7's 383 at 14) and wraps by its words.
- The tests prove nothing is cut. But the owner judges the row at stage 6 without ever seeing this, and section 8 does not list it.
- Fix: add one picture of look A at 600 × 400 with the Drawing pane open (OpenDrawing exists, :320), normal and refused. Or list the state in section 8 and qualify section 3's sentence.

Result: 0 must fix, 0 should fix, 3 optional.
