// Draws the saved steps from data/recording.json. It does not simulate anything.
"use strict";
const T = 40;            // pixels per tile on the canvas
const HUD = 80;          // pixels above the board for the text line
const C = {
  sky: "#0f1626", wall: "#2c3e66", edge: "#4a6aa8", spike: "#e05a5a", dropFill: "#1e4637",
  dropEdge: "#3fbf7f", parcel: "#f0b542", tape: "#96641e", body: "#e8eef7", visor: "#5ad1e6",
};
const canvas = document.getElementById("view");
const ctx = canvas.getContext("2d");
const levelSel = document.getElementById("level");
const speedSel = document.getElementById("speed");
const scrub = document.getElementById("scrub");
const playBtn = document.getElementById("play");
let rec = null, lvl = null, frame = 0, playing = true, acc = 0, last = 0, hold = 0;

function solid(g, x, y) { return y < 0 || y >= g.length || x < 0 || x >= g[0].length || g[y][x] === "#"; }

function drawBoard(L) {
  const g = L.grid;
  ctx.fillStyle = C.sky; ctx.fillRect(0, HUD, canvas.width, canvas.height - HUD);
  for (let y = 0; y < g.length; y++) for (let x = 0; x < g[y].length; x++) {
    const ch = g[y][x], px = x * T, py = HUD + y * T;
    if (ch === "#") {
      ctx.fillStyle = C.wall; ctx.fillRect(px, py, T, T);
      ctx.fillStyle = C.edge;
      if (!solid(g, x, y - 1)) ctx.fillRect(px, py, T, 5);
      if (!solid(g, x, y + 1)) ctx.fillRect(px, py + T - 5, T, 5);
    } else if (ch === "^") {
      const up = solid(g, x, y + 1) || !solid(g, x, y - 1);
      ctx.fillStyle = C.spike;
      for (let k = 0; k < 2; k++) {
        const x0 = px + k * T / 2;
        ctx.beginPath();
        if (up) { ctx.moveTo(x0 + 2, py + T); ctx.lineTo(x0 + T / 4, py + 8); ctx.lineTo(x0 + T / 2 - 2, py + T); }
        else { ctx.moveTo(x0 + 2, py); ctx.lineTo(x0 + T / 4, py + T - 8); ctx.lineTo(x0 + T / 2 - 2, py); }
        ctx.fill();
      }
    } else if (ch === "D") {
      ctx.fillStyle = C.dropFill; ctx.fillRect(px, py, T, T);
      ctx.strokeStyle = C.dropEdge; ctx.lineWidth = 3; ctx.strokeRect(px + 1.5, py + 1.5, T - 3, T - 3);
    }
  }
}

function drawParcel(cx, cy, alpha) {
  const s = T * 0.6;
  ctx.globalAlpha = alpha;
  ctx.fillStyle = C.parcel; ctx.fillRect(cx - s / 2, cy - s / 2, s, s);
  ctx.strokeStyle = C.tape; ctx.lineWidth = 3; ctx.strokeRect(cx - s / 2, cy - s / 2, s, s);
  ctx.beginPath(); ctx.moveTo(cx, cy - s / 2); ctx.lineTo(cx, cy + s / 2); ctx.moveTo(cx - s / 2, cy); ctx.lineTo(cx + s / 2, cy); ctx.stroke();
  ctx.globalAlpha = 1;
}

function drawCourier(x, y, w, h, gravity, facing) {
  // drawn upright in a 14 x 18 grid, mirrored for facing and gravity
  ctx.save();
  ctx.translate(x + w / 2, y + h / 2);
  ctx.scale(facing < 0 ? -w / 14 : w / 14, gravity < 0 ? -h / 18 : h / 18);
  ctx.translate(-7, -9);
  ctx.fillStyle = C.body;
  ctx.fillRect(3, 14, 3, 4); ctx.fillRect(8, 14, 3, 4);  // legs
  ctx.fillRect(2, 5, 10, 9);                              // body
  ctx.fillRect(3, 0, 8, 5);                               // head
  ctx.fillStyle = C.visor; ctx.fillRect(6, 2, 5, 2);
  ctx.restore();
}

const EVENT_TEXT = { 1: "flip", 2: "picked up a parcel", 3: "delivered", 4: "hit spikes", 5: "all parcels delivered" };
let flash = "", flashUntil = 0;

