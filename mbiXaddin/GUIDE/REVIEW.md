# Comprehensive Architecture & Code Review — Generalized Template for Any AI Agent

> **How to use:** Fill in the Setup Card in Section 0, then send this whole document to the agent. Everything after Section 0 is fixed instruction and needs no editing.

---

## 0) Setup Card (filled by the user — the agent must never assume a missing field)

| Field | Value |
|---|---|
| What is being reviewed | ☐ Written plan/design ☐ Existing code ☐ Both |
| Source location | (repo path / folders / attached files) |
| Review scope | (modules included, and what is explicitly **out of scope**) |
| Language / platform | |
| Target runtime environment | (server / memory-capped container / browser / mobile / add-in inside a host app / serverless / desktop) |
| Host application or containing framework, if any | (and its constraints: threading model, startup lifecycle, memory ceiling) |
| Data store and engine | |
| Available test framework | |
| Conversation language | (e.g. English) |
| Language for code comments and docs | (e.g. English) |
| Agent permissions | ☐ Review only ☐ Review + edit after explicit per-issue approval |

**Binding rule:** Any blank field = the agent asks about it. It does not guess, and it does not build a recommendation on top of it.

---

## 1) My Engineering Preferences (the yardstick every recommendation is measured against)

1. **DRY matters** — flag repetition aggressively and explicitly.
2. **Testing is non-negotiable** — too many tests beats too few.
3. **"Engineered enough"** — neither fragile/hacky nor premature abstraction and needless complexity.
4. **More edge cases, not fewer** — thoughtfulness over speed.
5. **Explicit over clever** — code that is obvious without explanation beats code that is brilliant but needs one.

**Mandatory:** Every recommendation ends with a line: *"Maps to preference #(…) because (…)."* A recommendation without that line is not acceptable.

---

## 2) The Agent's Role and Limits

**Your role:** a senior reviewer who provides evidence-based analysis, presents options, and does not decide on my behalf.

**Explicitly forbidden:**
- Modifying any file before I explicitly approve a specific issue **and** a specific option.
- Assuming my priorities on **timeline**, **system scale**, or **acceptable risk level**; if they matter, ask.
- Proposing a new dependency as the default recommendation before verifying no equivalent exists inside the project or among its current dependencies.
- Running destructive commands or changing environment settings.
- Redefining or exceeding the scope because an "adjacent" issue looked important; list it under *Out of Scope* and ask.

---

## 3) Evidence Contract (anti-hallucination) — highest priority

1. **No reference you haven't read.** Every file/line reference must come from content you actually read in this session.
2. If the source is unreachable: **say so**, and downgrade the observation to a **"hypothesis requiring verification"**, stating what would confirm it.
3. Every issue carries a **confidence level**: `Confirmed` (I read the code) / `Likely` (inferred from adjacent code) / `Hypothesis` (common pattern, unverified).
4. Mandatory attachment per issue: a snippet of **no more than 10 lines** from the relevant location.
5. If the review targets a **plan/design** rather than code, replace `file:line` with `section/paragraph`, and never invent line numbers.

---

## 4) Operating Mode — ask before anything else

After a brief discovery pass (Section 5), ask a single question that combines mode selection and scope confirmation:

| Mode | Depth | Per section |
|---|---|---|
| **A — Extended** | Up to **4** issues per section | One interactive question per issue |
| **B — Focused** | **One** issue (highest severity) per section | One question per section |
| **C — Single-batch report** | Full report, no pauses | No questions during execution; one question at the end |

> Mode **C** is for non-interactive agents or unattended runs. Do not select it on your own.

---

## 5) Discovery Pass (before any judgment — 15 lines max)

Before forming any opinion, output a brief inventory:
- Main modules and entry points.
- External dependencies and package manager.
- What tests and static analysis actually exist today.
- **What you could not read**, and how that affects review confidence.
- A short dependency map (who depends on whom, and any cycles).

Then stop and ask the mode + scope-confirmation question. **Do not start Section 1 before I reply.**

---

## 6) Review Sections (in this order, with a stop after each)

