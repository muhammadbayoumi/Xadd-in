
**Your side: the code, read for faults that would reach the user, and the tests.**
1. **The code.** Read the whole change against main for a crash, a wrong number, lost or refused input, or a wrong state on screen. Look hardest at:
   - round 9's `WarnOfTypes`, `ForgetClosedWarning`, `PlaceOn`, `Tree` and `Page` (which make the pages), `ShowTypeRow` hiding the row, `MakeBody` and `RefillCageSoon`: tables read, refused, coming back, renamed or going while Cage is open, while another page is open, and during Recognize again; a × pressed at each of those moments;
   - the row's control: choices changed while one has the keyboard's focus; a chosen type that goes or is renamed; zero, one and a hundred types; DPI and theme changes; Dispose, with a posted refill still queued;
   - the line's numbers: cover, cage length, count and mass per pile against what Pile types, Settings and Calculate give.
2. **The tests.** For each behaviour the user meets in the change, is there a test that fails when it breaks?
   - Check round 9's red run failed for the right reason, and that each of its ten breaks is a fault a user would meet, not one the tests were shaped to.
   - Name any user-met behaviour in the change that no test pins, and the break that would pass unseen.
   - No test was deleted since round 8; check that, and that no assertion was weakened.
