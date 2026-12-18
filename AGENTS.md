# Planetsmith Local Weather

- Read [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md), especially §5 for task order, §8 for evidence and §9 for handoffs. Read the [development setup](docs/DEVELOPMENT.md) for local build and test paths.
- Use the [RimWorld mod workflow](docs/rimworld-mod-workflow/SKILL.md). The repository copy is the reference for this project.
- Claude, Codex and Antigravity share this checkout. Start with `git status` and the latest handoff. Use one writer at a time, or give concurrent work its own branch and worktree. Keep Planetsmith and other reference checkouts read-only. Update the plan and commit the scoped work when handing it to another coding tool.
- Before starting a new task group, check the previous groups against the plan, code, Git and available PR/check status. Report the result even when clear. If earlier work is unresolved and the owner has yet to accept it, finish it first or wait for the owner's decision about proceeding. Record any accepted deferrals.
- Match testing to the change. These limits replace any older full-suite or full-matrix requirement in the plan or docs, including at gates:
  - **Tuning, constants, XML, text or UI layout:** build or syntax check only. Skip regression tests, Pickle scenarios and full map or pawn simulations. The upstream calibration exception below applies.
  - **Small C# fix or isolated logic change:** build plus at most one targeted test.
  - **Core architecture, Harmony patches, save/load, mod compatibility or pre-release:** build plus tests of the directly affected subsystems only.
  - Run the full suite or matrix only when the owner says "run full suite" or "release check". The owner's instructions in the current prompt override these limits, including the tags `[No tests]`, `[Tier 0 / build only]` and `[1 targeted test max]`.
  - **Exceptions:**
    - For upstream calibration, first read the dependency's source, XML or API. If necessary values are computed only at runtime, one read-only probe per task may sample several locations or seasons and print raw numbers only. No gameplay assertions, suite runs or retries for unrelated errors. The probe may use a temporary Pickle scenario if it only generates worlds and prints or saves numbers. One launch may cover several worlds and many tiles. Save the output. Calculations on saved data don't count as a probe or a test. Propose exact checks and wait for approval before a second probe or a full map simulation. Explicit prompt limits still apply.
    - If the owner asks to check layout, visuals or feel, run only the check needed to show that change.
    - If stuck on a bug, such as after two failed fixes or when runtime state is missing, stop and propose at most 2–3 exact tests and what each will confirm. Wait for approval.
    - If a change may cause a regression outside its limit, ask the owner in one sentence before running extra tests.
  - Rerun a failing test at most once without a targeted code change. Log unrelated failures in one line and move on. Stop once the required check passes, and record what was not tested.
- Launch RimWorld in windowed mode for testing so the owner can keep using the computer. If a test requires full-screen mode, ask the owner for approval before launching or switching to it.
- After an implementation milestone passes, record the date and evidence in the plan and summarize changes and checks in `CHANGELOG.md`. The shared handoff rules govern commits here. Pushing requires a configured remote and authorization for this repository.
- Development and release preparation belong on `main`. Keep showcase tooling on `showcase-capture`, and merge changes from `main` into that branch only. Track runtime art, including `Mod/About/Preview.png`. Keep raw captures and editing projects in ignored local storage. The owner uploads to Steam Workshop.
