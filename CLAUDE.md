# Xadd-in: rules every session follows

@AGENTS.md

## Releases: only when the owner asks, only from the release session

The owner's decision, 2026-12-14, recorded on #358: «… خلى الاصدارات لجلسة منفصلة … بحيث نقدر نعمل اصدار
عندما انا اطلب وليس مع كل pr».

- **Merging a PR never releases it.** Do not bump the version, do not tag, and do not run `release.yml`
  as part of a merge. A PR takes no version number, and asks no session for a release turn.
- **A release is cut only when the owner asks for one,** by the release session, on its own branch
  `claude/release-<version>`. It carries whatever `main` holds at that moment. If the owner asks you for
  a release, follow [docs/RELEASE-AUTOMATION.md](docs/RELEASE-AUTOMATION.md) §7, "Cut a release".
- **What a PR still does:** an unfinished feature merges hidden (Developer-only or unwired). A PR that
  changes what users see adds its line, written for users, under `## Unreleased` at the top of
  `RELEASE_NOTES.md`, and adds that heading if it is missing.

## Separation: every product, every project

The owner's decision, 2026-12-25 and 26, on #1955: «طريقة البناء الموحدة برده لازم تبقى عامة على كل
المشاريع … علشان متتنسيش بالخطا». Before you add or move code, place it in one of these parts:

| Part | Holds | Never holds |
|---|---|---|
| **Core** | The project, its rules and calculations | A window, a host (Excel, CAD), a file or the network |
| **Project file** | Reading and saving the project; one file for each product and project | A second copy of the inputs, or a need for Excel to be running |
| **Host adapter** | What only Excel, AutoCAD or a browser can do | Rules or calculations |
| **Interface** | Pages described as data, and the view that draws them | Its own colours, buttons or behaviour: those come from Oxygen |

- Products never share code or a file with each other. What two of them need goes in the platform or in Oxygen.
- **A test holds it, not memory.** `tests/Modules.Tests/DependencyRuleTests.cs` lists what each assembly may
  reference, and each core has its `CoreRuleGuardTests`. A new assembly gets its row in the same PR. Loosening
  a row needs the owner's word.
- Code from before this rule moves when its own task comes (#1956), not as a side change in another PR.
