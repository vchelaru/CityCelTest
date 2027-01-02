// Opens the browser version in a hidden Firefox, jumps to a far town over the map as a player does and drives there: node firefox.mjs <site folder or URL> <picture.png> [seconds of driving, 60]
// Fails if the game doesn't start, the jump doesn't arrive, a frame doesn't come back, or the page reports an error. Chrome waits for a frame for ever; Firefox offers to end a script
// after ten seconds, and the game is dead after that. Firefox is driven through WebDriver BiDi, which it brings itself. A folder is served as check.mjs does.
// Not a step of pages.yml yet: the hidden Firefox of GitHub's runner has no WebGL2 (tried 2027-01-01, with webgl.force-enabled). On a computer with a graphics card it runs, also against the published page.
import { spawn } from "node:child_process";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { pastTitle } from "./joins.mjs";

const [site, picture, seconds = "60"] = process.argv.slice(2);
const firefox = process.env.FIREFOX ?? { darwin: "/Applications/Firefox.app/Contents/MacOS/firefox", win32: "C:/Program Files/Mozilla Firefox/firefox.exe" }[process.platform] ?? "firefox";
const wait = ms => new Promise(r => setTimeout(r, ms));
const Limit = 480000;                                                // for a start, as in check.mjs
const Answer = 20000;                                                // ms without an answer from the page: a frame stands
const [width, height] = process.platform === "linux" ? [640, 360] : [1280, 720];          // without a graphics card every pixel costs
const kinds = { ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm", ".txt": "text/plain" };

let url = site, server;
if (!/^https?:/.test(site)) {
    server = http.createServer((q, r) => {
        const name = decodeURIComponent(new URL(q.url, "http://x").pathname);
        const file = path.join(site, name.replace(/^\/CityCelTest\//, "").replace(/^$/, "index.html"));
        if (!name.startsWith("/CityCelTest/") || !fs.existsSync(file)) return r.writeHead(404).end();
        r.writeHead(200, { "Content-Type": kinds[path.extname(file)] ?? "application/octet-stream", "Content-Length": fs.statSync(file).size }).end(fs.readFileSync(file));
    });
    await new Promise(r => server.listen(0, "127.0.0.1", r));
    url = `http://127.0.0.1:${server.address().port}/CityCelTest/`;
}

const profile = fs.mkdtempSync(path.join(os.tmpdir(), "cityfox-"));
// the page counts as in front, so that the game takes the keys; WebGL also where the graphics card is unknown or missing
const prefs = { "focusmanager.testmode": true, "webgl.force-enabled": true, "browser.shell.checkDefaultBrowser": false, "browser.aboutwelcome.enabled": false, "datareporting.policy.dataSubmissionEnabled": false, "app.update.auto": false, "media.volume_scale": "0.0", ...JSON.parse(process.env.FIREFOX_PREFS ?? "{}") };   // more settings, for example {"privacy.resistFingerprinting":true}
fs.writeFileSync(path.join(profile, "user.js"), Object.entries(prefs).map(([k, v]) => `user_pref(${JSON.stringify(k)}, ${JSON.stringify(v)});`).join("\n"));
const browser = spawn(firefox, ["-headless", "-no-remote", "-profile", profile, "--remote-debugging-port=0", "about:blank"], { stdio: ["ignore", "ignore", "pipe"] });
const errors = [], said = [];                                        // said: the last lines of the console
let failure, told;
try {
    const address = await new Promise((r, no) => {
        let text = "";
        browser.stderr.on("data", d => { const m = (text += d).match(/WebDriver BiDi listening on (ws:\/\/\S+)/); if (m) r(m[1]); });
        browser.on("exit", () => no(new Error("Firefox did not start: " + text.slice(-800))));
    });
    const socket = new WebSocket(address + "/session");
    await new Promise((r, no) => { socket.onopen = r; socket.onerror = () => no(new Error("No connection to Firefox.")); });
    let id = 0;
    const answers = new Map();
    const send = (method, params = {}) => new Promise((r, no) => {
        const n = ++id, late = setTimeout(() => no(new Error(`The page did not answer for ${Answer / 1000} s (${method}): a frame of the game does not come back.`)), Answer);
        answers.set(n, m => { clearTimeout(late); m.type === "error" ? no(new Error(`${method}: ${m.error} ${m.message}`)) : r(m.result); });
        socket.send(JSON.stringify({ id: n, method, params }));
    });
    socket.onmessage = e => {
        const m = JSON.parse(e.data);
        if (m.id) return answers.get(m.id)?.(m);
        if (m.method !== "log.entryAdded") return;
        const line = m.params.text ?? "";
        if (m.params.level === "error") errors.push(line + (m.params.stackTrace?.callFrames.slice(0, 30).map(f => `\n    ${f.functionName} ${f.url.split("/").pop()}:${f.lineNumber}`).join("") ?? ""));
        if (line.startsWith("jump to=")) told = line;
        said.push(`${m.params.level}: ${line}`.slice(0, 300));
        if (said.length > 12) said.shift();
    };
    await send("session.new", { capabilities: {} });
    await send("session.subscribe", { events: ["log.entryAdded"] });
    const context = (await send("browsingContext.getTree")).contexts[0].context;
    await send("browsingContext.setViewport", { context, viewport: { width, height } });
    const ask = async expression => (await send("script.evaluate", { expression, target: { context }, awaitPromise: true })).result?.value;
    const act = actions => send("input.performActions", { context, actions });
    const key = (type, value) => act([{ type: "key", id: "keys", actions: [{ type, value }] }]);
    const click = (x, y) => act([{ type: "pointer", id: "mouse", parameters: { pointerType: "mouse" }, actions: [{ type: "pointerMove", x, y }, { type: "pause", duration: 70 }, { type: "pointerDown", button: 0 }, { type: "pause", duration: 70 }, { type: "pointerUp", button: 0 }] }]);
    const state = () => ask("document.documentElement.dataset.state");
    const stopped = async () => new Error(`The game stopped: ${await ask("document.getElementById('status')?.textContent")}`);

    const began = Date.now();
    await send("browsingContext.navigate", { context, url, wait: "none" });
    let now;
    while (!(now = await state()) && Date.now() - began < Limit) await wait(500);
    if (now !== "running") throw new Error(`Not running after ${Math.round((Date.now() - began) / 1000)} s: ${now ?? "the city loaded to " + await ask("document.documentElement.dataset.loading") + " %"}. ${await ask("document.getElementById('status')?.textContent") ?? ""}\nThe console's last lines:\n${said.join("\n")}`);
    const card = await ask(`(() => { const c = document.createElement("canvas").getContext("webgl2"), i = c.getExtension("WEBGL_debug_renderer_info"); return c.getParameter(i ? i.UNMASKED_RENDERER_WEBGL : c.RENDERER); })()`);
    console.log(`Firefox: the city after ${Math.round((Date.now() - began) / 1000)} s, drawn by ${card}`);
    // the game asks the page whether it is in front
    await ask("document.hasFocus = () => true, document.getElementById('canvas').focus(), dispatchEvent(new Event('focus'))");
    // the title screen, as check.mjs passes it: its keys in Firefox's words
    await pastTitle((_, k) => key(k.type, { Enter: "\uE007", ArrowDown: "\uE015" }[k.key] ?? k.key), ask);

    // M opens the map, the wheel shows all of the land, and a double click far from the start puts the car on the closest road there
    await key("keyDown", "m");
    await wait(80);
    await key("keyUp", "m");
    await wait(2500);
    for (let i = 0; i < 10; i++, await wait(150)) await act([{ type: "wheel", id: "wheel", actions: [{ type: "scroll", x: width / 2, y: height / 2, deltaX: 0, deltaY: 240 }] }]);
    await wait(1500);
    const [x, y] = [Math.round(width * 730 / 1280), Math.round(height * 305 / 720)];                 // Watase, as long as the map shows the land as it does now
    await click(x, y);
    await wait(60);
    await click(x, y);
    const clicked = Date.now();
    while (!told && Date.now() - clicked < 180000) { await wait(500); if (await state() !== "running") throw await stopped(); }
    if (!told) throw new Error(`No jump in 3 minutes after the double click on the map.\nThe console's last lines:\n${said.join("\n")}`);
    console.log(`Firefox: ${told.split(" work=")[0]}`);

    await key("keyDown", "w");
    let frames = await ask("gameStands?.()");
    for (const end = Date.now() + seconds * 1000; Date.now() < end;) {
        await wait(3000);
        if (await state() !== "running") throw await stopped();
        const next = await ask("gameStands?.()");
        if (next != null && next === frames && !next.endsWith("after card")) throw new Error(`The game stands at ${next}.`);
        frames = next;
    }
    await key("keyUp", "w");
    const shot = await send("browsingContext.captureScreenshot", { context });
    fs.writeFileSync(picture, Buffer.from(shot.data, "base64"));
    console.log(`Firefox: drove ${seconds} s after the jump, the game is at ${frames ?? "a frame that it doesn't tell"}`);
    if (errors.length) throw new Error("Errors on the page.");
} catch (e) { failure = e; }
if (failure) console.error(failure.message, "\n", errors.join("\n"));
browser.kill();
server?.closeAllConnections();
await wait(1500);
try { fs.rmSync(profile, { recursive: true, force: true }); } catch { }            // Windows, while Firefox still has a file open
process.exit(failure ? 1 : 0);
