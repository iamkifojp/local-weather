# SPDX-License-Identifier: GPL-3.0-or-later
"""Extend the isolated 1.1 adapter without changing the frozen 3A source."""
import csv
import json
import subprocess
from pathlib import Path
from . import run_3a as a
from . import run_3b as b

OUT = Path(".local/atmosphere/3c")
DOC = Path("docs/atmosphere/3c")
PROJECT = Path("tools/atmosphere/reference_3c")
DLL = PROJECT / "bin/Release/net10.0/Reference.dll"


def prepare():
    OUT.mkdir(parents=True, exist_ok=True)
    text = (PROJECT.parent / "reference_3a/Program.cs").read_text()
    adapter = text[:text.index("if (args.")] + text[text.index("// Offline adapter"):]
    adapter = adapter[:adapter.index("        var sample =")] + "    }\n\n" + adapter[adapter.index("    internal IEnumerable<string> Rows"):]
    assert adapter.count("year <= 3;") == 1
    (OUT / "Calendar.cs").write_text(adapter.replace("year <= 3;", "year <= 20;"))
    subprocess.run([a.DOTNET, "build", PROJECT, "-c", "Release"], check=True)
    with (OUT / "reference.csv").open("w") as out:
        subprocess.run([a.DOTNET, DLL, OUT / "rolls.csv", *a.r.DEV], stdout=out, check=True)
    def rows(p, limit):
        with p.open() as f:
            return [r for r in csv.DictReader(f) if int(r["start"]) < limit * b.t.YEAR]
    assert rows(OUT/"rolls.csv", 4) == rows(a.OUT/"calendar/rolls.csv", 4)
    assert rows(OUT/"reference.csv", 3) == rows(a.OUT/"calendar.csv", 3)
    hashes = b._verify_hashes()
    for line in (a.DOC/"3a-inputs.txt").read_text().splitlines():
        sha, path = line.split()
        assert a.p.compute_sha256(Path(path)) == sha
        hashes[path] = sha
    for p in [OUT/"reference.csv", OUT/"rolls.csv", PROJECT/"Program.cs", OUT/"Calendar.cs"]:
        hashes[str(p)] = a.p.compute_sha256(p)
    (DOC/"inputs.json").write_text(json.dumps(hashes, indent=2)+"\n")


if __name__ == "__main__":
    prepare()
