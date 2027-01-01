// Two ways of drawing in turns in the browser version, as "--turns" on a desktop: node turns.mjs <site folder or URL> [arguments of the page, as &--own-draws] [places, as Sakura,Tenjin] [rounds]
// Prints what the game says about each place. See Turns.cs.
import { open, wait } from "./open.mjs";

const [site, more = "&--own-draws", places = "Sakura,Tenjin", rounds = "16"] = process.argv.slice(2);
await open(site, `--turns&--sharpness&0.5&--places&${places}&--rounds&${rounds}${more}`, "", async ({ heard, loaded }) => {
    let told = 0;
    heard.line = said => { if (/way [01]/.test(said[0])) { console.log(said[0]); told++; } };
    await loaded();
    for (const end = Date.now() + 300000; told < 3 * places.split(",").length && !heard.stopped && Date.now() < end;) await wait(500);
    if (heard.stopped) throw new Error(heard.stopped.slice(0, 1500));
    if (told < 3 * places.split(",").length) throw new Error("The game did not finish its turns in 5 minutes.");
});
