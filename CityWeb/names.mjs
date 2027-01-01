// The names of the functions in the browser version's .wasm: node names.mjs <site folder or URL> <number or part of a name>...
// A number gives the name of wasm-function[number], as an old stack without names has it, and the two around it; 100-120 all of those; a text gives the numbers of all functions whose names contain it (40 at most).
// The names are there since CityWebNative.csproj keeps them (KeepNames). The numbers change with every build, so ask the build that the stack is from.
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

const [site, ...asked] = process.argv.slice(2);
const file = "_framework/dotnet.native.wasm.gz";
const packed = /^https?:/.test(site) ? Buffer.from(await (await fetch(new URL(file, site.replace(/\/?$/, "/")))).arrayBuffer()) : fs.readFileSync(path.join(site, file));
const wasm = zlib.gunzipSync(packed);
let at = 8;
const number = () => { let n = 0, shift = 0, b; do { b = wasm[at++]; n += (b & 127) * 2 ** shift; shift += 7; } while (b & 128); return n; };
const text = () => { const size = number(); return wasm.toString("utf8", at, at += size); };
const names = new Map();
let imports = 0;
while (at < wasm.length) {
    const id = wasm[at++], end = number() + at;
    if (id === 2) {                                                  // imported functions come first in the numbering
        for (let n = number(); n > 0; n--) {
            text(); text();
            const kind = wasm[at++];
            if (kind === 0) { number(); imports++; }
            else if (kind === 1) { at++; const flags = number(); number(); if (flags & 1) number(); }
            else if (kind === 2) { const flags = number(); number(); if (flags & 1) number(); }
            else if (kind === 3) at += 2;
            else { at++; number(); }
        }
    } else if (id === 0 && text() === "name") {
        while (at < end) {
            const part = wasm[at++], partEnd = number() + at;
            if (part === 1) for (let n = number(); n > 0; n--) { const index = number(); names.set(index, text()); }
            at = partEnd;
        }
    }
    at = end;
}
if (!names.size) { console.error(`${file} has no names of functions.`); process.exit(1); }
console.log(`${names.size} functions with names, ${imports} of them imported`);
for (const one of asked) {
    if (/^\d+-\d+$/.test(one)) { const [from, to] = one.split("-"); for (let i = +from; i <= +to; i++) console.log(`  ${i} ${names.get(i) ?? "?"}`); }
    else if (/^\d+$/.test(one)) for (let i = +one - 1; i <= +one + 1; i++) console.log(`${i === +one ? ">" : " "} ${i} ${names.get(i) ?? "?"}`);
    else {
        const found = [...names].filter(([, name]) => name.includes(one));
        for (const [index, name] of found.slice(0, 40)) console.log(`  ${index} ${name}`);
        if (found.length > 40) console.log(`  and ${found.length - 40} more`);
    }
}
