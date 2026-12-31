// Opens the browser version in a hidden Chrome and puts the car into one town after the other: node memory.mjs <site folder or URL> [towns, as Sakura,Shinto,Tenjin] [more arguments of the page, as &--own-buffers]
// Tells how large the game's memory is after each. The memory of WebAssembly never shrinks, so this is also the most that it needed until then. Fails if the game stops.
import { open, wait } from "./open.mjs";

const [site, towns = "Sakura,Shinto,Tenjin,Shinto,Sakura", more = ""] = process.argv.slice(2);
// adds its size to the lines about the towns
const before = `{
    const log = console.log;
    console.log = (...a) => log(...a, ...(/: kept \\d+ MB/.test(a[0]) ? [memoryNow()] : []));
}`;
await open(site, `--memory&${towns}${more}`, before, async ({ ask, heard, loaded }) => {
    const began = Date.now(), count = towns.split(",").length, now = () => `${((Date.now() - began) / 1000).toFixed(0)} s`;
    let most = 0, seen = 0;
    heard.line = said => { if (typeof said.at(-1) === "number") { seen++; most = said.at(-1); console.log(`${now()}, ${most} MB: ${said[0]}`); } };
    await loaded();
    console.log(`${now()}, ${await ask("memoryNow()")} MB: at the start`);
    for (const end = Date.now() + 540000; seen < count && !heard.stopped && Date.now() < end; await wait(500)) most = Math.max(most, await ask("memoryNow()") ?? 0);
    if (heard.stopped) throw new Error(`The game stopped at ${most} MB: ${heard.stopped.slice(0, 1500)}`);
    if (seen < count) throw new Error(`Only ${seen} of ${count} towns in 9 minutes, ${most} MB`);
});
