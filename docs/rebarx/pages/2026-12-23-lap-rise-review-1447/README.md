# K-04's lap rise: two questions from the review (#1595, for #1447, 2026-12-23)

The review of #1595 found two points that need the owner's word before it merges. This page puts them to the owner:

1. **The words for runs of two stock bars or more.** The round added two forms: "To cut them as two bars" and "longer than two lapped stock bars". The owner had not seen them. The second is false on bundled bars, where the rise moves the staggered first bar. There, a run needs one more stock bar without getting any longer. The page shows today's words and the proposed ones, "cut from three stock bars instead of two", on three vector cases.
2. **A rise that cuts another run's whole stock bar shorter.** The example pile has two H25 runs that end at one lap. p-02's rise cuts p-04's whole 12,000 mm bar to 11,300 mm. p-04's own rise keeps both runs whole. The page draws the pile today and under each rise.

Each question has its options with the recommended one first.

- **Artifact:** https://claude.ai/artifact/676ND35oaUHFRSBYSoXp5F
- **Record:** #1447. The findings are the code-quality and requirements re-reviews on #1595.

## Where the numbers come from

Every number comes from RebarX's reference model, `tools/rebarx/pile_model.py`, at #1595's head, or is one of the inputs `build.py` gives it.

- **Question 1** runs the model's own vector cases `lap-rise-three-bars`, `lap-rise-two-to-three` and `lap-rise-bundle-stagger`. The words are K-04's, as `IssueWords` writes them at the head, ported in `k04_words`.
  - The proposed clause needs the stock bars each named run takes after the rise, which the model does not give yet.
  - `build.py` patches `lap_rise` in memory to add them. It stops if a line it patches is not in the model as read, and it never changes the model's file.
- **Question 2** runs `pile_1447` with three zones: 0 to 11,700 10 H25, to 21,200 20 H25, and to 30,000 20 H20. That is the requirements re-review's pile.
  - Each bar line is cut today and under each K-04 rise.
  - A run's whole stock bars are counted as that review counted them: a piece is whole when its cut length, rounded up to the step, is the stock length.

## Checks

- `build.py` stops if any number in the page's text did not come from the model or its inputs. Text inside `<cite>`, `<code>`, `<time>`, `<script>` and `<style>` is not checked, and neither are rule names such as K-04.
- It also stops if the model's results no longer match what the page says: today's clause true on the second case and false on the third, and p-02's rise alone cutting the other run's whole bar.
- On load, the page runs `overlap.js`, the mbi-ask skeleton's layout check. At 1,024 and 375 px wide it reported "layout: clean, nothing overlaps in 3 drawings".

Build it again from the worktree's root:

```
python -I docs/rebarx/pages/2026-12-23-lap-rise-review-1447/build.py . docs/rebarx/pages/2026-12-23-lap-rise-review-1447
```
