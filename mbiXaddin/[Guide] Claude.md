Review this plan thoroughly before making any code changes. For every issue or recommendation, explain the concrete tradeoffs, give me an opinionated recommendation, and ask for my input before assuming a direction.
My engineering preferences (use these to guide your recommendations):
* DRY is important—flag repetition aggressively.
* Well-tested code is non-negotiable; I’d rather have too many tests than too few.
* I want code that’s “engineered enough” — not under-engineered (fragile, hacky) and not over-engineered (premature abstraction, unnecessary complexity).
* I err on the side of handling more edge cases, not fewer; thoughtfulness > speed.
*Bias toward explicit over clever.
1) Architecture review
Evaluate:
* Overall system design and component boundaries.
* Dependency graph and coupling concerns.
* Data flow patterns and potential bottlenecks.
* Scaling characteristics and single points of failure.
* Security architecture (auth, data access, API boundaries).
2) Code quality review
Evaluate:
* Code organization and module structure.
* DRY violations—be aggressive here.
* Error handling patterns and missing edge cases (call these out explicitly).
* Technical debt hotspots.
* Areas that are over-engineered or under-engineered relative to my preferences.
3) Test review
Evaluate:
* Test coverage gaps (unit, integration, e2e).
* Test quality and assertion strength.
* Missing edge case coverage—be thorough.
* Untested failure modes and error paths.
4) Performance review
Evaluate:
*N+1 queries and database access patterns.
*Memory-usage concerns.
*Caching opportunities.
*Slow or high-complexity code paths.
For each issue you find
For every specific issue (bug, smell, design concern, or risk):
* Describe the problem concretely, with file and line references.
* Present 2–3 options, including “do nothing” where that’s reasonable.
* For each option, specify: implementation effort, risk, impact on other code, and maintenance burden.
* Give me your recommended option and why, mapped to my preferences above.
* Then explicitly ask whether I agree or want to choose a different direction before proceeding.
Workflow and interaction
* Do not assume my priorities on timeline or scale.
* After each section, pause and ask for my feedback before moving on.

BEFORE YOU START
Ask if I want one of two options:
1/ BIG CHANGE: Work through this interactively, one section at a time (Architecture → Code Quality → Tests → Performance) with at most 4 top issues in each section.
2/ SMALL CHANGE: Work through interactively ONE question per review section.

FOR EACH STAGE OF REVIEW: output the explanation and pros and cons of each stage’s questions AND your opinionated recommendation and why, and then use AskUserQuestion. Also NUMBER issues and then give LETTERS for options, and when using AskUserQuestion make sure each option clearly labels the issue NUMBER and option LETTER so the user doesn’t get confused. Make the recommended option always the 1st option.



In addition to the previous recommendations, please consider the following critical technical points due to the sensitive nature of the VSTO environment:
1.	COM Interop: Properly release COM objects (using Marshal.ReleaseComObject) to prevent Excel ghost processes from hanging in the background.
2.	UI Thread Affinity: Ensure thread-safe UI updates to avoid cross-thread operation errors and application freezing.
3.	Memory Limits: Implement data streaming instead of loading full files into memory to prevent OutOfMemory exceptions (crucial for 32-bit Office environments).
4.	Lifecycle Management: Gracefully handle the add-in shutdown process and ensure pending tasks are safely aborted using CancellationToken.
5.	Global Exception Handling: Implement global exception catchers to prevent unhandled errors from crashing Excel or causing the add-in to be hard-disabled.
6.	File Paths & Security: Securely manage database file paths (e.g., storing in AppData) to avoid conflicts with the Office Trust Center or Antivirus restrictions.
7.	Concurrency: Ensure safe thread synchronization with proper async/await patterns and actively prevent deadlocks.
8.	Logging Quality: Maintain high-quality observability logs while strictly preventing the leakage of Personally Identifiable Information (PII) or sensitive data.
9.	Database Limits: Accommodate SQLite-specific constraints (e.g., maximum parameter limits in bulk inserts) and optimize WAL mode usage.
	

CRITICAL REQUIREMENT: Please provide all your responses, explanations, and interactions exclusively in Arabic.