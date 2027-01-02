// What check.mjs and join.mjs share: a signaling on this computer, and joining a game by its code in the page with the keys of a player.
import { spawn } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

export const root = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const wait = ms => new Promise(r => setTimeout(r, ms));
export const netVersion = +/ushort Version = (\d+);/.exec(fs.readFileSync(path.join(root, "Online", "Party.cs"), "utf8"))[1];
/** What the address of the page gets, so that the game asks this signaling. */
export const asks = signal => `?--signal&${encodeURIComponent(signal)}`;

/** Tests/signaling.py, which lets a page of this origin ask. */
export async function signaling(origin) {
    const python = spawn(process.platform === "win32" ? "python" : "python3", [path.join(root, "Tests", "signaling.py"), "0", "origin=" + origin], { stdio: ["ignore", "pipe", "inherit"] });
    const port = await new Promise((r, no) => { python.stdout.once("data", d => r(parseInt(d))); python.once("exit", () => no(new Error("Tests/signaling.py did not start"))); python.once("error", no); });
    return { url: `http://127.0.0.1:${port}/citycel.php`, stop: () => python.kill() };
}

/**
 * For a computer without a graphics card: from now on the page has ms of its own after each frame. There a frame takes 1 to 2 s and the next one follows at once, so that whatever else the browser brings, an address,
 * an answer or a timer, waits for several frames each time: no offer had an address after 15 s (measured 2027-01-01; fewer pixels changed nothing). With a graphics card there is such a gap by itself.
 */
export const gaps = ms => `(() => { const own = requestAnimationFrame.bind(globalThis); globalThis.requestAnimationFrame = f => own(() => setTimeout(() => f(performance.now()), ${ms})); return 1; })()`;

const codes = { Escape: 27, Enter: 13, ArrowDown: 40 };
/** What a player does with the keys. send, ask: of the page. */
export function keys(send, ask) {
    const frames = n => ask(`new Promise(r => { let n = ${n}; const next = () => n-- ? requestAnimationFrame(next) : r(1); next(); })`);
    const marked = () => ask("document.documentElement.dataset.marked ?? ''");
    const press = async key => {
        const letter = key.length === 1, what = { key, code: letter ? (/\d/.test(key) ? "Digit" : "Key") + key : key, windowsVirtualKeyCode: letter ? key.charCodeAt(0) : codes[key] };
        await send("Input.dispatchKeyEvent", { type: "keyDown", ...what, ...letter ? { text: key } : {} });
        if (!letter) await frames(2);
        await send("Input.dispatchKeyEvent", { type: "keyUp", ...what });
        if (!letter) await frames(2);
    };
    const to = async row => {
        for (let i = 0; i < 20; i++) {
            const now = await marked();
            if (now === row) return press("Enter");
            if (/Host a game|Type an address/.test(now)) throw new Error(`A browser can't do "${now}".`);
            await press("ArrowDown");
        }
        throw new Error(`There is no row "${row}", it stands at "${await marked()}".`);
    };
    const type = async text => { for (const letter of text) await press(letter); await frames(2); };            // as fast as somebody types: a frame for each would take 2 s without a graphics card
    return { press, to, type, marked };
}

/** A start by a player opens on the title screen: on to Free Mode, which is only driving. */
export async function pastTitle(send, ask) {
    const { to, marked } = keys(send, ask);
    for (const end = Date.now() + 60000; !(await marked()).startsWith("Title"); await wait(100)) if (Date.now() > end) throw new Error(`The title screen did not come, it stands at "${await marked()}".`);
    await to("Title Free Mode");
}

/** Esc, Join a game, a name, Join with a code, the code, Join: each with its key. */
export async function joinByCode(send, ask, name, code) {
    const { press, to, type } = keys(send, ask);
    await press("Escape");
    await to("Main Join a game");
    await type(name);
    await to("Join Join with a code");
    await type(code);
    await to("Code Join");
}

/** Until the console has said this. lines: all that it has said. */
export async function says(lines, what, seconds) {
    for (const end = Date.now() + seconds * 1000; Date.now() < end; await wait(100)) { const line = lines.find(l => what.test(l)); if (line) return line; }
    throw new Error(`The page did not say ${what} in ${seconds} s. It said:\n${lines.filter(l => l.includes("online: ")).join("\n") || "nothing of a game"}`);
}

/** Where the code begins in a question to join, behind the packet's kind, the magic number, the version, the nonce, the oldest version and who asks: see the constructor in Online/Joining.cs. LenientTests.cs holds it to that. */
const codeAt = 1 + 4 + 2 + 8 + 2 + 8;
/**
 * A host made of a browser's WebRTC, for a second page, where no game can host (GitHub's Linux has no library for it): opens the room of this code, answers the first offer and reads the first packet,
 * which has to be the game's question with the version and the code. It refuses it as a wrong code, which the game then has to say. Gives what it saw.
 */
export const madeUpHost = (signal, code, version) => `(async () => {
    const hex = b => [...new Uint8Array(b)].map(x => x.toString(16).padStart(2, "0")).join("");
    const room = hex(await crypto.subtle.digest("SHA-256", new TextEncoder().encode("CityCelTest room 1:${code}")));
    const post = async says => (await fetch(${JSON.stringify(signal)}, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(says) })).json();
    const { secret } = await post({ do: "host", room, net: ${version} });
    globalThis.hostSaw = "no offer";
    (async () => {
        let offer;
        for (; !offer; await new Promise(r => setTimeout(r, 500))) offer = (await post({ do: "poll", room, secret })).offers?.[0];
        globalThis.hostSaw = "an offer";
        const peer = globalThis.hostPeer = new RTCPeerConnection();
        peer.ondatachannel = ({ channel }) => {
            channel.binaryType = "arraybuffer";
            globalThis.hostSaw = "a channel";
            channel.onmessage = ({ data }) => {
                const v = new DataView(data), text = new TextDecoder().decode(new Uint8Array(data, ${codeAt + 1}, v.getUint8(${codeAt})));
                if (v.getUint8(0) !== 1) return;
                globalThis.hostSaw = "asked " + v.getUint32(1, true).toString(16) + " net " + v.getUint16(5, true) + " code " + text;
                const no = new Uint8Array(10);
                no[0] = 3; no.set(new Uint8Array(data, 7, 8), 1); no[9] = 1;
                channel.send(no);
            };
        };
        await peer.setRemoteDescription({ type: "offer", sdp: offer.offer });
        await peer.setLocalDescription(await peer.createAnswer());
        while (peer.iceGatheringState !== "complete") await new Promise(r => setTimeout(r, 50));
        await post({ do: "answer", room, secret, ticket: offer.ticket, answer: peer.localDescription.sdp });
    })().catch(e => { globalThis.hostSaw = "failed: " + e; });
    return secret ? "open" : "no room";
})()`;
