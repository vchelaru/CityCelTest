// wwwroot/net.js with a made-up browser, in no time and without one: node CityWeb/net.test.mjs. check.mjs runs it first.
import assert from "node:assert/strict";
import { cityNet, Limits } from "./wwwroot/net.js";

/** A view of the game's memory as .NET gives it: slice, set and length. */
const view = (bytes, size = bytes.length) => { const all = new Uint8Array(size); all.set(bytes); return { all, get length() { return all.length; }, slice: () => all.slice(), set: b => all.set(b) }; };

function browser() {
    const timers = new Map(), peers = [];
    let now = 0, id = 1;
    const at = {
        peers, performance: { now: () => now },
        setTimeout: (f, ms) => (timers.set(id, { f, at: now + ms }), id++), clearTimeout: t => timers.delete(t),
        setInterval: (f, ms) => (timers.set(id, { f, at: now + ms, each: ms }), id++), clearInterval: t => timers.delete(t),
        later(ms) {
            for (const end = now + ms; ;) {
                const [t, timer] = [...timers].filter(([, t]) => t.at <= end).sort((a, b) => a[1].at - b[1].at)[0] ?? [];
                if (!timer) { now = end; return; }
                now = timer.at;
                if (timer.each) timer.at += timer.each; else timers.delete(t);
                timer.f();
            }
        },
        RTCPeerConnection: class {
            constructor(config) { Object.assign(this, { config, iceGatheringState: "new", connectionState: "new", closed: false }); peers.push(this); }
            createDataChannel(label, how) { return this.channel = { label, how, readyState: "connecting", bufferedAmount: 0, sent: [], send(b) { this.sent.push([...b]); } }; }
            async createOffer() { return { type: "offer", sdp: "v=0 offer" }; }
            async setLocalDescription(d) { this.localDescription = d; }
            async setRemoteDescription(d) { if (d.sdp.includes("wrong")) throw new DOMException("no", "OperationError"); this.heard = d; }
            async getStats() { return new Map([["t", { id: "t", type: "transport", selectedCandidatePairId: "p" }], ["p", { id: "p", type: "candidate-pair", localCandidateId: "a", remoteCandidateId: "b" }], ["a", { id: "a", candidateType: "prflx" }], ["b", { id: "b", candidateType: "<b>host" }]]); }
            close() { this.closed = true; }
        },
    };
    return at;
}
const settled = () => new Promise(r => setImmediate(r));
async function opened(stun = "") {
    const at = browser(), net = cityNet(async () => { throw new Error("no fetch here"); }, at), id = net.open(stun), peer = at.peers[0];
    await settled();
    peer.channel.readyState = "open";
    peer.channel.onopen();
    await settled();
    return { at, net, id, peer, channel: peer.channel };
}
const come = (w, ...bytes) => w.channel.onmessage({ data: new Uint8Array(bytes).buffer });

