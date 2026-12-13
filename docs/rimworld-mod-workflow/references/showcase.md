# RimWorld showcase capture

Agree on the shots, intended speed, settings and start/end beats before recording. Use the capture branch and test steps. Keep the capture work directory ignored. Establish one clip, inspect it and then run the rest.

| Method | Use when | Important details |
|---|---|---|
| In-game frames | Still shots and deterministic motion | Pause, step simulation and capture after drawing completes. |
| Screen recording | Live AI, work and mod interactions | Use Pickle watch mode, a visible game window and a bounded ffmpeg recording. |

## Stage and frame

- Let the actual gameplay mechanic choose jobs and actions. Disable work and stop jobs on the starting colonists if they might interfere. Check the cast can do the required work. Clear unwanted floors, zones, snow and animals, place the camera with end-of-action margins and check lighting. Log settings that affect the action, including compatibility mods' speed multipliers. Restore temporary settings, camera and preferences in cleanup.
- Screenshot mode hides the HUD. Clear selection separately, check pawn labels and hide the game's cursor as needed. A temporary Harmony patch to suppress labels belongs in the steps DLL. After positioning the camera and adjusting zoom, allow frames for the camera driver's update and check the visible rectangle.
- In deterministic capture, call `DoSingleTick` twice per frame for normal-speed playback at 30 fps. Capture after `WaitForEndOfFrame` and destroy the temporary texture after encoding. Paused visual interpolation may need explicit draw-position and rotation updates.

## Record live

- On macOS, check Screen Recording permission and use a short preflight to verify ffmpeg's AVFoundation display index and crop. Get the visible window bounds in points and multiply by the selected display's backing scale. Check the drawable size reported by the game and crop out the title bar. Verify the arithmetic on the actual display before recording.
- Warn the owner how long the game needs the foreground. Keep it uncovered and avoid switching apps or running desktop automation during the take. For recording launched with `open -W -n -a RimWorld.app --args ...`, use the Pickle report for the game verdict.
- A shared marker directory can coordinate the game and ffmpeg. The step writes a start marker and waits for a recording acknowledgment before unpausing. At the end beat, the step requests a stop and waits for completion. Bound each wait. Stop ffmpeg cleanly with `q`, and clean up the exact game and recorder processes started by this run. Restore the test profile and temporary settings after interruption as well as success.

## Review and hand off

- Tile frames across the whole clip and inspect the key beats at finer intervals. Check the intended actors, action and speed, start and end framing, labels, cursor, and any outside window or private material. Read the Pickle summary and game log. Remove private frames before handing over media and tell the owner if any were captured.
- Export an MP4 master, and for Workshop gallery use a still or GIF with the action trimmed to fit the size budget. Use H.264, `yuv420p` and `+faststart` for portable MP4 playback. A 12 fps palette-based GIF is a starting point. Reduce clip length or width to fit. Report duration, resolution and size and show a still or frame contact sheet when helpful.

The imported Claude references can provide deeper, version-specific recipes when available at `~/.claude/skills/rimworld-media-capture/`. See its four guides for frame capture, screen capture (including `scripts/window_bounds.swift`), scene staging and encoding. Check compatibility-mod hooks against the installed versions before reuse.
