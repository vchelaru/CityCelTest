# The look of the interface

The interface is the dashboard of the car: navy plates with an ink edge and a chrome rim, like the dials, in bold white letters. Orange marks what is chosen or named, yellow is money.

Sizes are for a screen 720 high and scale with it (Gum's unit is 1/720 of the window's height). Colors, fonts and the builders live in `Panels.cs`; no other file writes a color, a font, a text size, a corner or a time. What still has to move there is under "To bring in line".

Build nothing in another look: no new color, shape or font. The user agrees to the look of anything new on the screen before it is built.

## Colors

| Color | Hex | In code | Job |
|---|---|---|---|
| Ink | `#1A1C2C` | `Panels.Ink` | Edges. Text on orange and on chrome. |
| Navy | `#222F64` | `indigo` Shade | The fill of every plate and window. |
| Blue | `#34488C` | `indigo` Mid | A row that isn't chosen. The face of nobody drawn yet. |
| Chrome | `#DCE4E8` | `chrome` Mid | The rim, a key cap, quiet text (labels, small print). |
| White | `#FFFFFF` | | Text. |
| Orange | `#F4882C` | `orange` Mid | The chosen row, the tab of a window, who speaks, the title of a plate. |
| Yellow | `#F2B02C` | `yellow` Mid | Money only. A title is Orange. |
| Green | `#78D696` | `ShopPanel.Green` | Gained, done. |
| Red | `#F0787C` | `ShopPanel.Red` | A cost, "can't", failed. |

The named ones come from `materials.txt` through `Palette`. Dials, lamps and health bars are instruments and keep their own lamp colors (`Dashboard.cs`, `HealthBars.cs`).

Whatever is chosen, on, off or wrong shows by a mark or a place as well as by its color: a gain has `+`, a cost `−`, a finished quest its word, a setting its value in words ("Key hints: on").

## Fonts

Arial Bold for everything (`Panels.Text`). A text with Japanese letters is all in Noto Sans JP, which comes with the game. Text that lies on the game without a plate is white with an Ink outline of 3. A number keeps its digits in place while it counts: every digit takes the same room, also as the last letter and in pairs like 11 (`Panels.Text` and `Panels.Figures`; `DigitWidthTests`).

| Size | Job |
|---|---|
| 44 | The name of the game on the title screen. |
| 27 | A story line. The clock. A countdown. |
| 24 | A row. The title on a tab. The main line of a shop. |
| 21 | A prompt, an answer, the money, a gain, a notice, a line on the radio. |
| 17 | A goal, labels and values, the words of a key hint. |
| 15 | Small print, the letter on a key cap. |
| 13 | Numbers on a dial, the build line. |

## The pieces

A bar of several parts is one shape: only its two outer ends are rounded, and the parts meet in a straight edge.

A filled shape on top of another must not have its inset plus its radius equal to the lower one's radius. On DirectX with smoothing the lower shape then shows through as a faint broken line ([issue 122](https://github.com/vchelaru/CityCelTest/issues/122)). Make the upper corner smaller: in a backing with corner 8, a part 4 inside has corner 3. `Panels.Seams()` finds the shapes on the screen that break this, and the shop and tip tests ask it.

The rim of the dials (`Panels.Panel(box, corner, colors)`), from outside: Ink 4, Chrome 5, Ink 2, then Navy. It takes 11 on each side.

Text on a dial keeps a gap of 4 (3 on a small dial) to every tick, the red arc, the needle's hub, the rim and other text, measured from the edge of its letters, not their middle. `DialLayout.cs` places it; `Tests/DialLayoutTests.cs` holds every scale to it.

