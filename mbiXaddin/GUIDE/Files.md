# Configuration
Target Feature/Service: [INSERT FEATURE/SYSTEM NAME HERE - OR LEAVE BLANK/DELETE FOR GENERAL CONSOLIDATION]

---

# Context & Objective
The file structure for the target codebase has become overly fragmented, leading to high cognitive load. We need to consolidate the codebase to improve readability and maintainability.

- **If a "Target Feature/Service" is specified above:** Focus your review and consolidation strictly on the files related to that specific feature/service.
- **If the "Target Feature/Service" is left blank, deleted, or set to "General":** Apply the consolidation rules globally as general guidelines across all provided files and modules.

# Action Required
Please review the files based on the scope determined above and merge related logic into fewer files based on the "High Cohesion" principle.

- Merge private helper functions, interfaces/types, and minor components into the same file as the main logic they serve.
- Keep files separate ONLY if the code is genuinely reusable across other modules outside of this specific context.
- I do not care about the number of files in the test project or test directories; leave all test files and mock files exactly as they are.

# Step 1 (Mandatory First Step)
Do not write or modify the code yet. First, provide a bulleted plan showing which files you will merge together, and outline the new proposed file structure based on the scope defined in the Configuration. Wait for my approval before making any changes.