function draw() {
  const L = lvl, f = L.frames[frame], sub = rec.sub_units_per_tile, k = T / sub;
  drawBoard(L);
  const [x, y, g, facing, carrying, mask, ev] = f;
  L.parcels.forEach((p, i) => {
    if (mask & (1 << i)) { const d = L.drops[i % L.drops.length]; drawParcel(d[0] * T + T / 2, HUD + d[1] * T + T / 2, 0.45); }
    else if (carrying !== i) drawParcel(p[0] * T + T / 2, HUD + p[1] * T + T / 2, 1);
  });
  const w = rec.body[0] * k, h = rec.body[1] * k, px = x * k, py = HUD + y * k;
  drawCourier(px, py, w, h, g, facing);
  if (carrying >= 0) drawParcel(px + w / 2, py + h / 2 - g * 0.7 * T, 1);
  if (ev) { flash = EVENT_TEXT[ev] || ""; flashUntil = frame + 45; }
  if (frame > flashUntil || frame < flashUntil - 45) flash = "";
  ctx.fillStyle = "#0a0f1b"; ctx.fillRect(0, 0, canvas.width, HUD);
  ctx.fillStyle = C.body; ctx.font = "bold 26px system-ui, sans-serif";
  const t = (frame + 1) / rec.steps_per_second;
  const delivered = L.parcels.filter((_, i) => mask & (1 << i)).length;
  ctx.fillText(`${L.name}   time ${t.toFixed(2)} s / par ${L.par} s   parcels ${delivered}/${L.parcels.length}`, 16, 34);
  ctx.font = "20px system-ui, sans-serif"; ctx.fillStyle = "#f0b542";
  ctx.fillText(`Recording of a real run, ${rec.recorded_at.slice(0, 10)}   step ${frame + 1} of ${L.frames.length}`, 16, 64);
  if (flash) { ctx.fillStyle = C.visor; ctx.textAlign = "right"; ctx.fillText(flash, canvas.width - 16, 64); ctx.textAlign = "left"; }
  scrub.value = frame;
}

function load(i) {
  lvl = rec.levels[i]; frame = 0; acc = 0; hold = 0; flash = "";
  scrub.max = lvl.frames.length - 1;
  draw();
}

function tick(now) {
  const dt = Math.min(0.1, (now - last) / 1000); last = now;
  if (playing && lvl) {
    if (frame >= lvl.frames.length - 1) {
      hold += dt;
      if (hold > 2) { const next = (rec.levels.indexOf(lvl) + 1) % rec.levels.length; levelSel.value = next; load(next); }
    } else {
      acc += dt * rec.steps_per_second * parseFloat(speedSel.value);
      while (acc >= 1 && frame < lvl.frames.length - 1) { frame++; acc -= 1; }
      draw();
    }
  }
  requestAnimationFrame(tick);
}

fetch("data/recording.json").then(r => r.json()).then(data => {
  rec = data;
  document.getElementById("banner").innerHTML =
    `This is a <strong>recording of a real run</strong> made on ${rec.recorded_at.slice(0, 10)}, not the game running in your browser. ` +
    `The solver's route for each level was played through the game's rule code under ${rec.runtime} and every step was saved; this page draws the saved steps.`;
  const body = document.querySelector("#results tbody");
  rec.levels.forEach((L, i) => {
    const o = document.createElement("option"); o.value = i; o.textContent = `${i + 1}. ${L.name}`; levelSel.appendChild(o);
    const r = L.result, tr = document.createElement("tr");
    tr.innerHTML = `<td>${i + 1}. ${L.name}</td><td>${r.seconds.toFixed(2)} s</td><td>${L.par} s</td><td>${r.flips}</td><td>${r.deaths}</td><td>${"*".repeat(r.stars)}</td><td>${r.score}</td>`;
    body.appendChild(tr);
  });
  load(0);
  requestAnimationFrame(t => { last = t; tick(t); });
}).catch(err => { document.getElementById("banner").textContent = "Could not load data/recording.json: " + err; });

levelSel.addEventListener("change", () => load(parseInt(levelSel.value, 10)));
playBtn.addEventListener("click", () => { playing = !playing; playBtn.textContent = playing ? "Pause" : "Play"; });
document.getElementById("restart").addEventListener("click", () => load(rec.levels.indexOf(lvl)));
scrub.addEventListener("input", () => { frame = parseInt(scrub.value, 10); hold = 0; draw(); });
