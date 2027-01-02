// The page joins a real game: node CityWeb/join.mjs <site folder> <picture.png> [folder for the host's lines] [folder of another built game]
// With the last one that game hosts, whose world differs from the site's. Then both sides have to say so, and <picture.png>.note.png is the page as it does; the host's own is note_0.png in its folder.
// Starts Tests/signaling.py and a hidden desktop copy of the game that hosts (bin/Release, build it before; from the same commit as the site, or their worlds differ), opens the site in a hidden Chrome, joins with the
// keys of a player and drives. Fails unless the host sees that car drive, the page stays in the game for 12 s in the background, and hears when the host ends.
// On Windows or a Mac with Apple's chip, whose library the host needs. Not a step of pages.yml: GitHub's Linux has no such library and its Windows no graphics card.
import { spawn } from "node:child_process";
import fs from "node:fs";
import http from "node:http";
import os from "node:os";
import path from "node:path";
import { open, wait } from "./open.mjs";
import { asks, joinByCode, pastTitle, root, says, signaling } from "./joins.mjs";

const [site, picture, folder = fs.mkdtempSync(path.join(os.tmpdir(), "cityjoin-")), other] = process.argv.slice(2);
const kinds = { ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm", ".txt": "text/plain" };
const server = http.createServer((q, r) => {
    const file = path.join(site, decodeURIComponent(new URL(q.url, "http://x").pathname).replace(/\/$/, "/index.html"));
    if (!fs.existsSync(file)) return r.writeHead(404).end();
    r.writeHead(200, { "Content-Type": kinds[path.extname(file)] ?? "application/octet-stream", "Content-Length": fs.statSync(file).size }).end(fs.readFileSync(file));
});
await new Promise(r => server.listen(0, "127.0.0.1", r));
const origin = `http://127.0.0.1:${server.address().port}`;
const signal = await signaling(origin);
const Code = "ACDEFGHJ", lines = [];
fs.mkdirSync(folder, { recursive: true });
const host = spawn("dotnet", [path.join(other ?? root, "bin", "Release", "net10.0", "CityCelTest.dll"), "--size", "900x560", "--together", folder, "0", "1.2", Code, "127.0.0.1", "--players", "2", "--two", "--port", "47823", "--local", "--hidden", "--signal", signal.url],
    { cwd: other ?? root, stdio: ["ignore", fs.openSync(path.join(folder, "host.txt"), "w"), fs.openSync(path.join(folder, "host_errors.txt"), "w")] });
process.on("exit", () => { host.kill(); signal.stop(); });

/** Where the host last saw the guest. */
const seen = () => {
    const all = [...fs.readFileSync(path.join(folder, "copy0.txt"), "utf8").matchAll(/^player 1 (\S+) (\S+) .*? at (-?[\d.]+) (-?[\d.]+) speed (-?[\d.]+)/gm)];
    return { times: all.length, name: all.at(-1)?.[1], car: all.at(-1)?.[2], x: +all.at(-1)?.[3], y: +all.at(-1)?.[4], speed: +all.at(-1)?.[5] };
};
await open(origin + "/", asks(signal.url).slice(1), "", async ({ send, ask, heard, loaded }) => {
    heard.line = said => lines.push(said.join(" "));
    await loaded();
    const [loadedAt, before] = [Date.now(), await ask("memoryNow()")];
    await pastTitle(send, ask);
    await joinByCode(send, ask, "ZOE", Code);
    console.log(await says(lines, /online: joined wire=rtc/, 60));
    console.log(lines.find(l => /channel open/.test(l)));
    const joined = Date.now();
    if (other) {
        console.log(await says(lines, /the host has another version/, 30));
        await wait(500);
        fs.writeFileSync(picture + ".note.png", Buffer.from((await send("Page.captureScreenshot", { format: "png" })).data, "base64"));
    }
    while (!(seen().times > 0)) { if (Date.now() - joined > 60000) throw new Error("The host never wrote where the guest is."); await wait(250); }
    await wait(6000);                                                // it is put beside the host, and the round begins by the host's clock
    const from = seen();
    await send("Input.dispatchKeyEvent", { type: "keyDown", key: "w", code: "KeyW", windowsVirtualKeyCode: 87 });
    await wait(5000);
    fs.writeFileSync(picture, Buffer.from((await send("Page.captureScreenshot", { format: "png" })).data, "base64"));
    await send("Input.dispatchKeyEvent", { type: "keyUp", key: "w", code: "KeyW", windowsVirtualKeyCode: 87 });
    await wait(1500);
    const to = seen(), far = Math.hypot(to.x - from.x, to.y - from.y);
    if (other) {
        const note = /^note .*/m.exec(fs.readFileSync(path.join(folder, "copy0.txt"), "utf8"));
        if (!note) throw new Error("The host did not say that the page has another version.");
        console.log("the host: " + note[0]);
    }
    console.log(`the host saw ${to.name} in ${to.car} drive ${far.toFixed(0)} m`);
    if (to.name !== "ZOE" || !(far > 10)) throw new Error("The host did not see the guest drive.");

    // a page in the background gets no frames: without them for longer than Party.Silence, and it stays
    await ask("globalThis.ownFrames = requestAnimationFrame; globalThis.kept = []; globalThis.requestAnimationFrame = f => { kept.push(f); return 1; }; 1");
    await wait(12000);
    const during = seen().times;
    await wait(1500);
    if (!(seen().times > during)) throw new Error("The host took the guest for gone while its page was in the background.");
    await ask("globalThis.requestAnimationFrame = ownFrames; for (const f of kept) ownFrames(f); 1");
    await wait(2000);
    if (lines.some(l => /online over/.test(l))) throw new Error("The page lost the game in the background: " + lines.find(l => /online over/.test(l)));
    console.log("12 s in the background: still in the game");
    console.log(await says(lines, /online over why=Closed/, 120));
    console.log(`memory ${Math.round(before)} MB before joining, ${Math.round(await ask("memoryNow()"))} MB after; ${Math.round((Date.now() - loadedAt) / 1000)} s in all`);
    if (heard.stopped) throw new Error(heard.stopped);
}).finally(() => { host.kill(); signal.stop(); });
