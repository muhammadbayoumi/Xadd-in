# The Fuel button's three shapes (2027-01-02)

Put to the owner for Xadd-in #973, after their words of 2 January 2027: Fuel works like Diesel, for every petrol grade and diesel.

- Live page: https://claude.ai/artifact/T7aWDLYpxkRnLCLBa2tAoj (private to the owner)
- `build.py` reads the three published fuel tables the add-in reads, as they stood on 2 January 2027, checks the two Saudi diesel prices, and writes `index.html` from `template.html`.
- Rebuild: `python -I -X utf8 build.py <folder>`, with `SRC_Diesel.tsv`, `mbiLab_GPP_ENERGY.tsv` and `mbiLab_SA_Aramco.tsv` in the folder. The tables are not kept here.
