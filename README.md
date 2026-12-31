# Local Weather

An addon mod for [Planetsmith](https://github.com/aspctt/planetsmith) ([Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615)) for **RimWorld 1.7**.

Local Weather simulates the wind and clouds of the whole planet. Weather systems form and travel on their own, and each colony receives the conditions that pass over it. Biomes, annual rainfall and settlements stay as Planetsmith made them.

The features below describe 1.2 weather. Existing saves [keep 1.1 weather](docs/COMPATIBILITY.md#save-safety--lifecycle) until you switch them, and new games still start with 1.1 while 1.2 is in testing.

## Features

- **Planetary wind** calculated from the planet's own land, sea, mountains and seasonal temperatures, with shelter from nearby hills.
- **Fronts** that bring thickening cloud, long rain or snow, and a shift in the wind.
- **Winter storms** with fronts on the world map, early signs, an alert and, in the coldest places, blizzards.
- **Typhoons** that form over warm sea, follow the planet's winds and weaken over land or cold water. Their number and strength can be changed.
- **Storm wind damage** to exposed buildings, crops and trees, with shelter behind rock, walls and mature trees.
- **Wind turbines** that follow the local wind speed and direction.
- **Sky Panel and cloud shadows** that show the wind, ten cloud types and any danger over the colony.
- **Weather tab** with a year of temperature, rain, snow, wind and storms, and pinned site comparison.
- **Site filters** for **Rim Embark** and **Landing Tile Filter**, from a quick estimate of each site.
- A [public API (v1)](docs/API.md) for other mods.

**Odyssey** is optional and adds dust storms, river floods and gravships. **Real Earth (Worldbuilder)** is optional and [runs 1.2 weather](docs/atmosphere/6h-real-earth-loader.md).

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
