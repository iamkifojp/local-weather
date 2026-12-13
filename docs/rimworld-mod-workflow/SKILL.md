---
name: rimworld-mod-workflow
description: Plan, build, verify, stage releases for, or capture in-game showcase media for RimWorld mods. Use for version-specific C# and Harmony work, Pickle and Quickstarts suites, milestone handoffs, or Steam Workshop preparation.
---

# RimWorld mod workflow

Read the project's `AGENTS.md`, implementation plan, latest handoff and Git status. The repository determines the game version, layout, package IDs, dependencies and acceptance checks.

Before a new phase, check earlier phases for open work, review findings, PRs and incomplete checks against the plan, code, Git and available PR/check evidence. Tell the owner what remains by phase, or say the review is clear. Recommend closing outstanding work first and wait for the owner's decision before starting the new phase. Record accepted deferrals. On a shared checkout, coordinate edits and leave a handoff with changed files, decisions, exact checks, open items and the next action.

Use measurable exit gates. Record the gate result and date in the plan and add what changed and what was verified to the changelog. Follow repository commit and push rules. Glycogen's milestone commit-and-push rule applies to Glycogen. Set up an equivalent where the owner has adopted it.

- [Build and plan](references/build.md) for scaffolding, target framework and installed API inspection.
- [Pickle and Quickstarts](references/pickle.md) for selecting tests, isolated launch, scenario authoring and report verdicts.
- [Workshop release](references/workshop.md) for packaging, the owner's upload handoff and Steam description assets.
- [Showcase capture](references/showcase.md) for shots, staging, recording and visual review.

Develop and prepare releases on `main` where the project follows the owner's branch convention. Put showcase scenarios, code and notes on `showcase-capture`. Bring fixes found during capture to `main` as separate mod commits, then bring `main` back into the capture branch. Keep the capture branch out of merges into `main`. Store recordings and editing projects in ignored local storage. Track the mod's runtime art and preview.

The owner performs the Steam Workshop upload. Stage and hand off the release. Wait for upload confirmation before verifying, restoring the mod link and recording the release.
