# SPDX-License-Identifier: GPL-3.0-or-later
"""Build the standalone 1T-2 evidence viewer from the saved trace."""
import csv
import json
from pathlib import Path

ROOT = Path(".local/atmosphere/1t2")
HTML = """<!doctype html><html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Rockies · Wind direction audit</title>
<style>
body{background:#f4f6f4;color:#182e37;font:16px/1.5 system-ui;margin:auto;padding:4vw;max-width:980px}
header{color:#11675c;font-size:13px;letter-spacing:.14em;font-weight:700}
h1{font-size:clamp(25px,4vw,40px);line-height:1.15;margin:12px 0}
h2{font-size:19px}p{max-width:76ch}table{border-collapse:collapse;width:100%;text-align:right;font-variant-numeric:tabular-nums}
td,th{padding:6px 8px;border-bottom:1px solid #d3dddc;white-space:nowrap}
th:first-child,td:first-child{text-align:left}button{cursor:pointer;font:inherit;border:none;border-radius:4px}
#grid{display:grid;grid-template-columns:4em repeat(6,1fr);gap:4px;text-align:center;align-items:center;font-size:clamp(11px,1.6vw,15px)}
#grid button{height:48px;color:#102833;background:#d3ebe4;font-weight:650}
#grid .mid{background:#f6dfaa}#grid .bad{background:#ec9c73}#grid .severe{background:#923e30;color:white}
#grid .calm{background:#e3e8e8;color:#647373}#grid [aria-pressed=true]{outline:3px solid #142e45;outline-offset:-3px}
select{font:inherit;background:white;padding:7px;border:1px solid #879da3;border-radius:5px;margin:4px}
section{background:white;border:1px solid #d9e3e3;border-radius:12px;padding:2%;margin:18px 0;overflow:auto}
small{color:#405960}tr.active{background:#def0ee}#stat{color:#11675c;font-weight:650}
</style>
<header>LOCAL WEATHER &nbsp; / &nbsp; 1T-2</header><h1>Where the Rockies winds turn</h1>
<p>Inspect surface wind direction against ERA5. Each square is a 2.5° cell, with north at the top. Change season or model stage, then select a cell to trace its incoming wind.</p>
<label>Season <select id="season"><option value="5">Spring</option><option value="20" selected>Summer</option><option value="35">Autumn</option><option value="50">Winter</option></select></label>
<label>Stage <select id="stage"></select></label>
<section><div id="stat"></div><p></p><div id="grid"></div>
<p><small>Absolute error in degrees. Green ≤22.5°, yellow ≤45°, orange ≤90°, red above 90°. Gray cells fall below the direction threshold. Counts are seasonal grid samples.</small></p></section>
<section><h2 id="place"></h2><div id="detail"></div>
<p><small>Bearings show where the wind comes from, clockwise from north. Pressure gradients are relative hPa per degree. A positive northward gradient means pressure rises toward the north. The model uses both gradients, rotation and drag to calculate wind.</small></p></section>
<p>ERA5 seasonal components, 1990–2019. Exclude reference speeds below 1 m/s or model speeds below 0.08 relative units. The terrain treatment is off throughout. These grid cells cannot resolve individual valleys.</p>
<script>
const data=DATA, names={p0:"P0 · Baseline",p1:"P1 · Drag",p2:"P2 · Vertical",p3:"P3 · Pressure belts",u2:"U2 · Monsoon",o3:"O3 · Ocean"};
const el=id=>document.getElementById(id), season=el("season"), stage=el("stage");
for(const k in names)stage.add(new Option(names[k],k));
stage.value="o3";
let lat=41.25,lon=-106.25;
const fmt=(v,n=1)=>Number(v).toFixed(n);
function show(){
 const rows=data.filter(r=>r.day==season.value), subset=rows.filter(r=>r.stage==stage.value);
 const errors=subset.filter(r=>r.signed_error!=="").map(r=>Math.abs(r.signed_error)).sort((a,b)=>a-b);
 const n=errors.length;
 el("stat").textContent=fmt((errors[Math.floor(n/2)]+errors[Math.floor((n-1)/2)])/2,2)+"° median error · "+n+" of 36 cells scored";
 const grid=el("grid");grid.replaceChildren();
 function label(msg){let b=document.createElement("span");b.textContent=msg;grid.append(b)}
 label("N / W");for(let x=-118.75;x<=-106.25;x+=2.5)label(-x);
 for(let y=51.25;y>=38.75;y-=2.5){
  label(y);
  for(const r of subset.filter(r=>r.lat==y).sort((a,b)=>a.lon-b.lon)){
   const b=document.createElement("button"),e=Math.abs(r.signed_error);
   b.className=r.signed_error===""?"calm":e>90?"severe":e>45?"bad":e>22.5?"mid":"";
   b.textContent=b.className==="calm"?"–":fmt(e)+"°";
   b.setAttribute("aria-label",r.lat+" north "+(-r.lon)+" west, "+(b.className==="calm"?"excluded":b.textContent));
   b.setAttribute("aria-pressed",r.lat==lat&&r.lon==lon);
   b.onclick=()=>{lat=+r.lat;lon=+r.lon;show();grid.querySelector('[aria-pressed=true]').focus({preventScroll:true})};
   grid.append(b);
  }
 }
 const site=rows.filter(r=>r.lat==lat&&r.lon==lon),a=site[0];
 el("place").textContent=lat+"° N, "+(-lon)+"° W · ERA5 "+fmt(a.obs_from)+"° from, "+fmt(a.obs_ms,2)+" m/s";
 el("detail").innerHTML="<table><tr><th>Stage</th><th>From</th><th>Error</th><th>East gradient</th><th>North gradient</th></tr>"+site.map(r=>
 '<tr class="'+(r.stage==stage.value?'active':'')+'"><td>'+names[r.stage]+"</td><td>"+(r.valid==="True"?fmt(r.model_from)+"°":"calm")+"</td><td>"+(r.signed_error===""?"–":fmt(Math.abs(r.signed_error))+"°")+"</td><td>"+fmt(r.gx,3)+"</td><td>"+fmt(r.gy,3)+"</td></tr>").join("")+"</table>";
}
season.onchange=stage.onchange=show;show();
</script></html>"""

if __name__ == "__main__":
    with (ROOT / "trace/stages.csv").open() as stream:
        rows = list(csv.DictReader(stream))
    (ROOT / "rockies.html").write_text(HTML.replace("DATA", json.dumps(rows)), encoding="utf-8")
