# SPDX-License-Identifier: GPL-3.0-or-later
"""Build an isolated sensitivity model from the current climate code. Run at repo root."""
import csv
from pathlib import Path
from shutil import copyfile

out = Path(".local/atmosphere/6c2/formation")
out.mkdir(exist_ok=True)
source = Path("src/Climate/AtmosphereSystems.cs").read_text()
for old, new in [
    ("const int LongestLife = 192;", "const int LongestLife = 288;"),
    (".023 * (.03", "Trial.Birth * .023 * (.03"),
    ("72 + random.Uniform() * (LongestLife - 72)", "Trial.Life * (72 + random.Uniform() * 120)"),
    ("double front = low ?", "peak *= Trial.Depth;\n        double front = low ?"),
    ("return speed > 1.6 ?", "east *= Trial.Motion; north *= Trial.Motion; speed *= Trial.Motion;\n        return speed > 1.6 ?"),
]:
    if source.count(old) != 1:
        raise ValueError(old)
    source = source.replace(old, new)
(out / "Systems.cs").write_text(source)
copyfile(Path(__file__).with_name("Program.cs"), out / "Program.cs")
with Path(".local/atmosphere/6c1/cities_summary.csv").open() as f:
    ids = [r["tile"] for r in csv.DictReader(f) if r["split"] == "calibration"]
(out / "ids.txt").write_text("\n".join(ids))
(out / "Study.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <InvariantGlobalization>true</InvariantGlobalization>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../../../src/Climate/*.cs"
             Exclude="../../../../src/Climate/TornadoThresholds.cs;../../../../src/Climate/AtmosphereSystems.cs" />
  </ItemGroup>
</Project>
""")
