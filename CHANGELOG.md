# Changelog

## Unreleased

### Added

- Added the RimWorld 1.7 mod scaffold, with Harmony and Planetsmith declared as required dependencies.
- Added .NET 10 builds for the runtime and separate Pickle steps, plus a main-menu startup smoke test.
- Added a map-free internal reader for Planetsmith tile climate, with per-field availability and static caching tied to the active world.
- Added a Local Weather diagnostics section to the selected tile's Terrain tab in developer mode.

### Verified · 13 December 2026

- Both Release projects built with zero warnings and errors. The runtime output contained only `LocalWeather.dll`.
- On RimWorld 1.7.5028 rev893 with Core, Harmony and Planetsmith 2.0.1, Local Weather initialized once and introduced no startup errors. The Pickle smoke passed 1 of 1 scenarios.
- Task 02 passed both windowed Pickle scenarios. The reader matched Planetsmith's values through generation, save/load and a world switch. The Terrain tab added diagnostic rows only with developer mode enabled.
