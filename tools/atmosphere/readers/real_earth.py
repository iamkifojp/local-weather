# SPDX-License-Identifier: GPL-3.0-or-later
"""Read the installed Real Earth 1.7 preset. See docs/atmosphere/1b-real-earth.md."""
from __future__ import annotations

import base64
import hashlib
from pathlib import Path
import xml.etree.ElementTree as ET
import zlib

import numpy as np

from ..contract import WorldInput
from .planetsmith_tsv import compute_sha256

N = 590_492
DEFAULT_PRESET = Path.home() / (
    "Library/Application Support/Steam/steamapps/workshop/content/294100/"
    "3855647317/Worldbuilder/Real Earth"
)
GRID = Path(".local/11g-typhoon/full-local-weather-11-dev.tsv")
TERRAIN = {
    "tileBiome": "<u2", "tileElevation": "<u2", "tileTemperature": "<u2",
    "tileRainfall": "<u2", "tileHilliness": "u1", "tileSwampiness": "u1",
    "tilePollution": "<u2", "tileFeature": "<u2", "tileRiverDistances": "u1",
}
CLIMATE = {"seasonalAmplitude": "<u2", "dailyAmplitude": "<u2",
           "biomes": "u1", "stones": "3u1"}


def _decode(root, field, dtype, count=N):
    text = root.findtext(field + "Deflate")
    if not text:
        raise ValueError(f"Missing {field}")
    compressed = base64.b64decode("".join(text.split()), validate=True)
    inflater = zlib.decompressobj(-15)
    data = inflater.decompress(compressed, N * np.dtype(dtype).itemsize + 1)
    if not inflater.eof or inflater.unused_data:
        raise ValueError(f"Invalid or oversized {field} stream")
    values = np.frombuffer(data, dtype=dtype)
    if count is not None and len(values) != count:
        raise ValueError(f"{field}: expected {count}, got {len(values)}")
    return values


def _short_hash(name):
    # RimWorld 1.7 GenText.StableStringHash and ShortHashGiver, signed remainder.
    h = 23
    for c in name:
        h = (31 * h + ord(c)) & 0xffffffff
    if h >= 2**31:
        h -= 2**32
    return ((abs(h) % 65535) * (-1 if h < 0 else 1)) & 0xffff


def _coordinates(path):
    with path.open() as f:
        for _ in range(3):
            next(f)
        if next(f).split()[:3] != ["id", "lon", "lat"]:
            raise ValueError("Expected full export with id, lon, lat")
        rows = np.loadtxt(f, delimiter="\t", usecols=(0, 1, 2))
    rows = rows[rows[:, 0].argsort()]
    if not np.array_equal(rows[:, 0], np.arange(N)):
        raise ValueError("Grid IDs must cover 0..590491 exactly once")
    lon, lat = rows[:, 1], rows[:, 2]
    if not np.all((np.abs(lon) <= 180) & (np.abs(lat) <= 90)):
        raise ValueError("Invalid grid coordinates")
    return lon, lat


def _amplitude(raw):
    return np.where(raw == 65535, np.nan, raw / 100.0)


def _seasonal(mean, raw, lat):
    # Planetsmith SeasonalityPass at zero continentality, the convention 1A was built on.
    # RimWorld's own curve ignores the sea's moderation and overheats summer oceans.
    fallback = 3 + 19 * np.abs(lat) / 90
    amp = np.where(np.isnan(raw), fallback, raw)
    return mean - amp, mean + amp


def _alignment(lon, lat, biome, elevation, temp, climate):
    # Central angle on the sphere. Town records supply independent tile indices.
    def distance(x, y):
        return np.degrees(2 * np.arcsin(np.sqrt(np.clip(
            np.sin(np.radians(lat - y) / 2)**2 +
            np.cos(np.radians(lat)) * np.cos(np.radians(y)) *
            np.sin(np.radians(lon - x) / 2)**2, 0, 1))))

    towns = {}
    for node in climate.findall("towns/li"):
        tile, _, region, name = node.text.split(" ", 3)
        towns[region, name] = int(tile)
    checks = []
    for region, name, x, y in [
        ("japan", "Tokyo", 139.69, 35.68), ("australia", "Sydney", 151.21, -33.87),
        ("plata", "Buenos Aires", -58.38, -34.60), ("britain", "London", -.13, 51.51),
    ]:
        i = towns[region, name]
        if not 0 <= i < N or distance(x, y)[i] > 1:
            raise ValueError(f"Town alignment failed at {name}")
        checks.append((name, i, "land"))
    for name, x, y, kind in [
        ("Sahara", 15, 23, "land"), ("Amazon", -63, -5, "land"),
        ("Pacific", -150, 0, "ocean"), ("Indian Ocean", 80, -25, "ocean"),
        ("Tibet", 86, 32, "mountain"), ("Andes", -68, -22, "mountain"),
    ]:
        d = distance(x, y)
        i = int(d.argmin())
        if d[i] > .5:
            raise ValueError(f"No tile near {name}")
        checks.append((name, i, kind))
    results = []
    for name, i, kind in checks:
        land = biome[i] not in ("Ocean", "Lake", "SeaIce")
        if (kind == "ocean" and (biome[i] != "Ocean" or elevation[i] >= 0)
                or kind != "ocean" and not land
                or kind == "mountain" and elevation[i] < 3000):
            raise ValueError(f"Terrain mismatch at {name}, tile {i}")
        results.append(dict(place=name, tile=i, lon=float(lon[i]), lat=float(lat[i]),
                            biome=str(biome[i]), elevation_m=int(elevation[i])))
    ocean = biome == "Ocean"
    expected = 27 * np.cos(np.radians(lat[ocean]))**1.6 - 2
    err = float(np.max(np.abs(temp[ocean] - expected)))
    if err > .051:  # 0.1 °C storage and 0.001° exported coordinates
        raise ValueError(f"Ocean temperature / latitude mismatch: {err} °C")
    return results, err


