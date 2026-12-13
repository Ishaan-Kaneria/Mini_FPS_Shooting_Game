"""E. Interactive browser map: Build/WorldPlan/map.html, one self-contained file (data and base images embedded).

Zoom and pan, distance measurement, coordinate inspection (cell, tile, region, elevation, cover, country), district
labels, building (slot) identification, road hierarchy, selectable layers, cell/tile/region overlays, reserved-plot
highlighting and the three views (world, Kesar, neighbourhood). Drawn from the same world_resolved.json as every map.
"""
import base64
import json

import wm_common as C
from wm_render import label_point

DERIVED = C.OUT / "derived"


def r1(pts, nd=1):
    return [[round(p[0], nd), round(p[1], nd)] for p in pts]


def thin(pts, step=1):
    return pts[::step] + ([pts[-1]] if (len(pts) - 1) % step else [])


def build_data(R):
    K = R["kesar"]
    N = R["neighbourhood"]
    data = {
        "meta": {k: R["meta"][k] for k in ("version", "generated", "seed", "grid", "slope_cap")},
        "countries": R["countries"],
        "borders": [{"name": f"{b['between'][0][8:].title()} - {b['between'][1][8:].title()}", "points": b["points"],
                     "maritime": b.get("maritime", [])} for b in R["borders"]],
        "sea": R["sea"]["polygon"],
        "rivers": [{"id": r["id"], "name": r["name"], "points": r1(thin(r["points"], 2)), "hw": thin(r["half_widths"], 2),
                    "length_km": r.get("length_km")} for r in R["rivers"]],
        "lakes": [{"id": l["id"], "name": l["name"], "level_m": l["level_m"], "area_km2": l.get("area_km2"),
                   "polygon": l["polygon"]} for l in R["lakes"]],
        "dams": R["dams"],
        "settlements": [{k: s.get(k) for k in ("id", "name", "country", "rank", "centre", "radius_m", "ground_m", "character",
                                                "start", "cell", "tile", "region", "mean_slope_deg")} | {"outline": r1(s["outline"], 0)} for s in R["settlements"]],
        "fabric": [{"d": d["id"], "streets": [{"c": st["class"], "w": st["width"], "p": r1(st["points"], 0)} for st in d.get("fabric", {}).get("streets", [])],
                    "squares": d.get("fabric", {}).get("squares", [])} for d in K["districts"]] +
                  [{"d": s["id"], "streets": [{"c": st["class"], "w": st["width"], "p": r1(st["points"], 0)} for st in s.get("fabric", {}).get("streets", [])],
                    "squares": s.get("fabric", {}).get("squares", [])} for s in R["settlements"] if s.get("fabric")],
        "skyline": [{k: L.get(k) for k in ("id", "key", "name", "kind", "at", "height_m", "ground_m", "visibility", "sign", "district", "cell", "tile")}
                    for L in K.get("skyline", [])],
        "poi": [{k: q.get(k) for k in ("id", "key", "name", "kind", "at", "sign", "along", "chainage_km", "cell", "tile", "region", "ground_m", "slope_deg")}
                for q in R.get("countryside", [])],
        "wild": R.get("wilderness"),
        "landmarks": R["landmarks"],
        "bridges": R["bridges"],
        "xings": R["border_crossings"],
        "gs": R["grade_separations"],
        "roads": [{"id": r["id"], "name": r["name"], "cls": r["class"], "scope": r["scope"],
                   "points": r1(thin(r["points"], 2)), "structures": r.get("structures", []),
                   "max_grade": r.get("profile_max_grade"), "limit": r.get("grade_limit")} for r in R["roads"]],
        "rails": [{"id": r["id"], "name": r["name"], "points": r1(thin(r["points"], 2)), "structures": r.get("structures", []),
                   "elevated": r.get("elevated", False)} for r in R["rails"]],
        "transit": R["transit"] + K["transit"],
        "ring": K["ring"],
        "districts": [dict(d, label_at=[round(v, 1) for v in label_point(d["polygon"], [o["polygon"] for o in K["districts"] if o is not d])])
                      for d in K["districts"]],
        "places": K["places"],
        "ruins": K["ruins"],
        "nbh": {
            "name": N["name"], "origin": N["origin"], "size": N["size_m"], "tiles": N["tiles"], "cells": N["cells"],
            "placeholder": N["placeholder_text"],
            "streets": [{"id": s["id"], "name": s["name"], "cls": s["class"], "width": s["width"], "polygon": r1(s["polygon"]),
                         "points": s["points"]} for s in N["streets"]],
            "open": [{"id": o["id"], "name": o["name"], "polygon": r1(o["polygon"])} for o in N["open_spaces"]],
            "crossings": N["crossings"],
            "lanes": [{"w": l["width"], "p": r1(l["points"], 1), "kind": l.get("kind")} for l in N.get("lanes", [])],
            "chowks": [{k: c.get(k) for k in ("id", "key", "name", "at", "radius_m")} for c in N.get("chowks", [])],
            "gates": [{k: g.get(k) for k in ("id", "key", "name", "at")} for g in N.get("gates", [])],
            "routes": [{k: rt.get(k) for k in ("id", "name", "ok", "length_m", "straight_m", "detour", "points")} for rt in N["routes"]],
            "water_edge": r1(N["water_edge"]),
            "slots": [{
                "id": s["id"], "key": s["key"], "name": s["name"], "kind": s["kind"], "use": s.get("use"),
                "design": s.get("design"), "design_type": s.get("design_type"), "secured": bool(s.get("secured")),
                "provisional": bool(s.get("provisional")), "fixed": bool(s.get("fixed")), "note": s.get("note"),
                "interior": bool(s.get("interior")),
                "polygon": r1(s["polygon"], 2), "centre": r1([s["centre"]], 1)[0], "cell": s["cell"], "tile": s["tile"],
                "region": s["region"], "walk": s.get("walk_from_home_m"), "facing": s.get("facing_deg"),
                "entrances": r1(s.get("entrances", [])[:4], 2),
            } for s in N["slots"]],
        },
        "height64": R["height64"],
        "biome128": R["biome128"],
        "country128": R["country128"],
        "validation": {"summary": R["validation"]["summary"],
                       "checks": [{k: c[k] for k in ("id", "check", "status", "measured")} for c in R["validation"]["checks"]]},
    }
    return data


def b64(path):
    return "data:image/jpeg;base64," + base64.b64encode(path.read_bytes()).decode()


