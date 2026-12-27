# The spiral in the pile cap: does it lap with the pile's? (#1215)

The last open question of the option the owner chose on 2026-12-22 and 23: a toggle with an optional length, off by default, and its own mark in the schedule (#1561, #1215).

- `index.html` is the page, in the owner's Arabic. `build.py` makes it from what RebarX printed for case 01 and reads the numbers from there.
- `trial.patch` is the trial, on `main` of 2026-12-27, by the environment variables `REBARX_CAP` (blank or a length) and `REBARX_CAPLAP`. Never merge it.

- `img/built.png` is what the two build tasks ask for. The page's own picture was printed a step earlier, with the cap's marks before the pile's; the steel is the same.

**The question.** The record says that the cap's spiral laps to the pile's. The pile's first turn stands 75 mm below its head, in concrete that is cast already, so the two cannot lie together.

**Recommended: no lap,** each spiral closed by 1.5 turns at both ends (ACI 318M-25, 25.7.3.4; a lap is permitted by 25.7.3.5, not asked for).

**What the sources say of the default.** No clause read asks for a spiral in the cap of a pile without seismic design, so the option stays off. For a column on a footing, ACI 318M-25 18.7.5.6(b) asks for 300 mm of it in the footing, in special moment frames; AASHTO LRFD (2024) 5.11.4.3 asks for half the column's width and 15 in. at least, in its seismic zones.

**The page:** https://claude.ai/artifact/6TvY94bGJ858uwsd7zF49Z

**The owner's answer, 2026-12-27, word for word:** «أ · كل كانة تقفل بلفة ونص، من غير وصلة». The spiral in the cap closes with 1.5 turns at both ends and does not lap with the pile's. Built by #2358 (the schedule) and #2359 (the drawings).
