The file structure for the [INSERT FEATURE/SYSTEM NAME HERE] feature has become overly fragmented, leading to high cognitive load. We need to consolidate the codebase for this specific feature to improve readability and maintainability.

Action Required:
Please review the files specifically related to the [INSERT FEATURE/SYSTEM NAME HERE] and merge related logic into fewer files based on the "High Cohesion" principle.

Merge private helper functions, interfaces/types, and minor components into the same file as the main logic they serve within this feature.

Keep files separate ONLY if the code is genuinely reusable across other modules outside of this specific feature.

I do not care about the number of files in the test project or test directories; leave all test files and mock files exactly as they are.

Step 1: Do not write or modify the code yet. First, provide a bulleted plan showing which files within the [INSERT FEATURE/SYSTEM NAME HERE] you will merge together, and outline the new proposed file structure. Wait for my approval before making any changes.