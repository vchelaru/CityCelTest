// Opens the browser version in a hidden Chrome and drives: node check.mjs <site folder or URL> <picture.png>
// Fails if the game doesn't start, stops, or if holding W doesn't change the picture and then run the car into something that dents it, and if at 21:00 it is black or as bright as by day. A folder is served as GitHub Pages does: below /CityCelTest/, nothing compressed.
import { spawn } from "node:child_process";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";

const [site, picture] = process.argv.slice(2);
const chrome = process.env.CHROME ?? (process.platform === "darwin" ? "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" : "google-chrome");
const wait = ms => new Promise(r => setTimeout(r, ms));
const kinds = { ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm", ".txt": "text/plain" };

let url = site;
if (!/^https?:/.test(site)) {
    const server = http.createServer((q, r) => {
        const name = decodeURIComponent(new URL(q.url, "http://x").pathname);
        const file = path.join(site, name.replace(/^\/CityCelTest\//, "").replace(/^$/, "index.html"));
        if (!name.startsWith("/CityCelTest/") || !fs.existsSync(file)) return r.writeHead(404).end();
        r.writeHead(200, { "Content-Type": kinds[path.extname(file)] ?? "application/octet-stream", "Content-Length": fs.statSync(file).size }).end(fs.readFileSync(file));
    });
    await new Promise(r => server.listen(0, "127.0.0.1", r));
    url = `http://127.0.0.1:${server.address().port}/CityCelTest/`;
}

const profile = fs.mkdtempSync(path.join(os.tmpdir(), "citycheck-"));
const graphics = process.platform === "darwin" ? ["--use-angle=metal"] : ["--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--no-sandbox"];
const browser = spawn(chrome, ["--headless=new", "--remote-debugging-port=0", `--user-data-dir=${profile}`, "--no-first-run", "--mute-audio", "--hide-scrollbars", ...graphics, "about:blank"], { stdio: ["ignore", "ignore", "pipe"] });
const errors = [];
let failure;
try {
    const port = await new Promise((r, no) => {
        let text = "";
        browser.stderr.on("data", d => { const m = (text += d).match(/DevTools listening on ws:\/\/[^:]+:(\d+)/); if (m) r(m[1]); });
        browser.on("exit", () => no(new Error("Chrome did not start: " + text)));
    });
    const page = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t => t.type === "page");
    const socket = new WebSocket(page.webSocketDebuggerUrl);
    await new Promise(r => socket.onopen = r);
    let id = 0;
    const answers = new Map();
    const send = (method, params = {}) => new Promise(r => { answers.set(++id, r); socket.send(JSON.stringify({ id, method, params })); });
    socket.onmessage = e => {
        const m = JSON.parse(e.data);
        if (m.id) answers.get(m.id)(m.result ?? m.error);
        else if (m.method === "Runtime.exceptionThrown") errors.push(m.params.exceptionDetails.exception?.description);
        else if (m.method === "Runtime.consoleAPICalled" && m.params.type === "error") errors.push(m.params.args.map(a => a.value ?? a.description).join(" "));
    };
    const ask = async expression => (await send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true })).result?.value;
    const shoot = async () => (await send("Page.captureScreenshot", { format: "png" })).data;
    await send("Runtime.enable");
    await send("Page.enable");
    const [width, height] = process.platform === "darwin" ? [1280, 720] : [640, 360];      // without a graphics card every pixel costs
    await send("Emulation.setDeviceMetricsOverride", { width, height, deviceScaleFactor: 1, mobile: false });
    await send("Emulation.setFocusEmulationEnabled", { enabled: true });
    await send("Page.addScriptToEvaluateOnNewDocument", { source: "performance.setResourceTimingBufferSize(2000)" });
    await send("Page.navigate", { url });
    let state;
    for (const end = Date.now() + 240000; !state && Date.now() < end; await wait(100)) state = await ask("document.documentElement.dataset.state");
    if (state !== "running") throw new Error(`Not running: ${await ask("document.getElementById('status')?.textContent")}`);
    console.log(`first frame after ${Math.round(await ask("performance.getEntriesByName('first-frame')[0].startTime"))} ms, the city after about ${Math.round(await ask("performance.now()"))} ms`);
    console.log(`downloaded ${(await ask("performance.getEntriesByType('resource').reduce((s, r) => s + r.encodedBodySize, 0)") / 1e6).toFixed(1)} MB`);

    const frames = n => ask(`new Promise(r => { let n = ${n}; const next = () => n-- ? requestAnimationFrame(next) : r(1); next(); })`);
    await frames(5);
    const still = await shoot();
    await send("Input.dispatchKeyEvent", { type: "keyDown", key: "w", code: "KeyW", windowsVirtualKeyCode: 87 });
    await wait(4000);
    await frames(5);
    const driven = await shoot();
    fs.writeFileSync(picture, Buffer.from(driven, "base64"));
    let condition;
    const from = Date.now();
    while (!(condition = await ask("document.documentElement.dataset.condition")) && await ask("document.documentElement.dataset.state") === "running" && Date.now() - from < 120000) await wait(250);
    await frames(5);
    await send("Input.dispatchKeyEvent", { type: "keyUp", key: "w", code: "KeyW", windowsVirtualKeyCode: 87 });
    const changed = await ask(`(async () => {
        const pixels = async data => { const b = await createImageBitmap(await (await fetch("data:image/png;base64," + data)).blob()), c = new OffscreenCanvas(b.width, b.height).getContext("2d"); c.drawImage(b, 0, 0); return c.getImageData(0, 0, b.width, b.height).data; };
        const [a, b] = [await pixels("${still}"), await pixels("${driven}")];
        let n = 0;
        for (let i = 0; i < a.length; i += 4) if (Math.abs(a[i] - b[i]) + Math.abs(a[i + 1] - b[i + 1]) + Math.abs(a[i + 2] - b[i + 2]) > 30) n++;
        return n * 4 / a.length;
    })()`);
    console.log(`${Math.round(changed * 100)}% of the picture changed while driving`);
    if (!(changed > .25)) throw new Error("The car did not drive.");
    if (await ask("document.documentElement.dataset.state") !== "running") throw new Error(`The game stopped: ${await ask("document.getElementById('status')?.textContent")}`);
    if (!condition) throw new Error("The car hit nothing that dents it.");
    console.log(`dented after ${((Date.now() - from) / 1000).toFixed(1)} s more, condition ${Math.round(condition)} of 100`);
    if (errors.length) throw new Error("Errors on the page.");

    // the night has shaders and a file of its own
    const began = Date.now();
    await send("Page.navigate", { url: url + "?--night" });
    state = undefined;
    for (const end = Date.now() + 240000; !state && Date.now() < end; await wait(500)) state = await ask("performance.getEntriesByName('first-frame').length ? document.documentElement.dataset.state : undefined");
    if (state !== "running") throw new Error(`Not running at night: ${await ask("document.getElementById('status')?.textContent")}`);
    await frames(5);
    const night = await shoot();
    fs.writeFileSync(picture.replace(/(\.\w+)$/, "_night$1"), Buffer.from(night, "base64"));
    const [mean, bright] = await ask(`(async () => {
        const b = await createImageBitmap(await (await fetch("data:image/png;base64,${night}")).blob()), c = new OffscreenCanvas(b.width, b.height).getContext("2d");
        c.drawImage(b, 0, 0);
        const d = c.getImageData(0, 0, b.width, Math.floor(b.height * .45)).data;                  // the upper part: sky and lit windows, no dashboard
        let sum = 0, lit = 0;
        for (let i = 0; i < d.length; i += 4) { sum += (d[i] + d[i + 1] + d[i + 2]) / 3; if (d[i] > 200 && d[i + 1] > 150) lit++; }
        return [sum * 4 / d.length, lit * 400 / d.length];
    })()`);
    console.log(`at night: mean brightness ${mean.toFixed(0)} of 255, ${bright.toFixed(1)}% bright; took ${Math.round((Date.now() - began) / 1000)} s`);
    if (!(mean > 15 && mean < 85 && bright > 1)) throw new Error("The night does not look like one.");
    if (errors.length) throw new Error("Errors on the page at night.");
} catch (e) { failure = e; }
if (failure) console.error(failure.message, "\n", errors.join("\n"));
browser.kill();
await wait(500);
fs.rmSync(profile, { recursive: true, force: true });
process.exit(failure ? 1 : 0);
