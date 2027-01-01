# Jokamachi, the castle town

Three sections in `towns/Jokamachi/`, on streets of 50 to 200 m that end at a house of another street. The castle (`Castle.cs`, `stands castle` in `land.txt`) stands 800 m north, and the long streets run toward it.

| Section | Purpose | Recognizable place, with room to stop | Sends out | Needs |
|---|---|---|---|---|
| Merchants | Shops and inns | The old bank where Ote ends, with the car park on Ote | Rice, kimono | Sake, dyed cloth |
| Samurai | Houses with gardens, the shrine | The shrine on Yagura | Tea, letters | Rice, offerings |
| Craftsmen | Smiths, dyers, brewers by the lake | The lake shore on Hama, with its car park | Sake, dyed cloth, tools | Rice |

First deliveries: rice from Kome to a brewery on Bizen, sake from there to the inn on Naka, dyed cloth from Aoya to Gofuku, offerings from Honmachi to the shrine.

## Log

- `check` 10 to 14 s, `map` 10 s, 9 pictures 60 s, a drive of 2:30 about 2 minutes, a new building type 1 to 2 minutes with its pictures.
- The first plan took 25 minutes. Turning the streets to the castle, new fronts and three versions of the road in took the rest.
- 07:32 to 09:23 is 1:51. From 08:52 on, half an hour went into faults that `check` doesn't report and tests do (issue 36). Run the map tests as soon as the roads are laid.
- The castle was in none of the first 11 pictures through town. It shows now because it stands where the streets point and is twice the real size.
- Four plain new fronts did more against repetition than colors: with 0 % twins, a row of one model in many colors still looked alike.
- A script gave each lot its kind and colors: another kind when its neighbor has the same one, other colors when a house within 60 m has them. `varied` on the hub line does that now, and the 134 lines of the script are gone: 0 % twins, and no pair of the same kind side by side where the script left three.
