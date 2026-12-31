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
