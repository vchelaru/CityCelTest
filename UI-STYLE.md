# The look of the interface

The interface is the paper of a delivery job: a price tag for the money, a receipt that prints what was earned, a slip for an offer, a seal for a name, a notebook page for Esc. Everything on the screen is a piece of paper with an ink line, lying on the game.

All sizes are for a 1280×720 screen and scale with it. Every color, size and time below will live in one file, `UiStyle.cs` (today `Panels.cs` holds a few: `Ink`, the fonts); no other file writes a color, a font size or a time.

## Colors

| Color | Hex | Job |
|---|---|---|
| Paper | `#FBF3DC` | Every piece of paper. |
| Ink | `#2B2A33` | Text, outlines, holes. |
| Seal red | `#D8362B` | Names in a seal, amounts of money, a gain, the "more" arrow. Never a fill, never an outline around a button. |
| Marker | `#FFE36E` | The chosen row of a list, tape. |
| Rule blue | `#C5DFEA` | Ruled lines on a page, the line under a title. |
| White | `#FFFFFF` | The receipt, the rim of a photo. |
| Shadow | `#19142D` at 42% | The shadow of paper. |
| Dim | `#0A0E22` at 50% | Over the game behind a window. |

Text that lies on the game without paper (key hints) is Paper with an Ink outline of 2.

## Fonts

Zen Maru Gothic 900 for everything, 700 for small print. Klee One 600 only for what a person of the story says. Both are OFL and come with the game.

| Size | Job |
|---|---|
| 16 | Key caps, units (km/h, m). |
| 21 | Hints, small print, the second part of a goal. |
| 27 | Answers, rows of a list, a goal, pay on a slip. |
| 33 | Titles, money, the clock, story lines (Klee One). |
| 46 | One large number, such as a countdown. |

## Paper

All paper: Paper fill, Ink outline 2.5, corner 5, a hard shadow 5 right and 6 down with no blur, and a tilt between 0.4° and 1.5°, the smaller the larger the piece. No blur, no gradient, no see-through paper.

| Kind | For | Shape |
|---|---|---|
| Tag | The money. | Left end round (22) with a hole of 14. Padding 16, on the left 38. |
| Receipt | A gain. | White, 2.5 Ink on the left and right only, teeth of 12 at the bottom, red text, padding 12. Hangs out from under the tag. |
| Slip | An offer or a question. | 490 wide. Title, a Rule blue line, one line of pay, a tear line, then the answers as stubs 64 high. Margin 26. |
| Note | One short line: the clock, a goal, a notice. | Padding 7 and 14. A goal has a round red seal with the arrow on the left. |
| Page | A list (Esc), and the box of a story line. | Ruled in Rule blue. A list has three holes on the left and rows 64 high. A story line has the photo of the speaker (white rim 6, tilted 4°) and the name in a seal on its top edge. |
| Seal | A name, a gear, a mark. | Red outline 3, red text, Paper inside, tilted 2°. Round for one letter. |

A tear line is dashed, 2 thick, Ink at 45%. Nothing red or thick lies against it.

## Where things sit

| Thing | Place |
|---|---|
| Clock | Top right, 22 from the edges. |
| Money | Under the clock. A gain hangs under the money. |
| Goal | Top left. |
| Key hints | Left, in a column above the map. |
| Map | Bottom left, round, 184 wide, with a Paper rim and a piece of tape. |
| Speed, gear, gas | Bottom right. |
| Story line | Bottom, 50 from the sides, 150 high. |
| Slip, page | The middle, over the dimmed game. |

## Coming and going

- Paper comes in from the nearest edge in 0.2 s and ends in its tilt; it leaves the same way in 0.15 s. A slip or page comes from below.
- A chosen answer tears off downward in 0.15 s, then the slip leaves.
- A receipt prints downward in 0.3 s.
- Nothing fades, pulses or bounces.

## Money

- The money is always on the screen, also under a window.
- A gain shows under the total for 1 s. Then it counts down to 0 over 1 s while the total counts up, and the receipt leaves.
- An amount inside a story line is Seal red, in Zen Maru Gothic 900, 1.2 times the size of the line.
- Amounts are written `¥12,300`; a gain `+¥2,550`.

## Keys and buttons

- A key is a Paper cap: Ink outline 2, bottom 5, corner 6, size 16, left of its word.
- A gamepad button is a circle of 30 with its letter in white: A green `#3AA745`, B red `#D8362B`.
- Only the kind in use shows. A accepts, B goes back. Every new key gets its row in `KeyHints.cs`.
- The chosen row of a list has a Marker stripe behind it and a red ▶ on its left.
- Whatever is chosen, on, off or wrong is shown by a mark or a place as well as a color. Color alone never carries a meaning.
- An outline never runs beside a dashed or dotted line.

## Rules

- The user agrees to the look of anything new on the screen before it is built.
- Text that isn't story is as short as it can be.
- An offer is a title, the pay, Yes / No. Nothing else.
- Everything works with the gamepad.
- Nothing on the screen may show or suggest that a person is hurt.

## Open

Not agreed. Ask before building any of these; don't copy what the first pictures showed.

- The instruments are agreed as a drawing, the "wide protractor" (user, 2027-01-01): one paper half dial with a red needle on a brass pin that comes out from under a cover sheet; the sheet carries the speed numbers, a small rev dial, a small gas dial and the gear on a seal, so the needle crosses nothing; turn signals and the speed as a number in the foot. They are real instruments made of paper: speedometer, rev counter, gas gauge, turn signals. Still open: the small print on the dials (10 to 14 in the drawing, under the smallest size here), reverse, and the plane's dials.
- How the chosen answer of a slip looks. Decided so far: it has a mark of its own (a sign or a change of place), never color alone, so that it reads without seeing colors; and no outline beside a dashed or dotted line. The drawing is still to be agreed.
- All times under "Coming and going": proposed, not yet seen moving.
- How paper looks at night.
- Where damage shows, if it does.
- The size 46 and what uses it.
