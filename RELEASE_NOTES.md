# Release notes

The release workflow reads the **topmost `##` section** of this file and copies it, verbatim, into the
`notes` field of `version.json`. That text is shown to end users in the update prompt — so write it for
them, not for developers. No commit hashes, no file paths, no internal names.

Keep the newest release at the top. If the top section is empty, the workflow keeps whatever notes were
previously published rather than shipping a blank prompt.

---

## 1.0.1.71

• Test release — verifying the automated update pipeline on an already-installed machine.
• No functional changes from 1.0.1.70.

## 1.0.1.70

• Fixed data sources whose header row sits below a title block — the affected table was importing zero rows.
• A sync that imports no valid rows is now reported as a failure instead of success.
• Clearer message when a data source or the licence server returns a web page instead of data.