const tests = {
    async "the channel loses packets and is unordered, as on a desktop, and asks one server or none"() {
        const w = await opened("stun:a:1");
        assert.deepEqual([w.channel.label, w.channel.how, w.peer.config.iceServers], ["city", { ordered: false, maxRetransmits: 0 }, [{ urls: "stun:a:1" }]]);
        assert.deepEqual((await opened()).peer.config.iceServers, []);
    },
    async "the offer is whole only with all addresses"() {
        const at = browser(), net = cityNet(null ?? (() => { }), at), id = net.open("");
        assert.equal(net.says(id, false), "");
        await settled();
        assert.deepEqual([net.says(id, true), net.says(id, false)], ["", "v=0 offer"]);
        at.peers[0].iceGatheringState = "complete";
        assert.equal(net.says(id, true), "v=0 offer");
        assert.equal(net.isOpen(id), false);
    },
    async "packets come in their order, and too long ones, texts and a flood do no harm"() {
        const w = await opened(), into = view([], 2048);
        assert.equal(w.net.receive(w.id, into), -1);
        come(w, 1, 2, 3); come(w, 4);
        assert.deepEqual([w.net.receive(w.id, into), [...into.all.slice(0, 3)], w.net.receive(w.id, into), into.all[0], w.net.receive(w.id, into)], [3, [1, 2, 3], 1, 4, -1]);
        w.channel.onmessage({ data: new ArrayBuffer(Limits.Packet + 1) });
        w.channel.onmessage({ data: "<script>alert(1)</script>" });
        assert.deepEqual([w.net.receive(w.id, into), w.net.receive(w.id, into), w.net.receive(w.id, into)], [0, 0, -1]);
        come(w, 1, 2, 3);
        assert.equal(w.net.receive(w.id, view([], 2)), 0);
        for (let i = 0; i < Limits.Waiting + 10; i++) come(w, i & 255);
        assert.deepEqual([w.net.receive(w.id, into), into.all[0]], [1, 10]);                // the oldest are gone
    },
    async "what is sent is a copy, and is left out while the browser holds much back or nothing is open"() {
        const w = await opened(), packet = view([7, 8]);
        w.net.send(w.id, packet);
        packet.all[0] = 0;
        assert.deepEqual(w.channel.sent, [[7, 8]]);
        w.channel.bufferedAmount = Limits.Unsent + 1;
        w.net.send(w.id, packet);
        w.channel.bufferedAmount = 0;
        w.channel.readyState = "closing";
        w.net.send(w.id, packet);
        assert.equal(w.channel.sent.length, 1);
    },
    async "in the background the last sign of life goes on, for a minute"() {
        const w = await opened();
        w.net.repeats(w.id, view([9]));
        for (let i = 0; i < 100; i++) { w.net.send(w.id, view([1])); w.at.later(33); }
        assert.ok(w.channel.sent.every(p => p[0] === 1));
        w.channel.sent.length = 0;
        w.at.later(8000);
        assert.ok(w.channel.sent.length >= 14 && w.channel.sent.every(p => p[0] === 9), `${w.channel.sent.length} in 8 s`);
        w.at.later(120000);
        const all = w.channel.sent.length;
        assert.ok(all > 110 && all < 125, `${all} in all`);
    },
    async "why it is over, the kinds of address, and closing"() {
        const w = await opened();
        assert.deepEqual([w.net.isOpen(w.id), w.net.ended(w.id), w.net.pair(w.id)], [true, "", "prflx/unknown"]);
        w.net.close(w.id);
        assert.equal(w.peer.closed, false);                                              // the goodbye is still leaving
        w.at.later(300);
        assert.deepEqual([w.peer.closed, w.net.isOpen(w.id), w.net.ended(w.id)], [true, false, "closed here"]);
        const other = await opened();
        other.channel.onclose();
        assert.deepEqual([other.net.isOpen(other.id), other.net.ended(other.id)], [false, "the channel is closed"]);
        const third = await opened();
        third.net.hears(third.id, "wrong");
        await settled();
        assert.equal(third.net.ended(third.id), "the browser takes no such answer: OperationError");
        const fourth = await opened();
        fourth.net.hears(fourth.id, "v".repeat(Limits.Text + 1));
        assert.equal(fourth.net.ended(fourth.id), "the answer is too long");
        assert.equal(cityNet(() => { }, { ...browser(), RTCPeerConnection: undefined }).open(""), 0);
    },
    async "a request sends no cookies, and only a whole, short answer with status 200 counts"() {
        let asked, answer;
        const net = cityNet(async (url, how) => { asked = [url, how]; return answer(how); }, globalThis);
        const ask = async (a, patience = 1000) => {
            answer = a;
            const id = net.post("https://x/citycel.php", "{}", patience);
            assert.equal(net.posted(id), false);
            while (!net.posted(id)) await new Promise(r => setTimeout(r, 2));
            return net.answer(id);
        };
        assert.equal(await ask(() => new Response('{"ok":true}')), '{"ok":true}');
        assert.deepEqual([asked[1].method, asked[1].credentials, asked[1].redirect, asked[1].body], ["POST", "omit", "error", "{}"]);
        assert.equal(await ask(() => new Response("x", { status: 500 })), "");
        assert.equal(await ask(() => new Response("x".repeat(Limits.Answer + 1))), "");
        assert.equal(await ask(() => { throw new TypeError("Failed to fetch"); }), "");
        assert.equal(await ask(how => new Promise((_, no) => how.signal.addEventListener("abort", () => no(new Error("aborted")))), 20), "");
        // the page stands for longer than its patience while the answer comes
        assert.equal(await ask(() => { setTimeout(() => { for (const t = Date.now(); Date.now() - t < 150;); }, 1); return new Promise(r => setTimeout(() => r(new Response("late")), 30)); }, 100), "late");
    },
};
for (const [name, test] of Object.entries(tests)) try { await test(); } catch (e) { e.message = `net.js: ${name}: ${e.message}`; throw e; }
console.log(`net.js: ${Object.keys(tests).length} checks are fine`);
