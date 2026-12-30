# SPDX-License-Identifier: GPL-3.0-or-later
"""Build an offline-only AtmosphereWorld constructor for paired ocean inputs."""
from pathlib import Path

from .score import OUT


def main():
    source = Path("src/Climate/AtmosphereWorld.cs").read_text()
    hook = "    private AtmosphereWorld(AtmosphereWorld planet)"
    if source.count(hook) != 1:
        raise ValueError("AtmosphereWorld constructor moved")
    constructor = """    // The two trial worlds share the same storm catalogue.
    internal AtmosphereWorld(AtmosphereWinds ordinary, int seed, AtmosphereStorms catalogue, double milderC = 0)
    {
        Seed = seed;
        systems = new(ordinary, seed, WindRules.Current, milderC);
        storms = catalogue;
        storms.Through(AtmosphereStormSite.ExpectedYears - 1);
        storms.Rest();
    }

"""
    (OUT / "TrialWorld.cs").write_text(source.replace(hook, constructor + hook))


if __name__ == "__main__":
    main()
