# Xadd-in: rules every session follows

## Releasing is part of merging

The owner's rule, 2026-12-14, recorded on #358.

- **The session that merges a PR that changes a shipped path releases it, as part of that merge.** The
  shipped paths are `mbiXaddin/**` and the projects `mbiXaddin.csproj` references (today
  `platform/mbi.platform`, `modules/stationx/mbi.stationx.core`, `modules/stationx/mbi.stationx.ui`). Do
  not hand the release to another session, and do not open a separate release PR.
- **One release at a time, by turn** (owner, 2026-12-14: «إصدار واحد بالدور (مُوصى به)»). When the
  merge gate is clean, with CI green on a head that holds today's `main`, ask the coordinator session
  ("Coordinator: final say across all sessions") for the release turn by SendMessage. The coordinator
  gives turns in the order PRs became ready. Take no version before your turn.
- **On your turn,** post `<version> started` on #358, and take the version number then: from today's
  `main`, as the next number after its `<addinVersion>`. Never while the PR is open or in review. When
  the release is out, post `<version> is out` on #358 and tell the coordinator, so the next turn starts.
- **If `main` still gained a release before you merge** (one run from the other machine), your number is
  taken. Merge `main` in, take the next number, and run the dry run again.
- **The steps, in order,** are in [docs/RELEASE-AUTOMATION.md](docs/RELEASE-AUTOMATION.md) §7, "Release
  at merge": bump, notes, dry run, the owner's 10-minute check, merge, tag, check the hub, then the
  after-merge steps on the main checkout and a line on #358.
- **A PR that changes no shipped path** takes no turn, takes no version and starts no release.
