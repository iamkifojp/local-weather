# Stage 1B · Real Earth input adapter

25 December 2026 · Codex · Reviewed by Claude Code, ocean seasons corrected · Passed for offline comparison

All 590,492 tile IDs aligned. The [reader](../../tools/atmosphere/readers/real_earth.py) supplies the frozen [1A contract](1a-planetsmith-baseline.md) with no unresolved required fields. The main uncertainty is the open-ocean seasonal cycle. Treat this as a temperature-driven experiment and use independent wind and pressure observations for 1C.

## Reproduce

Run from the repository root with Python 3.14.8 and NumPy 2.5.5 (review machine macOS 27.3 arm64). Use the installed [Real Earth preset](https://steamcommunity.com/sharedfiles/filedetails/?id=3855647317) and the existing full 11-dev export.

```sh
python3 -m unittest -v tools.atmosphere.test_real_earth
python3 -m tools.atmosphere.run_1b
```

The [converter](../../tools/atmosphere/run_1b.py) defaults to the Mac Steam library, Workshop 294100/3855647317, under `Worldbuilder/Real Earth`. Use `--preset "/path/to/Worldbuilder/Real Earth"` for another installation. It reads `.local/11g-typhoon/full-local-weather-11-dev.tsv` for grid coordinates and a separate input comparison. No procedural climate, mask, belt or track is transferred to Earth.

Generated files stay under ignored `.local/atmosphere/1b/`. The manifest records source and code hashes, array shapes, sample locations, field coverage, input distributions, settings and output hashes. `inputs.npz` holds the contract arrays. `reference.npz` contains tile IDs, native mean, both raw amplitudes in °C, rain and the estimated-amplitude mask. For 1C use `world, audit, reference = read_real_earth()` from `tools.atmosphere.readers.real_earth` and pass only `world` to `prepare_grid`. Mean and seasonal amplitude already drive the model through the seasonal endpoints. They cannot independently validate it.

| Source | SHA-256 |
|---|---|
| Preset.xml | `e27e3a20b67677e8fdc0849e1416313f76a50f235382bdbb782c7b1f31e2cb83` |
| TerrainData.xml | `c7c2ada961f5cb84188bba56ed2a0ffc213c7d253dc3b1fc8e54b99859086264` |
| RealEarthClimate.xml | `784ea52213e50b5a0cdae9bb1eba86f69a76fabd32d5f1bc14eaf81945b6beea` |
| 11-dev grid | `2a9886d42cdaa6139a6f1eb3e32ba8a36f31e11445a3826242c1e76fbb5f6bee` |

## Field provenance and coverage

Checked the [generator](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/tools/build_preset.py#L2095-L2144) and [climate reader](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/mod/Source/RealEarth.cs#L269-L278) against the installed XML. Streams are base64-encoded raw DEFLATE. Numeric words below are unsigned little-endian 16-bit values. Counts describe encoded or derived availability, not observational coverage.

| Field | Valid | Missing | Origin and conversion |
|---|---:|---:|---|
| Tile ID, longitude, latitude, each | 590,492 | 0 | Array offset joined to sorted TSV IDs 0–590491. Degrees east and north, rounded to 0.001°. |
| Core biome and three masks, each | 590,492 | 0 | All 14 short hashes matched preset names using RimWorld 1.7 GenText and ShortHashGiver. Ocean separate from Lake and SeaIce. IceSheet is land. Optional biome overrides excluded. |
| Elevation | 590,492 | 0 | Stored word minus 8192 m. 103 ocean tiles reach the encoding floor of −8192 m. Lakes can sit above sea level. |
| Annual mean air temperature | 590,492 | 0 | Word / 10 − 300 °C. WorldClim BIO1 on land, latitude proxy on ocean, −14 °C on sea ice. |
| Annual rainfall | 590,492 | 0 | mm/year, reference only. Ocean zero is a placeholder, sea ice 150 mm is assigned. Exclude both from climate scoring. |
| Seasonal amplitude | 181,117 | 409,375 | Word / 100 °C, 65535 missing. Generator uses half the BIO5–BIO6 difference on land, 15 °C on sea ice. |
| Daily amplitude | 181,117 | 409,375 | Same encoding. Half BIO2 on land, 3 °C on sea ice. Preserve missing values as NaN. No daily multiplier. |
| Local winter and summer, each | 590,492 | 0 | Mean minus and plus seasonal amplitude. The model handles hemisphere sign and lag. Includes 409,375 estimated amplitudes. |
| Belt latitude | 590,492 | 0 | All estimated as geographic latitude. |
| North and south track, each | 360 | 0 | All estimated as 0° displacement at one-degree longitude intervals. |
| Continentality, moisture index, monsoon strength, coastal anomaly, each | 0 | 590,492 | Unavailable and optional. No rainfall-to-moisture conversion. |

The [generator](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/tools/build_preset.py#L1890-L1902) uses a wider temperature span than seasonal monthly means. Some coastal pixels and dry lake values are filled from neighbors. Both amplitude gaps match exactly the 408,457 ocean and 918 lake tiles. For these the [seasonal patch](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/mod/Source/RealEarth.cs#L581-L590) leaves the game's result in place. The reader instead estimates amplitude as 3 + 19 × |latitude| / 90 °C, [Planetsmith's seasonal rule](https://github.com/aspctt/planetsmith/blob/bfeb7170ea2f12d549889dda9b60cb5241dbd32e/src/Generation/Passes/SeasonalityPass.cs) at zero continentality and default settings. It reproduces every 11-dev ocean tile within 0.02 °C, so both providers now share the ocean convention behind the 1A model. It was not fitted to Earth observations and remains a high-uncertainty proxy.

The zero tracks keep the baseline's seasonal belt migration while removing longitude-dependent bends. The grid metadata value `storm_track_exact` means direct evaluation of the supplied arrays. Both tracks are synthetic, and their actual displacement is unknown. No Earth wind observations were used to infer them.

## Alignment checks

The [generator indexes dense tile IDs](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/tools/build_preset.py#L72-L81). All 590,492 sorted IDs and coordinate pairs matched the 1A reader exactly. All nine terrain and four climate tile arrays had 590,492 entries each, including three stone bytes per tile. River and road origins, adjacency and definition arrays matched within each group (29,461 and 10,519 records respectively). All origins were in range.

Four town IDs from the preset had to fall on land within 1° of their city. Six independent geographic targets required a nearest tile within 0.5° with the expected mask, negative depth for ocean and elevation ≥3,000 m for mountains. All ten passed.

| Location | Tile | Longitude | Latitude | Core biome | m |
|---|---:|---:|---:|---|---:|
| Tokyo | 71044 | 139.948 | 35.711 | TemperateSwamp | 13 |
| Sydney | 87853 | 151.199 | −33.724 | TemperateForest | 89 |
| Buenos Aires | 470931 | −58.582 | −34.570 | TemperateForest | 21 |
| London | 207685 | −0.240 | 51.541 | TemperateSwamp | 43 |
| Sahara | 284705 | 14.975 | 22.864 | ExtremeDesert | 764 |
| Amazon | 169034 | −63.103 | −4.999 | TropicalSwamp | 51 |
| Pacific | 1959 | −150.041 | 0.000 | Ocean | −3889 |
| Indian Ocean | 408222 | 80.042 | −24.990 | Ocean | −3954 |
| Tibet | 414536 | 85.948 | 32.137 | AridShrubland | 4769 |
| Andes | 375046 | −67.866 | −21.925 | AridShrubland | 4739 |

All open-ocean means matched the [air-temperature proxy](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/tools/build_preset.py#L1703-L1705) of 27 × cos(latitude)^1.6 − 2 °C within 0.051 °C, allowing for temperature and coordinate rounding. Maximum error was 0.05021 °C. The formula supplies no independent evidence about sea-surface temperatures or currents.

## Comparison and handoff

Medians use individual tiles within each provider's own mask. These are input distributions across different geographies.

| World | Mask | Tiles | Elevation m | Winter °C | Summer °C | Seasonal amplitude °C |
|---|---|---:|---:|---:|---:|---:|
| 11-dev | Land | 384,184 | 421 | −3.25 | 26.17 | 14.54 |
| Earth | Land | 171,893 | 418 | −0.50 | 29.76 | 15.36 |
| 11-dev | Ocean | 199,978 | −171 | 12.61 | 28.66 | 7.97 |
| Earth | Ocean | 408,457 | −4129 | 11.34 | 28.55 | 8.86 |
| 11-dev | Other water | 6,330 | −40 | −37.16 | 13.56 | 18.65 |
| Earth | Other water | 10,142 | −1787 | −29.00 | 1.00 | 15.00 |

**Review correction.** The first version used RimWorld's latitude curve for ocean and lake seasons. It ignores the sea's moderation and weakened or reversed the land–sea contrast. Temperatures below are sea-level values from the prepared grid with the frozen seasonal lags. No wind was evaluated. Coastal cells hold more than 5% each of land and ocean.

| Check | RimWorld curve | Planetsmith rule | 11-dev |
|---|---:|---:|---:|
| East Asia land minus northwest Pacific, day 20 | +3.3 °C | +8.0 °C | n/a |
| Same, day 50 | −9.6 °C | −14.3 °C | n/a |
| Coastal cells with warmer water, day 20, 30–45°N | 58% | 1% | 4% |
| Same, 45–60°N | 98% | 70% | 0% |

East Asia is land at 28–45°N, 105–122°E. Northwest Pacific is ocean at 28–45°N, 145–170°E.

**Limits for 1C.** On day 20 water is still warmer than land along most coasts at 45–60°N. Treat summer contrasts there as an input limitation before blaming the model. Land seasons span winter nights to summer afternoons, with a median amplitude of 15.4 °C against about 9.3 °C after subtracting the daily part. Earth's deeper bathymetry can also increase the frozen model's within-cell elevation spread and surface drag. Retain these effects in the first unchanged run and distinguish them from errors in circulation. Do not add a second coastal temperature adjustment.

Three synthetic checks passed for decoding, local seasons and biome hashes. The frozen grid produced finite inputs in 10,332 populated cells plus 36 filled cells. Contract and model files match `0fb0ab1`, and the serialized ModelConfig matches 1A exactly. No wind calculation, Earth fitting, live compatibility check, game launch or reserved-world access in 1B. Next is 1C with independent seasonal observations.

## Source credits

The installed `LICENSE.txt` identifies primor, 2026, MIT for Real Earth. Its `Credits.txt` and [upstream data credits](https://github.com/pprimor/rimworld-earth/blob/ef0c3edf3bec3b0dd60377dad73496bf4aff3f76/README.md#data) retain separate terms. Derived inputs include NOAA ETOPO1 (Amante and Eakins, 2009) and Natural Earth, public domain. WorldClim (Fick and Hijmans, 2017), Köppen-Geiger (Beck et al., 2023), RESOLVE (Dinerstein et al., 2017), GLWD v2 (Lehner et al., 2025) and GeoNames use CC BY 4.0. Sea ice uses NSIDC Sea Ice Index v4, doi:10.7265/a98x-0f50. GLiM (Hartmann and Moosdorf, 2012) uses CC BY 3.0. Stone data was length-checked only. No preset data files or converted arrays are tracked.
