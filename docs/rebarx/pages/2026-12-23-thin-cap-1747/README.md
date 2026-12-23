# #1747: main bars that come out of the top of a thin cap

Case 14's cap is 600 mm thick, and its H25 bars project 1,000 mm (40Ø) above the cut-off. They stand 475 mm out of the cap's top,
and RebarX says nothing.

- **The artifact:** https://claude.ai/artifact/Uea1Sh8AYohdWiHbEhh8MZ
- **`index.html`** asks two questions:
  - the finding's level: **A (recommended)** a Warning, as P-05 is for a cage longer than its pile; B an Error, which leaves the
    main bars out of the BBS (958 kg of 2,808) and refuses sheet 2;
  - what it suggests: **C (recommended)** the most that fits, 19Ø, on the designer's word, or a thicker cap; D RebarX shortens the
    bars by itself; E as C, and a bent bar shape later.

## Settled by the codes: the limit

A bar ends below the cap's top by the cover. That is a ruling, not a question:

- ACI 318-19, 20.5.1.3.1 and its table: 50 mm for No. 19 bars and larger in concrete in contact with ground, 40 mm up to No. 16;
- SBC 304-CR-18, 20.6.1.3.1 and its table: the same, from Dia 18.

So the finding is raised when `projection × bar > thickness − embedment − cover`. Case 14: 600 − 75 − 50 = 475 mm. RebarX does not
know the cap's top steel, which can take more of it.

SBC 304-2024 was not checked: a search of its PDF found neither table.

## Why the finding cannot only say «shorten the bars»

The bars are there to be anchored. With 30 MPa concrete, 420 MPa steel and every factor 1.0, an H25 needs about 456 mm in
compression and 1,128 mm in tension (ACI 318-25 SI, 25.4.9.2 and 25.4.2.3). RebarX does not hold those strengths or know if a pile
is in tension.

## Rebuild

`main/` is an export of `edaece56`; `cases/14-thin-cap/` holds the case's workbook, from PR #1753.

```
python -P patch.py main        # option E's bent leg, by RXLEG
dotnet build main/docs/rebarx/cases/harness/Cases.csproj -p:REPO=<main> -o bin
bash render.sh
python -X utf8 -P measure.py   # model.json and crops/
python -X utf8 -P assemble.py  # build.py, from #1560's page builder and part1747.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

## The owner's answers: #1747 is settled

2026-12-23, word for word:

> «A تحذير» (#1747 -7984312744)

> «E والمثني بعدين» (#1747 -7984511163)

The finding is a Warning, and sheet 2 and the BBS still come out. It gives the most the bars can project, if the designer confirms
the anchorage, or a thicker cap. The recommendation for the second question was C, which is E without the bent bar.

- **The build's spec,** the finding only, is on #1747, comment -7984594053.
- **The bent bar** is #1764, for later.
- RebarX holds no cover for the cap. Settings' Cover and Bottom cover are the pile's own, so the finding uses the codes' values. A cap
  cover added later would win over them (the coordinator's ruling).
