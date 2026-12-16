# P-07: what «levels differ within a type» compares (2026-12-16)

This is the owner's page for #592: https://claude.ai/artifact/6zGe4VyCLKBARtrDv7MvuB (slug `307cb9de-4f83-43be-944a-36d4d2297c66`,
version `1797420527-b92b`). It is built from `tools/rebarx/pile_model.py`.

It draws one type, P2, with a 12000 mm cage and three piles, and compares three readings: each pile's length, the toe
alone, and either level.

The owner's answer, recorded on #592 (issuecomment-7769602871): «طول الخازوق (مُوصى به)».

## Rebuild

    python -I docs/rebarx/pages/2026-12-16-p07-levels-drawn/build.py

The builder checks every number it writes: 66 numbers against 43 values. `mbi_ask_builder.py` and `overlap.js` are
mbi-ask's skeleton, copied here.
