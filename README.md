# Local Weather

An addon mod for [Planetsmith](https://github.com/aspctt/planetsmith) ([Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615)) for **RimWorld 1.7**.

Every place has its own weather. Planetsmith generates your planet's climate—monsoons, ocean currents, wind belts, and rain shadows—and Local Weather translates those fields into regional storms, fog, wind, and temperature patterns without altering biomes, annual rainfall, or settlement placement.

## Features

- **Typhoons** that form over open seas warmer than 26°C, intensify over warm water, track across the planet on the world map, weaken over land and cooler seas, and develop a calm eye when strong.
- **Monsoons** with wetter summers, drier winters, and multi-day rain spells.
- **Thunderstorms and inland squall lines** on warm, humid afternoons and summer evenings, with constrained vanilla tornadoes in severe squalls and typhoons (avoiding mountains).
- **Passing fronts, snow, and blizzards** — heavy inland snow, plus blizzards when **Odyssey** is active.
- **Rain shadows and dry lands** with long clear spells, dry lightning, and dust storms when **Odyssey** is active.
- **Coastal fog and temperature swings** — cold ocean currents favor fog; dry continental interiors have wider day–night swings, bigger day-to-day shifts, and stronger heat waves and cold snaps.
- **Local wind for turbines** driven by planetary wind belts, upwind open sea, and monsoons, affecting wind turbine output.
- **Weather tab** with a 12-month climograph, rain/snow/wind/storm outlook, and pinned site comparison.
- **Site filter integration** for **Rim Embark** and **Landing Tile Filter**.
- **Configurable presets** (`Gentle`, `Balanced`, `Realistic`, `Extreme`, `API only`, and `Custom`) with independent toggles per system.
- **Per-save weather** in the 1.2 developer build. [Existing colonies keep 1.1](docs/COMPATIBILITY.md#save-safety--lifecycle) until you switch. Active typhoons remember recent rain for river floods.
- A [public API (v1)](docs/API.md) for other mods.

Features marked **Odyssey** (blizzards, dust storms, torrential rain, river floods, and gravship tracking) are optional and require the Odyssey DLC.

## Requirements & Load Order

- **RimWorld 1.7** (Waylith / .NET 10)
- [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (`brrainz.harmony`)
- [Planetsmith](https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615) (`aspctt.planetsmith`)
- Local Weather (`iamkifojp.localweather`)

RimWorld 1.6 is not supported.

## Building from Source

Requires the **.NET 10 SDK** and local RimWorld 1.7, Harmony, and Planetsmith assemblies.

```bash
# Build the runtime mod assembly (outputs Mod/1.7/Assemblies/LocalWeather.dll)
dotnet build src/LocalWeather.csproj -c Release

# Run the game-free climate unit tests
dotnet run --project tests/Climate.Tests/LocalWeather.Climate.Tests.csproj -c Release
```

[Directory.Build.props](Directory.Build.props) resolves default paths on macOS and Windows. It uses a sibling `../planetsmith/Mod/1.7/Assemblies/Planetsmith.dll` when present, and otherwise falls back to the Steam Workshop copy (`3773634615/1.7/Assemblies`).

You can override any path via MSBuild properties:

- `-p:SteamAppsDir=...`
- `-p:RimWorld17Dir=...`
- `-p:WorkshopDir=...`
- `-p:HarmonyDir=...`
- `-p:PlanetsmithDir=...`
- `-p:PickleDir=...`

On macOS with Homebrew keg-only `.NET 10`, use `/opt/homebrew/opt/dotnet@10/bin/dotnet`.

## Documentation

- [Public API (v1)](docs/API.md)
- [Compatibility & Save Safety](docs/COMPATIBILITY.md)
- [Development Setup](docs/DEVELOPMENT.md)
- [Changelog](CHANGELOG.md)

## Credits & Disclosure

- Built for [Planetsmith](https://github.com/aspctt/planetsmith) by `aspctt` (GPL-3.0-or-later).
- Local Weather was developed with AI-assisted code and artwork.

## License

Copyright (C) 2026 iamkifojp.

Local Weather is free software licensed under the **GNU General Public License v3.0 or later** (`GPL-3.0-or-later`). See [LICENSE](LICENSE) and [Mod/NOTICE.txt](Mod/NOTICE.txt) for details.
