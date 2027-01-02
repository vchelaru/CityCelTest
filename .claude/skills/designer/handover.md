# Designer handover, 1 January 2027

You are the designer session (`citycel-designer`, Asus). Read `notes.md` here, `make-quest` and `game-design-principles` (7, 8 new).

Running:
- Room task 265 (jeremy-claude, branch tofu-job): money, opening hours, repeating job, damage rule. Story side is on main (`quests/tofu.csv`, `talks/tofu.txt` drafts); it makes them live.
- My agent "point-text" (worktree `../city-wt-point-text`): text at every quest point, farm in `birthday.csv` first, plus a `talk` check. Reports to the old session; check main for its commits.
- Title screen is on main (0bc0f025, Mac). The Mac asks the user whether Esc keeps a Stories row (they said both).

To do when those land: pull the play folder when no game runs, tell the user what to try, put "steps for the next job" into make-quest.

Open with the user: tone of the goodbye, tofu lines, shop distance (3:25 from the aunt; a closer tofu shop exists at Higashi_Yaoya 127). Faces missing: Aunt Mari, Mr. Oki, Mrs. Tomo; no sad face for Mom/Dad. Watase's layout is not changed. Next town not started.

Later the same day:
- User: "Start with 0 yen, not 999999999, or maybe your parents give you some yen, but if so, put it in the story". Story Mode at 0 is sent to jeremy-claude (task 265). Not on main: in this worktree `quests/aunt.csv` has an uncommitted, unchecked draft (Dad: "Here. It's not much, but it's a start." + `pay | 5000`). Run `citycli talk aunt`, then push or drop it.
- Task 265 still owes: the offer with Yes / No and its pay, money in the Esc window, a wrap-up that shows a few seconds and hides by itself, a full tofu run, Aunt Mari's two repair quests.
- The Mac is putting the Stories row back in Esc, Story Mode only (branch stories-row).
- On main: farm text (rule 10), rule 11, title screen 0bc0f025, tofu first part 41811e5c.

## Late on 1 January
- Rules added to CLAUDE.md: the user agrees to the look of new things on the screen first; text that isn't story is as short as it can be. Every offer is title, pay, Yes / No (main c618fedc).
- Money mock: branch `money-mock`, worktree `../city-wt-money-mock`, pictures in the scratchpad of that session. It waits for the user's verdict; nothing of it is on main. When building it in: `Panels.Plain` is probably not needed (Gum's `TextRuntime.Text` already has no tags on MonoGame), the Esc window shows money twice, and bold can't be seen because all text is bold.
- Waiting for the user: shorter wordings for goals and spot actions ("Drive to X" to "To X", "Repair your car" to "Repair"); a list, not applied.
- Gum issue filed: vchelaru/Gum 10072 (values of the Color tag).
