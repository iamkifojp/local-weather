# Steam Workshop preparation

## Build and stage

- Build Release from the release revision on `main`. Record game and mod versions, verify the DLLs match the load folders and check the release gates.
- Use a fresh stage in ignored storage. Copy or archive an explicit allowlist from the release revision. Include `About`, `LoadFolders.xml` where applicable, versioned game DLLs and the Defs, Patches, Languages, Textures, Sounds and other runtime folders the mod uses. Preserve `About/PublishedFileId.txt` for an update and verify the item identity. A first upload can create the ID. Include required licenses or notices.
- Review the exact manifest and sizes. Exclude source, Pickle, test DLLs, reference binaries, logs, decompilation, editing assets and Git metadata. Check `About/Preview.png` is below 1 MiB. If making a zip, inspect its manifest and record its SHA-256. `~/Projects/just-pedal/Workshop/Package.ps1` shows a working allowlist and checks. Adapt it to the current layout and preserve local installations during deployment.
- Record the current `RimWorld.app/Mods` entry (RimWorld 1.7.5041 and later read local mods there; earlier builds used `RimWorld/Mods`) and point its verified local link at the stage. Preserve existing directories and resolve unexpected link targets before switching. Because the owner's active play profile may load a subscribed Steam Workshop copy instead of a linked repo folder, test unreleased builds in an isolated `-savedatafolder` profile or select the local folder-icon entry and disable the subscribed Workshop copy. Restore the previous state after local checks unless handing off a stage for upload.

## Owner upload and follow-through

Leave the game closed. Give the owner the stage path, Workshop item identity and short change notes. The owner uses the local folder-icon entry in RimWorld's Mods screen and, for an existing item, **Advanced → Update on Steam Workshop**. After the owner confirms upload, verify the item and update time, capture or verify the published ID, point the link back to the mod root, and tag and record the release.

## Workshop descriptions and images

Have the owner upload gallery media and supply addresses. Use `https://images.steamusercontent.com/ugc/<id>/<hash>/` with the query removed to use the full image. Where the URL hash matches the local SHA-1, use it to pair the URL with its asset. Budget 8,000 characters and preserve the owner's other-mods list when trimming. In the owner's workflow, the game submits the description on initial upload and the preview on updates. Prepare later description edits separately for the owner. Use gallery images or GIFs and a YouTube link for Workshop video. Recheck limits during release preparation.
