// Opens the browser version in a hidden Chrome and drives: node check.mjs <site folder or URL> <picture.png>
// Fails if the game doesn't start, stops, or if holding W doesn't change the picture and then run the car into something that dents it, if at 21:00 it is black or as bright as by day, and if it doesn't join a game by its code (only from a folder: a page of the internet may not ask this computer's signaling). A folder is served as GitHub Pages does: below /CityCelTest/, nothing compressed.
import { spawn } from "node:child_process";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { asks, gaps, joinByCode, madeUpHost, netVersion, pastTitle, says, signaling } from "./joins.mjs";
import "./net.test.mjs";

const [site, picture] = process.argv.slice(2);
const chrome = process.env.CHROME ?? (process.platform === "darwin" ? "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" : "google-chrome");
const wait = ms => new Promise(r => setTimeout(r, ms));
// For a start. CI has no graphics card: there a start took 67 s by day and the night 150 s with its pictures (one run, 1 Jan 2027), and its machines differ by three times.
const Limit = 480000;
const kinds = { ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm", ".txt": "text/plain" };

let url = site, signal;
if (!/^https?:/.test(site)) {
    const server = http.createServer((q, r) => {
        const name = decodeURIComponent(new URL(q.url, "http://x").pathname);
        const file = path.join(site, name.replace(/^\/CityCelTest\//, "").replace(/^$/, "index.html"));
        if (!name.startsWith("/CityCelTest/") || !fs.existsSync(file)) return r.writeHead(404).end();
        r.writeHead(200, { "Content-Type": kinds[path.extname(file)] ?? "application/octet-stream", "Content-Length": fs.statSync(file).size }).end(fs.readFileSync(file));
    });
    await new Promise(r => server.listen(0, "127.0.0.1", r));
    url = `http://127.0.0.1:${server.address().port}/CityCelTest/`;
    signal = await signaling(new URL(url).origin);
}

const profile = fs.mkdtempSync(path.join(os.tmpdir(), "citycheck-"));
const graphics = process.platform === "darwin" ? ["--use-angle=metal"] : ["--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--no-sandbox"];
const browser = spawn(chrome, ["--headless=new", "--remote-debugging-port=0", `--user-data-dir=${profile}`, "--no-first-run", "--mute-audio", "--hide-scrollbars", ...graphics, "about:blank"], { stdio: ["ignore", "ignore", "pipe"] });
const errors = [], online = [], said = [];                                       // said: the last lines of the console, for a start that doesn't end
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
        else if (m.method === "Runtime.consoleAPICalled") {
            const line = m.params.args.map(a => a.value ?? a.description).join(" ");
            if (m.params.type === "error") errors.push(line);
            if (line.startsWith("online: ")) online.push(line);
            said.push(`${m.params.type}: ${line}`.slice(0, 300));
            if (said.length > 12) said.shift();
        }
    };
    const ask = async expression => (await send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true })).result?.value;
    const shoot = async () => (await send("Page.captureScreenshot", { format: "png" })).data;
    await send("Runtime.enable");
    await send("Page.enable");
    const [width, height] = process.platform === "darwin" ? [1280, 720] : [640, 360];      // without a graphics card every pixel costs
    await send("Emulation.setDeviceMetricsOverride", { width, height, deviceScaleFactor: 1, mobile: false });
    await send("Emulation.setFocusEmulationEnabled", { enabled: true });
    await send("Page.addScriptToEvaluateOnNewDocument", { source: "performance.setResourceTimingBufferSize(2000)" });
    await send("Page.navigate", { url: url + (signal ? asks(signal.url) : "") });
    // Where a start stands: what the page shows while it downloads, then how much of the city the game has loaded (Program.cs), with the seconds at which each tenth came.
    const reached = [];
    const stands = async () => {
        const [first, loading, status, share] = await Promise.all([ask("performance.getEntriesByName('first-frame')[0]?.startTime"), ask("document.documentElement.dataset.loading"), ask("document.getElementById('status')?.textContent"), ask("document.getElementById('share')?.textContent")]);
        return first == null ? `no frame yet, the page says "${share ?? ""}" ${status ?? ""}` : `first frame after ${Math.round(first / 1000)} s, the city loaded to ${loading ?? "?"} %, tenths after ${reached.join(" ")} s`;
    };
    const started = async (limit, what, done) => {
        const from = Date.now();
        let state, tenth = 0;
        reached.length = 0;
        for (; !state && Date.now() - from < limit; await wait(250)) {
            state = await ask(done);
            for (const loading = +(await ask("document.documentElement.dataset.loading") ?? 0); loading >= tenth + 10; tenth += 10) reached.push(Math.round((Date.now() - from) / 1000));
        }
        if (state !== "running") throw new Error(`${what} after ${Math.round((Date.now() - from) / 1000)} s: ${state ?? await stands()}. ${await ask("document.getElementById('status')?.textContent") ?? ""}\nThe console's last lines:\n${said.join("\n")}`);
    };
    await started(Limit, "Not running", "document.documentElement.dataset.state");
    console.log(`first frame after ${Math.round(await ask("performance.getEntriesByName('first-frame')[0].startTime"))} ms, the city after about ${Math.round(await ask("performance.now()"))} ms, its tenths after ${reached.join(" ")} s`);
    console.log(`downloaded ${(await ask("performance.getEntriesByType('resource').reduce((s, r) => s + r.encodedBodySize, 0)") / 1e6).toFixed(1)} MB`);

    const frames = n => ask(`new Promise(r => { let n = ${n}; const next = () => n-- ? requestAnimationFrame(next) : r(1); next(); })`);
    await pastTitle(send, ask);
    await frames(5);
    const still = await shoot();
    await send("Input.dispatchKeyEvent", { type: "keyDown", key: "w", code: "KeyW", windowsVirtualKeyCode: 87 });
    await wait(4000);
    await frames(5);
    const driven = await shoot();
    fs.writeFileSync(picture, Buffer.from(driven, "base64"));
    let condition;
    // By frames and not by time: the game counts at most half a second of a frame, so the same way takes 10 s with a graphics card and 40 frames without one, however long each is. Over 3 s each they were more than the 120 s
    // that this waited before, and the live page seemed broken (2 Jan 2027).
    const Frames = 120, Least = 60000;
    const from = Date.now(), frame = async () => +/frame (\d+)/.exec(await ask("gameStands()") ?? "")?.[1], first = await frame();
    while (!(condition = await ask("document.documentElement.dataset.condition")) && await ask("document.documentElement.dataset.state") === "running" && (Date.now() - from < Least || Date.now() - from < Limit && await frame() - first < Frames)) await wait(250);
    const drove = `${((Date.now() - from) / 1000).toFixed(0)} s and ${await frame() - first} frames more`;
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
    if (!condition) throw new Error(`The car hit nothing that dents it in ${drove}.`);
    console.log(`dented after ${drove}, condition ${Math.round(condition)} of 100`);
    if (errors.length) throw new Error("Errors on the page.");

    if (signal) {
        // the whole way of a player who joins, up to the host's answer to the game's own question. join.mjs plays with a real host
        const [began, code] = [Date.now(), "ACDEFGHJ"];
        await ask(gaps(150));
        // the host is a page of its own, which no frames of the game keep waiting
        const other = new WebSocket((await (await fetch(`http://127.0.0.1:${port}/json/new?${encodeURIComponent(url + "net.js")}`, { method: "PUT" })).json()).webSocketDebuggerUrl);
        await new Promise(r => other.onopen = r);
        let asked = 0;
        const askHost = expression => new Promise(r => {
            const mine = ++asked;
            other.addEventListener("message", function hear(e) { const m = JSON.parse(e.data); if (m.id === mine) { other.removeEventListener("message", hear); r(m.result?.result?.value ?? m.result?.exceptionDetails?.exception?.description); } });
            other.send(JSON.stringify({ id: mine, method: "Runtime.evaluate", params: { expression, awaitPromise: true, returnByValue: true } }));
        });
        for (let n = 0; n < 100 && await askHost("location.pathname") !== "/CityCelTest/net.js"; n++) await wait(100);
        const room = await askHost(madeUpHost(signal.url, code, netVersion));
        if (room !== "open") throw new Error(`The signaling opens no room: ${room}`);
        await joinByCode(send, ask, "ZOE", code);
        try { await says(online, /join failed why=Code/, 120); } catch (e) { throw new Error(`${e.message}\nThe host saw: ${await askHost("hostSaw")}`); }
        const saw = await askHost("hostSaw");
        if (saw !== `asked 59544943 net ${netVersion} code ${code}`) throw new Error(`The host saw: ${saw}`);
        console.log(`joined by code as far as the host's word in ${Math.round((Date.now() - began) / 1000)} s: ${online.find(l => l.includes("channel open"))}`);
        if (errors.length) throw new Error("Errors on the page while joining.");
    }

    // the night has shaders and a file of its own
    const began = Date.now();
    await send("Page.navigate", { url: url + "?--night" });
    await started(Limit, "Not running at night", "performance.getEntriesByName('first-frame').length ? document.documentElement.dataset.state : undefined");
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
    console.log(`at night: mean brightness ${mean.toFixed(0)} of 255, ${bright.toFixed(1)}% bright; took ${Math.round((Date.now() - began) / 1000)} s, the tenths of its start after ${reached.join(" ")} s`);
    if (!(mean > 15 && mean < 85 && bright > 1)) throw new Error("The night does not look like one.");
    if (errors.length) throw new Error("Errors on the page at night.");
} catch (e) { failure = e; }
if (failure) console.error(failure.message, "\n", errors.join("\n"));
browser.kill();
signal?.stop();
await wait(500);
try { fs.rmSync(profile, { recursive: true, force: true }); } catch { }            // Windows, while Chrome still has a file open
process.exit(failure ? 1 : 0);
