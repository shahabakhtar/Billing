## Business Requirements Impact Assessment and Approval

Whenever I request a new feature, functionality, business rule, requirement, or modification to existing behavior:

1. **Do not start implementation immediately.**
2. First review the relevant existing business requirements, architectural decisions, roadmap, documentation, and implementation.
3. Identify whether the proposed change:
   - Conflicts with an existing business requirement or decision.
   - Changes or breaks existing functionality or expected behavior.
   - Introduces regressions, edge cases, data consistency issues, or architectural implications.
   - Affects other modules, workflows, integrations, or dependent features.
   - Requires changes to existing tests, documentation, or acceptance criteria.
4. Clearly explain the proposed change, its impact, potential conflicts, risks, and alternatives.
5. If any existing requirement conflicts with the new request, explicitly discuss the conflict with me. Do not silently override, reinterpret, remove, or modify previously agreed requirements.
6. Ask for my approval before implementing the new requirement or making consequential changes.
7. If I have not explicitly approved implementation, limit your work to analysis, investigation, clarification, and recommendations.
8. After I approve, implement only the agreed scope. Preserve all unaffected requirements and existing behavior.
9. If implementation reveals an unexpected conflict or a materially different impact, stop and discuss it with me before proceeding.
10. After implementation, report which existing requirements were preserved, which were affected, and what tests verify the changes.

**My approval is required before implementation of new or changed business requirements. Do not treat my initial feature request as automatic approval to proceed with coding.**