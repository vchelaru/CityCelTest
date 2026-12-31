// Opens a page of the browser version in a hidden Chrome that uses the real graphics card, for memory.mjs and frame.mjs. site: a folder or a URL.
import { spawn } from "node:child_process";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";

export const wait = ms => new Promise(r => setTimeout(r, ms));
const chrome = process.env.CHROME ?? { darwin: "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome", win32: "C:/Program Files/Google/Chrome/Application/chrome.exe" }[process.platform] ?? "google-chrome";
const kinds = { ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm", ".txt": "text/plain" };

// Finds the game's memory where its module is made. It never shrinks, so its size is also the most that was needed.
const memory = `(() => {
    let memory;
    const look = r => { for (const o of Object.values((r.instance ?? r).exports)) if (o instanceof WebAssembly.Memory) memory = o; return r; };
    for (const name of ["instantiate", "instantiateStreaming"]) { const own = WebAssembly[name]; WebAssembly[name] = (...a) => { for (const part of Object.values(a[1] ?? {})) for (const o of Object.values(part)) if (o instanceof WebAssembly.Memory) memory = o; return own.apply(WebAssembly, a).then(look); }; }
    globalThis.memoryNow = () => memory ? memory.buffer.byteLength / 1048576 : -1;
})();`;

/** before: a script that runs before those of the page. run: gets send, ask and heard, and ends when it returns. Exit code 1 when it throws. */
export async function open(site, query, before, run) {
    let url = site, server;
    if (!/^https?:/.test(site)) {
        if (!fs.existsSync(path.join(site, "index.html"))) throw new Error(`${site} has no index.html`);
        server = http.createServer((q, r) => {
            const file = path.join(site, decodeURIComponent(new URL(q.url, "http://x").pathname).replace(/\/$/, "/index.html"));
            if (!fs.existsSync(file)) return r.writeHead(404).end();
            r.writeHead(200, { "Content-Type": kinds[path.extname(file)] ?? "application/octet-stream", "Content-Length": fs.statSync(file).size }).end(fs.readFileSync(file));
        });
        await new Promise(r => server.listen(0, "127.0.0.1", r));
        url = `http://127.0.0.1:${server.address().port}/`;
    }
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), "citypage-"));
    const graphics = { darwin: ["--use-angle=metal"], win32: ["--use-angle=d3d11"] }[process.platform] ?? ["--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--no-sandbox"];
    const browser = spawn(chrome, ["--headless=new", "--remote-debugging-port=0", `--user-data-dir=${profile}`, "--no-first-run", "--mute-audio", ...graphics, ...(process.env.CHROME_FLAGS ?? "").split(" ").filter(f => f), "about:blank"], { stdio: ["ignore", "ignore", "pipe"] });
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
        const answers = new Map(), heard = { line: () => { }, stopped: undefined, most: 0 };
        const send = (method, params = {}) => new Promise(r => { answers.set(++id, r); socket.send(JSON.stringify({ id, method, params })); });
        socket.onmessage = e => {
            const m = JSON.parse(e.data);
            if (m.id) return answers.get(m.id)(m.result ?? m.error);
            if (m.method === "Runtime.exceptionThrown") heard.stopped ??= m.params.exceptionDetails.exception?.description;
            if (m.method !== "Runtime.consoleAPICalled") return;
            const said = m.params.args.map(a => a.value ?? a.description);
            if (m.params.type === "error") heard.stopped ??= said.join(" "); else heard.line(said);
        };
        const ask = async expression => (await send("Runtime.evaluate", { expression, returnByValue: true, awaitPromise: true })).result?.value;
        await send("Runtime.enable");
        await send("Page.enable");
        await send("Emulation.setDeviceMetricsOverride", { width: 1280, height: 720, deviceScaleFactor: 1, mobile: false });
        // as a page in front: without the focus MonoGame waits 20 ms in every frame, which no player has
        await send("Emulation.setFocusEmulationEnabled", { enabled: true });
        await send("Page.addScriptToEvaluateOnNewDocument", { source: memory + before });
        await send("Page.navigate", { url: `${url}?${query}` });
        /** Until the city is there. */
        const loaded = async () => {
            for (const end = Date.now() + 540000; Date.now() < end; await wait(250)) {
                heard.most = Math.max(heard.most, await ask("memoryNow()") ?? 0);
                const state = await ask("document.documentElement.dataset.state");
                if (state === "running") return;
                if (state === "failed" || heard.stopped) throw new Error(`The game stopped before it was loaded, at ${heard.most} MB: ` + (heard.stopped ?? await ask("document.getElementById('status').textContent")).slice(0, 1500));
            }
            throw new Error("The city was not there after 9 minutes.");
        };
        await run({ send, ask, heard, loaded });
    } catch (e) { failure = e; }
    if (failure) console.error(failure.message);
    browser.kill();
    server?.closeAllConnections();
    await wait(500);
    try { fs.rmSync(profile, { recursive: true, force: true }); } catch { }        // Windows, while Chrome still has a file open
    process.exit(failure ? 1 : 0);
}
