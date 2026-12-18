# How RateX's tables build a rate analysis (2026-12-18)

Put to the owner on Xadd-in #679 after «اريد ARTIFACT يوضح كل جدول هيككون دوره اى فى تحليل السعر وايضا لو طلب المستخدم تحليل سعر لخرسانة او تحليل سعر لبند طرق».

- Live page: https://claude.ai/artifact/EKZAQRyeot37EYjJa8V6FE
- `build.py` holds the example rows and computes every figure with asserts; `template.html` is the page; `index.html` is the built page.
- Rebuild: `python -I -X utf8 build.py`.
- The prices and productivities are examples to show the computation, not market prices.

## Version 2 (2026-12-18)

After «اقترح اسماء للجدداول واخبرنى دور كل جدول وارسم لى FLOW CHART واعطننى عدة امثلة على WORKFLOW وتحليل عدة بننود سهل ومتوسط وصعب ومعقد»: proposed names and roles for the 14 new tables (and the later projects layer), a 12-step flowchart, six workflows, and five worked items: paint (easy), plastering (medium), asphalt wearing course and RC columns in two methods (hard), and a Riyadh slab with rebar imported from China (complex: three currencies, freight and customs only when the origin differs).

## Version 3 (2026-12-18)

After «صلح المشاكل وشوف هل يمكن نقلص قليلا عدد الجداول ام لا» and the quick-price question («لو فى معلومات مش متوفرة مثلا زى المشروع لازم فى طريق سريع لحساب السعر فى مصر او السعودية دون دخول عوامل المشروع الدقيقة او التعديلات فدى مرحلة متقدمة»):
- 14 tables instead of 19 (10 new, 4 existing), with `T_LOCATIONS` added; the merges and the rejected merges are on the page.
- The 15 fixes from the critique on #679, each placed in a table, a column or a rule.
- A quick price from the item and the country alone, every other factor from the country's defaults and listed; the project is the advanced stage.
- The five worked items in both modes, and two rate build-ups (a steel fixer's day, an owned paver's hour).
- Rounding policy: each line to 2 places, each markup amount to 2 places; the plastering rate moves from 125.57 to 125.58.

## Version 3.1 (2026-12-18): table names

The owner approved version 3 in principle («اوافق مبدائيا على الخطة ولكن اريد مراجعة اسماء الجداول هل هى معبرة و standard هل يوجد ref للاسماء هل نستخدم الاسماء جمع ام مفرد») and chose «Plural + 5 renames (Recommended)».
- The rule: `T_` prefix, full English words, the plural of what one row is, the content not the source, at most 31 characters.
- The renames: `T_CLASS_NODES` → `T_CLASSIFICATION_CODES`, `T_CLASS_LINKS` → `T_CLASSIFICATION_ASSIGNMENTS`, `T_LOGISTICS` → `T_LANDED_COST_CHARGES`, `T_ASSEMBLY_LINES` → `T_ASSEMBLY_COMPONENTS`, `T_PARAMS` → `T_PARAMETERS`.
- The later layers' names follow the same rule and are proposals until those layers are built.

## Step 1 (2026-12-18): the columns of the six quick-price tables

After «Start step 1»: the columns of `T_LOCATIONS`, `T_PARAMETERS`, `T_RESOURCES`, `T_RESOURCE_PRICES`, `T_ASSEMBLIES` and `T_ASSEMBLY_COMPONENTS` (type, required, allowed values, the table each refers to, and which ones only a later stage reads), with the five examples' rows as they will sit in the sheet.
- `build.py` holds the columns and the rows, and a small pricer that reads nothing else. Its asserts prove it gives every example's quick price line by line, reads exactly the tables each example's lines cite, and gives both rate build-ups.
- The page's example chips now take each variant's tables from the builder, not from a second list in the template.
- Refinements of version 3, for the owner's approval: the pack is on the price row as chosen on 2026-12-17, with `UNIT_CODE` as the unit inside the pack (no `PACK_SIZE_UNIT`), and the page no longer puts packs in `T_UNIT_CONVERSIONS`; `TRADE` moves from resources to assemblies; assemblies get `LOCATION_CODE`; `LAYER` is not written in a sheet, RateX fills it from the row's source; rounding uses each currency's decimals from `T_CURRENCIES` (fix 13); a defined formula language (`QTY`, `LINE`, parameter codes).
- Step 2 work listed on the page: the new tabs and their config rows, two new conversion rows, the `DAY` note, the `PRICE` role on the feed tables, and one place for a country's currency (`T_LOCATIONS`; `COUNTRY_CODE` leaves `T_CURRENCIES`, and `T_LOCATIONS` replaces the hidden country list).
- The question put with it: `T_COST_INDICES` in stage 1 (7 new tables; the asphalt and slab examples as shown) or stage 2 (6 tables; those two old prices stay as they are, so 39.23 and 843.13 SAR instead of 39.90 and 850.25).
- The owner's answers, 2026-12-18: «Approve (Recommended)» for the columns, and «Stage 1 (Recommended)» for the indices. `T_COST_INDICES` is the seventh stage-1 table on the page, with its own columns (`PERIOD` is the first day of the month). Totals: 92 columns, 158 rows.