def bases(R):
    from wm_render import kesar_bounds
    half = R["meta"]["grid"]["playable_half_m"]
    N = R["neighbourhood"]
    ox, oz = N["origin"]
    S = N["size_m"]
    kx0, kz0, kx1, kz1 = kesar_bounds(R)
    return [
        {"src": b64(DERIVED / "base_world.jpg"), "x0": -half, "z0": -half, "x1": half, "z1": half},
        {"src": b64(DERIVED / "base_kesar.jpg"), "x0": kx0, "z0": kz0, "x1": kx1, "z1": kz1},
        {"src": b64(DERIVED / "base_nbh.jpg"), "x0": ox, "z0": oz, "x1": ox + S, "z1": oz + S},
    ]


PAGE = r"""<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Vara Basin map (M4 plan)</title>
<style>
:root { --bg:#17181b; --panel:#202226; --line:#33363c; --text:#e8e6e1; --dim:#a4a29c; --accent:#e0a040; }
* { box-sizing: border-box; }
html, body { margin:0; height:100%; background:var(--bg); color:var(--text); font:13px/1.4 system-ui, -apple-system, "Segoe UI", sans-serif; }
#app { display:grid; grid-template-columns: 1fr 320px; height:100vh; }
#mapwrap { position:relative; overflow:hidden; }
canvas { display:block; width:100%; height:100%; cursor:grab; touch-action:none; }
canvas.measure { cursor:crosshair; }
#side { background:var(--panel); border-left:1px solid var(--line); overflow:auto; padding:12px 14px; }
h1 { font-size:15px; margin:0 0 2px; }
h2 { font-size:12px; text-transform:uppercase; letter-spacing:.06em; color:var(--dim); margin:16px 0 6px; font-weight:600; }
.sub { color:var(--dim); font-size:12px; }
.btns { display:flex; gap:6px; flex-wrap:wrap; }
button { background:#2b2e34; color:var(--text); border:1px solid var(--line); border-radius:4px; padding:5px 9px; font:inherit; cursor:pointer; }
button:hover { border-color:#555; }
button.on { background:var(--accent); color:#1a1a1a; border-color:var(--accent); }
label.layer { display:flex; align-items:center; gap:7px; padding:2px 0; cursor:pointer; }
#readout { position:absolute; left:10px; bottom:10px; background:rgba(20,21,24,.9); border:1px solid var(--line); border-radius:4px;
  padding:6px 9px; font:12px/1.45 ui-monospace, "DejaVu Sans Mono", monospace; pointer-events:none; min-width:300px; }
#measureinfo { position:absolute; right:10px; top:10px; background:rgba(20,21,24,.9); border:1px solid var(--line); border-radius:4px;
  padding:6px 9px; display:none; font:12px ui-monospace, monospace; }
#info { font-size:12px; }
#info table { border-collapse:collapse; width:100%; }
#info td { padding:2px 4px; vertical-align:top; border-bottom:1px solid #2a2c31; }
#info td:first-child { color:var(--dim); white-space:nowrap; }
input[type=text] { width:100%; background:#14151a; color:var(--text); border:1px solid var(--line); border-radius:4px; padding:5px 7px; font:inherit; }
.st { display:inline-block; min-width:40px; text-align:center; border-radius:3px; padding:0 4px; font-size:11px; font-weight:600; }
.PASS { background:#2f6b3a; } .WARN { background:#8a6a1e; } .FAIL { background:#8a2e2e; }
.vrow { display:grid; grid-template-columns: 34px 46px 1fr; gap:4px; padding:2px 0; font-size:11.5px; border-bottom:1px solid #26282d; }
#scale { position:absolute; right:12px; bottom:12px; font:11px ui-monospace, monospace; color:#ddd; text-align:right; pointer-events:none; }
#scale div { height:6px; border:1px solid #ddd; border-top:none; margin-top:2px; }
</style>
</head>
<body>
<div id="app">
  <div id="mapwrap">
    <canvas id="c"></canvas>
    <div id="readout">move the pointer over the map</div>
    <div id="measureinfo"></div>
    <div id="scale"><span id="scalelab"></span><div id="scalebar"></div></div>
  </div>
  <div id="side">
    <h1>Vara Basin (M4 plan)</h1>
    <div class="sub" id="gen"></div>
    <h2>View</h2>
    <div class="btns">
      <button data-view="world">World</button><button data-view="kesar">Kesar</button><button data-view="nbh">Neighbourhood</button>
    </div>
    <h2>Tools</h2>
    <div class="btns">
      <button id="measure">Measure distance</button><button id="clearm">Clear</button>
    </div>
    <div class="sub" style="margin-top:6px">Drag to pan, wheel or pinch to zoom. Measure: click points, double-click or Escape ends.</div>
    <h2>Find</h2>
    <input type="text" id="find" placeholder="slot id, name or key (e.g. SLT-000004, Stepwell)">
    <h2>Layers</h2>
    <div id="layers"></div>
    <h2>Selected</h2>
    <div id="info"><span class="sub">Click a building slot, road, district, settlement or place.</span></div>
    <h2>Validation</h2>
    <div id="valid"></div>
  </div>
</div>
<script>
const D = /*DATA*/null;
const BASES = /*BASES*/null;

// ---------------------------------------------------------------- decoding
function b64bytes(s) { const bin = atob(s); const a = new Uint8Array(bin.length); for (let i = 0; i < bin.length; i++) a[i] = bin.charCodeAt(i); return a; }
const H = (() => { const b = b64bytes(D.height64.data); return new Uint16Array(b.buffer, b.byteOffset, b.byteLength / 2); })();
const BIO = b64bytes(D.biome128.data), CTY = b64bytes(D.country128.data);
const G = D.meta.grid;
function heightAt(x, z) {
  const h = D.height64, n = h.n, s = h.step_m;
  let fx = (x - h.origin_m) / s, fz = (z - h.origin_m) / s;
  if (fx < 0 || fz < 0 || fx > n - 1 || fz > n - 1) return null;
  const i = Math.min(Math.floor(fx), n - 2), j = Math.min(Math.floor(fz), n - 2), tx = fx - i, tz = fz - j;
  const v = (a, b) => H[b * n + a] / 20 - 100;
  return (v(i, j) * (1 - tx) + v(i + 1, j) * tx) * (1 - tz) + (v(i, j + 1) * (1 - tx) + v(i + 1, j + 1) * tx) * tz;
}
function rasterAt(arr, meta, x, z) {
  const i = Math.round((x - G.origin_m) / meta.step_m), j = Math.round((z - G.origin_m) / meta.step_m);
  if (i < 0 || j < 0 || i >= meta.n || j >= meta.n) return null;
  return arr[j * meta.n + i];
}
const pad = (v, n) => String(v).padStart(n, "0");
function gridIds(x, z) {
  const f = (m) => [Math.floor((x - G.origin_m) / m), Math.floor((z - G.origin_m) / m)];
  const c = f(G.cell_m), t = f(G.tile_m), r = f(G.region_m);
  return { cell: `C_${pad(c[0], 3)}_${pad(c[1], 3)}`, tile: `T_${pad(t[0], 3)}_${pad(t[1], 3)}`, region: `R_${pad(r[0], 2)}_${pad(r[1], 2)}` };
}

// ---------------------------------------------------------------- view
const cv = document.getElementById("c"), ctx = cv.getContext("2d");
let W = 0, Hh = 0, dpr = 1;
const view = { cx: -4200, cz: 1600, mpp: 12 };   // centre (basin metres) and metres per CSS pixel
const VIEWS = {
  world: () => fit(-G.playable_half_m, -G.playable_half_m, G.playable_half_m, G.playable_half_m),
  kesar: () => { const b = BASES[1]; fit(b.x0, b.z0, b.x1, b.z1); },
  nbh: () => { const o = D.nbh.origin, s = D.nbh.size; fit(o[0] - 20, o[1] - 20, o[0] + s + 20, o[1] + s + 20); },
};
function fit(x0, z0, x1, z1) { view.cx = (x0 + x1) / 2; view.cz = (z0 + z1) / 2; view.mpp = Math.max((x1 - x0) / W, (z1 - z0) / Hh) * 1.02; draw(); }
const sx = (x) => (x - view.cx) / view.mpp + W / 2;
const sy = (z) => (view.cz - z) / view.mpp + Hh / 2;
const wx = (px) => (px - W / 2) * view.mpp + view.cx;
const wz = (py) => view.cz - (py - Hh / 2) * view.mpp;
function resize() {
  dpr = window.devicePixelRatio || 1; const r = cv.getBoundingClientRect(); W = r.width; Hh = r.height;
  cv.width = Math.round(W * dpr); cv.height = Math.round(Hh * dpr); ctx.setTransform(dpr, 0, 0, dpr, 0, 0); draw();
}

// ---------------------------------------------------------------- layers
const LAYERS = [
  ["base", "Satellite-style base", true], ["elev", "Elevation tint", false], ["country", "Countries", false],
  ["cover", "Land cover", false], ["borders", "Borders and posts", true], ["water", "Rivers, lakes, dams", true],
  ["roads", "Roads (by hierarchy)", true], ["structures", "Tunnels and viaducts", true], ["rail", "Railways", true],
  ["transit", "Public transport", false], ["settlements", "Settlements", true], ["landmarks", "Landmarks", true],
  ["districts", "Kesar districts", true], ["fabric", "Street patterns (districts, villages)", true], ["places", "Kesar places", true], ["ruins", "Ruins", true],
  ["skyline", "Skyline landmarks (reserved)", true], ["poi", "Countryside reservations", true], ["lanes", "Pol lanes, chowks, gates", true],
  ["slots", "Building slots", true], ["reserved", "Highlight reserved plots", false], ["streets", "Neighbourhood streets", true],
  ["routes", "Walking routes", false], ["crossings", "Crossings", true], ["regions", "Regions (1,024 m)", false],
  ["tiles", "Streaming tiles (256 m)", false], ["cells", "Generation cells (128 m)", false],
];
const on = {};
const lw = document.getElementById("layers");
for (const [k, label, def] of LAYERS) {
  on[k] = def;
  const l = document.createElement("label"); l.className = "layer";
  l.innerHTML = `<input type="checkbox" ${def ? "checked" : ""}> ${label}`;
  l.querySelector("input").addEventListener("change", (e) => { on[k] = e.target.checked; draw(); });
  lw.appendChild(l);
}

const imgs = BASES.map((b) => { const im = new Image(); im.onload = draw; im.src = b.src; return im; });
function rasterCanvas(fn) {   // 393 or 197 square overlays, made once
  const cache = {};
  return (key) => {
    if (cache[key]) return cache[key];
    const { n, col } = fn(key), c = document.createElement("canvas"); c.width = n; c.height = n;
    const x = c.getContext("2d"), id = x.createImageData(n, n);
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
      const rgba = col(i, j), o = ((n - 1 - j) * n + i) * 4; id.data.set(rgba, o);
    }
    x.putImageData(id, 0, 0); return (cache[key] = c);
  };
}
function elevColour(h) {
  const stops = [[-40, [30, 70, 110]], [0, [80, 140, 170]], [1, [120, 160, 100]], [150, [210, 200, 140]], [400, [190, 150, 100]], [800, [150, 120, 110]], [1200, [235, 235, 240]]];
  for (let k = 1; k < stops.length; k++) if (h <= stops[k][0]) {
    const [a, ca] = stops[k - 1], [b, cb] = stops[k], t = (h - a) / (b - a);
    return ca.map((v, i) => Math.round(v + (cb[i] - v) * t));
  }
  return stops[stops.length - 1][1];
}
const COVER = { sea: [156, 195, 217], fresh_water: [127, 178, 209], beach: [239, 226, 185], desert: [236, 219, 177], dunes: [233, 207, 152], salt: [243, 240, 231], scrub: [216, 210, 160], steppe: [210, 214, 165], farmland: [200, 217, 157], pine_forest: [143, 176, 138], woodland: [166, 196, 142], wetland: [169, 201, 179], rock: [196, 186, 170], snow: [244, 246, 248], urban: [218, 206, 194], meadow: [191, 216, 160], salt_pans: [236, 232, 222], beach_resort: [240, 223, 192] };
const CCOL = { "country.sura": [217, 160, 91], "country.veyra": [110, 150, 200], "country.namar": [120, 170, 120] };
const overlay = rasterCanvas((key) => {
  if (key === "elev") { const n = D.height64.n; return { n, col: (i, j) => [...elevColour(H[j * n + i] / 20 - 100), 255] }; }
  const n = D.biome128.n;
  if (key === "cover") return { n, col: (i, j) => [...(COVER[D.biome128.names[BIO[j * n + i]]] || [200, 200, 200]), 255] };
  return { n, col: (i, j) => { const c = CTY[j * n + i]; return c ? [...CCOL[D.country128.keys[c - 1]], 255] : [0, 0, 0, 0]; } };
});

// ---------------------------------------------------------------- drawing helpers
function path(pts, close) { ctx.beginPath(); pts.forEach((p, i) => i ? ctx.lineTo(sx(p[0]), sy(p[1])) : ctx.moveTo(sx(p[0]), sy(p[1]))); if (close) ctx.closePath(); }
function stroke(pts, col, w, dash) { path(pts); ctx.strokeStyle = col; ctx.lineWidth = w; ctx.setLineDash(dash || []); ctx.lineJoin = "round"; ctx.lineCap = "round"; ctx.stroke(); ctx.setLineDash([]); }
function fill(pts, col, out, ow) { path(pts, true); ctx.fillStyle = col; ctx.fill(); if (out) { ctx.strokeStyle = out; ctx.lineWidth = ow || 1; ctx.stroke(); } }
function label(t, x, y, size, col, bold, halo) {
  ctx.font = `${bold ? "600 " : ""}${size}px system-ui, sans-serif`; ctx.textAlign = "center"; ctx.textBaseline = "middle";
  ctx.lineWidth = 3; ctx.strokeStyle = halo || "rgba(15,15,18,.85)"; ctx.strokeText(t, x, y); ctx.fillStyle = col || "#fff"; ctx.fillText(t, x, y);
}
function sub(pts, a, b) {
  let ia = 0, ib = 0, da = 1e18, db = 1e18;
  pts.forEach((p, i) => { const d1 = (p[0] - a[0]) ** 2 + (p[1] - a[1]) ** 2, d2 = (p[0] - b[0]) ** 2 + (p[1] - b[1]) ** 2; if (d1 < da) { da = d1; ia = i; } if (d2 < db) { db = d2; ib = i; } });
  if (ia > ib) [ia, ib] = [ib, ia]; return pts.slice(ia, ib + 1);
}
const RW = { expressway: [34, "#f08c3c", 2.6], highway: [26, "#f8b25a", 2.2], arterial: [22, "#fcd68c", 1.8], regional: [12, "#ffecb4", 1.5],
  collector: [14, "#fffaeb", 1.3], mountain: [9, "#ecce a0", 1.3], restricted: [9, "#c8b4b4", 1.2], street: [10, "#ffffff", 1], lane: [6, "#ffffff", 0.9] };
RW.mountain[1] = "#eccea0";
const ORDER = ["lane", "street", "collector", "restricted", "mountain", "regional", "arterial", "highway", "expressway"];
const USE = { mixed: "#e2a878", residential: "#eccda0", civic: "#b0a0d2", commercial: "#e68c78", park: "#a0cd8c", transport: "#bebebe", industrial: "#af96be", utility: "#96bedc", reserve: "#ebebe1" };
const USEKIND = { courtyard: "rgba(232,214,170,.85)", garden: "rgba(140,190,110,.85)", gathering: "rgba(240,204,130,.85)", vacant: "rgba(226,220,200,.75)",
  abandoned: "rgba(150,136,122,.85)", ruin: "rgba(160,150,140,.85)", parking: "rgba(190,190,190,.85)", playground: "rgba(150,200,120,.85)", development: "rgba(230,230,220,.8)" };
const POICOL = { petrol: "#dc7814", dhaba: "#c85028", service: "#a06428", roadside_shop: "#e6a03c", rest_area: "#78963c", viewpoint: "#288c5a", hamlet: "#96823c", ruin: "#785a46", abandoned: "#6e6e6e", mission: "#be1e3c" };
const KIND = { "shop-house": "#e48c60", arcade: "#d67056", house: "#ecc896", "row-houses": "#e2ba82", "pol-house": "#cc9668", chawl: "#beaa8c", bungalow: "#f4d6aa", "police station": "#6e78c8", ghat: "#96bed2", stepwell: "#78aac8", shrine: "#f0b450", playground: "#96c878", school: "#aa96dc", ruin: "#a09690", parking: "#bebebe", utility: "#8cbedc", development: "#e6e6dc" };

let selected = null, hover = null;
let measuring = false, mpts = [], mcursor = null;

function draw() {
  if (!W) return;
  ctx.fillStyle = "#101114"; ctx.fillRect(0, 0, W, Hh);
  const m = view.mpp;
  if (on.base) BASES.forEach((b, i) => {
    if (!imgs[i].complete || !imgs[i].naturalWidth) return;
    if (i > 0 && m > (i === 1 ? 30 : 6)) return;          // finer bases only once zoomed in enough to matter
    ctx.drawImage(imgs[i], sx(b.x0), sy(b.z1), (b.x1 - b.x0) / m, (b.z1 - b.z0) / m);
  });
  for (const k of ["elev", "cover", "country"]) if (on[k]) {
    const c = overlay(k), meta = k === "elev" ? D.height64 : D.biome128, ext = meta.n * meta.step_m;
    ctx.globalAlpha = k === "country" ? 0.35 : 0.7; ctx.imageSmoothingEnabled = k === "elev";
    ctx.drawImage(c, sx(G.origin_m), sy(G.origin_m + ext), ext / m, ext / m); ctx.globalAlpha = 1; ctx.imageSmoothingEnabled = true;
  }
  if (on.districts && m < 14) for (const d of D.districts) {
    fill(d.polygon, USE[d.use] + (d.use === "reserve" ? "55" : "66"), USE[d.use], 1.2);
  }
  if (on.fabric && m < 14) for (const f of D.fabric) {
    for (const st of f.streets) stroke(st.p, { "freight road": "#d8cbb0", "park path": "#c9b27a", "service track": "#bdb6a6", "contour road": "#fff0d0", "approach road": "#ffe0b0" }[st.c] || "rgba(255,250,240,.85)", Math.max(st.c === "lane" ? 0.7 : 1, st.w / m));
    if (m < 6) for (const q of f.squares) { ctx.beginPath(); ctx.arc(sx(q.at[0]), sy(q.at[1]), Math.max(2, (q.radius_m || 10) / m), 0, 7); ctx.fillStyle = "rgba(236,214,170,.9)"; ctx.fill(); }
  }
  if (on.ruins && m < 14) for (const r of D.ruins) {
    if (r.polygon) fill(r.polygon, "rgba(120,100,90,.55)", "#6e5a50", 1); else stroke(r.points, "#8a6a5a", Math.max(2, 10 / m), [6, 5]);
  }
  if (on.water) {
    for (const r of D.rivers) for (let i = 0; i < r.points.length - 1; i++) stroke([r.points[i], r.points[i + 1]], "#3f86b8", Math.max(1.5, 2 * r.hw[i] / m));
    for (const l of D.lakes) fill(l.polygon, "#3f86b8");
    for (const d of D.dams) { ctx.fillStyle = "#eee"; ctx.fillRect(sx(d.at[0]) - d.length_m / m / 2 - 2, sy(d.at[1]) - 2, d.length_m / m + 4, 4); }
  }
  if (on.borders) for (const b of D.borders) { stroke(b.points, "rgba(255,255,255,.6)", 4); stroke(b.points, "#b0304a", 2, [8, 5]); if (b.maritime.length) stroke(b.maritime, "#b0304a", 1.2, [3, 4]); }
  const roads = [...D.roads].sort((a, b) => ORDER.indexOf(a.cls) - ORDER.indexOf(b.cls));
  if (on.roads) {
    for (const pass of [0, 1]) for (const r of roads) {
      if (r.scope !== "world" && m > 25 && !["expressway", "arterial"].includes(r.cls)) continue;
      const [wm, col, minw] = RW[r.cls] || RW.collector, w = Math.max(minw, wm / m);
      stroke(r.points, pass ? col : "rgba(40,30,20,.85)", pass ? w : w + 2);
    }
    if (on.structures) for (const r of roads) for (const s of r.structures) {
      const seg = sub(r.points, s.from, s.to), [wm, col, minw] = RW[r.cls] || RW.collector, w = Math.max(minw, wm / m);
      if (s.kind === "tunnel") { stroke(seg, "rgba(20,20,20,.75)", w + 2); stroke(seg, col, Math.max(1, w * 0.5), [6, 5]); }
      else if (s.kind === "viaduct") { stroke(seg, "#111", w + 4); stroke(seg, col, w); }
    }
  }
  if (on.streets && m < 6) for (const s of D.nbh.streets) fill(s.polygon, s.cls === "arterial" || s.cls === "collector" ? "#58585c" : "#78746e");
  if (on.rail) for (const r of D.rails) { stroke(r.points, "#151515", Math.max(3, 9 / m)); stroke(r.points, "#f2f2f2", Math.max(1.2, 3 / m), [7, 7]); }
  if (on.transit) for (const t of D.transit) {
    const col = { brt: "#d23c3c", bus: "#2c6ed2", tram: "#1e9664", "ring bus": "#9a3caa", ferry: "#3c78c8", "cable car": "#7a5ad2" }[t.mode] || "#3c64c8";
    stroke(t.points, col, 2, [5, 4]);
    if (t.stops && m < 8) for (const s of t.stops) { ctx.beginPath(); ctx.arc(sx(s[0]), sy(s[1]), 3.5, 0, 7); ctx.fillStyle = "#fff"; ctx.fill(); ctx.strokeStyle = col; ctx.lineWidth = 2; ctx.stroke(); }
  }
  if (on.lanes && m < 4) {
    for (const l of D.nbh.lanes) stroke(l.p, "rgba(196,188,172,.95)", Math.max(1, l.w / m));
    for (const c of D.nbh.chowks) { ctx.beginPath(); ctx.arc(sx(c.at[0]), sy(c.at[1]), Math.max(3, c.radius_m / m), 0, 7); ctx.fillStyle = "rgba(226,214,186,.95)"; ctx.fill(); ctx.strokeStyle = "#5a7a46"; ctx.lineWidth = 2; ctx.stroke(); }
  }
  if (on.slots && m < 4) for (const s of D.nbh.slots) {
    const res = s.secured;
    if (s.interior && res) { fill(s.polygon, on.reserved ? "rgba(255,190,110,.6)" : (USEKIND[s.kind] || "rgba(236,226,200,.7)"), "rgba(160,120,80,.9)", 0.8);
      if (m < 0.6) label(D.nbh.placeholder.replace("{name}", s.name), sx(s.centre[0]), sy(s.centre[1]), 10, "#fff", false); continue; }
    fill(s.polygon, res ? (on.reserved ? "rgba(255,150,40,.75)" : "rgba(245,235,215,.85)") : KIND[s.kind] || "#ccc", res ? "#e08a2a" : "rgba(40,30,20,.7)", res ? 2 : 0.8);
    if (m < 0.35) label(s.id.slice(4).replace(/^0+/, ""), sx(s.centre[0]), sy(s.centre[1]), 10, "#222", false, "rgba(255,255,255,.8)");
    if (m < 1.2 && (res || s.fixed)) label(res ? D.nbh.placeholder.replace("{name}", s.name) : s.name, sx(s.centre[0]), sy(s.centre[1]), 11, "#fff", true);
  }
  if (on.reserved && m >= 4) for (const s of D.nbh.slots) if (s.secured) { const c = s.centre; ctx.fillStyle = "#ff9a2a"; ctx.fillRect(sx(c[0]) - 2, sy(c[1]) - 2, 4, 4); }
  if (on.crossings && m < 1.5) for (const c of D.nbh.crossings) { ctx.fillStyle = "rgba(255,255,255,.9)"; ctx.fillRect(sx(c.at[0]) - 3, sy(c.at[1]) - 3, 6, 6); }
  if (on.routes) D.nbh.routes.forEach((r, i) => { if (r.points) stroke(r.points, ["#ff3c64", "#3cc864", "#a050f0", "#3cb4f0", "#f0a000", "#bbbbbb"][i % 6], 3, [10, 5]); });
  if (on.places && m < 14) for (const p of D.places) {
    const x = sx(p.at[0]), y = sy(p.at[1]); ctx.fillStyle = "#fff"; ctx.fillRect(x - 5, y - 5, 10, 10); ctx.strokeStyle = "#1e4a90"; ctx.lineWidth = 2; ctx.strokeRect(x - 5, y - 5, 10, 10);
    if (m < 5) label(p.name, x, y + 14, 11, "#cfe0ff");
  }
  if (on.districts && m < 14 && m > 0.8) for (const d of D.districts) {
    label(d.name.replace("Old Kesar: ", "").replace(/ \(.*\)$/, ""), sx(d.label_at[0]), sy(d.label_at[1]), 12, "#fff4e0", true);
  }
  if (on.landmarks && m > 2) for (const l of D.landmarks) {
    const x = sx(l.at[0]), y = sy(l.at[1]); ctx.beginPath(); ctx.arc(x, y, 4, 0, 7); ctx.fillStyle = "#fff"; ctx.fill(); ctx.strokeStyle = "#7a2aa0"; ctx.lineWidth = 2; ctx.stroke();
    if (m < 20) label(l.name, x, y - 11, 11, "#ead2ff");
  }
  if (on.borders && m > 2) for (const x of D.xings) { const px = sx(x.at[0]), py = sy(x.at[1]); ctx.fillStyle = "#b0304a"; ctx.beginPath(); ctx.moveTo(px, py - 5); ctx.lineTo(px + 5, py); ctx.lineTo(px, py + 5); ctx.lineTo(px - 5, py); ctx.fill(); }
  if (on.lanes && m < 4) for (const g of D.nbh.gates) { ctx.fillStyle = "#7a4a26"; ctx.fillRect(sx(g.at[0]) - 4, sy(g.at[1]) - 4, 8, 8); }
  if (on.poi) for (const q of D.poi) {
    const x = sx(q.at[0]), y = sy(q.at[1]); ctx.fillStyle = POICOL[q.kind] || "#888"; ctx.fillRect(x - 4, y - 4, 8, 8); ctx.strokeStyle = "#fff"; ctx.lineWidth = 1; ctx.strokeRect(x - 4, y - 4, 8, 8);
    if (m < 4) label(q.name, x, y - 11, 10, "#fff");
  }
  if (on.skyline) for (const L of D.skyline) {
    const x = sx(L.at[0]), y = sy(L.at[1]); ctx.beginPath(); ctx.moveTo(x, y - 12); ctx.lineTo(x + 7, y + 6); ctx.lineTo(x - 7, y + 6); ctx.closePath();
    ctx.fillStyle = L.kind === "hill fort" ? "#b06a30" : "#3c8ad0"; ctx.fill(); ctx.strokeStyle = "#fff"; ctx.lineWidth = 1.5; ctx.stroke();
    if (m < 30) label(L.name + " (reserved)", x, y - 18, 12, "#ffe2b0", true);
  }
  if (on.settlements) for (const s of D.settlements) {
    const x = sx(s.centre[0]), y = sy(s.centre[1]);
    if (m > 6) { ctx.beginPath(); s.outline.forEach((p, i) => i ? ctx.lineTo(sx(p[0]), sy(p[1])) : ctx.moveTo(sx(p[0]), sy(p[1]))); ctx.closePath(); ctx.strokeStyle = "rgba(255,240,220,.55)"; ctx.lineWidth = 1; ctx.stroke(); }
    if (m > 3) {
      ctx.beginPath(); ctx.arc(x, y, s.rank === "village" ? 3.5 : 5.5, 0, 7); ctx.fillStyle = s.rank === "capital" ? "#ffd27a" : "#fff"; ctx.fill(); ctx.strokeStyle = "#111"; ctx.lineWidth = 1.5; ctx.stroke();
      label(s.name + (s.rank === "capital" ? " (capital)" : ""), x, y - 13, s.rank === "village" ? 11 : 14, s.start ? "#ffb050" : "#fff", s.rank !== "village");
    }
  }
  // grid overlays
  const gl = (step, col, lw, ids, fmt) => {
    if ((step / m) < 6) return;
    const x0 = wx(0), x1 = wx(W), z0 = wz(Hh), z1 = wz(0);
    ctx.strokeStyle = col; ctx.lineWidth = lw; ctx.beginPath();
    for (let x = G.origin_m + Math.ceil((x0 - G.origin_m) / step) * step; x <= x1; x += step) { ctx.moveTo(sx(x), 0); ctx.lineTo(sx(x), Hh); }
    for (let z = G.origin_m + Math.ceil((z0 - G.origin_m) / step) * step; z <= z1; z += step) { ctx.moveTo(0, sy(z)); ctx.lineTo(W, sy(z)); }
    ctx.stroke();
    if (step / m > 90) for (let x = G.origin_m + Math.floor((x0 - G.origin_m) / step) * step; x <= x1; x += step)
      for (let z = G.origin_m + Math.floor((z0 - G.origin_m) / step) * step; z <= z1; z += step) {
        const i = Math.round((x - G.origin_m) / step), j = Math.round((z - G.origin_m) / step);
        ctx.font = "10px ui-monospace, monospace"; ctx.textAlign = "left"; ctx.textBaseline = "top"; ctx.fillStyle = col.replace(/[\d.]+\)$/, "1)");
        ctx.fillText(fmt(i, j), sx(x) + 3, sy(z + step) + 3);
      }
  };
  if (on.regions) gl(G.region_m, "rgba(255,210,120,.6)", 1.5, true, (i, j) => `R_${pad(i, 2)}_${pad(j, 2)}`);
  if (on.tiles) gl(G.tile_m, "rgba(120,170,255,.7)", 1.2, true, (i, j) => `T_${pad(i, 3)}_${pad(j, 3)}`);
  if (on.cells) gl(G.cell_m, "rgba(160,200,255,.4)", 0.8, true, (i, j) => `C_${pad(i, 3)}_${pad(j, 3)}`);
  // neighbourhood frame
  const o = D.nbh.origin, S = D.nbh.size; ctx.strokeStyle = "#ff9a2a"; ctx.lineWidth = 2; ctx.strokeRect(sx(o[0]), sy(o[1] + S), S / m, S / m);
  // selection, hover
  const hl = (f, col) => { if (!f) return; if (f.polygon) fill(f.polygon, "rgba(0,0,0,0)", col, 3); else if (f.points) stroke(f.points, col, 4); else if (f.centre) { ctx.beginPath(); ctx.arc(sx(f.centre[0]), sy(f.centre[1]), 9, 0, 7); ctx.strokeStyle = col; ctx.lineWidth = 3; ctx.stroke(); } };
  hl(hover, "rgba(255,255,255,.7)"); hl(selected, "#ffd040");
  // measurement
  if (mpts.length) {
    const pts = mcursor && measuring ? [...mpts, mcursor] : mpts;
    stroke(pts, "#000", 4); stroke(pts, "#ffd040", 2);
    pts.forEach((p) => { ctx.beginPath(); ctx.arc(sx(p[0]), sy(p[1]), 3.5, 0, 7); ctx.fillStyle = "#ffd040"; ctx.fill(); });
    let L = 0; for (let i = 1; i < pts.length; i++) L += Math.hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]);
    const mi = document.getElementById("measureinfo"); mi.style.display = "block";
    const h0 = heightAt(...pts[0]), h1 = heightAt(...pts[pts.length - 1]);
    mi.textContent = `distance ${L >= 1000 ? (L / 1000).toFixed(3) + " km" : L.toFixed(1) + " m"} · ${pts.length - 1} leg(s)` +
      (h0 != null && h1 != null ? ` · rise ${(h1 - h0).toFixed(1)} m` : "");
  }
  // scale bar
  const target = 120 * m, pw = Math.pow(10, Math.floor(Math.log10(target))), nice = [1, 2, 5, 10].map((k) => k * pw).filter((v) => v <= target).pop();
  document.getElementById("scalebar").style.width = (nice / m) + "px";
  document.getElementById("scalelab").textContent = nice >= 1000 ? nice / 1000 + " km" : nice + " m";
}

// ---------------------------------------------------------------- picking
function inPoly(x, z, P) { let c = false; for (let i = 0, j = P.length - 1; i < P.length; j = i++) { const [xi, zi] = P[i], [xj, zj] = P[j]; if ((zi > z) !== (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) c = !c; } return c; }
function segDist(x, z, P) { let best = 1e18; for (let i = 0; i < P.length - 1; i++) { const [ax, az] = P[i], [bx, bz] = P[i + 1], dx = bx - ax, dz = bz - az, L = dx * dx + dz * dz || 1; let t = ((x - ax) * dx + (z - az) * dz) / L; t = Math.max(0, Math.min(1, t)); best = Math.min(best, Math.hypot(x - ax - t * dx, z - az - t * dz)); } return best; }
function pick(x, z) {
  const m = view.mpp;
  if (on.slots && m < 4) for (const s of D.nbh.slots) if (inPoly(x, z, s.polygon)) return { type: "slot", ...s };
  for (const s of D.settlements) if (Math.hypot(x - s.centre[0], z - s.centre[1]) < 9 * m) return { type: "settlement", ...s };
  if (on.places) for (const p of D.places) if (Math.hypot(x - p.at[0], z - p.at[1]) < 8 * m) return { type: "place", ...p, centre: p.at };
  if (on.skyline) for (const p of D.skyline) if (Math.hypot(x - p.at[0], z - p.at[1]) < 10 * m) return { type: "skyline landmark", ...p, centre: p.at };
  if (on.poi) for (const p of D.poi) if (Math.hypot(x - p.at[0], z - p.at[1]) < 7 * m) return { type: "countryside reservation", ...p, centre: p.at };
  if (on.lanes && m < 4) { for (const p of [...D.nbh.chowks]) if (Math.hypot(x - p.at[0], z - p.at[1]) < Math.max(p.radius_m, 6 * m)) return { type: "chowk", ...p, centre: p.at };
    for (const p of D.nbh.gates) if (Math.hypot(x - p.at[0], z - p.at[1]) < 6 * m) return { type: "pol gate", ...p, centre: p.at }; }
  if (on.landmarks) for (const p of D.landmarks) if (Math.hypot(x - p.at[0], z - p.at[1]) < 8 * m) return { type: "landmark", ...p, centre: p.at };
  if (on.streets && m < 6) for (const s of D.nbh.streets) if (inPoly(x, z, s.polygon)) return { type: "street", ...s };
  if (on.roads) { let best = null, bd = 7 * m; for (const r of [...D.roads, ...D.rails.map((r) => ({ ...r, cls: "rail" }))]) { const d = segDist(x, z, r.points); if (d < bd) { bd = d; best = r; } } if (best) return { type: best.cls === "rail" ? "railway" : "road", ...best }; }
  if (on.districts && m < 14) for (const d of D.districts) if (inPoly(x, z, d.polygon)) return { type: "district", ...d };
  return null;
}
function esc(s) { return String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c])); }
function showInfo(f) {
  const el = document.getElementById("info");
  if (!f) { el.innerHTML = '<span class="sub">Nothing here.</span>'; return; }
  const rows = [["type", f.type]];
  const add = (k, v) => { if (v !== undefined && v !== null && v !== "") rows.push([k, typeof v === "object" ? JSON.stringify(v) : v]); };
  if (f.type === "slot") {
    add("id", f.id); add("key", f.key); add("name", f.secured ? D.nbh.placeholder.replace("{name}", f.name) : f.name); add("kind", f.kind); add("use", f.use);
    add("design", f.design || "none (placeholder)"); add("design type", f.design_type); add("reserved", f.secured ? "yes, secured (WORLD-004)" : "no");
    add("provisional", f.provisional ? "yes" : ""); add("cell", f.cell); add("tile", f.tile); add("region", f.region);
    add("walk from family home", f.walk != null ? f.walk + " m" : ""); add("facing", f.facing != null ? f.facing + " deg" : ""); add("note", f.note);
  } else if (f.type === "road" || f.type === "railway") {
    add("id", f.id); add("name", f.name); add("class", f.cls); add("scope", f.scope);
    if (f.max_grade != null) add("steepest grade", (f.max_grade * 100).toFixed(1) + "% (limit " + (f.limit * 100).toFixed(1) + "%)");
    let L = 0; for (let i = 1; i < f.points.length; i++) L += Math.hypot(f.points[i][0] - f.points[i - 1][0], f.points[i][1] - f.points[i - 1][1]);
    add("length", (L / 1000).toFixed(2) + " km");
    for (const s of f.structures || []) add(s.kind, s.length_m + " m");
  } else if (f.type === "district") {
    add("id", f.id); add("name", f.name); add("side", f.side); add("era", f.era); add("use", f.use); add("condition", f.condition);
    add("storeys", f.storeys ? f.storeys.join("-") : ""); add("area", f.area_km2 + " km2");
  } else if (f.type === "settlement") {
    add("id", f.id); add("name", f.name); add("rank", f.rank); add("country", (f.country || "").replace("country.", ""));
    add("radius", f.radius_m + " m"); add("ground", f.ground_m + " m"); add("mean slope", f.mean_slope_deg + " deg"); add("character", f.character); add("cell", f.cell);
  } else if (f.type === "skyline landmark") {
    add("id", f.id); add("key", f.key); add("name", f.name); add("sign", f.sign); add("reserved height", f.height_m + " m"); add("ground", f.ground_m + " m");
    for (const [k, v] of Object.entries(f.visibility || {})) add("seen from " + k, Math.round(v.share * 100) + "% (" + v.seen + " of " + v.of + ", terrain only)");
    add("cell", f.cell); add("tile", f.tile);
  } else if (f.type === "countryside reservation") {
    add("id", f.id); add("key", f.key); add("sign", f.sign); add("kind", f.kind); add("on road", f.road); add("chainage", f.chainage_km != null ? f.chainage_km + " km" : "");
    add("ground", f.ground_m != null ? f.ground_m + " m" : ""); add("slope", f.slope_deg != null ? f.slope_deg + " deg" : ""); add("cell", f.cell); add("tile", f.tile); add("region", f.region);
  } else { for (const k of ["id", "key", "name", "kind", "cell", "tile", "region"]) add(k, f[k]); }
  el.innerHTML = "<table>" + rows.map(([k, v]) => `<tr><td>${esc(k)}</td><td>${esc(v)}</td></tr>`).join("") + "</table>";
}

// ---------------------------------------------------------------- input
let drag = null; const pointers = new Map(); let pinch = null;
cv.addEventListener("pointerdown", (e) => {
  cv.setPointerCapture(e.pointerId); pointers.set(e.pointerId, [e.offsetX, e.offsetY]);
  if (pointers.size === 2) { const [a, b] = [...pointers.values()]; pinch = { d: Math.hypot(a[0] - b[0], a[1] - b[1]), mpp: view.mpp }; drag = null; return; }
  drag = { x: e.offsetX, y: e.offsetY, cx: view.cx, cz: view.cz, moved: false };
});
cv.addEventListener("pointermove", (e) => {
  pointers.set(e.pointerId, [e.offsetX, e.offsetY]);
  if (pinch && pointers.size === 2) { const [a, b] = [...pointers.values()]; view.mpp = pinch.mpp * pinch.d / Math.max(10, Math.hypot(a[0] - b[0], a[1] - b[1])); clampZoom(); draw(); return; }
  const x = wx(e.offsetX), z = wz(e.offsetY);
  if (drag) { const dx = e.offsetX - drag.x, dy = e.offsetY - drag.y; if (Math.abs(dx) + Math.abs(dy) > 3) drag.moved = true; if (drag.moved) { view.cx = drag.cx - dx * view.mpp; view.cz = drag.cz + dy * view.mpp; draw(); return; } }
  mcursor = [x, z];
  const ids = gridIds(x, z), h = heightAt(x, z), b = rasterAt(BIO, D.biome128, x, z), c = rasterAt(CTY, D.country128, x, z);
  const f = pick(x, z); if ((f && f.id) !== (hover && hover.id)) { hover = f; }
  document.getElementById("readout").innerHTML =
    `x ${x.toFixed(1)}  z ${z.toFixed(1)} m<br>${ids.cell}  ${ids.tile}  ${ids.region}<br>` +
    `elevation ${h == null ? "-" : h.toFixed(1) + " m"}  ·  ${b == null ? "-" : D.biome128.names[b].replace("_", " ")}  ·  ${c ? D.country128.keys[c - 1].replace("country.", "") : "sea"}` +
    (f ? `<br>${esc(f.type)}: ${esc(f.id || "")} ${esc(f.secured ? D.nbh.placeholder.replace("{name}", f.name) : f.name || "")}` : "");
  draw();
});
cv.addEventListener("pointerup", (e) => {
  pointers.delete(e.pointerId); if (pointers.size < 2) pinch = null;
  if (drag && !drag.moved) {
    const x = wx(e.offsetX), z = wz(e.offsetY);
    if (measuring) { mpts.push([x, z]); draw(); }
    else { selected = pick(x, z); showInfo(selected); draw(); }
  }
  drag = null;
});
cv.addEventListener("dblclick", () => { if (measuring) { measuring = false; mpts.pop(); document.getElementById("measure").classList.remove("on"); cv.classList.remove("measure"); draw(); } });
function clampZoom() { view.mpp = Math.max(0.05, Math.min(60, view.mpp)); }
cv.addEventListener("wheel", (e) => {
  e.preventDefault(); const x = wx(e.offsetX), z = wz(e.offsetY), k = Math.exp(e.deltaY * 0.0015);
  view.mpp *= k; clampZoom(); view.cx = x - (e.offsetX - W / 2) * view.mpp; view.cz = z + (e.offsetY - Hh / 2) * view.mpp; draw();
}, { passive: false });
document.querySelectorAll("[data-view]").forEach((b) => b.addEventListener("click", () => VIEWS[b.dataset.view]()));
document.getElementById("measure").addEventListener("click", (e) => { measuring = !measuring; if (measuring) mpts = []; e.target.classList.toggle("on", measuring); cv.classList.toggle("measure", measuring); draw(); });
document.getElementById("clearm").addEventListener("click", () => { mpts = []; measuring = false; document.getElementById("measure").classList.remove("on"); cv.classList.remove("measure"); document.getElementById("measureinfo").style.display = "none"; draw(); });
window.addEventListener("keydown", (e) => { if (e.key === "Escape" && measuring) { measuring = false; document.getElementById("measure").classList.remove("on"); cv.classList.remove("measure"); draw(); } });
document.getElementById("find").addEventListener("keydown", (e) => {
  if (e.key !== "Enter") return; const q = e.target.value.trim().toLowerCase(); if (!q) return;
  const all = [...D.nbh.slots.map((s) => ({ type: "slot", ...s })), ...D.settlements.map((s) => ({ type: "settlement", ...s })),
    ...D.places.map((p) => ({ type: "place", ...p, centre: p.at })), ...D.landmarks.map((p) => ({ type: "landmark", ...p, centre: p.at })),
    ...D.skyline.map((p) => ({ type: "skyline landmark", ...p, centre: p.at })), ...D.poi.map((p) => ({ type: "countryside reservation", ...p, centre: p.at })),
    ...D.nbh.chowks.map((p) => ({ type: "chowk", ...p, centre: p.at })), ...D.nbh.gates.map((p) => ({ type: "pol gate", ...p, centre: p.at })),
    ...D.districts.map((d) => ({ type: "district", ...d, centre: d.polygon.reduce((a, p) => [a[0] + p[0] / d.polygon.length, a[1] + p[1] / d.polygon.length], [0, 0]) }))];
  const f = all.find((s) => (s.id || "").toLowerCase() === q) || all.find((s) => (s.key || "").toLowerCase() === q) || all.find((s) => (s.name || "").toLowerCase().includes(q));
  if (!f) { document.getElementById("info").innerHTML = '<span class="sub">No match.</span>'; return; }
  selected = f; showInfo(f); view.cx = f.centre[0]; view.cz = f.centre[1]; view.mpp = f.type === "slot" ? 0.25 : f.type === "district" ? 3 : 6; draw();
});

// ---------------------------------------------------------------- side panel
document.getElementById("gen").textContent = `generated ${D.meta.generated} · seed ${D.meta.seed} · cells ${G.cell_m} m, tiles ${G.tile_m} m, regions ${G.region_m} m`;
const vs = D.validation.summary;
document.getElementById("valid").innerHTML = `<div class="sub" style="margin-bottom:4px">${Object.entries(vs).map(([k, v]) => k + " " + v).join(" · ")}</div>` +
  D.validation.checks.map((c) => `<div class="vrow"><b>${c.id}</b><span class="st ${c.status}">${c.status}</span><span title="${esc(c.measured)}">${esc(c.check)}</span></div>`).join("");
window.addEventListener("resize", resize);
resize(); VIEWS.kesar();
</script>
</body>
</html>
"""


def main():
    R = json.loads((DERIVED / "world_resolved.json").read_text())
    data = json.dumps(build_data(R), separators=(",", ":")).replace("</", "<\\/")
    html = PAGE.replace("/*DATA*/null", data).replace("/*BASES*/null", json.dumps(bases(R)))
    out = C.OUT / "map.html"
    out.write_text(html)
    print(f"wrote {out} ({len(html) / 1e6:.1f} MB)")


if __name__ == "__main__":
    main()
