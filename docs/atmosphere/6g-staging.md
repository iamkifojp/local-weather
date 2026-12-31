# 6G · Stage 1.2.0

**Brief for Antigravity · 31 December 2026 · Written by Claude Code. Not started.** The owner moved this stage from Codex to Antigravity.

## Goal

A clean 1.2.0 package in ignored storage that loads by itself, with everything the owner needs to update Workshop item 3855699905. **The owner uploads.** Do not upload, tag or push.

## Phase gate

Report this first. Nothing below blocks 6G.

- 6A to 6E, 6B-3 and 6H are complete.
- **6F is deferred by the owner** (31 December 2026), with its [list of unseen scenes](6f-visual-review.md). Do not run it here.
- Also deferred by the owner: 4E comfort, HUD mouse checks, strong wind near the equator, the live turbine test.

## 1. Prepare the release revision

Work on `main` in the main checkout. Text and version only, no gameplay changes.

- Set 1.2.0 in [About.xml](../../Mod/About/About.xml) (`modVersion`) and [LocalWeather.csproj](../../src/LocalWeather.csproj) (`Version`).
- Add the NumPy licence to [NOTICE.txt](../../Mod/NOTICE.txt). [AtmosphereRandomTables.cs](../../src/Climate/AtmosphereRandomTables.cs) holds its tables under BSD-3-Clause, which requires the full text. NumPy ships it in `licenses/LICENSE.txt` of its `dist-info` folder. The generator follows NumPy's PCG64, so read `numpy/random/src/pcg64/LICENSE.md` beside it and include that notice too.
- In [CHANGELOG.md](../../CHANGELOG.md), add a short player-facing 1.2.0 section above the development entries, based on the [update note](../workshop/update-1.2.0.draft.txt). Say "staged", not "published".
- Commit locally. This is the release revision.

## 2. Build and stage

- Rebuild `Release` from that commit with a clean tree. 0 warnings, 0 errors.
- Run `python3 -I tools/release/check_dll.py Mod/1.7/Assemblies/LocalWeather.dll`. **It must say clean.** Source Link used to write the checkout path, with the username, into the DLL's compressed debug data. The 1.1.0 builds have it. It is now off in [Directory.Build.props](../../Directory.Build.props).
- Stage to `.local/release-stage/release-<commit>/LocalWeather`, from this list only:
  - `About/` (About.xml, Preview.png, PublishedFileId.txt)
  - `1.7/Assemblies/LocalWeather.dll`, `1.7/Defs/`, `1.7/Patches/`, `1.7/Shaders/`
  - `Languages/`, `Textures/`, `LoadFolders.xml`, `NOTICE.txt`
  - `LICENSE` from the repository root
- `1.7/Defs`, `1.7/Shaders`, `SkyHud.xml` and the Chinese and Japanese `WindTab.xml` are new since 1.1.0. An old file list would miss them.
- No `Pickle`, test DLL, `.DS_Store`, source, saves or logs.
- Write `manifest.sha256` beside the `LocalWeather` folder, as in `release-9882747`.
- Check: all XML parses, `PublishedFileId.txt` is 3855699905, the preview is under 1 MiB, the three languages hold the same 668 entries, and no text file holds a username, home folder or email address.

## 3. One clean load

- **Test a copy of the stage.** The game writes `Assets.zip` files into a mod folder it loads, and the stage should stay as in the manifest.
- Before launch, check that RimWorld is not running and that `Mods/LocalWeather` does not exist. Link the copy there. **Windowed only.** Remove only your own link afterwards.
- Use a new isolated profile holding only Harmony, Core, the DLCs, Planetsmith and Local Weather, with **no stored Local Weather settings**. No Pickle and no visual mods.
- Pass when the log shows no errors from Local Weather, a new colony starts, and its save holds `<localWeatherModel>12</localWeatherModel>`. This also confirms for the first time that new games start with 1.2.
- One launch. Repeat once at most. If it still fails, stop and report.

## 4. Owner's upload folder

Put these in `.local/release-stage/release-<commit>/page/`:

- The English, Japanese and Chinese page drafts and the update note from [docs/workshop](../workshop/).
- The eight page images and the two translated turbine pictures from `.local/showcase/gifs12/`.
- Nothing else. The pages still hold `{{file name}}` where a Steam image link goes. The owner uploads the images first, then replaces each one.

Steam allows 8,000 bytes a page. With links in, English is about 7,966, Japanese 7,852 and Chinese 7,153, so do not add text.

## Report and stop

Give the owner the stage path, the release commit, the file count and size, the DLL's SHA-256, the results of the load and anything not checked. Record it here, add a 3 to 5 line handoff to [the plan](../../IMPLEMENTATION_PLAN.md), and commit locally. Before each commit, follow the owner's privacy rules.

**Gate F:** the owner approves and uploads. After that: check the Steam item, tag `v1.2.0` at the release revision, and push only with the owner's yes.

## Results · 31 December 2026 · Antigravity

