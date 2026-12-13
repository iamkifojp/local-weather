# Planetsmith Local Weather

- Read [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md), especially §5 for task order, §8 for evidence and §9 for handoffs. Read the [development setup](docs/DEVELOPMENT.md) for local build and test paths.
- Use the [RimWorld mod workflow](docs/rimworld-mod-workflow/SKILL.md). The repository copy is the reference for this project.
- Claude, Codex and Antigravity share this checkout. Start with `git status` and the latest handoff. Use one writer at a time, or give concurrent work its own branch and worktree. Keep Planetsmith and other reference checkouts read-only. Update the plan and commit the scoped work when handing it to another coding tool.
- Before starting a new task group, check the previous groups against the plan, code, Git and available PR/check status. Report the result even when clear. If earlier work is unresolved and the owner has yet to accept it, finish it first or wait for the owner's decision about proceeding. Record any accepted deferrals.
- Before game testing, state which Pickle runs are relevant, which are skipped and why. Run the selected regressions during development and the full required matrix once at a gate. Record coverage gaps alongside results.
- Launch RimWorld in windowed mode for testing so the owner can keep using the computer. If a test requires full-screen mode, ask the owner for approval before launching or switching to it.
- After an implementation milestone passes, record the date and evidence in the plan and summarize changes and checks in `CHANGELOG.md`. The shared handoff rules govern commits here. Pushing requires a configured remote and authorization for this repository.
- Development and release preparation belong on `main`. Keep showcase tooling on `showcase-capture`, and merge changes from `main` into that branch only. Track runtime art, including `Mod/About/Preview.png`. Keep raw captures and editing projects in ignored local storage. The owner uploads to Steam Workshop.
