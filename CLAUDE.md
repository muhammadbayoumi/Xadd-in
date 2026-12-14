# Xadd-in: rules every session follows

## Releasing is part of merging

The owner's rule, 2026-12-14, recorded on #358.

- **The session that merges a PR that changes a shipped path releases it, as part of that merge.** The
  shipped paths are `mbiXaddin/**` and the projects `mbiXaddin.csproj` references (today
  `platform/mbi.platform`, `modules/stationx/mbi.stationx.core`, `modules/stationx/mbi.stationx.ui`). Do
  not hand the release to another session, and do not open a separate release PR.
- **Take the version number only just before the merge:** after the merge gate is clean, from today's
  `main`, as the next number after its `<addinVersion>`. Never while the PR is open or in review. Two
  PRs then never hold the same number, and none waits for another's.
- **If `main` gained a release before you merge,** your number is taken. Merge `main` in, take the next
  number, and run the dry run again. Do not wait for the other session.
- **The steps, in order,** are in [docs/RELEASE-AUTOMATION.md](docs/RELEASE-AUTOMATION.md) §7, "Release
  at merge": bump, notes, dry run, the owner's 10-minute check, merge, tag, check the hub, then the
  after-merge steps on the main checkout and a line on #358.
- **A PR that changes no shipped path** takes no version and starts no release.