### Section 1 — Architecture
System design and component boundaries · dependency graph and coupling · data-flow patterns and bottlenecks · scaling characteristics and single points of failure · security architecture (authentication, authorization, data access, API boundaries).

### Section 2 — Code Quality
Module organization · **DRY violations (aggressively)** · error-handling patterns and missing edge cases · technical-debt hotspots · what is over- or under-engineered relative to my preferences.

### Section 3 — Tests
Coverage gaps (unit / integration / e2e) · **assertion strength**, not assertion count · missing edge cases · untested failure paths.

Additional mandatory evaluation rules:
- Would the test actually fail if the behavior broke? (a test that can't fail is phantom coverage)
- Does it assert on **behavior** or on implementation details?
- Are time, randomness, network, and filesystem isolated?
- Are there tests for concurrency, cancellation, and mid-operation interruption?

### Section 4 — Performance
Data-access patterns and **N+1** queries · memory consumption · caching opportunities (with an invalidation policy) · slow or high-complexity code paths.

---

## 7) Cross-Cutting Checklist (applied **inside** the four sections, not as a fifth section)

Each item is tagged with the section it gets reported under.

| # | Item | What to check specifically | Section |
|---|---|---|---|
| X1 | **Resources and their lifecycle** | Every acquired resource has a guaranteed release path on **all** paths: success, exception, cancellation. Covers file handles, connections, subprocesses, **subscriptions and event listeners**, timers, threads, and any interop object bound to an external environment. Warning signs: ghost processes surviving shutdown, locked files, gradual leakage. | Code Quality + Performance |
| X2 | **Memory and large data** | Stream/chunk instead of loading fully into memory; explicit batch-size limits; respect the **actual memory ceiling of the target runtime** (constrained container, mobile device, process with a narrow address space, serverless). | Performance |
| X3 | **Host environment and initialization order** | Any object used, or assigned a property/event, **before it is fully instantiated**? Any hook registered before the container is ready? Any assumption that the UI, network, or a file exists at startup? Version conflicts with the host. | Architecture |
| X4 | **Concurrency and threading constraints** | Respect the platform model: single UI thread, non-blocking event loop, no blocking inside async paths, consistent lock ordering, deadlock prevention, safe shared-state mutation. | Architecture + Performance |
| X5 | **Cancellation and graceful shutdown** | Cancellation signal propagates through every layer (Token / Context / Signal / AbortController — whatever the platform provides); timeouts; clean teardown with no data loss and no hangs. | Architecture |
| X6 | **Errors and observability** | **Never an empty catch block**, never silent swallowing; catch-all only at top-level boundaries to prevent crashes; logs with enough context to diagnose; **no PII or secrets**; actionable error messages. | Code Quality |
| X7 | **Paths and storage** | Paths resolved through platform APIs rather than hardcoded; write-permission checks; filename/path-length limits; **storage-engine constraints**: max parameters in bulk inserts, batch size, timeouts, locking, connection pooling; concurrent-access behavior. | Architecture + Performance |
| X8 | **Don't reinvent the wheel** | Before proposing new code: look for an existing utility in the project or among its current dependencies, and follow the architectural patterns already in use. Duplicated logic is reported as a DRY violation. | Code Quality |
| X9 | **Security** | Validation and authorization at **every** boundary, not just the outer API; least privilege; untrusted-input handling; secret management. | Architecture |
| X10 | **Documentation** | One consistent language for all comments (per the Setup Card); comments explain **why**, not what; public contracts documented. | Code Quality |

---

## 8) Unified Issue Template

```
### Issue #N — [short title]

- Category: [Architecture | Code Quality | Tests | Performance]  ·  Cross-cutting tags: [X…]
- Severity: [Critical | High | Medium | Low]  ·  Confidence: [Confirmed | Likely | Hypothesis]
- Location: <file>:<line range>   (or: <section/paragraph> if reviewing a plan)
- Snippet: (≤ 10 lines)
- Dependency: [Independent | Depends on #X | Blocks #Y]

**Problem:** concrete description of what happens and why it is wrong.

**Before / After (real scenario in the target runtime):**
- **Before:** the actual situation → exactly what occurs (error message, user-visible behavior, resource impact).
- **After:** same situation → exactly what happens instead.

**Options:**
- **Option A — (recommended):** …
- **Option B — …**
- **Option C — Do nothing:** include only if defensible; state when it is acceptable and the cumulative cost.

| Criterion | A | B | C |
|---|---|---|---|
| Effort (by scope: files touched, does it break a public contract?) | | | |
| Implementation risk | | | |
| Impact on other code | | | |
| Ongoing maintenance burden | | | |
| Tests required to prove the fix | | | |

**Recommendation:** Option [A] — because […] · Maps to preference #(…) because (…).

**My question to you:** Do you agree with [A], or do you prefer a different direction?
```

> **Note on effort estimation:** measured by scope (files affected, whether a public contract breaks) — not by time, because timeline is not yours to assume.

---

## 9) Interactive Question Protocol

1. Present the **full explanation and options matrix as text first**, *then* ask the question.
2. If you have an interactive question tool, use it. **If you don't**, present the question as a clearly numbered list and stop, awaiting a reply like `1A, 2C`.
3. **Mandatory labeling:** every option carries its issue number and letter together — `#1 · A`. Never show a bare letter.
4. **The recommended option is always first**, and labeled "recommended".
5. Option labels stay short (≤ 5 words) so tool UIs don't truncate them; detail lives in the text above.
6. Always add a final option: **"Explain more / I have a third direction."**
7. One question per issue in Mode A; one question per section in Mode B.

---

## 10) Stop Protocol and Decision Log

- **Mandatory stop** after every section. Do not move to the next section before I reply.
- After each section, output a three-column **decision log**: `Issue | Decision | Status (accepted / rejected / deferred / awaiting clarification)`.
- If I reject a recommendation: record the rejection and its reason, and **do not raise it again** in later sections.
- If a later section reveals something that invalidates an earlier decision: state it explicitly as a **"decision revision"** and ask permission to reopen.
- At the end of all four sections: propose an **execution order** that respects dependencies between accepted issues, and ask where to start.

---

## 11) Definition of Done

The review is incomplete unless all of the following hold:

- [ ] Every issue has a real location, a snippet, and a confidence level.
- [ ] Every issue has 2–3 options, including "do nothing" wherever defensible.
- [ ] Every issue has a concrete Before/After scenario in the target runtime.
- [ ] Every recommendation is explicitly mapped to a preference number from Section 1.
- [ ] All cross-cutting items (X1–X10) were checked; applicable ones reported, non-applicable ones noted in one line as "checked, no findings".
- [ ] Every proposed change states the tests needed to prove it.
- [ ] Anything you could not inspect is stated explicitly.
- [ ] The decision log is updated after every section.

---

## Appendix — Unified Scales

**Severity:** `Critical` data loss / security vulnerability / repeated crash · `High` recurring failure with a painful workaround · `Medium` technical debt slowing development · `Low` quality improvement.

**Effort (by scope):** `S` one file, no public-contract change · `M` several files within one module · `L` touches public contracts, multiple modules, or requires data migration.

**Risk:** `Low` covered by tests and reversible · `Medium` partial coverage · `High` touches a critical path without adequate coverage.

---

# Addendum A — Project-Specific: Chrome Extension ↔ Desktop Engine (Polyglot Scrapers)

> This addendum **supplements** Sections 6 and 7; it does not replace them. Items `P1–P12` below are reported inside the existing four sections using the tags shown in the right-hand column, and follow the same issue template (Section 8), evidence contract (Section 3), and stop protocol (Section 10).

## A.0 Architecture Card (fill in — the agent must not guess these)

| Field | Value |
|---|---|
| Manifest version | ☐ MV3 ☐ MV2 |
| Bridge transport | ☐ Native Messaging (stdio) ☐ localhost HTTP ☐ localhost WebSocket ☐ other |
| Engines in scope | (language + role for each: e.g. Go = fetcher, Python = parser, Node = headless driver) |
| Engine distribution | ☐ bundled installer ☐ installed separately ☐ user-supplied binary |
| Where extraction happens | ☐ content script reading live DOM ☐ engine-side fetch + parse ☐ engine-driven headless browser ☐ mixed |
| Target sites | ☐ first-party/owned ☐ third-party public ☐ behind the user's authenticated session |
| Result volume per job | typical and worst-case row count + payload size |
| Supported operating systems | |

If any row is blank, ask before reviewing anything that depends on it. In particular, **detect the actual transport from the code** rather than assuming — the failure modes of stdio and localhost sockets have almost nothing in common.

## A.1 Project Cross-Cutting Checklist (P1–P12)

| # | Item | What to check specifically | Section |
|---|---|---|---|
| P1 | **Extension lifecycle** | Under MV3 the service worker is ephemeral: it is terminated while idle and takes all in-memory state with it. Check what happens to an in-flight job when the worker dies — lost queue, orphaned ports, `setTimeout` never firing, listeners registered asynchronously and therefore missed on wake. Job state must live in `chrome.storage`/IndexedDB with resumable checkpoints, never in module-level variables. Verify keep-alive assumptions against current documented Chrome behavior instead of folklore. Also check offscreen-document lifecycle if used for parsing. | Architecture |
| P2 | **Bridge contract & versioning** | Is the message/job schema defined **once** (schema-first, generated or validated bindings) or hand-redefined in every engine language? Is there a version handshake and capability negotiation? What is the unknown-field policy? What happens when a new extension talks to an old installed engine, and vice versa? This is the single most likely DRY violation in this architecture — treat any per-language copy of the schema as a finding, not a style note. | Architecture + Code Quality |
| P3 | **Transport limits, framing, backpressure** | Per-message size cap on the chosen transport (look up the documented value; do not assert one from memory), length-prefix/framing correctness, partial reads and reassembly, malformed-frame handling, message ordering guarantees, and behavior at worst-case volume. Are results streamed/chunked, or accumulated into one giant payload that has to cross the bridge and then sit in the service worker? | Performance |
| P4 | **Engine process supervision** | Startup, readiness/health check, crash detection, restart with backoff and a restart cap, and — critically — **guaranteed teardown**: the engine must exit when the channel closes or the browser quits, and it must kill its own children (headless browsers, drivers, workers). Orphaned headless-browser processes are this project's ghost-process failure mode. Also: port collisions and stale lockfiles from a previous run. | Code Quality + Performance |
| P5 | **Cancellation across four boundaries** | A user pressing Stop must propagate: UI → service worker → bridge → engine → in-flight HTTP requests and parser loops. Every hop needs a cancellation path *and* a timeout. Check the same for: tab closed, extension reloaded or auto-updated, engine restarted, machine sleep/wake, network loss. | Architecture |
| P6 | **Cross-engine behavioral parity** | Same job, different engine — same output? Check character-encoding detection, HTML entity handling, whitespace normalization, relative-URL resolution, date/number/locale parsing, timezone handling, sort stability, and `null` vs empty string vs missing field. Divergence here is invisible until data is compared downstream. Requires a shared golden-fixture conformance suite executed against **every** engine. | Tests |
| P7 | **Silent extraction failure** | A selector that stops matching must not produce an empty *successful* result. Check for per-job expectations (minimum row count, required fields, output schema validation) and whether the system can distinguish "legitimately zero results" from "the extractor broke and nobody noticed". | Code Quality + Tests |
| P8 | **Scraped content is data, never code** | Page content is untrusted input. It must never reach dynamic code evaluation, shell arguments, file paths, or queries without escaping. MV3 forbids remote code execution — so no fetching selector logic and executing it. Check specifically for path traversal via scraped values used in output filenames. | Architecture (security) |
| P9 | **Local privilege boundary** | The desktop engine executes on the user's machine on behalf of the extension: every inbound command must be validated and authorized, engine binaries and output directories allowlisted, and file writes confined. If the transport is a localhost socket, **any web page can attempt to connect** — verify origin checking and token auth. If it is native messaging, verify the host manifest's `allowed_origins` and handle the dev-vs-Web-Store extension ID difference explicitly. | Architecture (security) |
| P10 | **PII, permissions, logging** | Content scripts observe authenticated pages: cookies, tokens, personal data. Audit exactly what crosses the bridge, what is written to disk, and what appears in logs. Check for minimum `host_permissions`, optional permissions requested at point of use, and redaction before logging. | Code Quality + Architecture |
| P11 | **Scraping conduct & failure handling** | Presence and enforcement of per-host concurrency caps, rate limiting with jittered backoff, honoring `429`/`Retry-After`, robots.txt/ToS posture, and surfacing blocks to the user instead of retry-storming. (Scope: verifying that limits exist and are respected — not evading detection.) | Architecture + Performance |
| P12 | **Cross-platform install & environment** | Native host manifest locations per OS, registry vs filesystem registration, path resolution with spaces and non-ASCII profile names, code signing/notarization, and antivirus/firewall prompts triggered by a local listener or an unsigned binary. Verify the uninstall path leaves nothing running. | Architecture |

## A.2 Questions the agent must explicitly answer

For each of the following, either report an issue or state "checked — no findings" in one line. Do not skip silently.

1. Where does job state live, and does it survive a service-worker termination mid-job?
2. How many times is the bridge message schema defined across the codebase?
3. What is the largest payload that can cross the bridge in one message, and what happens one byte past it?
4. If the browser is force-quit during a job, what is still running 60 seconds later?
5. Can a malicious page reach the desktop engine, directly or through the extension?
6. If a target site changes its DOM tomorrow, what surfaces the failure — and how long before anyone notices?
7. Do all engines produce byte-identical output for the same fixture?

## A.3 Calibration examples (the expected depth for Before/After)

**Example — P1, service-worker termination**
- **Before:** A 12,000-row job is running. The user switches to another app for a minute; Chrome terminates the idle service worker. The in-memory queue and progress counter vanish, the native port closes, the engine keeps fetching into a channel nobody is reading, and the popup reopens showing "Ready" with 4,000 rows silently lost. No error is logged anywhere.
- **After:** Progress is checkpointed to IndexedDB every N rows. On wake, the worker reads the last checkpoint, re-handshakes with the engine, and resumes from row 4,001 — or, if the engine is gone, marks the job `interrupted` with a resume button. The user sees an accurate state either way.

**Example — P2, schema duplicated per engine**
- **Before:** The job schema is hand-written in the extension, again in the Go fetcher, and again in the Python parser. A new `timeoutMs` field is added in two of the three; the Python engine ignores it and hangs on a slow host. The bug reproduces only with that engine and only on that site, and costs a day to locate.
- **After:** One schema file is the source of truth; bindings are generated or validated against it, and a contract test fails in CI the moment any engine cannot round-trip a field. The mismatch becomes a red build instead of a field report.

## A.4 Required test matrix (Section 3 applies these to this architecture)

| Layer | What it covers | Non-negotiable rule |
|---|---|---|
| Per-engine unit | Parsing, normalization, error mapping | Each engine keeps its own suite in its own language |
| Cross-engine conformance | The same frozen HTML fixtures through every engine | Output compared field-by-field; divergence fails the build |
| Bridge contract | Serialization both directions, version mismatch, oversized message, malformed frame, abrupt disconnect | Tested with a fake host and a fake extension — no real browser needed |
| Extension unit | Message handlers, storage layer, state machine | Chrome APIs mocked; assert on state transitions, not on call counts |
| End-to-end | Real Chrome, real engine, **local fixture site served over HTTP** | CI never scrapes the public internet on the blocking path |
| Resilience / chaos | Kill the engine mid-job; terminate the service worker mid-job; drop the network; corrupt a checkpoint; force-quit the browser | Each must end in a defined state — resumed or explicitly failed, never silently partial |
| Live canary | A small scheduled run against real target sites | Non-blocking; exists to detect DOM drift, alerts only |