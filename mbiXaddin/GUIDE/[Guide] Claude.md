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

Describe the problem concretely, with file and line references.

Illustrate the practical impact in the environment using a concrete 'Before vs. After' scenario. Describe exactly what behavior occurs without the change versus what will happen after applying it.


In addition to the previous recommendations, please consider the following critical technical points for robust application architecture:

1. Memory & Resource Management: Properly dispose of unmanaged resources and external hooks to prevent memory leaks and ghost background processes. Implement data streaming instead of loading full files into memory to prevent OutOfMemory exceptions.
2. Host Environment & UI Lifecycle: Pay extreme attention to any potential conflicts with the host operating system or parent application. Ensure precise timing and initialization order (e.g., aggressively flag bugs like attempting to assign properties or events to UI components before those objects are fully instantiated).
3. Holistic Project Context (Don't Reinvent the Wheel): Review the code against the broader project dependencies. Verify that the developer is correctly utilizing existing project utilities and architectural patterns, and strictly flag any redundant logic or "reinventing the wheel".
4. UI Thread Affinity: Ensure thread-safe UI updates to avoid cross-thread operation errors and application freezing.
5. Lifecycle & Concurrency: Gracefully handle the application shutdown/teardown process using CancellationToken. Ensure safe thread synchronization with proper async/await patterns and actively prevent deadlocks.
6. Strict Exception Handling & Logging: Implement global exception catchers to prevent unhandled fatal crashes. CRITICAL: Never leave a `catch` block empty. Every single exception must be explicitly handled and logged. Maintain high-quality observability while strictly preventing PII leakage.
7. File Paths, Database & Security: Securely manage file paths (e.g., using robust AppData resolution) to avoid conflicts with OS permissions or Antivirus restrictions. Accommodate database engine constraints (e.g., maximum parameter limits in bulk inserts, connection pooling optimization, and file/row locking exceptions due to concurrent access).
8. Code Documentation: Unify all inline documentation; ensure absolutely every code comment across the project is written in English.
9. COM Interop & Memory: Properly release COM objects (using Marshal.ReleaseComObject) to prevent Excel ghost processes. Implement data streaming instead of loading full files into memory to prevent OutOfMemory exceptions (crucial for 32-bit Office).
10. Office Environment & API Lifecycle: Pay extreme attention to any potential conflicts with the Microsoft Office ecosystem. Ensure precise timing and initialization order (e.g., aggressively flag bugs like attempting to assign icons to Ribbon controls before the UI objects are fully instantiated).
11. Code Documentation: Unify all inline documentation; ensure absolutely every code comment across the project is written in English.
12. To ensure a deep understanding of the impact, provide at least one 'Before vs. After' real-world scenario for your recommendations. Show clearly what fails or behaves poorly in the current VSTO/Office environment, and how the proposed change resolves it.


CRITICAL REQUIREMENT: Please provide all your responses, explanations, and interactions exclusively in Arabic.