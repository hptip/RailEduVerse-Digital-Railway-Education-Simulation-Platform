# UTTVR infrastructure rules (merge into existing AGENTS.md, do not overwrite)
- For railway infrastructure tasks, read `Documentation/InfrastructureDesign/Design_Baseline_v1.0.md`, `Design_Configuration.json`, `Implementation_Rules.md`, `Acceptance_Criteria.csv` and `Implementation_Status.md`. Read relevant reference sheet only.
- Approved design choices are locked; measure actual geometry and record resolved parameters. Reference image numbers are illustrative, never authoritative.
- Reuse SO201 generators/validators and BIM architecture. Fix root cause, deterministic/idempotent generation, full regression before integration. Do not create placeholder BIM leaves.
- Stop at G1 for explicit user visual approval; do not self-approve or change production before approval. G2/G3 only after confirmation. Keep evidence, manifests, hashes, and status; do not re-audit unchanged inputs.
- Preserve accepted SO201, train, spline, track DB/user data, existing five-scene menu, login, XR, other scenes, source assets. No automatic git commit/push, no Library deletion, no paid assets/tools. Respect licenses; no publishing unverified source.
- Atomic replacement and cleanup of legacy instances/generators; Visual and Detailed share canonical geometry; no BIM DB in route. Build Web only after Editor gates. VR NOT_TESTED without hardware. Report actual blockers and evidence, not fabricated PASS.

## Cleanup after builds and testing

- Before handoff, check for temporary build output and Codex-only test caches created or superseded by the task. Use `Documentation/Project_Cleanup_Report.md` as a reference for the cleanup scope.
- Verify the active servers, build paths, Git status and rollback requirements before deleting anything. Keep the latest verified build, the previous accepted build until replacement acceptance, final test evidence and the minimum rollback needed.
- Close only the task's test browsers and servers before clearing their generated HTTP caches. Keep browser profiles and IndexedDB, SQLite, Excel, UserData, source assets, Unity dependencies, Library and Git metadata intact. Keep any item whose use or dependencies are uncertain.
- Limit deletion to verified disposable paths inside the workspace. Record what was removed, the space reclaimed and anything that could not be removed.
