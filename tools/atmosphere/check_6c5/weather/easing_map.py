# SPDX-License-Identifier: GPL-3.0-or-later
"""Draw the sea and typhoon tracks of one extreme world before and after easing."""
import struct
import zlib
from pathlib import Path
import numpy as np

SOURCE = Path(".local/atmosphere/6c5/weather/easing/parity-beta-earth40-all.grid")
TARGET = Path("docs/atmosphere/6c5/easing/extreme-world.png")
SCALE, GAP = 5, 12


def shade(v, low, high, stops):
    x = np.clip((v - low) / (high - low), 0, 1) * (len(stops) - 1)
    i = np.minimum(x.astype(int), len(stops) - 2)
    s = np.array(stops, float)
    return s[i] + (x - i)[..., None] * (s[i + 1] - s[i])


def main():
    land, before, after, tracks, eased = np.fromfile(SOURCE, "<f8").reshape(5, 72, 144)
    heat = [(20, 30, 90), (40, 130, 200), (230, 235, 200), (240, 140, 40), (150, 10, 20)]
    change = [(30, 60, 160), (150, 190, 230), (245, 245, 245)]
    storm = [(245, 247, 250), (250, 200, 90), (210, 60, 40), (70, 0, 60)]
    top = np.percentile(tracks, 99.5)
    rows = []
    # Left before, right after. The last row is the change in the sea, then land for orientation.
    for pair in ([shade(before, -10, 42, heat), shade(after, -10, 42, heat)],
                 [shade(tracks, 0, top, storm), shade(eased, 0, top, storm)],
                 [shade(after - before, (after - before).min(), 0, change), shade(land, 0, 1, [(225, 235, 245), (120, 120, 110)])]):
        panels = []
        for p in pair:
            p = np.where((land > .5)[..., None], .35 * p + .65 * 120, p)
            panels.append(np.kron(p[::-1], np.ones((SCALE, SCALE, 1))))
        rows.append(np.concatenate([panels[0], np.full((72 * SCALE, GAP, 3), 255.), panels[1]], 1))
    gap = np.full((GAP, rows[0].shape[1], 3), 255.)
    image = np.concatenate([rows[0], gap, rows[1], gap, rows[2]]).astype(np.uint8)
    h, w, _ = image.shape

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    raw = b"".join(b"\0" + row.tobytes() for row in image)
    TARGET.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", w, h, 8, 2, 0, 0, 0)) +
                       chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))
    d = after - before
    sea = land < .5
    print("change", d[sea].min(), d[sea].max())
    for i in range(36, 60):
        m = sea[i]
        print(-88.75 + 2.5 * i, m.sum(), round(before[i][m].mean(), 2), round(after[i][m].mean(), 2))
    print("track share by 10 deg band before/after")
    for v in (tracks, eased):
        print(np.round(100 * v.reshape(18, 4, 144).sum((1, 2)) / v.sum(), 1))


if __name__ == "__main__":
    main()
