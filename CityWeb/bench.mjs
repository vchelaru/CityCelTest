// The frame times of "--bench" in the browser version: node bench.mjs <site folder or URL> [so many of its lines, 4: Sakura twice and Shinto twice] [more arguments of the page, as &--monogame-draws]
// Each place is driven twice, as the wait for the graphics card of every second run does nothing in a page. For the worst 1 %, run two versions in turns, a page each:
// inside one page (turns.mjs) the way that comes back meets everything that turned up meanwhile at once.
import { open, wait } from "./open.mjs";

const [site, lines = "4", more = ""] = process.argv.slice(2);
await open(site, `--bench&--sharpness&0.5${more}`, "", async ({ heard, loaded }) => {
    let told = 0;
    heard.line = said => { if (/frame mean/.test(said[0])) { console.log(said[0]); told++; } };
    await loaded();
    for (const end = Date.now() + 540000; told < +lines && !heard.stopped && Date.now() < end;) await wait(500);
    if (heard.stopped) throw new Error(heard.stopped.slice(0, 1500));
    if (told < +lines) throw new Error(`Only ${told} of ${lines} lines in 9 minutes.`);
});
