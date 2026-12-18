# RebarX drawing sheet, step 10: the sheets part by part, and the pile cap (2026-12-18)

This is the owner's page for #660 (study #610, step 10): https://claude.ai/artifact/T1vCZ5q5fqsack8dnosYCN (slug `d2ae63ec-7709-4760-b953-e05f50cd733f`, version `1797580966-353a`). It draws P1 (`example-p1-whole-mm`) on two A1 sheets, as step 9's answer lays them out, and a detail at the pile's head at 1:20.

The page asks two questions:
- **Q1, where the bar shapes and the notes go.** The options: with the cage on sheet 2; or the notes on sheet 1.
- **Q2, what the elevation shows of the pile cap.** The options: the cap with the cage's bars projecting into it; or its outline and levels only.

The model holds no pile cap. The page uses three inputs a user would type: a cap 1500 mm thick, a pile head 75 mm into the cap, and a projection of 40Ø.

The owner's answers are on #660 (issuecomment-7834487602), word for word.
- **Sheet 1:** the coordinates table goes under the plan, and the content is centred.
- **Sheet 2:** the notes stay in the right column. The sections are enlarged and stacked three deep, with the BBS last.
- **The bar shapes go inside the BBS.**
- **The pile cap:** the recommended option, the cap with the bars projecting, plus a section through the cap drawn the same way.

The code need is #788.

## Rebuild

    python -I docs/rebarx/pages/2026-12-18-drawing-sheet-by-sheet/build.py

The builder imports step 9's builder (`../2026-12-18-drawing-sheet-block-sizes/build.py`). It checks 580 numbers. It also asserts:
- the projection stays inside the cap, under its cover;
- P1's BBS fits sheet 2.

The page's layout check reported it clean in 24 drawings.
