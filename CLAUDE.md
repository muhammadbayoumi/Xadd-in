# Xadd-in: rules every session follows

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
