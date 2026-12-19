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

Build the runtime and the Pickle steps from the repository root.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release
```

On Windows, use the .NET 10 `dotnet` host. [Directory.Build.props](../Directory.Build.props) provides macOS and Windows defaults. Override `SteamAppsDir` for another Steam library, or pass `-p:RimWorld17Dir=...`, `-p:WorkshopDir=...`, `-p:HarmonyDir=...`, `-p:PlanetsmithDir=...` or `-p:PickleDir=...` individually. The SDK supplies its own .NET 10 reference pack.

The runtime build outputs `Mod/1.7/Assemblies/LocalWeather.dll`. The steps build also outputs `Mod/Pickle/Assemblies/LocalWeather.Steps.dll`. Game and mod references are compile-only. The runtime assembly carries mapped source paths in its embedded debug symbols. Put features under `Mod/Pickle/Features`, where Pickle discovers them from the installed mod root. The independent API consumer belongs in `tests/ConsumerSmoke` when that feature is implemented.

`tests/Climate.Tests` is a console program that compiles `src/Climate` directly, so it runs in a few seconds without the game. Exit code 1 means a check failed. Keep `src/Climate` free of RimWorld, Unity and Planetsmith types so this stays possible.

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
```

Add `-- report` to compare every preset and rain curve over single years. Use it when tuning §7 of the plan.

Inspect a version-matched decompile and installed XML before choosing a hook; keep local decompilation under `.local/decompiled` using:

```bash
DOTNET_ROOT=/opt/homebrew/Cellar/dotnet/11.0.100/libexec DOTNET_ROLL_FORWARD=LatestMajor \
  ~/.dotnet/tools/ilspycmd -p -o .local/decompiled \
  "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/Assembly-CSharp.dll"
```

Antigravity also shares these reusable rules, dev/release skills, and full media-capture references globally via the `rimworld-modding` plugin (`~/.gemini/config/plugins/rimworld-modding/`).

## Test profiles and launch

Use `.local/gamedata` for Pickle and a separate save-data directory for each production or compatibility profile. Link this project's `Mod/` into RimWorld's local `Mods` directory. Use one installed copy of Planetsmith. Its Workshop copy can serve the live test when it matches the checkout DLL used for compilation.

For Task 01, use these package IDs in `Config/ModsConfig.xml` under `activeMods`, in order. List all installed DLCs under `knownExpansions` to keep them inactive in these Core-only profiles.

| Profile | Active packages |
|---|---|
| `.local/gamedata-production-control` | `brrainz.harmony`, `ludeon.rimworld`, `aspctt.planetsmith` |
| `.local/gamedata-production` | Same as control, then `iamkifojp.planetsmithlocalweather` |
| `.local/gamedata` | Same as control, then `rimworks.rimlogging`, `rimworks.pickle`, `iamkifojp.planetsmithlocalweather` |

From the repository root, run the smoke feature after the profile and feature exist. Replace the filter for other scoped runs.

```bash
rimworld_exe="$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld"
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py \
  --game "$rimworld_exe" --profile .local/gamedata \
  --reports .local/test-runs --filter smoke.feature
```

Task 01's Pickle scenario checks the main menu, required mods and their load order, the Local Weather mod instance and startup errors. Confirm that `[Planetsmith Local Weather] Initialized.` appears once in the run's `stdout.log`. The production profile should also log it once, with no new startup errors compared with the control. Quickstarts is useful when a scenario needs a colony. `weather-odds.feature` starts its own colony on fixed monsoon and fog tiles, so it does not need Quickstarts. Run it on a Core profile and on one with Odyssey, which has the real drought. `daily-temperature.feature` also starts its own colony. Run it on Core and on Odyssey, whose orbit layer should keep the normal temperatures. For later climate tests, record the world seed, coordinates, DLC and exact mod set. Use a known world fixture or deterministic generator for geographic comparisons. Run `python3 weather_sanity.py` for the existing math baseline. At a release gate, follow the matrix in §8 of the plan and review logs alongside the reports.

<a id="standard-colony"></a>
## Standard colony for base simulations

Owner's definition, 19 December 2026. Use it whenever a test needs a base, on a 250 × 250 map unless the owner says otherwise. Sizes are floor space inside the walls.

| Room | Size | Number |
|---|---|---:|
| Bedroom, one per colonist and one spare | 4 × 4 | 7 |
| Dining, recreation and research in one room | 8 × 8 | 1 |
| Workshop | 8 × 8 | 1 |
| Storeroom | 8 × 8 | 1 |

Six colonists. The layout, about 33 × 15 cells with shared walls, is in `TornadoCost` in `tests/Pickle.Steps/TyphoonStageSteps.cs`. It is built but has not been used in a run yet.

## Release and showcase

Stage a future release from `Mod/` using the runtime allowlist in the [Workshop workflow](rimworld-mod-workflow/references/workshop.md). Keep `Mod/Pickle/` out of the upload stage. The owner's upload is a separate handoff. Use the [capture workflow](rimworld-mod-workflow/references/showcase.md) on `showcase-capture` when showcase work begins.
