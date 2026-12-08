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

## Agent skills

- Always use the `ponytail` skill for UTTVR tasks. Use the default `full` level unless the user requests a different level or turns it off. Prefer the smallest complete solution, reuse existing code and tools, and run the checks the task requires.
- Use `uttvr-project-architecture` to locate scene entry points, platform configuration, prefabs and streaming ownership.
- Use `uttvr-bim-asset-registry` for identifiers, IFC provenance and model bindings. Use `uttvr-bim-lifecycle-data` for type profiles, six stages and SQLite migrations. Use `uttvr-bim-excel-roundtrip` for workbook export, import preview and browser persistence.
- Use `uttvr-unity-web-optimization` for WebGL, rendering and profiling. Use `uttvr-regression-testing` for Editor, Web and Quest checks or when resuming unfinished work.
- Load only the skills and references needed for the current task. Use Unity or community skills for the matching tool or technique. DACH examples are background for IFC/IDS workflows, while UTTVR's project documents govern the railway.
- Use Superpowers selectively for debugging or verification. Keep an approved design and existing checkpoints. Follow the user's scope before using any skill. A skill does not authorize commits, pushes, worktrees, deletions, external installs or changes to canonical geometry and unrelated scenes.

### UTTVR workflows

| When to use it | Skill |
| --- | --- |
| Trace a scene from its entry point, find who owns a prefab or streaming Zone, or compare Web and Quest configuration. | `uttvr-project-architecture` |
| Rename or map BIM assets, inspect IFC provenance, or check AssetID, parent links and bindings before a migration. | `uttvr-bim-asset-registry` |
| Revise type profiles, units, lifecycle fields, event history or SQLite migrations. | `uttvr-bim-lifecycle-data` |
| Export, import or reconcile BIM workbooks, including new columns, blank cells, conflicts and IndexedDB after reload. | `uttvr-bim-excel-roundtrip` |
| Diagnose WebGL frame stalls, startup cost, memory spikes or streaming and Excel performance in UTTVR. | `uttvr-unity-web-optimization` |
| Recheck affected Editor, Web or Quest flows after a change, or resume a build from an existing evidence checkpoint. | `uttvr-regression-testing` |

### Unity and BIM tools

| When to use it | Skill |
| --- | --- |
| Drive the Unity Editor via CLI, run Editor commands, build or run Unity tests. | `unity-cli` |
| Fix MonoBehaviour lifecycle, serialization, missing scripts, Inspector fields or .meta/GUID references. | `unity-csharp-scripting` |
| Inspect the Unity package manifest or resolve Unity-version and UPM dependency compatibility. | `unity-package-management` |
| Edit a Unity menu, HUD, BIM panel, import preview or Editor window using the UI framework already in use. | `create-ui` |
| Diagnose missing Vietnamese glyphs, TMP font fallback, atlas size or text rendering cost. | `optimize-text-mesh-pro` |
| Work on outline or selection shader math, HLSL ports, or shader artifacts such as shimmer. | `shader-programming` |
| Investigate Unity Web build size, compression or browser loading techniques. Pair with the UTTVR Web skill when project measurements matter. | `optimize-web` |
| Import CAD or point clouds, or derive LODs with Pixyz when the required toolkit is available. Use the project's canonical geometry rules. | `import-and-optimize-cad-models` |
| Plan BIM information requirements, model handover or PIM-to-AIM review. Apply UTTVR's agreed deliverables and approvals. | `bim-management` |
| Validate an IFC export, investigate schema or property failures, or run checks against an IDS specification. | `ifc-model-validation` |

### Debugging, review and documentation

| When to use it | Skill |
| --- | --- |
| Reproduce a bug, trace a failed import or unexplained regression, and identify the cause before editing. | `systematic-debugging` |
| Turn a coding request into a small change with explicit assumptions and measurable success criteria. | `karpathy-guidelines` |
| Review a diff or PR for correctness, regressions and maintainability, or review changes before a requested merge. | `code-review-and-quality` |
| Verify the outcome with fresh evidence before reporting it fixed, tested or complete. | `verification-before-completion` |
| Exercise a browser flow, capture screenshots or reproduce Web UI issues with Playwright when available. | `playwright` |
| Review security or secure defaults when explicitly requested for Python, JavaScript/TypeScript or Go. | `security-best-practices` |
| Record an approved architecture decision, update an API or workflow guide, or compare documentation against code. | `documentation-and-adrs` |
| Clarify domain distinctions such as Asset, Type and Occurrence, or write a glossary or domain ADR. | `domain-modeling` |
| Edit specialist-facing instructions, reports or announcements to preserve the author's meaning and voice. | `humanizer` |
| Use a terse style when the user requests Caveman mode or asks to reduce words or tokens. Preserve technical conditions and evidence. | `caveman` |
| Prepare a continuation note for another agent or session when the user explicitly invokes the skill. | `handoff` |
