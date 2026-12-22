// Renders a page in headless Microsoft Edge, never in a window, and reads its layout report from the rendered DOM.
//
//     node render.mjs index.html <out-folder>
//
// Edge runs with its own throwaway profile in <out-folder>, and is driven over the DevTools protocol (Node's own
// WebSocket, no package): on this machine `msedge --dump-dom` hands the page to a relaunched process that does not
// write to this one's output. Once the page and its fonts have loaded, the page's own check (overlap.js) has written
// its report into #layout-check and data-layout on <html>; this reads both, in light and then in dark (where it runs
// checkLayout() again), saves the rendered DOM and a picture of each. Then, in light, at each width of FIT it runs
// checkLayout() again and measures every figure: a drawing wider than its figure scrolls sideways, which the label check
// cannot see. It closes Edge, and exits 1 unless light and dark say clean and every figure fits at every width.
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join, resolve } from "node:path";
import { pathToFileURL } from "node:url";

const EDGE = "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe";
const WIDTH = 1280, HEIGHT = 900;
// The widths the fit pass measures: the page's own, and a small laptop's window, 1,024 px (#1449's review, F5).
const FIT = [WIDTH, 1024];
const [pagePath, outArg] = process.argv.slice(2);
if (!pagePath || !outArg) {
  console.error("usage: node render.mjs <page.html> <out-folder>");
  process.exit(2);
}
const out = resolve(outArg);
const profile = join(out, "edge-profile");
rmSync(profile, { recursive: true, force: true });
mkdirSync(profile, { recursive: true });
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));

spawn(EDGE, ["--headless=new", "--disable-gpu", "--no-first-run", "--no-default-browser-check",
  "--disable-extensions", `--user-data-dir=${profile}`, "--remote-debugging-port=0",
  `--window-size=${WIDTH},${HEIGHT}`, "about:blank"], { stdio: "ignore", detached: true }).unref();

// Edge writes the port it chose, and the browser's own address, to DevToolsActivePort in its profile.
const portFile = join(profile, "DevToolsActivePort");
let port, browserPath;
for (let i = 0; i < 200 && !browserPath; i++) {
  await sleep(100);
  if (existsSync(portFile)) [port, browserPath] = readFileSync(portFile, "utf8").trim().split(/\r?\n/);
}
if (!browserPath) throw new Error("headless Edge did not start");

const ws = new WebSocket(`ws://127.0.0.1:${port}${browserPath}`);
await new Promise((done, fail) => { ws.onopen = done; ws.onerror = fail; });
let next = 0;
const waiting = new Map(), events = [];
ws.onmessage = ({ data }) => {
  const message = JSON.parse(data);
  if (message.id && waiting.has(message.id)) {
    const { done, fail } = waiting.get(message.id);
    waiting.delete(message.id);
    message.error ? fail(new Error(JSON.stringify(message.error))) : done(message.result);
  } else if (message.method) events.push(message);
};
const send = (method, params = {}, sessionId) => new Promise((done, fail) => {
  const id = ++next;
  waiting.set(id, { done, fail });
  ws.send(JSON.stringify({ id, method, params, ...(sessionId ? { sessionId } : {}) }));
});

const reports = {};
try {
  const { targetId } = await send("Target.createTarget", { url: "about:blank" });
  const { sessionId } = await send("Target.attachToTarget", { targetId, flatten: true });
  const call = (method, params) => send(method, params, sessionId);
  const evaluate = async (expression) => {
    const { result, exceptionDetails } = await call("Runtime.evaluate",
      { expression, awaitPromise: true, returnByValue: true });
    if (exceptionDetails) throw new Error(JSON.stringify(exceptionDetails));
    return result.value;
  };
  await call("Page.enable");
  await call("Runtime.enable");
  await call("Emulation.setDeviceMetricsOverride", { width: WIDTH, height: HEIGHT, deviceScaleFactor: 1, mobile: false });
  await call("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value: "light" }] });
  await call("Page.navigate", { url: pathToFileURL(resolve(pagePath)).href });
  // The page's load handler waits for its fonts, then writes the report: wait for data-layout to appear.
  let read = null;
  for (let i = 0; i < 300 && !read; i++) {
    await sleep(100);
    read = await evaluate(`document.readyState === "complete" && document.documentElement.dataset.layout
      ? { layout: document.documentElement.dataset.layout,
          report: document.getElementById("layout-check").textContent,
          hidden: document.getElementById("layout-check").hidden,
          drawings: document.querySelectorAll("svg").length,
          labels: document.querySelectorAll("svg text").length,
          marked: document.querySelectorAll("svg text.overlap").length }
      : null`).catch(() => null);
  }
  if (!read) throw new Error("the page never wrote its layout report");
  reports.light = read;
  writeFileSync(join(out, "rendered-light.html"), await evaluate("document.documentElement.outerHTML"), "utf8");
  const shoot = async (name) => {
    const { cssContentSize } = await call("Page.getLayoutMetrics");
    const { data } = await call("Page.captureScreenshot", { format: "png", captureBeyondViewport: true,
      clip: { x: 0, y: 0, width: Math.ceil(cssContentSize.width), height: Math.ceil(cssContentSize.height), scale: 1 } });
    writeFileSync(join(out, name), Buffer.from(data, "base64"));
  };
  await shoot("light.png");
  await call("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value: "dark" }] });
  await sleep(300);
  reports.dark = await evaluate(`({ again: checkLayout(), layout: document.documentElement.dataset.layout,
    background: getComputedStyle(document.body).backgroundColor,
    marked: document.querySelectorAll("svg text.overlap").length })`);
  await shoot("dark.png");
  // The fit, in light: at each width, the layout check runs again, and every figure must hold its drawing with no
  // sideways scroll (a figure scrolls only on a phone). overlap.js measures labels, not frames, so this pass is the one
  // that sees a drawing wider than its figure.
  await call("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value: "light" }] });
  reports.fit = {};
  for (const width of FIT) {
    await call("Emulation.setDeviceMetricsOverride", { width, height: HEIGHT, deviceScaleFactor: 1, mobile: false });
    await sleep(300);
    reports.fit[width] = await evaluate(`(() => {
      const figures = [...document.querySelectorAll("figure")];
      const sizes = figures.map((f) => ({ drawing: [...f.querySelectorAll("svg")].map((s) => s.getAttribute("aria-label")).join(" + "),
        client: f.clientWidth, scroll: f.scrollWidth }));
      return { again: checkLayout(), figures: figures.length,
        over: sizes.filter((s) => s.scroll > s.client), sizes,
        page: { client: document.documentElement.clientWidth, scroll: document.documentElement.scrollWidth } };
    })()`);
    if (width !== WIDTH) await shoot(`light-${width}.png`);
  }
} finally {
  await send("Browser.close").catch(() => {});
  ws.close();
}
console.log(JSON.stringify(reports, null, 1));
const fits = FIT.every((width) => {
  const fit = reports.fit?.[width];
  return fit && fit.again.startsWith("layout: clean") && fit.over.length === 0 && fit.page.scroll <= fit.page.client;
});
process.exit(reports.light?.layout === "clean" && reports.dark?.layout === "clean" && fits ? 0 : 1);
