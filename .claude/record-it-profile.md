# Record profile — mbiXaddin

The project's half of the `record-it` skill. The skill is the same file in every project
and carries the commands for each kind of record and question. This file carries what the
skill cannot know, and nothing else.

## 1. Where the record lives

The record is this repository's issues and pull requests, `muhammadbayoumi/Xadd-in`. That
is the skill's default, and there is no other tracker. The repository is private: the owner
and the sessions working for the owner read it. Even so, no token, licence key, signing
secret or customer data goes into it.

## 2. How this project records

- **A plan that spans several pieces of work is a milestone.** The first milestone is
  "StationX phase 1". R-0 of the StationX design opens it, so before R-0 there is no
  milestone at all. A plan that is a single piece of work stays one issue titled `Plan: …`
  (#54). A map of work to come can also be one issue (#45, the review roadmap).
- **Titles carry a prefix that says what kind of record the issue is:**
  - `Study: …`: an open problem that needs investigating. A surface's design study is one
    too, titled as section 6 of `.claude/design-the-experience-profile.md` says.
  - `Backlog: …`: accepted limitations.
  - `Verify …`: a check the owner owes in real Excel. Nothing in this repository can
    click a ribbon button.
  - `Plan: …`
  - `Policy: …`: a rule only the owner can set.
  - `Sweep: …`: a hunt for more of a defect shape already found once.
  - `Standing control: …`: a rule held on every change.
  - `Optionals from the merge gate on #<PR>`: what a review left optional.
  - `Tracking: …` (#22) and `Code-review backlog: …` (#17–#21): legacy forms from the
    review of 2026-08-08.
  - No prefix: a defect, or a list, a question or a roadmap. The body says which, so never
    count defects by title.
- **Labels are only GitHub's defaults** (`bug`, `documentation`, `enhancement`,
  `question`, …), and they are applied loosely. Never count or filter work by label.
- **Findings from one pass may share an issue.** A review pass that finds several defects
  in one area can file them as one issue listing them (#38, #55). A long-lived tracker
  carries numbered items, with a re-audit comment for each pass (#22 for #17–#21,
  consolidated in #23). A finding that needs its own fix and its own PR gets its own issue.
- **A filed claim that turns out wrong is retracted in a visible comment**, never by
  editing the body silently. Where the whole issue was wrong, the comment is headed
  `WITHDRAWN` and the issue is closed (#51).
- **Every artifact page is kept in this repository as well.** The owner's rule of 2026-12-09:
  «اى artifact لازم يتحفظ على gitthub ربما احتاج العودة له فى المستقبل اقصد لا يبقى هنا فقط على الجهاز».
  A page published as a claude.ai artifact is committed under `docs/<area>/pages/<date>-<name>/`, with
  whatever builds it, and the record comment that cites the artifact links the committed file too. Before
  the commit, the page is checked for what section 1 keeps out of this repository and for copyrighted
  material.

## 3. Legacy records

Before the tracker held the work, it was kept in the markdown files below. On 2026-12-03,
everything still open in them was carried into the tracker: into a new issue, into an
existing issue that already covered it, or as a comment on one. Nothing new is added to
these files. A finding about them, or about what they describe, is an issue.

**How to find where a legacy item went:**
- A new issue that carries a legacy item ends its title with the record's tag in
  parentheses, plus the item's old number where it had one. To find every issue a record
  left, search for its tag: `gh issue list --state all --search 'in:title "BACKLOG.md"'`.
  For a single numbered item, add the number:
  `gh issue list --state all --search 'in:title "icon review defect 6"'`.
- Inside a list issue, each item keeps its old number or label.
- An item that went into an existing issue is named below.

**The records:**
- **`BACKLOG.md`**, tag `BACKLOG.md`. The *Done* table's rows are numbered 1–25, and
  letters A–F are rows 12–17: `git grep -n -E '^\| 12 \|' -- BACKLOG.md`. The open items
  had no numbers. They went to #92 (the region cluster) and #93 (the lower-value list).
  Before this, #13, #23 and #25 had already taken the rest.
- **`docs/ICON_PIPELINE_ADVERSARIAL_REVIEW.md`**, tag `icon review`. It numbers three
  kinds of entry:
  - `F1`–`F28` are unverified leads, each a heading `### F<n> —`.
  - `V1`–`V10` are verdicts, each a heading `### V<n> —`.
  - "defect N" is item N of the numbered list under *Confirmed defects*, at the end.

  To reach one: `git grep -n -E '^### F17 ' -- docs/ICON_PIPELINE_ADVERSARIAL_REVIEW.md`.
  Defects 1–4 are fixed (`4ba42b5`, `9dc9e23`), and defect 6 is #91. A comment of
  2026-12-03 on #24 carries what remains of defect 5, the leads still standing, and the
  checks that would settle the original incident. Elsewhere: F11 and F17 are #72, F21 is
  #19, and V7 is #16.
- **`docs/SYNC_VERSION_CHANGE_ARCHITECTURE_REVIEW_AR.md`**, in Arabic, tag
  `sync review A.<n>`, where A is its appendix أ. That appendix is the source of truth over
  the body. Its numbered entries:
  - `D1`–`D8` are headings `### D<n> —`: `git grep -n -E '^### D7 ' -- <the file>`.
  - The four issues are headings `## القضية <n>`.
  - The defect numbers `#1`–`#13` and `#9-full` are rows of the table in أ.1.

  A.5 is #87. A.4's decomposition and NDepend re-run are #94. A.4's live ETL audit is a
  comment on #54.
- **`docs/design-system/MBIXADDIN_UI_AUDIT.md`**, tag `UI audit`. Its gaps and risks are
  rows `| <n> |` of the tables under §16.1 and §23, and all of them are in #88.
  `MBIXADDIN_GLOBAL_MAPPING.md`, beside it, is a reference. Its §17 lists design-system
  work for other products, which is not carried here.
- **`mbiXaddin/GUIDE/Bugs.md`**, in Arabic, tag `Bugs.md`. It holds four documents, each a
  `#` heading, with no numbers. What remains is #90.
- **`mbiXaddin/GUIDE/vivid-weaving-fairy.md`**, a plan, tag `vivid-weaving-fairy`. Its
  phases are headings `## PHASE <n>`. PHASE 3 is #94, PHASE 2's catch sweep is #95, and the
  rest is #96.
- **Two progress tables inside reference files.** The *Review Status* table in
  `mbiXaddin/Project_Map.md` is #89, which asks the owner whether to finish the map or
  retire it. The *State* table in `tools/study/README.md` is a comment on #24, and since
  2026-12-03 #24 holds the study's progress.

Every other markdown file is a reference, not a record: a guide, runbook, prompt or set of
release notes. Where one contradicts the code, that is an issue (#20, #53, #74).

**Numbers cited in code that no file defines.** These come from interactive review
sessions, and are kept nowhere but the comment beside the code and, sometimes, a commit.
The list gives examples, not a full catalogue: `T2`–`T4`, `Q4`, `P0.3` and `P1.3` are in
the code too.

- "Decision N-A", for example "Decision 2-A" (also in `docs/RibbonButtonStates.md`).
- "Issue N", for example `ExportEngine`'s "Issue 15".
- `P1.1` and `P1.1b`: the pipeline-observability roadmap, which numbers its items with
  dots.
- `P2-A` and `P4-A`: the performance pass of 2026-06-16 (`e8ac677`).
- `A1`, `A2` and `T1`.
- `D1`–`D6` in the licence and sync code: the Signed Entitlement Kernel (`ee35ee3`). Its
  commit message names none of them, so the comment is all that remains.
- "finding #N" and `Q1`–`Q3`.

To trace one, start from the comment, then run the skill's bounded `git log -E --grep`. The
same short number was reused by different reviews, so the grep can return another review's
commits:

- `A1` names both the export refactor (`a482b2a`, 2026-06-29) and the security state owner
  (`b0c4d5e`, 2026-07-15).
- `T1` comes from more than one review (`b239868`, and `T1a` in `ea3899e`).
- `D1`, `D2` and `D4` also name other reviews' commits, among them a review of 2026-07-02
  (`c191e7d`, `45884e7`, `3b292f8`, `e817430`). Because the Kernel's commit names no
  D-number, those other commits are all the grep finds. For example, the Kernel's `D4`,
  the anti-rollback watermark in `LicenseService.cs`, is not among them.
- `P0.1` names two commits (`2192dba`, `1b9533e`) and appears in no code.

So match a hit to the comment by its file and date, never by the number alone. Most
"Decision N-A" numbers and "Issue 7" are in no commit; for those, the comment is all that
remains.

Two of these are not legacy numbers at all:

- "Conventions Rule N" is rule N of `mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding
  Rules.md`.
- `L1`–`L4` are `ConfigValidator`'s own levels, set out in its header.

**`#N` is not always a GitHub number.** In these files and in commit subjects, `#N` is
often a review's own number, and GitHub links it to an unrelated issue. Examples are the
sync review's defects `#1`–`#13` and `#9-full`, the ETL guide's `#4` and `#5`, and
"finding #8". Read it against the document or commit it came from.
