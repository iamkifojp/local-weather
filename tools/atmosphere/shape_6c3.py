# SPDX-License-Identifier: GPL-3.0-or-later
"""How ERA5's surface wind departures travel, fade and vary by latitude. Uses the 2018 fields saved in 6C-2."""
import numpy as np
from .layers_6c2 import STEPS, era, seasonal


def main():
    field, lat, lon = era()
    dev = [f - seasonal(f.reshape(1, STEPS, -1), STEPS).reshape(f.shape) for f in field[:2]]
    s = dev[0]
    print("lat | RMS surface, 850 | peak shift, deg longitude east, and its correlation after 12, 24, 48 h | same place 24, 48 h")
    for i in range(len(lat)):
        if abs(lat[i]) > 80:
            continue
        a, power, row = s[:, i], (abs(s[:, i]) ** 2).mean(), []
        for q in (2, 4, 8):
            c = np.array([(a[q:] * np.roll(a[:-q], k, 1).conj()).real.mean() / power for k in range(-8, 9)])
            k = int(np.argmax(c))
            j = np.clip(k, 1, 15)
            bend = c[j - 1] - 2 * c[j] + c[j + 1]
            row += [round((j - 8 + .5 * (c[j - 1] - c[j + 1]) / bend) * 5.625, 1), round(c[k], 2)]
        still = [round((a[q:] * a[:-q].conj()).real.mean() / power, 2) for q in (4, 8)]
        print(f"{lat[i]:6.1f} | {power ** .5:.2f} {(abs(dev[1][:, i]) ** 2).mean() ** .5:.2f} |", *row, "|", *still)


if __name__ == "__main__":
    main()
