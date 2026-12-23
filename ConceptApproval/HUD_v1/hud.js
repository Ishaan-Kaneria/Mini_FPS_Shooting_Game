/* HUD v1 concept mock-ups. Concept only, NOT approved; nothing here changes KesarUI.
   One size table (SIZES) drives every page, so the px numbers on the typography page are the ones drawn in the frames. */
const KH = (() => {
  const NS = "http://www.w3.org/2000/svg";
  const C = { ink: "#0b1228", panel: "#0e1630", line: "#7a86b2", ivory: "#f3ebd8", muted: "#a0a8c4", mint: "#3ee6a0", amber: "#f2b33d", alarm: "#ec6858" };

  // Whole screen px per resolution (frame height). Heading face Silkscreen Bold: 8 px per em grid, so only multiples of 8.
  // Option A body = Pixelify Sans (pixel-styled, about 11 px per em, no exact grid: 22 and 33 are its 2x and 3x).
  // Option B body = Noto Sans (system, OFL). Layout boxes are fractions of the screen (m, mini, cardW come from H or W).
  const SIZES = {
    720:  { m: 16, b: 2, mini: 166, cardW: 384, label: 16, head: 24, title: 32,
            A: { body: 22, small: 22, value: 22, prompt: 22, map: 11 }, B: { body: 16, small: 14, value: 19, prompt: 18, map: 13 } },
    900:  { m: 20, b: 2, mini: 208, cardW: 480, label: 16, head: 24, title: 40,
            A: { body: 22, small: 22, value: 33, prompt: 22, map: 11 }, B: { body: 19, small: 16, value: 23, prompt: 22, map: 15 } },
    1080: { m: 24, b: 3, mini: 248, cardW: 576, label: 16, head: 32, title: 48,
            A: { body: 33, small: 22, value: 33, prompt: 33, map: 22 }, B: { body: 23, small: 19, value: 28, prompt: 26, map: 17 } },
  };
  const lh = (px, pixel) => Math.round(px * (pixel ? 1.25 : 1.35)) + "px";

  function vars(h, type, panelA) {
    const s = SIZES[h], t = s[type], A = type === "A";
    const v = {
      "--m": s.m + "px", "--b": s.b + "px", "--mini": s.mini + "px", "--cardW": s.cardW + "px",
      "--label": s.label + "px", "--labelLH": lh(s.label, 1), "--head": s.head + "px", "--headLH": lh(s.head, 1),
      "--title": s.title + "px", "--titleLH": lh(s.title, 1),
      "--body": t.body + "px", "--bodyLH": lh(t.body, A), "--small": t.small + "px", "--smallLH": lh(t.small, A),
      "--value": t.value + "px", "--valueLH": lh(t.value, A), "--prompt": t.prompt + "px", "--promptLH": lh(t.prompt, A),
      "--valueW": A ? 400 : 700, "--bodyface": A ? "var(--pixbody)" : "var(--sans)", "--panelA": panelA,
    };
    return Object.entries(v).map(([k, x]) => `${k}:${x}`).join(";");
  }

  const D = window.KESAR_MAP, SC = D.scenario;
  const money = n => "\u00a4 " + n.toLocaleString("en-IN");   // the generic currency sign: a placeholder (ECON-005 names come at M5)

  // ------------------------------------------------------------ small parts
  function star(size, on) {
    return `<svg width="${size}" height="${size}" viewBox="0 0 10 10" shape-rendering="crispEdges"><polygon points="5,0.6 6.3,3.6 9.6,3.9 7.1,6.1 7.9,9.4 5,7.7 2.1,9.4 2.9,6.1 0.4,3.9 3.7,3.6"
      fill="${on ? C.alarm : "none"}" stroke="${on ? C.alarm : C.line}" stroke-width="1"/></svg>`;
  }
  const chip = k => `<span class="chip">${k}</span>`;

  function card(st, h) {
    const at = st.scene === "atShop";
    const place = at ? SC.pickup.name : SC.dropoff.name;
    const verb = at ? SC.job.collect : SC.job.deliver;
    const where = at ? SC.pickup.street : SC.dropoff.street;
    const dist = at ? "Here" : SC.onWay.left + " m";
    return `<div class="card box">
      <div class="row"><span class="lbl mint">Job</span><span class="small grow">${SC.job.title}</span><span class="small">1 of 3</span></div>
      <div class="head">${place}</div>
      <div class="body">${verb}</div>
      <div class="row"><span class="value">${dist}</span><span class="small">${where}</span></div>
      <div class="rule"></div>
      <div class="row"><span class="lbl">Pay</span><span class="body">${money(SC.job.pay)}</span><span class="small">on delivery</span></div>
    </div>`;
  }

  function topRight(st) {
    let s = `<div class="tr">
      <div class="box"><span class="lbl">Wallet</span><span class="value">${money(1240)}</span></div>
      <div class="box"><span class="lbl">Morning</span><span class="value">07:40</span></div>`;
    if (st.m1) {
      const n = st.wanted, sz = Math.round(SIZES[st.h].label * 1.25);
      s += `<div class="box"><span class="lbl ${n ? "alarm" : ""}">${n ? "Wanted" : "Not wanted"}</span><span class="stars">${[0, 1, 2, 3, 4].map(i => star(sz, i < n)).join("")}</span></div>`;
    }
    return s + "</div>";
  }

  function health(st) {
    if (!st.m1) return "";
    const v = st.low ? 22 : 72, n = Math.round(v / 10);
    return `<div class="health box"><span class="lbl ${st.low ? "alarm" : ""}">${st.low ? "Health low" : "Health"}</span>
      <span class="segs ${st.low ? "low" : ""}">${[...Array(10)].map((_, i) => `<i class="${i < n ? "" : "off"}"></i>`).join("")}</span><span class="value">${v}</span></div>`;
  }

  function prompt(st) {
    if (st.scene !== "atShop") return "";
    return `<div class="prompt box">${chip("E")}<span class="t">${SC.job.collect}</span></div>`;
  }

  function toast(st) {
    if (st.scene !== "onWay") return "";
    return `<div class="toast box"><div class="head">${SC.onWay.street}</div><div class="small">Old Kesar &middot; ${SC.district}</div></div>`;
  }

  // the target marker in the 3D view: inside the view when within the camera's half-angle, else a chevron on the edge
  function marker(st, w, h) {
    const p = SC[st.scene], t = SC.dropoff.uv;
    if (st.scene === "atShop") return "";
    const bearing = Math.atan2(t[0] - p.uv[0], -(t[1] - p.uv[1])) * 180 / Math.PI;
    let rel = ((bearing - p.heading + 540) % 360) - 180;
    const half = 40, s = SIZES[h];
    const dia = `<svg width="${s.label * 1.5}" height="${s.label * 1.5}" viewBox="-8 -8 16 16"><rect x="-5" y="-5" width="10" height="10" transform="rotate(45)" fill="${C.mint}" stroke="${C.ink}" stroke-width="1.5"/></svg>`;
    const txt = `<span class="box" style="padding:2px 6px"><span class="body">${SC.dropoff.name}</span> <span class="small">${SC.onWay.left} m</span></span>`;
    if (Math.abs(rel) <= half) {
      const x = Math.round(w / 2 + Math.tan(rel * Math.PI / 180) / Math.tan(half * Math.PI / 180) * w / 2);
      return `<div class="marker" style="left:${x}px;top:${Math.round(h * 0.40)}px;transform:translateX(-50%)">${dia}${txt}</div>`;
    }
    const left = rel < 0, chev = left ? "&lt;" : "&gt;";
    return `<div class="marker" style="${left ? "left" : "right"}:${s.m}px;top:${Math.round(h * 0.45)}px">${left ? `<span class="head" style="color:var(--mint)">${chev}</span>` : ""}${dia}${txt}${left ? "" : `<span class="head" style="color:var(--mint)">${chev}</span>`}</div>`;
  }

  // ------------------------------------------------------------ the map view (shared by the minimap and the full map)
  function mapView(vp, w, h) {
    vp.innerHTML = D.svg;
    const svg = vp.querySelector("svg");
    const world = document.createElementNS(NS, "g");
    [...svg.childNodes].forEach(n => { if (n.nodeName !== "defs") world.appendChild(n); });
    svg.appendChild(world);
    const dyn = document.createElementNS(NS, "g"); world.appendChild(dyn);
    const over = document.createElementNS(NS, "svg"); over.setAttribute("class", "over"); over.setAttribute("viewBox", `0 0 ${w} ${h}`);
    vp.appendChild(over);
    return { svg, world, dyn, over, w, h, labels: [...svg.querySelectorAll(".labels text")] };
  }

  function drawMap(mv, o) {   // o: {cu, cv, ppm, rot, st, labelPx, placePx, showPlaces, mini}
    const { w, h } = mv, ppm = o.ppm;
    mv.svg.setAttribute("viewBox", `${o.cu - w / 2 / ppm} ${o.cv - h / 2 / ppm} ${w / ppm} ${h / ppm}`);
    mv.world.setAttribute("transform", o.rot ? `rotate(${-o.rot} ${o.cu} ${o.cv})` : "");
    for (const t of mv.labels) {
      const place = t.classList.contains("lbl-place");
      t.setAttribute("font-size", (place ? o.placePx : o.labelPx) / ppm);
      t.setAttribute("stroke-width", 3 / ppm);
      t.style.fontFamily = "var(--bodyface)"; t.style.fontWeight = place ? 700 : 400;
      t.style.display = place && !o.showPlaces ? "none" : "";
    }
    const st = o.st, p = SC[st.scene], k = 1 / ppm, R = SC.route.map(q => q.join(",")).join(" ");
    let s = "";
    if (st.scene === "onWay" || o.full) {
      s += `<polyline points="${R}" fill="none" stroke="${C.ink}" stroke-width="7" vector-effect="non-scaling-stroke" stroke-linejoin="round" stroke-linecap="round"/>`;
      s += `<polyline points="${R}" fill="none" stroke="${C.mint}" stroke-width="3.5" vector-effect="non-scaling-stroke" stroke-linejoin="round" stroke-linecap="round"/>`;
    }
    const at = (u, v, inner, rot = 0) => `<g transform="translate(${u} ${v}) rotate(${rot}) scale(${k})">${inner}</g>`;
    const pip = st.scene === "atShop" ? SC.dropoff.uv : SC.dropoff.uv;
    s += at(SC.home[0], SC.home[1], `<rect x="-6" y="-6" width="12" height="12" fill="${C.ink}" stroke="${C.ivory}" stroke-width="2"/><rect x="-2" y="-2" width="4" height="4" fill="${C.ivory}"/>`);
    s += at(pip[0], pip[1], `<rect x="-7" y="-7" width="14" height="14" transform="rotate(45)" fill="${C.mint}" stroke="${C.ink}" stroke-width="2"/>`, o.rot || 0);
    if (st.waypoint) s += at(st.waypoint[0], st.waypoint[1], `<rect x="-7" y="-7" width="14" height="14" transform="rotate(45)" fill="none" stroke="${C.mint}" stroke-width="3"/><rect x="-9" y="-9" width="18" height="18" transform="rotate(45)" fill="none" stroke="${C.ink}" stroke-width="1"/>`, o.rot || 0);
    if (st.m1 && st.wanted) for (const q of SC.police.slice(0, st.wanted > 2 ? 2 : 1))
      s += at(q[0], q[1], `<rect x="-6" y="-6" width="12" height="12" fill="${C.alarm}" stroke="${C.ink}" stroke-width="2"/><rect x="-2" y="-2" width="4" height="4" fill="${C.ink}"/>`);
    s += at(p.uv[0], p.uv[1], `<polygon points="0,-11 8,9 0,4 -8,9" fill="${C.ivory}" stroke="${C.ink}" stroke-width="2.5" stroke-linejoin="round"/>`, p.heading);
    mv.dyn.innerHTML = s;

    // screen-space overlay: rim pip for an off-map target and the north mark (minimap only)
    let ov = "";
    if (o.mini) {
      const toScr = (u, v) => {
        let dx = (u - o.cu) * ppm, dy = (v - o.cv) * ppm;
        const a = -(o.rot || 0) * Math.PI / 180, c = Math.cos(a), sn = Math.sin(a);
        return [w / 2 + dx * c - dy * sn, h / 2 + dx * sn + dy * c];
      };
      const [tx, ty] = toScr(pip[0], pip[1]), inset = 10;
      if (tx < inset || ty < inset || tx > w - inset || ty > h - inset) {
        const dx = tx - w / 2, dy = ty - h / 2, f = Math.min((w / 2 - inset) / Math.abs(dx || 1e-6), (h / 2 - inset) / Math.abs(dy || 1e-6));
        const x = w / 2 + dx * f, y = h / 2 + dy * f, ang = Math.atan2(dy, dx) * 180 / Math.PI + 90;
        ov += `<g transform="translate(${x} ${y}) rotate(${ang})"><polygon points="0,-8 7,6 -7,6" fill="${C.mint}" stroke="${C.ink}" stroke-width="2"/></g>`;
      }
      const [nx, ny] = toScr(o.cu, o.cv - 1000), dx = nx - w / 2, dy = ny - h / 2;
      const f = Math.min((w / 2 - 12) / Math.abs(dx || 1e-6), (h / 2 - 12) / Math.abs(dy || 1e-6));
      const L = SIZES[st.h].label;
      ov += `<g transform="translate(${Math.round(w / 2 + dx * f)} ${Math.round(h / 2 + dy * f)})"><rect x="${-L * 0.7}" y="${-L * 0.7}" width="${L * 1.4}" height="${L * 1.4}" fill="${C.ink}" stroke="${C.line}" stroke-width="2"/>
        <text x="0" y="1" text-anchor="middle" dominant-baseline="central" font-family="KH Silkscreen" font-size="${L}" fill="${C.ivory}">N</text></g>`;
    }
    mv.over.innerHTML = ov;
  }

  function minimap(stage, st) {
    const s = SIZES[st.h], p = SC[st.scene];
    const el = stage.querySelector(".mini");
    const mv = mapView(el.querySelector(".vp"), s.mini, s.mini);
    drawMap(mv, { cu: p.uv[0], cv: p.uv[1], ppm: s.mini / 170, rot: st.mini === "heading" ? p.heading : 0, st, labelPx: 0, placePx: 0, mini: true });
  }
  const miniHtml = st => `<div class="mini"><div class="hint"><span class="lbl">${chip("M")} Map</span></div><div class="box"><div class="vp"></div><div class="strip"><span class="small">${SC[st.scene].street}</span></div></div></div>`;

  // ------------------------------------------------------------ the full-screen map
  function legendRow(sw, text) { return `<span>${sw}</span><span class="small">${text}</span>`; }
  function sw(fill, extra = "") { return `<svg width="22" height="14"><rect x="1" y="1" width="20" height="12" fill="${fill}" ${extra}/></svg>`; }

  function fullMap(stage, st, w, h) {
    const s = SIZES[st.h], fm = stage.querySelector(".fullmap");
    if (!st.mapOpen) { fm.classList.remove("open"); return; }
    fm.classList.add("open");
    fm.classList.toggle("nolabels", !st.labels);
    fm.classList.toggle("nophs", !st.phs);
    const p = SC[st.scene];
    const wp = st.waypoint ? `${Math.round(Math.hypot(st.waypoint[0] - p.uv[0], st.waypoint[1] - p.uv[1]))} m in a straight line` : "None. Enter sets one at the crosshair.";
    fm.querySelector(".side").innerHTML = `
      <div class="title" data-glitch>Kesar <em>map</em></div>
      <div><div class="lbl">You are here</div><div class="body">${p.street}</div><div class="small">Old Kesar &middot; ${SC.district}</div></div>
      <div class="rule"></div>
      <div><div class="lbl mint">Job</div><div class="body">${st.scene === "atShop" ? SC.pickup.name : SC.dropoff.name}</div>
        <div class="small">${st.scene === "atShop" ? "Here" : SC.onWay.left + " m by the lanes"} &middot; ${SC.dropoff.street}</div></div>
      <div><div class="lbl">Waypoint</div><div class="small">${wp}</div></div>
      <div class="rule"></div>
      <div class="legend">
        ${legendRow(`<svg width="22" height="14"><polygon points="11,1 21,7 11,13 1,7" fill="${C.mint}" stroke="${C.ink}" stroke-width="1.5"/></svg>`, "Job target")}
        ${legendRow(`<svg width="22" height="14"><rect x="1" y="5" width="20" height="4" fill="${C.mint}"/></svg>`, "Route")}
        ${legendRow(`<svg width="22" height="14"><polygon points="11,1 17,13 11,10 5,13" fill="${C.ivory}" stroke="${C.ink}"/></svg>`, "You")}
        ${legendRow(`<svg width="22" height="14"><rect x="5" y="1" width="12" height="12" fill="${C.ink}" stroke="${C.ivory}" stroke-width="2"/></svg>`, "Home")}
        ${legendRow(sw(D.tones.arterial), "Road")}
        ${legendRow(sw(D.tones.shop), "Shop")}
        ${legendRow(sw(D.tones.home), "Home or flats")}
        ${legendRow(sw(D.tones.civic, `stroke="${C.ivory}"`), "Civic, ghat")}
        ${legendRow(sw("url(#kh-hatch-legend)", `stroke="${D.tones.hatch}"`), "Coming soon")}
        ${legendRow(sw("none", `stroke="${C.line}" stroke-dasharray="3 3"`), "Ruin")}
        ${legendRow(`<svg width="22" height="14"><rect x="1" y="1" width="20" height="12" fill="${D.tones.water}"/><rect x="4" y="6" width="9" height="1" fill="${C.line}"/></svg>`, "Water")}
        ${legendRow(sw(D.tones.green), "Garden")}
        ${st.m1 ? legendRow(`<svg width="22" height="14"><rect x="5" y="1" width="12" height="12" fill="${C.alarm}" stroke="${C.ink}" stroke-width="2"/></svg>`, "Police") : ""}
      </div>
      <svg width="0" height="0" style="position:absolute"><defs><pattern id="kh-hatch-legend" width="4" height="4" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><rect width="4" height="4" fill="${D.tones.home}" opacity="0.35"/><rect width="1.5" height="4" fill="${D.tones.hatch}"/></pattern></defs></svg>
      <div class="rule"></div>
      <div class="keys">
        <span>${chip("W A S D")}</span><span class="small">Pan (or the arrows)</span>
        <span>${chip("+ &minus;")}</span><span class="small">Zoom (or two-finger scroll)</span>
        <span>${chip("C")}</span><span class="small">Centre on you</span>
        <span>${chip("Enter")}</span><span class="small">Waypoint at the crosshair</span>
        <span>${chip("X")}</span><span class="small">Clear the waypoint</span>
        <span>${chip("L")}</span><span class="small">Labels on or off</span>
        <span>${chip("M")}</span><span class="small">Close (Esc too)</span>
      </div>`;
    const main = fm.querySelector(".main");
    const mw = Math.round(w * 0.73) - 0, mh = h;
    const vp = main.querySelector(".vp");
    const mv = mapView(vp, mw, mh);
    const base = mh * 0.94 / D.size;
    st.map = st.map || { cu: p.uv[0], cv: p.uv[1], z: 2 };
    const Z = [1, 1.5, 2, 3, 4, 6];
    const t = SIZES[st.h][st.type];
    const redraw = () => {
      const ppm = base * Z[st.map.z];
      drawMap(mv, { cu: st.map.cu, cv: st.map.cv, ppm, rot: 0, st, labelPx: t.map, placePx: t.map, showPlaces: Z[st.map.z] >= 2, full: true });
      const info = lookup(mv, st.map.cu, st.map.cv);
      main.querySelector(".info").innerHTML = `<span class="body">${info[0]}</span>${info[1] ? ` <span class="small">&middot; ${info[1]}</span>` : ""}`;
      const nice = [10, 20, 25, 50, 100, 200], target = 110 / ppm, m = nice.reduce((a, b) => Math.abs(b - target) < Math.abs(a - target) ? b : a);
      main.querySelector(".scale").innerHTML = `<span class="small">${m} m &middot; zoom ${Z[st.map.z]}x</span><i style="width:${Math.round(m * ppm)}px"></i>`;
    };
    st.mapApi = {
      pan(dx, dy) { const ppm = base * Z[st.map.z]; st.map.cu += dx * mw * 0.2 / ppm; st.map.cv += dy * mh * 0.2 / ppm; clamp(); redraw(); },
      zoom(d) { st.map.z = Math.max(0, Math.min(Z.length - 1, st.map.z + d)); redraw(); },
      centre() { st.map.cu = p.uv[0]; st.map.cv = p.uv[1]; redraw(); },
      waypoint() { st.waypoint = [st.map.cu, st.map.cv]; st.rerender(); },
      clear() { st.waypoint = null; st.rerender(); },
    };
    const clamp = () => { st.map.cu = Math.max(0, Math.min(D.size, st.map.cu)); st.map.cv = Math.max(0, Math.min(D.size, st.map.cv)); };
    vp.onclick = e => {   // a single click (a touchpad tap) centres the map there: no drag needed
      const r = vp.getBoundingClientRect(), sc = r.width / mw, ppm = base * Z[st.map.z];
      st.map.cu += ((e.clientX - r.left) / sc - mw / 2) / ppm; st.map.cv += ((e.clientY - r.top) / sc - mh / 2) / ppm; clamp(); redraw();
    };
    vp.onwheel = e => { e.preventDefault(); st.mapApi.zoom(e.deltaY < 0 ? 1 : -1); };
    main.querySelector(".btns").innerHTML = `<button data-a="zi">+</button><button data-a="u">&uarr;</button><button data-a="zo">&minus;</button>
      <button data-a="l">&larr;</button><button data-a="c">C</button><button data-a="r">&rarr;</button>
      <button data-a="wp">Set</button><button data-a="d">&darr;</button><button data-a="x">Clr</button>`;
    main.querySelector(".btns").onclick = e => {
      const a = e.target.dataset.a, A = st.mapApi;
      ({ zi: () => A.zoom(1), zo: () => A.zoom(-1), u: () => A.pan(0, -1), d: () => A.pan(0, 1), l: () => A.pan(-1, 0), r: () => A.pan(1, 0), c: A.centre, wp: A.waypoint, x: A.clear }[a] || (() => {}))();
    };
    redraw();
    glitch(fm.querySelector("[data-glitch]"));
  }

  // what is under the crosshair: computed from the drawn shapes (not the screen), so it works wherever the frame is scrolled
  function lookup(mv, u, v) {
    if (!mv.index) {
      const poly = el => { const a = el.getAttribute("points").trim().split(/[\s,]+/).map(Number); const o = []; for (let i = 0; i < a.length; i += 2) o.push([a[i], a[i + 1]]); return o; };
      mv.index = { slots: [...mv.svg.querySelectorAll("polygon.slot")].map(e => [poly(e), e]),
        streets: [...mv.svg.querySelectorAll("polygon.st")].map(e => [poly(e), e]),
        lanes: [...mv.svg.querySelectorAll("polyline.st")].map(e => [poly(e), e, +e.getAttribute("stroke-width")]) };
    }
    const inside = (P, x, y) => { let c = false; for (let i = 0, j = P.length - 1; i < P.length; j = i++) { const [xi, yi] = P[i], [xj, yj] = P[j]; if ((yi > y) !== (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) c = !c; } return c; };
    for (const [P, e] of mv.index.slots.slice().reverse()) if (inside(P, u, v)) return [e.dataset.n, e.dataset.s || ""];
    for (const [P, e] of mv.index.streets) if (inside(P, u, v)) return [e.dataset.n, "Street"];
    for (const [P, e, wd] of mv.index.lanes) for (let i = 0; i + 1 < P.length; i++) {
      const [ax, ay] = P[i], [bx, by] = P[i + 1], dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1, t = Math.max(0, Math.min(1, ((u - ax) * dx + (v - ay) * dy) / L));
      if (Math.hypot(u - ax - t * dx, v - ay - t * dy) < wd / 2 + 0.5) return [e.dataset.n, "Lane"];
    }
    return ["Open ground", ""];
  }

  // the approved opening scramble, on the map title only (a screen heading); never on values, names or controls
  function glitch(el) {
    if (!el) return;
    const keep = el.innerHTML, txt = el.textContent, chars = "#%&*+=?@";
    const idx = [1, 3, 6].filter(i => i < txt.length && txt[i] !== " ");
    let n = 0;
    const tick = () => {
      if (n++ > 6) { el.innerHTML = keep; return; }
      const a = [...txt]; idx.forEach(i => a[i] = chars[(Math.random() * chars.length) | 0]);
      el.innerHTML = `${a.slice(0, 6).join("")}<em>${a.slice(6).join("")}</em>`.replace(/<em> /, " <em>");
      setTimeout(tick, 45);
    };
    tick();
  }

  // ------------------------------------------------------------ a placeholder 3D view behind the HUD (not a look proposal)
  function backdrop(kind) {
    const N = kind === "noon"
      ? { sky: ["#cdbb97", "#d6c6a3", "#dfd0ae"], far: "#b8a684", wallL: "#9a8261", wallR: "#a68c68", side: "#7d6a50", ground: "#9d8b6d", lane: "#8b7a5f", win: "#4a3f33", awn: "#6f5b45" }
      : { sky: ["#3b3a52", "#7a5a52", "#c58a52"], far: "#4f4048", wallL: "#3d3236", wallR: "#463a3c", side: "#2e2629", ground: "#4b3f3a", lane: "#3e3431", win: "#e9b56a", awn: "#2a2224" };
    let s = `<svg class="backdrop" viewBox="0 0 1600 900" preserveAspectRatio="xMidYMid slice">
      <rect width="1600" height="300" fill="${N.sky[0]}"/><rect y="300" width="1600" height="110" fill="${N.sky[1]}"/><rect y="410" width="1600" height="80" fill="${N.sky[2]}"/>
      <polygon points="560,470 600,380 640,390 650,330 700,335 720,300 760,310 800,280 850,300 880,340 930,330 960,380 1040,390 1060,470" fill="${N.far}"/>
      <polygon points="0,900 640,490 960,490 1600,900" fill="${N.ground}"/>
      <polygon points="700,900 770,490 830,490 900,900" fill="${N.lane}"/>
      <polygon points="0,0 560,330 560,505 0,900" fill="${N.wallL}"/>
      <polygon points="1600,0 1060,330 1060,505 1600,900" fill="${N.wallR}"/>`;
    for (let i = 0; i < 4; i++) {   // windows and doors receding
      const x = 60 + i * 130, y = 180 + i * 40, wd = 70 - i * 12, ht = 110 - i * 20;
      s += `<rect x="${x}" y="${y}" width="${wd}" height="${ht}" fill="${N.win}"/><rect x="${1600 - x - wd}" y="${y}" width="${wd}" height="${ht}" fill="${N.win}"/>`;
      s += `<polygon points="${x - 20},${y + ht + 40} ${x + wd + 30},${y + ht + 30} ${x + wd + 30},${y + ht + 55} ${x - 20},${y + ht + 75}" fill="${N.awn}"/>`;
    }
    return s + `<rect x="0" y="0" width="1600" height="40" fill="${N.side}" opacity="0.4"/></svg>`;
  }

  // ------------------------------------------------------------ one HUD frame
  function frameHtml(st, w, h) {
    return `<div class="screen" style="width:${w}px;height:${h}px;${vars(h, st.type, st.panelA)}">
      ${backdrop(st.backdrop)}
      <div class="hud">${card(st, h)}${topRight(st)}${toast(st)}<div class="dot"></div>${prompt(st)}${marker(st, w, h)}${health(st)}${miniHtml(st)}</div>
      <div class="fullmap"><div class="side"></div><div class="main"><div class="vp"></div><div class="cross"></div><div class="info box"></div><div class="btns"></div><div class="scale box"></div></div></div>
    </div>`;
  }

  function segCtl(label, key, opts, st) {
    return `<span class="seg"><span>${label}</span>${opts.map(([v, t]) => `<button data-k="${key}" data-v="${v}" class="${String(st[key]) === String(v) ? "on" : ""}">${t}</button>`).join("")}</span>`;
  }

  function mountHud(w, h) {
    const st = { h, type: "B", mini: "north", scene: "onWay", m1: true, wanted: 2, low: false, backdrop: "noon", panelA: 0.86,
      mapOpen: false, labels: true, phs: true, waypoint: null, fit: false };
    for (const [k, v] of new URLSearchParams(location.search)) if (k in st) st[k] = typeof st[k] === "boolean" ? v === "true" : typeof st[k] === "number" ? +v : v;
    const stage = document.getElementById("stage"), ctl = document.getElementById("controls");
    st.rerender = () => {
      ctl.innerHTML = [
        segCtl("Type", "type", [["A", "A: all pixel"], ["B", "B: pixel heads + sans body"]], st),
        segCtl("Minimap", "mini", [["north", "North-up"], ["heading", "Heading-up"]], st),
        segCtl("Moment", "scene", [["atShop", "At the kirana"], ["onWay", "On the way"]], st),
        segCtl("M1 parts", "m1", [[false, "Off"], [true, "On"]], st),
        segCtl("Wanted", "wanted", [[0, "0"], [2, "2"], [4, "4"]], st),
        segCtl("Health", "low", [[false, "72"], [true, "Low"]], st),
        segCtl("Panels", "panelA", [[0.86, "86 %"], [1, "Opaque"]], st),
        segCtl("Backdrop", "backdrop", [["noon", "Noon"], ["dusk", "Dusk"]], st),
        segCtl("Map", "mapOpen", [[false, "Closed"], [true, "Open (M)"]], st),
        segCtl("Coming soon plots", "phs", [[true, "Show"], [false, "Hide"]], st),
        segCtl("View", "fit", [[false, "100 % (crisp)"], [true, "Fit window (soft)"]], st),
      ].join("");
      const k = st.fit ? Math.min(1, (window.innerWidth - 30) / w) : 1;
      stage.innerHTML = `<div style="width:${w * k}px;height:${h * k}px"><div style="transform:scale(${k});transform-origin:0 0;width:${w}px">${frameHtml(st, w, h)}</div></div>`;
      minimap(stage, st);
      fullMap(stage, st, w, h);
    };
    ctl.onclick = e => {
      const b = e.target.closest("button"); if (!b) return;
      const cur = st[b.dataset.k], v = b.dataset.v;
      st[b.dataset.k] = typeof cur === "boolean" ? v === "true" : typeof cur === "number" ? +v : v;
      st.rerender();
    };
    document.addEventListener("keydown", e => {
      const k = e.key.toLowerCase();
      if (!st.mapOpen) { if (k === "m") { st.mapOpen = true; st.rerender(); } return; }
      const A = st.mapApi, m = {
        w: () => A.pan(0, -1), arrowup: () => A.pan(0, -1), s: () => A.pan(0, 1), arrowdown: () => A.pan(0, 1),
        a: () => A.pan(-1, 0), arrowleft: () => A.pan(-1, 0), d: () => A.pan(1, 0), arrowright: () => A.pan(1, 0),
        "+": () => A.zoom(1), "=": () => A.zoom(1), "-": () => A.zoom(-1), c: A.centre, enter: A.waypoint, x: A.clear,
        l: () => { st.labels = !st.labels; st.rerender(); }, m: () => { st.mapOpen = false; st.rerender(); }, escape: () => { st.mapOpen = false; st.rerender(); },
      }[k];
      if (m) { e.preventDefault(); m(); }
    });
    st.rerender();
  }

  // ------------------------------------------------------------ the doc pages
  function mountTypography() {
    const el = document.getElementById("spec");
    let out = "";
    for (const h of [720, 900, 1080]) {
      const w = h === 720 ? 1280 : h === 900 ? 1600 : 1920, s = SIZES[h];
      out += `<h2>${w} &times; ${h}${h === 900 ? " <em>(his window)</em>" : ""}</h2><div class="specimen">`;
      for (const type of ["A", "B"]) {
        const t = s[type];
        out += `<div class="spec screen" style="${vars(h, type, 1)}">
          <div class="cap">Option ${type}: ${type === "A" ? "all pixel (Silkscreen Bold + Pixelify Sans)" : "pixel headings (Silkscreen Bold) + Noto Sans body"}</div>
          <div class="title">Kesar <em>map</em></div><div class="cap">Title, Silkscreen Bold ${s.title} px (${s.title / 8} &times; 8)</div>
          <div class="head">Desai house</div><div class="cap">Head, Silkscreen Bold ${s.head} px (${s.head / 8} &times; 8)</div>
          <div><span class="lbl mint">Job</span> <span class="lbl">Wallet</span> <span class="lbl alarm">Wanted</span> ${chip("E")}</div><div class="cap">Label and key chip, Silkscreen Bold ${s.label} px (2 &times; 8)</div>
          <div class="body">Hand over the groceries</div><div class="cap">Body, ${type === "A" ? "Pixelify Sans" : "Noto Sans"} ${t.body} px</div>
          <div class="value">${money(1240)} &middot; 176 m &middot; 07:40</div><div class="cap">Value (numbers), ${type === "A" ? "Pixelify Sans" : "Noto Sans Bold, tabular figures"} ${t.value} px</div>
          <div class="small">Desai ni Pol &middot; Old Kesar</div><div class="cap">Small (context, muted), ${t.small} px</div>
          <div style="font-size:var(--prompt);line-height:var(--promptLH)">${chip("E")} Take Desai aunty's groceries</div><div class="cap">Prompt, ${t.prompt} px</div>
        </div>`;
      }
      out += "</div>";
    }
    el.innerHTML = out;
    const tb = document.getElementById("sizes");
    const roles = [["Title (screen titles, map)", "title", 1], ["Head (place name, toast)", "head", 1], ["Label and key chip", "label", 1],
      ["Body (sentences)", "body"], ["Value (money, metres, time)", "value"], ["Small (context)", "small"], ["Prompt", "prompt"], ["Map street labels", "map"]];
    let r = `<tr><th>Role</th><th>Face</th>${[720, 900, 1080].map(h => `<th>${h === 720 ? 1280 : h === 900 ? 1600 : 1920}&times;${h} A</th><th>B</th>`).join("")}</tr>`;
    for (const [name, key, px] of roles) {
      r += `<tr><td>${name}</td><td>${px ? "Silkscreen Bold (both)" : "A: Pixelify Sans / B: Noto Sans"}</td>`;
      for (const h of [720, 900, 1080]) r += px ? `<td colspan="2">${SIZES[h][key]} px</td>` : `<td>${SIZES[h].A[key]} px</td><td>${SIZES[h].B[key]} px</td>`;
      r += "</tr>";
    }
    r += `<tr><td>Margin / border / minimap / job card width</td><td>layout</td>${[720, 900, 1080].map(h => `<td colspan="2">${SIZES[h].m} / ${SIZES[h].b} / ${SIZES[h].mini} / ${SIZES[h].cardW} px</td>`).join("")}</tr>`;
    tb.innerHTML = r;
  }

  function mountComponents() {
    const el = document.getElementById("comps"), h = 900;
    const mk = (type, w, ht, inner, extra = {}) => `<div class="screen" style="width:${w}px;height:${ht}px;${vars(h, type, 0.86)}">${backdrop(extra.bd || "noon")}<div class="hud">${inner}</div></div>`;
    const base = { h, scene: "onWay", m1: true, wanted: 2, low: false, mini: "north" };
    const fig = (cap, html) => `<figure>${html}<figcaption>${cap}</figcaption></figure>`;
    let o = "";
    for (const type of ["A", "B"]) {
      o += `<h2>Option ${type} <em>${type === "A" ? "all pixel" : "pixel heads + sans body"}</em>, drawn at the 1600 &times; 900 sizes</h2><div class="comp-grid">`;
      o += fig("Job card, on the way: the place name is the largest text on the HUD (level 1); the verb under it; metres and the street; pay with a label.", mk(type, 520, 250, card({ ...base }, h)));
      o += fig("Job card at the pickup: distance reads Here.", mk(type, 520, 250, card({ ...base, scene: "atShop" }, h)));
      o += fig("Interaction prompt, PC: the bound key in a chip (from ControlSettings in the game), the verb in prompt size. Centred, just under the view centre.", mk(type, 520, 110, `<div class="prompt box" style="top:50%;transform:translate(-50%,-50%)">${chip("E")}<span class="t">${SC.job.collect}</span></div>`));
      o += fig("Interaction prompt, touch: the whole plate is the button (mint outline = the selected control, as approved). Shown for completeness; PC comes first.", mk(type, 520, 110, `<div class="prompt box" style="top:50%;transform:translate(-50%,-50%);border-color:var(--mint);padding:14px 26px"><span class="t">${SC.job.collect}</span></div>`));
      o += fig("Refused prompt: the reason in words, Alarm only beside the label.", mk(type, 520, 110, `<div class="prompt box" style="top:50%;transform:translate(-50%,-50%)"><span class="lbl alarm">Closed</span><span class="t">Opens at 09:00</span></div>`));
      o += fig("Money, time and wanted (top right). Wallet ivory. The amber state is only for an amount owed and always says Unpaid.", mk(type, 520, 210, topRight({ ...base }) + `<div class="box" style="position:absolute;left:var(--m);top:var(--m);padding:9px 14px;display:flex;gap:12px;align-items:baseline"><span class="lbl amber">Unpaid</span><span class="value" style="color:var(--amber)">${money(40)}</span></div>`));
      o += fig("Health, M1: ten segments and the number; low turns Alarm and the label says Health low.", mk(type, 520, 170, health({ ...base }) + `<div style="position:absolute;left:0;top:0;width:100%">${health({ ...base, low: true }).replace('class="health box"', 'class="health box" style="bottom:auto;top:var(--m)"')}</div>`));
      o += fig("Place toast on entering a named street (fades after about 3 s).", mk(type, 640, 120, toast({ ...base })));
      o += "</div>";
    }
    el.innerHTML = o;
    // minimaps (both orientations) at 1600 x 900 sizes
    const mm = document.getElementById("minis");
    let m = "";
    const opts = [["north", "onWay", "North-up (proposed default): the map never turns; the arrow turns. Matches the full map, so what he learns on one is true on the other."],
      ["heading", "onWay", "Heading-up (option in Settings): the map turns so ahead is up; the N chip moves round the rim."],
      ["north", "atShop", "At the kirana: the target is off the minimap, so a rim pip points to it."]];
    opts.forEach((x, i) => m += `<figure><div class="screen" id="mm${i}" style="width:256px;height:296px;${vars(900, "B", 0.86)}">${backdrop("noon")}<div class="hud">${miniHtml({ scene: x[1] })}</div></div><figcaption>${x[2]}</figcaption></figure>`);
    mm.innerHTML = m;
    opts.forEach((x, i) => minimap(document.getElementById("mm" + i), { h: 900, mini: x[0], scene: x[1], m1: false }));
  }

  return { mountHud, mountTypography, mountComponents, SIZES };
})();
