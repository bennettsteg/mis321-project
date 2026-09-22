IMPORTANT FOR PROJECT DEVELOPERS:

DESIGN.md - A markdown file that contains design elements to use for this project
CONTEXT.md - Is a glossary claude keeps of project definitions (Important when using grill-with-docs etc.)
CLAUDE.md - Contains what is being built, tech stack, design etc.
.claude - contains actual skills, can read through markdown files here to understand skills better
docs/adr - contains architecture decision records (ADR) which are important design choices

User claude workflow using skills

When working with claude, skills should be run in the following order for best results

1. grill-with-docs: This will be used to gather needed clarification and documenting vocabulary, it will also store information in a glossary CONTEXT.md for future reference.
    sub-skills: grilling, domain-modeling
2. implement: This will be used to implement the changes that have just been agreed upon with you and claude via grill-with-docs. This creates test cases first, runs them and then once it finds a working version implements that.
    sub-skills: tdd
3. code-review: Can be run after to review code that was just written, ensures code has no issue

Other skills available that can be run are:

1. diagnosing-bugs: used for methodical debugging
2. improve-codebase-architecture:

