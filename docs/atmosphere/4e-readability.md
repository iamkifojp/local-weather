# 4E · Can you follow a colonist through a storm?

Proposed 29 December 2026 by Codex. **Awaiting owner approval.** Antigravity takes the visual review. Another harness can use the same evidence and criteria.

## Entry check

Clear through `44f216d`. The owner approved [4D](4d-clouds-shadows.md). Its final scenario passed 1/1 in `pickle-u0vp08bj`. The shared checkbox fix passed its Tier 0 Release build. Live and regression checks were skipped per Tier 0. GitHub showed no open PRs and no statuses on the tracked remote commit. Local changes are unpushed.

Earlier accepted misses and deferrals stand, including 4A and 4B speed and memory, the 4C rain fade, world clouds in 5D and planet calibration in 6C. During ordinary observations, note any repeat of the 674 ms tick and any available memory readings alongside 4D’s 98.6–112.6 MiB range.

## Review

Start with the original frames in `.local/atmosphere/4d/looks/` and the matching reports. List what they show and which views are missing. Judge motion at playback speed. A weather label or a passing scenario alone cannot establish visibility.

| View | What to look for | Pass when |
|---|---|---|
| Thunderstorm and typhoon | At normal zoom and fully zoomed out, follow the same moving colonist past a doorway and an outdoor item. Compare a matched view with storm colors off. | The reviewer can follow the pawn without selecting it and identify the doorway and item wherever they are visible in the comparison. |
| Dusk | Watch patchy shadows continuously as sky glow falls through 60% to 30%. Keep the camera fixed. | Shadows fade smoothly, disappear by 30% and stay absent at night. |
| Squall and extreme desert | Watch a squall and Odyssey’s orange sandstorm in motion. Compare the orange storm with the ordinary dust storm. | Wind drives rain consistently, the two dust looks are distinct and the ground stays readable. |
| Speed and comfort | Watch two uninterrupted minutes of moving shadows at normal speed, then 30 seconds at 3×. Include heavy rain or snow at 3× and a pause. | No visible jumps, frozen extra layers during play or drift while paused. The owner judges whether the motion distracts from play. |
| Other visual mods | Compare one available RimWorld 1.7 weather or lighting mod off and on at the same place, time and zoom. Record its name and version. | No doubled streaks, disappearing rain, broken shadows or new errors. If no suitable mod is installed, report the gap for an owner decision. |

## Evidence and decision

After approval, fill only missing views in windowed RimWorld using the local Mod link and an isolated profile. Use the 4D storm, rain and cloud scenarios as references. Check that the chosen hours actually produce each event before filming. Keep new checks scoped to the missing views. Use the [standard colony](../DEVELOPMENT.md#standard-colony) where a base is needed.

Save raw evidence under `.local/atmosphere/4e/`. Record versions, load order, seed, tile, hour, zoom, speed, run ID and clip timestamps for each verdict. Mark each row pass, fail or unseen. Give the owner the shortest clips that show each finding and flag any new errors. Leave visual tuning for a separate decision.

Close after owner review of visibility and comfort, with failures resolved and any remaining gaps explicitly accepted. Hand lightning fires, turbine output, crop and solar dimming, and heavy snow from 2 mm/h to Codex in 4F. Review the 4E diff and check the phase gate before starting 4F.
