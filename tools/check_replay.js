// Runs site/replay.js in Node with a stand-in canvas and page, draws every saved step of every level,
// and fails on any script error. Usage: node tools/check_replay.js
"use strict";
const fs = require("fs"), path = require("path"), vm = require("vm");
const site = path.join(__dirname, "..", "site");
const data = JSON.parse(fs.readFileSync(path.join(site, "data", "recording.json"), "utf8"));
let calls = 0;
const ctx = new Proxy({}, { get: (t, k) => (k in t ? t[k] : () => { calls++; }), set: (t, k, v) => { t[k] = v; return true; } });
function el(id) {
  return { id, value: "1", max: 0, textContent: "", innerHTML: "", listeners: {}, children: [],
    getContext: () => ctx, width: 1280, height: 800,
    addEventListener(ev, fn) { this.listeners[ev] = fn; }, appendChild(c) { this.children.push(c); } };
}
const els = {};
const document = {
  getElementById: id => (els[id] = els[id] || el(id)),
  querySelector: q => (els[q] = els[q] || el(q)),
  createElement: tag => el(tag),
};
let rafFn = null, fetched = null;
const sandbox = {
  document, console, Math, JSON, parseInt, parseFloat,
  requestAnimationFrame: fn => { rafFn = fn; },
  fetch: () => (fetched = Promise.resolve({ json: () => Promise.resolve(data) })),
};
vm.createContext(sandbox);
vm.runInContext(fs.readFileSync(path.join(site, "replay.js"), "utf8") + "\n;this.__load = load; this.__state = () => ({ frame, lvl });", sandbox);
fetched.then(() => new Promise(r => setTimeout(r, 0))).then(() => {
  if (!els.banner.innerHTML.includes("recording of a real run")) throw new Error("banner does not say it is a recording");
  let frames = 0;
  data.levels.forEach((L, i) => {
    sandbox.__load(i);
    for (let f = 0; f < L.frames.length; f++) { els.scrub.value = String(f); els.scrub.listeners.input(); frames++; }
  });
  // run the animation loop for a few simulated seconds too
  let t = 0;
  for (let i = 0; i < 600 && rafFn; i++) { const fn = rafFn; rafFn = null; t += 16.7; fn(t); }
  const rows = els["#results tbody"].children.length;
  console.log(`replay.js drew ${frames} saved steps over ${data.levels.length} levels, ${rows} result rows, ${calls} canvas calls, no errors`);
}).catch(e => { console.error("FAILED:", e); process.exit(1); });