def read_real_earth(preset=DEFAULT_PRESET, grid_path=GRID):
    """Return WorldInput, audit metadata and separate non-predictor arrays."""
    preset, grid_path = Path(preset), Path(grid_path)
    if "parity-beta" in str(grid_path.resolve()).lower():
        raise ValueError("Reserved world")
    files = [preset / name for name in ("Preset.xml", "TerrainData.xml", "RealEarthClimate.xml")]
    info, terrain, climate = (ET.parse(p).getroot() for p in files)
    if (info.findtext("name") != "Real Earth" or info.findtext("saveTerrain") != "True"
            or float(info.findtext("worldInfo/planetCoverage")) != 1
            or int(climate.findtext("tilesCount")) != N):
        raise ValueError("Expected the full Real Earth terrain and climate preset")
    lon, lat = _coordinates(grid_path)
    arrays = {k: _decode(terrain, k, dt) for k, dt in TERRAIN.items()}
    arrays.update({k: _decode(climate, k, dt) for k, dt in CLIMATE.items()})
    for prefix in ("tileRiver", "tileRoad"):
        origins = _decode(terrain, prefix + "Origins", "<i4", None)
        if np.any((origins < 0) | (origins >= N)):
            raise ValueError(f"{prefix} origin out of range")
        arrays[prefix + "Origins"] = origins
        for suffix, dt in [("Adjacency", "u1"), ("Def", "<u2")]:
            arrays[prefix + suffix] = _decode(terrain, prefix + suffix, dt, len(origins))

    names = [a.text for a in info.findall("biomes/li")]
    lookup = {_short_hash(name): name for name in names}
    codes, indices = np.unique(arrays["tileBiome"], return_inverse=True)
    if len(lookup) != len(names) or not set(codes) <= lookup.keys():
        raise ValueError("Ambiguous or unknown core biome short hash")
    biome = np.array([lookup[c] for c in codes])[indices]
    ocean = biome == "Ocean"
    other = (biome == "Lake") | (biome == "SeaIce")
    land = ~(ocean | other)
    elevation = arrays["tileElevation"].astype(float) - 8192
    mean = arrays["tileTemperature"] / 10.0 - 300
    seasonal = _amplitude(arrays["seasonalAmplitude"])
    daily = _amplitude(arrays["dailyAmplitude"])
    missing = ocean | (biome == "Lake")
    if any(not np.array_equal(np.isnan(a), missing) for a in (seasonal, daily)):
        raise ValueError("Unexpected amplitude gaps outside ocean/lake convention")
    winter, summer = _seasonal(mean, seasonal, lat)
    spots, error = _alignment(lon, lat, biome, elevation, mean, climate)
    hashes = {p.name: compute_sha256(p) for p in [*files, grid_path]}
    digest = hashlib.sha256("".join(hashes.values()).encode()).hexdigest()
    provenance = {}

    def field(name, status, units, valid=N, total=N):
        provenance[name] = dict(status=status, units=units, valid_count=int(valid),
                                missing_count=int(total - valid))

    for name, unit in [("tile_ids", "index"), ("lon_deg", "°E"), ("lat_deg", "°N"),
                       ("biome_names", "defName"), ("elevation_m", "m"),
                       ("mean_temp_c", "°C"), ("rainfall_mm", "mm/year")]:
        field(name, "supplied", unit)
    for name in ("is_land", "is_ocean", "is_other_water"):
        field(name, "derived", "bool")
    for name in ("seasonal_amplitude_c", "daily_amplitude_c"):
        field(name, "supplied", "°C", (~missing).sum())
    for name in ("winter_temp_c", "summer_temp_c"):
        field(name, "derived", "°C")
        provenance[name]["estimated_amplitude_count"] = int(missing.sum())
    field("belt_lat_deg", "estimated", "°")
    for side in ("north", "south"):
        field("storm_track_" + side, "estimated", "°", 360, 360)
    for name in ("continentality", "aridity_moisture", "monsoon_strength", "coastal_anomaly"):
        field(name, "unavailable", None, 0)
    world = WorldInput(
        source_name="primor.realearth", world_id="Real Earth", input_path=str(preset),
        input_sha256=digest, seed=None, average_tile_span_deg=None,
        tile_ids=np.arange(N), lon_deg=lon, lat_deg=lat, is_land=land, is_ocean=ocean,
        is_other_water=other, elevation_m=elevation, winter_temp_c=winter, summer_temp_c=summer,
        belt_lat_deg=lat.copy(), storm_track_north=np.zeros(360), storm_track_south=np.zeros(360),
        biome_names=biome.tolist(), field_provenance=provenance,
    )
    world.validate()
    audit = dict(hashes=hashes, fields=provenance, spot_checks=spots, ocean_max_error_c=error,
                 array_shapes={k: list(v.shape) for k, v in arrays.items()},
                 biome_counts={lookup[c]: int((arrays["tileBiome"] == c).sum()) for c in codes},
                 elevation_floor_count=int((elevation == -8192).sum()))
    reference = dict(mean_temp_c=mean, seasonal_amplitude_c=seasonal, daily_amplitude_c=daily,
                     rainfall_mm=arrays["tileRainfall"], estimated_amplitude=missing)
    return world, audit, reference
