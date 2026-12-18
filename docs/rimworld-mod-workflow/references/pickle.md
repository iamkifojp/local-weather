# Pickle and Quickstarts

## Select coverage

Before launch, name the new checks, prior features reached by changed code and compatibility profiles needed for changed integrations. Give a one-line reason for each selected or skipped run. Stay within the testing limits in the repository's `AGENTS.md`, including at gates. Run a full suite or matrix only when the owner asks for it. Rerun a failing test at most once without a targeted code change. Keep scenarios that assert distinct behavior.

## Author scenarios

- Put Gherkin at `<mod root>/Pickle/Features` and build separate steps to `<mod root>/Pickle/Assemblies`. Search built-in steps first (`Defs`, `Mods`, `Save and reload`, `World conditions`, `Simulation`, `Performance` with a 600-tick warmup before measuring). New step classes need `[PickleSteps]`, a Cucumber expression on `[Given]`, `[When]` or `[Then]`, and `PickleContext` as parameter one. Use `ctx.Require` for invalid setup, `ctx.Assert` for expectations (with actual values in failures), `TimeoutSeconds` on steps waiting >5s, and `[PickleStateDump]` to attach state on failures.
- Use `@quickstart:ScenarioTestQuickstart` for a small disposable colony, and `@requires:<ModOrPkgId>` for optional DLC/mod scenarios (such as `@requires:Odyssey`). Use deterministic generation or a versioned fixture when geography or save migration matters. Choose one startup method per scenario. Reacquire game objects after a save reload.
- Use bounded, awaited Pickle waits for frames, ticks and eventual assertions. Pin or record the seed. Investigate recovered flaky outcomes. Keep `@same-world` for intentional sharing and error allowances narrowly justified. In watch steps that touch game state, check the main thread first. If needed, await `ctx.WaitFrames(1)` and require `UnityData.IsInMainThread` before accessing game objects.

## Run and read the verdict

1. Create a separate save-data profile with `Config/ModsConfig.xml`, the exact local mod, game content, dependencies and test tools in load order. Check installed tool manifests for RimLogging and other prerequisites. A subscribed copy can share the local package ID. Verify the intended local path and build in startup output. Give compatibility profiles their own save directories.
2. Build the runtime and steps DLLs. Use a fresh report directory and a filter such as `smoke.feature`, `weather.feature::dry season` or `@smoke`. Pass `-savedatafolder=<profile> -pickle-run=<filter> -pickle-report-dir=<report> -pickle-no-browser -pickle-mode=fast -pickle-run-timeout=<minutes>`. Quickstarts can run independently with `-quickstart=<Class> -quickstartverify -quickstartreport=<path>`. Check its startup errors separately.
3. Read `summary.json`, process status and logs. Confirm a terminal pass, at least one passed scenario, expected skips and no unresolved flakes. Missing, empty, partial or timeout reports leave the gate open. Check mod warnings and load errors even when assertions pass. Diagnose with `report.html`, `junit.xml` and failing steps. On macOS `open -W` reports the launcher status. Use the game binary directly for unattended runs.

Run [run_pickle.py](../scripts/run_pickle.py) with Python 3 (pass `--mode watch` when real-time waiting is required; defaults to `fast`). It uses a prepared profile and fresh report directory, bounds the run and fails for a bad process or summary verdict. Logs remain available for inspection. It requires no external timeout utility.

Local sources under `~/Projects` include `Rimworld-Pickle/Docs/{authoring,steps,running,autorun}.md`, `Rimworld-Quickstarts/README.md` and `pickle-template/README.md`. Glycogen's `Pickle/Features` shows smoke, existing-save, performance and compatibility checks. Its `.local/run.sh` informed the runner.
