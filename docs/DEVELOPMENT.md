# Local Weather development setup

[Implementation plan](../IMPLEMENTATION_PLAN.md) defines the task sequence and acceptance checks. [RimWorld mod workflow](rimworld-mod-workflow/SKILL.md) holds the reusable procedures. Task 01 owns the first mod project, metadata and smoke test.

## Build on this Mac

RimWorld 1.7 uses Waylith and .NET 10. Use `/opt/homebrew/opt/dotnet@10/bin/dotnet` for exact-target builds and runtime tests. The default `dotnet` currently resolves to .NET 11. Use `net10.0` for Local Weather, following Planetsmith.

| Input | Local path |
|---|---|
| Steam apps | `~/Library/Application Support/Steam/steamapps` |
| RimWorld 1.7 DLLs and executable | `common/RimWorld/RimWorld.app/Contents/MacOS` under Steam apps |
| Harmony DLL | `workshop/content/294100/2009463077/1.7/Assemblies/0Harmony.dll` under Steam apps |
| Planetsmith DLL | `../planetsmith/Mod/1.7/Assemblies/Planetsmith.dll` from this checkout |
| Workshop test tools | Pickle `3791648678` and Quickstarts `3793646067`; both declare RimLogging |
| ILSpy CLI | `~/.dotnet/tools/ilspycmd` |

For Task 01, use a shared `Directory.Build.props` above runtime and test projects to provide overridable paths (with macOS and Windows defaults, e.g., `Net10RefDir`, `RimWorld17Dir`, `WorkshopDir`). Build against these assemblies with `Private=false`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<PathMap>` so local paths are stripped from stack traces. Build the runtime DLL into `Mod/1.7/Assemblies` and keep the steps output under `Mod/Pickle/Assemblies`, referencing the four Pickle step assemblies (`RimWorks.Pickle`, `RimWorks.Pickle.Core`, `RimWorks.Pickle.Host.RimWorld`, `RimWorks.Pickle.Vanilla`) plus the runtime project with `Private=false`. Put features under `Mod/Pickle/Features`, because `Mod/` is what RimWorld loads. Use `tests/Climate.Tests` for pure calculations and `tests/ConsumerSmoke` for the API per the plan.

Inspect a version-matched decompile and installed XML before choosing a hook; keep local decompilation under `.local/decompiled` using:

```bash
DOTNET_ROOT=/opt/homebrew/Cellar/dotnet/11.0.100/libexec DOTNET_ROLL_FORWARD=LatestMajor \
  ~/.dotnet/tools/ilspycmd -p -o .local/decompiled \
  "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/Assembly-CSharp.dll"
```

Antigravity also shares these reusable rules, dev/release skills, and full media-capture references globally via the `rimworld-modding` plugin (`~/.gemini/config/plugins/rimworld-modding/`).

## Test profiles and launch

Use `.local/gamedata` for the baseline profile and a separate directory for each compatibility mod set. Prepare the profile's `Config/ModsConfig.xml` with Core and the intended DLCs, Harmony followed by dependent mods, RimLogging, Pickle, Quickstarts, Planetsmith and Local Weather in dependency order. Check the actual manifests. Enable dev mode in the test profile if required. Once runtime artifacts exist, link their `Mod/` directories into RimWorld's Mods folder. Check game logs for the loaded paths and avoid duplicate subscribed copies in the test profile. Use a different save-data folder from the owner's play profile.

From the repository root, run the smoke feature after the profile and feature exist. Replace the filter for other scoped runs.

```bash
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py \
  --game "$rimworld_exe" --profile .local/gamedata \
  --reports .local/test-runs --filter smoke.feature
```

For Task 01, confirm a clean load with the production dependencies and use the isolated test profile for any automated check. For later climate tests, record the world seed, coordinates, DLC and exact mod set. Use a known world fixture or deterministic generator for geographic comparisons. Use `python3 weather_sanity.py` for the existing math baseline. At a release gate, follow the matrix in §8 of the plan and review logs alongside the reports.

## Release and showcase

Stage a future release from `Mod/` using the runtime allowlist in the [Workshop workflow](rimworld-mod-workflow/references/workshop.md). Keep `Mod/Pickle/` out of the upload stage. The owner's upload is a separate handoff. Use the [capture workflow](rimworld-mod-workflow/references/showcase.md) on `showcase-capture` when showcase work begins.
