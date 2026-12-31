// What a frame of the browser version asks of WebGL, and where its time goes, on the bench's drive through Sakura: node frame.mjs calls|profile <site folder or URL> [more arguments of the page, as &--own-buffers]
// calls: how often each WebGL function is called in one frame, the one with the middle number of draws of 200. profile: the functions with the most time of their own in 5 seconds, and who calls the heaviest
// (names need a build with --profiling-funcs in EmccFlags of CityWebNative.csproj). Apart, since counting takes time too.
import { open, wait } from "./open.mjs";

const [what, site, more = ""] = process.argv.slice(2);
// same: calls with the same arguments as the call of that name before, for what sets a state
const before = what !== "calls" ? "" : `(() => {
    const own = HTMLCanvasElement.prototype.getContext, done = new WeakSet();
    let now = {}, same = {}, last = {};
    globalThis.frames = [];
    HTMLCanvasElement.prototype.getContext = function (...a) {
        const gl = own.apply(this, a);
        if (!gl || !/^webgl/.test(a[0]) || done.has(gl)) return gl;
        done.add(gl);
        for (let p = Object.getPrototypeOf(gl); p && p !== Object.prototype; p = Object.getPrototypeOf(p))
            for (const name of Object.getOwnPropertyNames(p)) {
                const d = Object.getOwnPropertyDescriptor(p, name);
                if (typeof d.value !== "function" || Object.hasOwn(gl, name) || name === "constructor") continue;
                gl[name] = function (...b) {
                    now[name] = (now[name] ?? 0) + 1;
                    const key = /^(vertexAttribPointer|vertexAttribDivisor|enableVertexAttribArray|bindBuffer|bindTexture|useProgram|enable|disable|viewport|scissor|activeTexture|bindFramebuffer|bindSampler)/.test(name) ? name + (/vertexAttrib|VertexAttrib|bindBuffer|bindTexture|bindSampler/.test(name) ? b[0] : "") : null;
                    if (key) { if (last[key]?.length === b.length && last[key].every((x, i) => x === b[i])) same[name] = (same[name] ?? 0) + 1; last[key] = b; }
                    return d.value.apply(gl, b);
                };
            }
        return gl;
    };
    const next = () => { frames.push([now, same]); if (frames.length > 200) frames.shift(); [now, same] = [{}, {}]; requestAnimationFrame(next); };
    requestAnimationFrame(next);
})()`;
await open(site, `--bench&--sharpness&0.5${more}`, before, async ({ send, ask, heard, loaded }) => {
    await loaded();
    const frames = n => ask(`new Promise(r => { let n = ${n}; const from = performance.now(), next = () => n-- ? requestAnimationFrame(next) : r(performance.now() - from); next(); })`);
    await frames(120);
    if (what === "calls") {
        await frames(210);
        const all = JSON.parse(await ask("JSON.stringify(frames)")), draws = f => Object.entries(f[0]).reduce((s, [k, n]) => s + (/^draw(Arrays|Elements|Range)/.test(k) ? n : 0), 0);
        const [calls, same] = all.sort((a, b) => draws(a) - draws(b))[all.length >> 1], sum = Object.values(calls).reduce((a, b) => a + b, 0);
        console.log(`draws ${draws([calls])}, calls ${sum}, ${(sum / draws([calls])).toFixed(1)} for each draw`);
        for (const [name, n] of Object.entries(calls).sort((a, b) => b[1] - a[1])) console.log(`${String(n).padStart(6)} ${name}${same[name] ? `, ${same[name]} of them set what was set` : ""}`);
    } else {
        await send("Profiler.enable");
        await send("Profiler.setSamplingInterval", { interval: 500 });
        await send("Profiler.start");
        const n = 240, ms = await frames(n);
        const { profile } = await send("Profiler.stop");
        const nodes = new Map(profile.nodes.map(x => [x.id, x])), self = new Map();
        profile.samples.forEach((s, i) => { const f = nodes.get(s).callFrame, name = f.functionName || `(${f.url.split("/").at(-1)}:${f.lineNumber})`; self.set(name, (self.get(name) ?? 0) + profile.timeDeltas[i] / 1000); });
        const line = ([name, t]) => console.log(`${(t / n).toFixed(3).padStart(8)} ms a frame ${(100 * t / ms).toFixed(1).padStart(5)} % ${name}`), by = [...self].sort((a, b) => b[1] - a[1]);
        console.log(`${(ms / n).toFixed(2)} ms a frame, ${n} frames`);
        by.slice(0, 25).forEach(line);
        console.log("WebGL's glue:");
        by.filter(([name]) => /^_?_?(emscripten_)?gl[A-Z]/.test(name)).slice(0, 25).forEach(line);
        line(["all of the glue", by.filter(([name]) => /^_?_?(emscripten_)?gl[A-Z]/.test(name)).reduce((s, x) => s + x[1], 0)]);
        // who calls the heaviest ones: for each, its heaviest places in the tree, from the caller outward
        const up = new Map(), own = new Map(), called = x => x.callFrame.functionName || `(${x.callFrame.url.split("/").at(-1)}:${x.callFrame.lineNumber})`;
        for (const x of profile.nodes) for (const c of x.children ?? []) up.set(c, x.id);
        profile.samples.forEach((s, i) => own.set(s, (own.get(s) ?? 0) + profile.timeDeltas[i] / 1000));
        console.log("Called by:");
        for (const [name] of by.filter(([name]) => !/^\((program|idle|garbage collector)\)$/.test(name)).slice(0, 6))
            for (const [id, t] of [...own].filter(([id]) => called(nodes.get(id)) === name).sort((a, b) => b[1] - a[1]).slice(0, 3)) {
                const path = [];
                for (let at = up.get(id); at && path.length < 9; at = up.get(at)) path.push(called(nodes.get(at)));
                console.log(`${(t / n).toFixed(3).padStart(8)} ms a frame ${name} <- ${path.join(" <- ")}`);
            }
    }
    if (heard.stopped) throw new Error(heard.stopped);
});
