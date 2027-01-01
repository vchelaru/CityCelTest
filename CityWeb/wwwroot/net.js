// What the game in a browser has in place of sockets: a WebRTC data channel to one host, and POST requests to the signaling file (Online/signaling/citycel.php).
// CityWeb/PageNet.cs asks for everything in the game's own frame, and nothing here calls the game or waits for it. What others send is only ever kept as bytes or text and handed on:
// it is never made into script, HTML or an address. Online/Signal.cs checks the texts, Online/Wire.cs the packets.
export const Limits = {
    Packet: 2048,               // bytes of one packet, as Party takes them. A longer one counts as an empty one
    Waiting: 512,               // packets that the game has not fetched yet, as while the page is in the background. The oldest go first, and what matters of them is sent again
    Unsent: 64 * 1024,          // bytes that the browser may hold back before what is new is left out, as if it had got lost
    Text: 16384,                // letters of an offer or answer
    Answer: 64 * 1024,          // bytes of an answer of the signaling
    Quiet: 400, Each: 500,      // ms without a packet of the game, after which the last sign of life is sent again, and between two looks at that
    Hangs: 60000,               // ms after which a game that sends nothing itself is gone for good, as Party.Hangs
};

/** at: where RTCPeerConnection, setInterval and the like are, for tests. load: the fetch to use. */
export function cityNet(load = globalThis.fetch.bind(globalThis), at = globalThis) {
    const wires = new Map(), posts = new Map();
    let next = 1;

    const end = (w, why) => { if (w) { w.ended ??= String(why).slice(0, 200); w.open = false; } };

    /** The kinds of address at both ends, as "host/srflx". */
    const pair = async w => {
        const all = new Map();
        (await w.peer.getStats()).forEach(s => all.set(s.id, s));
        const chosen = [...all.values()].find(s => s.type === "transport" && s.selectedCandidatePairId)?.selectedCandidatePairId;
        const way = all.get(chosen) ?? [...all.values()].find(s => s.type === "candidate-pair" && s.state === "succeeded" && s.nominated);
        const kind = id => /^[a-z]{1,8}$/.exec(all.get(id)?.candidateType ?? "")?.[0] ?? "unknown";
        return way ? `${kind(way.localCandidateId)}/${kind(way.remoteCandidateId)}` : "";
    };

    const send = (w, bytes) => {
        if (!w?.open || w.channel.readyState !== "open" || w.channel.bufferedAmount > Limits.Unsent) return false;
        try { w.channel.send(bytes); return true; } catch (e) { return false; }                       // as if it had got lost
    };

    return {
        /** Offers a channel. stun: one server, or "" for none. 0: this browser can't. */
        open(stun) {
            let peer;
            try {
                peer = new at.RTCPeerConnection({ iceServers: stun ? [{ urls: stun }] : [] });
                const channel = peer.createDataChannel("city", { ordered: false, maxRetransmits: 0 });
                channel.binaryType = "arraybuffer";
                const w = { peer, channel, came: [], open: false, ended: null, pair: "", repeat: null, sent: 0 };
                channel.onopen = () => {
                    const ready = () => { if (w.ended === null) { w.open = true; w.sent = at.performance.now(); } };
                    // the recording wants the pair with the opening; a browser that is slow with it keeps nobody waiting
                    Promise.race([pair(w).then(p => { w.pair = p; }), new Promise(r => at.setTimeout(r, 300))]).then(ready, ready);
                };
                channel.onmessage = ({ data }) => {
                    w.came.push(data instanceof ArrayBuffer && data.byteLength <= Limits.Packet ? new Uint8Array(data) : new Uint8Array(0));
                    if (w.came.length > Limits.Waiting) w.came.shift();
                };
                channel.onclose = () => end(w, "the channel is closed");
                // "disconnected" is left out: the browser may find the other end again, and Party.Silence decides long before it gives up
                peer.onconnectionstatechange = () => { if (["failed", "closed"].includes(peer.connectionState)) end(w, peer.connectionState === "failed" ? "the connection failed" : "the connection is closed"); };
                peer.createOffer().then(o => peer.setLocalDescription(o)).catch(e => end(w, `no offer: ${e?.name}`));
                w.alive = at.setInterval(() => {
                    const quiet = at.performance.now() - w.sent;
                    if (w.repeat && quiet > Limits.Quiet && quiet < Limits.Hangs) send(w, w.repeat);
                }, Limits.Each);
                wires.set(next, w);
                return next++;
            } catch (e) {
                try { peer?.close(); } catch { }
                return 0;
            }
        },
        /** The offer, with whole only once all addresses are in it. "": not yet. */
        says(id, whole) {
            const peer = wires.get(id)?.peer;
            return peer?.localDescription && (!whole || peer.iceGatheringState === "complete") ? peer.localDescription.sdp : "";
        },
        hears(id, answer) {
            const w = wires.get(id);
            if (!w) return;
            if (typeof answer !== "string" || answer.length > Limits.Text) return end(w, "the answer is too long");
            w.peer.setRemoteDescription({ type: "answer", sdp: answer }).catch(e => end(w, `the browser takes no such answer: ${e?.name}`));
        },
        isOpen: id => wires.get(id)?.open === true,
        /** Why it is over, or "". */
        ended(id) { const w = wires.get(id); return w ? w.ended ?? "" : "closed here"; },
        pair: id => wires.get(id)?.pair ?? "",
        /** bytes: a view of the game's memory, good only during the call. */
        send(id, bytes) {
            const w = wires.get(id);
            if (send(w, bytes.slice())) w.sent = at.performance.now();
        },
        /** What the page sends by itself while the game doesn't run: a browser calls no frame of a page in the background, and the host would take the player for gone. */
        repeats(id, bytes) { const w = wires.get(id); if (w) w.repeat = bytes.slice(); },
        /** Puts the next packet into the view and gives its length. -1: none has come. */
        receive(id, into) {
            const packet = wires.get(id)?.came.shift();
            if (!packet) return -1;
            if (packet.length > into.length) return 0;
            if (packet.length) into.set(packet);
            return packet.length;
        },
        close(id) {
            const w = wires.get(id);
            if (!w) return;
            wires.delete(id);
            at.clearInterval(w.alive);
            w.channel.onmessage = null;
            // what was sent last, the goodbye, still has to leave
            at.setTimeout(() => { try { w.peer.close(); } catch { } }, 200);
        },

        /** Asks the signaling. patience: ms. It is counted in ten turns of the page, so a page whose frames take long doesn't give up an answer that is there and only waits for its turn. */
        post(url, body, patience) {
            const id = next++, post = { done: false, text: "" };
            posts.set(id, post);
            (async () => {
                const gives = new AbortController();
                let timer, turns = 0;
                const turn = () => { if (turns++ === 10) gives.abort(); else timer = at.setTimeout(turn, patience / 10); };
                turn();
                try {
                    const r = await load(url, { method: "POST", body, headers: { "Content-Type": "application/json" }, mode: "cors", credentials: "omit", cache: "no-store", redirect: "error", referrerPolicy: "no-referrer", signal: gives.signal });
                    if (r.status !== 200) return;
                    const parts = [], reader = r.body.getReader();
                    for (let size = 0, part; !(part = await reader.read()).done; parts.push(part.value))
                        if ((size += part.value.length) > Limits.Answer) { gives.abort(); return; }
                    post.text = await new Blob(parts).text();
                } catch { }                                          // nothing came: the game says that the signaling can't be reached
                finally { at.clearTimeout(timer); post.done = true; }
            })();
            return id;
        },
        posted: id => posts.get(id)?.done !== false,
        /** The answer, once. "": none came. */
        answer(id) { const text = posts.get(id)?.text ?? ""; posts.delete(id); return text; },
    };
}