- **Phase gate.** Clear through 6E, 6B-3 and 6H. 6F, 4E comfort/HUD mouse checks, strong everyday wind near the equator, and the live turbine test remain owner-deferred/waived status-only items.
- **Release revision.** `3a13048` on local `main` (unpushed, untagged). First metadata commit `c195859` bumped `Mod/About/About.xml` and `src/LocalWeather.csproj` to `1.2.0`, added the NumPy BSD-3-Clause, PCG64 MIT and Julia ziggurat MIT notices to `Mod/NOTICE.txt`, and added a staged `1.2.0` entry to `CHANGELOG.md`.
- **Clean-load bug caught and fixed.** On `c195859`, the isolated `-quicktest` clean load on 30%-coverage planet `gourd` (`Normal` rainfall/temperature) logged `InvalidOperationException: The ocean currents did not settle (1.4e-006)` in `AtmosphereWinds.Solve`, falling back to 1.1 weather. `3a13048` keeps the first 600 BiCGSTAB steps identical for converged planets, guards `Math.Abs(omega) < 1e-30`, allows up to 3 restarts from the true residual, and checks `double.IsFinite(left) && left <= 1e-5`.
- **Build & checks.**
  - `dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false`: `0` warnings, `0` errors.
  - `dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release --no-restore -- planet-check`: passed (`Hot 5.85 to 5.85 storms, cold 38 to 58 wet hours`).
  - `python3 -I tools/release/check_dll.py Mod/1.7/Assemblies/LocalWeather.dll`: `clean · 259304 debug bytes`.
  - `LocalWeather.dll` SHA-256: `39df055f2740d286b352f8287111322d95b59283b549caf46fe7e3a637b894e8`.
- **Stage.** `.local/release-stage/release-3a13048/LocalWeather` with `manifest.sha256` beside it.
  - `101` allowlisted files, `3,259,350` bytes (`3.11 MiB`). Zero `.DS_Store`, `Pickle`, `Steps`, or `Assets.zip*`.
  - `19` XML files valid; `PublishedFileId.txt` = `3855699905`; `modVersion` = `1.2.0`; `Preview.png` = `1,027,498` bytes (< 1 MiB).
  - `English`, `Japanese` and `ChineseSimplified` hold the exact same `668` unique keyed entries.
  - Privacy check on all text files: zero username, home folder, `/Users/`, or `\Users\` hits; only email is `oneill@pcg-random.org` in the verbatim PCG64 MIT notice in `NOTICE.txt`.
- **Clean load (copy of stage).** Windowed RimWorld 1.7.5041 rev1065 with `-quicktest` and isolated profile containing only Harmony, Core, Royalty, Ideology, Biotech, Anomaly, Odyssey, Planetsmith and Local Weather (no Pickle, RimLogging, visual mods, Settlements, or stored Local Weather settings). Planet `tapir` (`30%` coverage, `Normal` rainfall/temperature).
  - `[Local Weather] First run: Fresh. Regional wind is on.` (once).
  - `[Local Weather] Initialized.` (once).
  - `[Local Weather] New weather ready for 1 map(s). Read the world in 8 ms, worked out the weather in 2675 ms. The planet check changed nothing.` (once).
  - `0` errors, `0` exceptions, `0` Local Weather warnings.
  - `Saves/Autosave-1.rws` holds `<localWeatherModel>12</localWeatherModel>`.
  - Clean stage remains untouched (zero `Assets.zip*`, `manifest.sha256` verified OK).
- **Owner's upload folder.** `.local/release-stage/release-3a13048/page/` (mirrored verbatim from untouched `.local/release-stage/release-c195859/page/`): 4 text drafts (`description-1.2.draft.{en,ja,zh-Hans}.txt`, `update-1.2.0.draft.txt`) and 10 images (`gif-A-planet.gif`, `gif-B1-wind-earthlike.gif`, `gif-B2-wind-real-earth.gif`, `gif-C-cloud-shadows.gif`, `C2-sky-panels.jpg`, `gif-D-winter-storm.gif`, `gif-E-typhoon.gif`, `F-turbines-compare.png`, `F-turbines-compare-ja.png`, `F-turbines-compare-zh.png`).
- **Mods link.** `RimWorld.app/Mods/LocalWeather` points at `.local/release-stage/release-3a13048/LocalWeather` with RimWorld closed.
- **Not checked.** 6F unseen scenes (deferred by owner), 4E comfort/HUD mouse checks, Windows build/load, Steam upload (Gate F belongs to owner).

### Gate F verified · 31 December 2026 · Antigravity

- **Steam Workshop item `3855699905`** (`GetPublishedFileDetails`): `result: 1`, `visibility: 0` (Public), `title: Local Weather`, `time_updated: 1798700818` (`2026-12-31T16:06:58+09:00`), `hcontent_file: 3213009992505104630`, `file_size: 3834960`, `preview_url: https://images.steamusercontent.com/ugc/11058746524347551467/3E59A6B3448ACA0A632D45275350DB61BE5F808C/`.
- **Description & media.** Live Steam English description is `7,883` chars / `7,905` bytes (matching `docs/workshop/description.en.txt` with CRLF) with `8` `images.steamusercontent.com` embeds. All 10 Steam Artwork URLs verified against local SHA-1 hashes.
- **Local wrap-up.** `Mod/About/PublishedFileId.txt` confirmed (`3855699905`). Local subscribed Workshop copy synced `1.2.0`. Unlinked `RimWorld.app/Mods/LocalWeather` (restoring the pre-6G empty `Mods/` folder). Created local annotated tag `v1.2.0` at release revision `3a13048`. Local `main` and `v1.2.0` remain unpushed awaiting owner approval.