| Piece | For | Made of | From |
|---|---|---|---|
| Plate | A few words over the drive: goal, prompt, clock, money, notice, wrap-up. | Dial rim, corner 12. As wide as its text, text 8 from the rim. A title in Orange 17 over white 17. | Goal and prompt: `StoryLook.cs`, `Panels.Prompt` |
| Tip line | A tip that the drive still earns, in the goal plate under the goal. | A line 22 high: "Tip" in Chrome 17, the yen in Yellow 17, and at the right the time that is left ("5:56") in white 17. Between them the bar of a bill, thin: Ink, corner 7, 14 high, and inside it, 3 from its edge, what is left of the time in white, round at the left and cut straight where it ends. It empties evenly. At 0:00 the line goes, and the plate is as without it. | `StoryLook.cs` `MakeTip` |
| Clock and money | The time, and under it what the player has. | Two plates with one right edge, 6 apart, each as wide as its own text: the clock's for the widest time, so that it never changes, the money's for what it holds. The clock white 27, the money white 21, each in the middle. A gain or a cost is a second line in the money plate, which opens for it before it shows and closes after it went; a tip is a third. Without the clock the money plate is at the top. | `MoneyPlate.cs`, over the road and in a shop; `Dashboard.cs` `Arrange` |
| Window | Something to answer: Esc, an offer, a shop, a list, a panel. | Dial rim, corner 16. Its title on a tab: `Panels.Tab(box, 22, -22, 24, colors)`, Orange with an Ink edge of 4, corner 10, Ink text. Content 26 from the edge. At the bottom a foot of key hints. | Esc: `PauseMenu.cs` |
| Row | A thing to choose in a window. A button is a row. | Blue, corner 10, 52 high, 6 apart, white 24 in the middle. Chosen: Orange with Ink text. Why a row can't be used: 15 under its name. | Esc: `PauseMenu.cs` |
| Bill | One thing to pay for in a shop: gas, a repair. | A window as high as its lines, which are stacked: 284 with all of them, 26 less for each that says nothing. A label in Chrome 17 with its value in white 17 at the right. One bar, Ink, corner 8, 28 high: what there is solid white (the gas in the tank, the part of the car that is whole); what paying changes hatched with a line of 3 around it, Green for what is added (the liters, the percent a repair gives back) and Red for what is taken away, and that amount in the same color 17 under its middle. The service in white 24 with the total in Yellow 24 at the right (Red when the money is short, "Free" in Green). The white part and the hatched part meet in a straight edge, 2 apart, and are round only where one ends the bar (Gum's corner radius for each corner). For a lower price than usual "14 % off" in Green 17 and the usual price in Red 17 (struck through once Gum can, issue 107) stand before the price they lower: the total, as at the repair shop, or at the gas station the price of a liter in the line under it, Chrome words and Yellow price in 17. "Money after" in Chrome 17 with the amount in white; a reason why not, in Red, takes its place. Nothing to do: one line in Green 24. No color of the bar means money. | `BillMenu.cs` |
| Key hint | What a key or button does. | A cap: Chrome, corner 5, with an Ink edge of 2.5, as high as its line (21 over the game, 24 in a window), the key in Ink 15. Then one or two words in white 17, 7 to the right. Hints are 4 apart in a column, 18 in a line. | `KeyHints.cs`, `ShopPanel.Keys` |
| Dialog box | What a person says. | Dial rim, corner 16, 194 high, full width. The face round in a dial rim; `nobody.png` for nobody drawn. The name on a tab. Text white 27 beside the face. A yellow arrow at the lower right while there is more. | Talk: `StoryLook.cs` |
| Note | A line that nobody says. | The dialog box without face and tab; the text starts where the face was. | Talk: `StoryLook.cs` |
| Answers | What the player can say. | A box of its own above the dialog box, on the right. Rows with a yellow number and white 21. Chosen as a row. | Talk: `StoryLook.cs` |
| Turn sign | The next turn of the line, from 8 seconds before it (80 to 250 m) until 6 m after it. | A plate 78 wide and 80 high. A white arrow whose shaft bends by a quarter of the turn at first and by all of it where the turn begins, and under it the meters to there in white 15, none at the turn. Chevrons lie on the road through the corner, in the pink of the line with a white edge inside Ink; the pink keeps its color at night. Not while the mirror of the reverse gear is there. | `TurnSign.cs`; values in `Panels.Turn` |
| Notice | Who came, who left, what an event does. | A plate, white 21, a line of at most 560. A countdown in 27. The clock and the results of an event are one plate under it, a line each. | `Panels.Plate`; `CityOnline.cs` `DrawNotice`, `CityEvent.cs` `DrawEvent` |

Gum's own controls (Button, Slider, RadioButton, TextBox) get these colors once, before any is made, and never show Gum's default look.

## Where things sit

Everything is 14 from the edge of the screen.

| Thing | Place |
|---|---|
| Clock | Top right. |
| Money | 6 under the clock, at the top where the clock hides (story scenes, shops). A gain or a cost inside its plate, under the total. |
| Goal | Top left. |
| Wrap-up, radio | Top, right of the goal. |
| Turn sign, then a notice, then the clock of an event | Top middle: the sign at 14. The notice at 14, or 6 under the sign. The event at 72, or 6 under the sign, or 6 under a notice that stands lower. |
| Key hints | Left, in a column above the map. |
| Map | Bottom left, round, 188 wide. How far it is: above it. |
| Dials | Bottom right. |
| Prompt | Bottom middle. |
| Dialog box | Bottom, full width. |
| Window | The middle. |
| Shop, panel | Right, under the clock and the money. |

## How long

- Nothing fades, slides or bounces: a piece is there or not. Only money being counted moves, and the money plate that opens for it.
- A gain or a cost: the plate opens in 0.25 seconds, eased, the line stands 2 seconds, is counted over in 1, and the plate closes in 0.25 (`Panels.GainGrows`, `GainWaits`, `GainCounts`).
- Story text appears at 45 letters a second.
- A notice stays 5 seconds unless its caller asks for more. A wrap-up stays 6.
- A wrap-up is for a story quest, where it names more than pay. Its yen are only what changed hands after the quest's last drive. A paid delivery of a job (a quest that opens `every time`) shows none: the gain in the money plate is its only sign.

## Money
- A panel shows the price the player pays and never how it is worked out: no line for the price of a unit (a percent, 100 m) and no formula. The one exception is gas, which people know by the liter: its line reads "Per liter". A discount stands beside the price it lowers.

- The money plate always shows, also in a shop and in a window, so nothing else repeats the total.
- `¥12,300`: the sign, a comma, no label. What the player has is white, in the money plate.
- A price or pay is Yellow, also inside a story line (`[Color=#F2B02C]`; the quest files keep writing plain `¥2,550`).
- A tip is a second line under the pay that it came with, in Green: "+¥2,460" and under it "+¥490 tip". The plate opens for both, and both are counted over at once.
- Gained money: the money plate first opens to the size that holds the line. Then the line appears under the total in Green with `+`, stands 2 seconds, and counts down for 1 second while the total counts up (`Dashboard.GainSteps`). At 0 it goes, and the plate closes as it opened. More money meanwhile joins what is left, which stands anew.
- Spent money: the same steps in the same plate, over the road and in a shop (`MoneyCount`, which `Purse.Moved` feeds with every gain and cost): the line in Red with `−`, under a total that still holds the cost and counts down with it. A gain and a cost at once add up to one line.
- Paid for in a shop: the white part of the bar grows into the hatched part by 30 % of the bar each second (`Panels.BarFills`). Until it is there the bill that was paid stays, without the key to pay; then the panel says what is.
- A cost is Red with `−`. A price the player can't pay is Red, with a line that says so.

## Words
- A piece that holds a short phrase is as large as its text plus its padding, never a fixed width with empty room or cut text.

- Text that isn't story is as short as it can be and says nothing twice.
- An offer is its title, the pay, Yes / No. A tip is a line under the pay: "Tip ¥490 in 6:00". The yen are Yellow.
- A key hint is a cap and a verb: `Enter` Buy. Never "Enter: buy" in words.
- Nothing may show or suggest that a person is hurt.

## Keys and the gamepad

- Everything works with the gamepad, in the same change. A accepts, B goes back.
- A new key gets its row in `KeyHints.cs`. While a gamepad is in use, every cap shows the button's name from `PadNames`, in the same chrome cap.
- A new thing of a kind the game has uses that kind's key and button.

## To bring in line

| Piece | File | What differs |
|---|---|---|
| Notice and event plate | `CityOnline.cs`, `CityEvent.cs` | They lie over the radio and the wrap-up, which reach across the top middle. |
| Titles of goal and wrap-up | `StoryLook.cs` | Sizes 17 and 19. |
| Yellow that isn't money | `SliderPanel.cs`, `StoryLook.cs`, `StoryView.cs`, `Panels.cs` | A slider's number, the time to wake, the number of an answer, the arrow for "more", "shown" and the badge of an offered quest, the cap of the prompt. |
| Loading plate | `Loading.cs` | Corner 13. |
| Haze and weather panels | `SliderPanel.cs` | Corner 14, a tab of 18 at 18. Gum's default Button (Reset, Lightning) and RadioButton. Foot "V: close" in words. |
| Name window | `PauseMenu.cs` | No tab: the question in 26 inside. |
| Text boxes | `PauseMenu.cs` | Gum's default TextBox. |
| Dialog box, answers, radio | `StoryLook.cs` | Corners 14 and 12; answer rows corner 7 and 8, text 22 and 18; name on the tab 22. |
| Quest list rows | `StoryLook.cs` | 78 high, corner 9, text 23 on the left, a gray of its own (`Pale`). |
| Cards of cars and paints, letters | `CarMenu.cs`, `PaintMenu.cs`, `LetterField.cs` | Corners 10, 7, 5, 4, 3. |
| Rows | `PauseMenu.cs` | Text 23, shrinking to 17. The chosen row shows by color alone: it needs a mark, which the user has to agree to. |
| Shop lines | `ShopPanel.cs`, `PaintMenu.cs`, `SleepMenu.cs` | Text 25 and 22; content 30 from the edge, in `BillMenu.cs` too. |
| Prompt | `Panels.cs` `Prompt` | Yellow cap without an edge, corner 7, key in 18. |
| Foot of a window | `PauseMenu.cs` `Foot` | "Up, Down: choose   Enter: go on" in Chrome words. |
| Foot of the quest list and the car choice | `StoryLook.cs`, `CarMenu.cs` | Words. |
| Foot of the map | `WorldMap.cs` | Words in the thin sprite font on a dark strip. |
| Key cap | `KeyHints.cs`, `ShopPanel.cs` | Built twice; key in 15 and 16, words 16 and 17. |
| `Ink`, `Text()` | `Dashboard.cs` | Second copies of `Panels.Ink` and `Panels.Text`. |
| Color names | `StoryLook.cs`, `ShopPanel.cs` | `Navy`, `Bright`, `Orange`, `Yellow`, `Rim`, `Pale`, `Done`, `Failed`, `Green`, `Red` belong in `Panels.cs`, as do the row, the key cap, the sizes, the corners and the times (`TellFor`, the 5 s of a notice; those of a gain are there). |
