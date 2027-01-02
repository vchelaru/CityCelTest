"""Real copies of the game, hidden, on this computer only, play an event: python3 Tests/event.py FOLDER [derby|race] [list] [three] [straight] [ram] [other=DIR]
Build before: dotnet build -c Release -p:DX=false (the OpenGL game, also on Windows). Every event has the same run: the copies meet, the host begins it, each writes every second what it sees of the round, and the copies must agree on
its stages and its result. What only one kind has is judged in its own part below.
race: the host makes up a race from where it stands to a road about 400 m away, all are put on the grid and drive along the line, each at its own speed. Two copies, or three with three,
about a minute and a half. All must be let go at the same moment, within a quarter of a second, stand on their own places then, apart from each other, with no traffic in the world, and agree on
the winner and the times.
derby, which it is without a name: The host waits in the circle of the bowl, the others join, the host presses Enter and Enter again, all are placed and drive into each other, and
after a while each guest drives at the way out, where the wall stops it. It wins no more: it is a wreck by the wall, or out over the bank beside it. Says what each copy saw of the round, second by second, and whether they saw the same.
Two copies play one round, about two minutes. three: three copies play two rounds in a row, about four minutes. In each round all must begin whole and inside, nobody may be out in the first
8 s, and all three must agree on health, on who is out and why, and on the winner. straight, with three: one round in which the last copy only holds the gas from its place, as somebody
who doesn't steer; it says when and why that one is out, and checks nothing about it. ram, with two: the host stands and the guest drives into its side at 15 m/s again and again;
the host must lose no more than (15 - 2) * 0.018 for a crash, the guest no more than scrapes, both must see the same steps of the health, and the guest wins.
other=DIR: all but the host are the game in DIR, a built copy of this folder whose city.txt says something else, so that the worlds differ. Then each side must have noted that, too."""
import glob, os, random, re, subprocess, sys, time

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
folder = os.path.abspath(sys.argv[1])
three = "three" in sys.argv[2:]
straight = "straight" in sys.argv[2:]
ram = "ram" in sys.argv[2:]
race = "race" in sys.argv[2:]
other = next((os.path.abspath(a[6:]) for a in sys.argv[2:] if a.startswith("other=")), None)
address = "list" if "list" in sys.argv[2:] else "127.0.0.1"
n = 3 if three else 2
os.makedirs(folder, exist_ok=True)
for f in os.listdir(folder):
    if f.startswith(("copy", "out")): os.remove(os.path.join(folder, f))
code = "".join(random.choices("ACDEFGHJKLMNPQRTUVWXY34679", k=8))
home = lambda i: other if other and i else root
dll = lambda i: os.path.join(home(i), "bin", "Release", "net10.0", "CityCelTest.dll")
began = time.time()
copies = [subprocess.Popen(["dotnet", dll(i), "--size", "640x400", "--together", folder, str(i), "1.5" if race else "1.2" if straight else "4.2" if three else "1.8", code, address, *(["--race"] if race else []), *([] if three else ["--two"]), *(["--straight"] if straight else []), *(["--ram"] if ram else []), "--event", "--local", "--hidden"], cwd=home(i),
                           stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT) for i in range(n)]
print("started", [c.pid for c in copies], flush=True)
try:
    end = time.time() + (480 if three and not race else 240)
    while None in (now := [c.poll() for c in copies]) and not any(now) and time.time() < end: time.sleep(.2)
finally:
    for c in copies:
        if c.poll() is None: c.kill()
print("ended with", [c.wait() for c in copies])

def read(i):
    all, now, did, results = {}, None, [], []
    for line in open(os.path.join(folder, f"copy{i}.txt")):
        w = line.split()
        if w[0] == "at": now = all[int(w[1])] = dict(players={}, event="none")
        elif w[0] == "does": did.append(line.strip())
        elif w[0] == "event" and w[1].startswith("result"): results.append(line.strip()[14:])
        elif now is None: continue
        elif w[0] == "player":
            m = re.match(r"player (\d) .* hits (\d+) at (\S+) (\S+) speed (\S+)", line)
            now["players"][int(m[1])] = (float(m[3]), float(m[4]), float(m[5]), int(m[2]))
        elif w[0] == "event": now["event"] = line.strip()[6:]
    return all, did, results

seen = [read(i) for i in range(n)]
notes = [[l.strip() for l in open(os.path.join(folder, f"copy{i}.txt")) if l.startswith("note ")] for i in range(n)]
if other: print("notes:", *notes, sep="\n  ")
unsaid = [f"copy {i} didn't note the other version" for i in range(n) if other and not notes[i]]
recordings = [p for home in {root, other or root} for p in sorted(glob.glob(os.path.join(home, "out", "sessions", "*.txt")))]

def judge_race():
    wrong, stages = [*unsaid], []
    did = [seen[i][1] for i in range(n)]
    for i in range(n): print(f"copy {i}:", *did[i], sep="\n  ")
    for at in sorted(set.intersection(*(set(s[0]) for s in seen))):
        events = [s[0][at]["event"] for s in seen]
        print(f"{at:3} s " + "\n      ".join(f"{'host: ' if i == 0 else f'copy {i}:'} {e}" for i, e in enumerate(events)))
        if (m := re.search(r"round (\d+) (\w+)", events[0])) and (not stages or stages[-1] != m[2]): stages.append(m[2])
        # the cars stand while it counts down, on every copy
        for i, e in enumerate(events):
            if " Ready " in e and "holds 1" not in e: wrong.append(f"{at} s: copy {i} isn't held while it counts down")
        if " Ready " in events[0] and "quiet 1" not in events[0]: wrong.append(f"{at} s: the host's streets aren't empty while it counts down")
        if " Ready " in events[0] and int(re.search(r"cars (\d+)", events[0])[1]) > 0: wrong.append(f"{at} s: traffic in the world while it counts down")
    print("stages seen:", " ".join(stages))
    if stages != ["Ready", "On", "Over"]: wrong.append("stages")
    # let go at the same moment of the shared clock, each on its own place
    goes = [[(float(m[1]), float(m[2]), float(m[3]), int(m[4])) for l in d if (m := re.search(r"go utc (\S+) clock \S+ ran \S+ off (\S+) turned (\S+) traffic (\d+)", l))] for d in did]
    if any(len(g) != 1 for g in goes): wrong.append(f"not every copy was let go once: {[len(g) for g in goes]}")
    else:
        clocks = [g[0][0] for g in goes]
        print("let go at, by the clock of this computer:", clocks)
        if max(clocks) - min(clocks) > .25: wrong.append(f"the copies were let go {max(clocks) - min(clocks):.2f} s apart")
        for i, g in enumerate(goes):
            if g[0][1] > 1 or g[0][2] > 5: wrong.append(f"copy {i} stood {g[0][1]} m and {g[0][2]} degrees off its place when it was let go")
            if g[0][3] > 0: wrong.append(f"copy {i} had {g[0][3]} cars of the traffic in the world when it was let go")
    # apart from each other while it counts down, as the host sees them
    for at, now in sorted(seen[0][0].items()):
        if " Ready " not in now["event"] or len(now["players"]) < n: continue
        ps = list(now["players"].values())
        if any(v[2] > .5 for v in ps): continue                               # still on the way
        near = min(((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** .5 for i, a in enumerate(ps) for b in ps[i + 1:])
        print(f"{at} s: on the grid, the closest two {near:.1f} m apart")
        if near < 2.5: wrong.append(f"{at} s: two cars of the grid are {near:.1f} m apart")
    results = [s[2] for s in seen]
    for i, r in enumerate(results): print(f"results at {'the host' if i == 0 else f'copy {i}'}:", *r, sep="\n  ")
    if any(len(r) != 1 for r in results): wrong.append(f"not one race ended on every copy: {[len(r) for r in results]}")
    else:
        winners = {re.search(r"winner (\d+)", r[0])[1] for r in results}
        times = [[float(t) for t in re.search(r"times ([\d. ]+),", r[0])[1].split()] for r in results]
        if len(winners) != 1: wrong.append(f"the copies saw other winners: {winners}")
        if any(abs(a - b) > .15 for t in times for a, b in zip(t, times[0])): wrong.append(f"the copies saw other times: {times}")
        if sum(t > 0 for t in times[0]) < n: wrong.append(f"not everybody arrived: {times[0]}")
        elif "winner 0" not in results[0][0]: wrong.append("the host is the fastest and didn't win")
    for path in recordings:
        if os.path.getmtime(path) < began: continue
        lines = [l.strip() for l in open(path, errors="replace") if "event finish" in l or "online: event go" in l or "event quiet" in l or "race " in l]
        if lines: print(os.path.basename(path), *lines, sep="\n  ")
    print("OK" if not wrong else "NOT OK: " + "; ".join(wrong))
    sys.exit(0 if not wrong else 1)

if race: judge_race()
host, did = seen[0][0], seen[0][1] + seen[1][1]
print(*did, sep="\n")
short = lambda e: re.sub(r" holds.*", "", e)
number = lambda e, what: (m := re.search(what + r" (\S+)", e)) and m[1]
health = lambda e: (m := re.search(r"health (\S+) (\S+) (\S+)", e)) and [float(m[k]) for k in (1, 2, 3)]
stages, wrong, east, on, differed = [], [*unsaid], 0, {}, set()                                     # on: of each round, the second at which it began to run
for at in sorted(set.intersection(*(set(s[0]) for s in seen))):
    events = [s[0][at]["event"] for s in seen]
    h = host[at]
    where = "  ".join(f"p{p} {v[0]:.0f},{v[1]:.0f} {v[2]:.0f} m/s" for p, v in sorted(h["players"].items()))
    print(f"{at:3} s " + "\n      ".join(f"{'host: ' if i == 0 else f'copy {i}:'} {e}" for i, e in enumerate(events)) + f"\n      {where}")
    if (m := re.search(r"round (\d+) (\w+)", events[0])):
        if not stages or stages[-1] != (m[1], m[2]): stages.append((m[1], m[2]))
        if m[2] == "On" and m[1] not in on:
            on[m[1]] = at
            for i, e in enumerate(events):
                if "On" not in e: continue                                  # it hears of it a moment later
                if health(e)[:n] != [1] * n or number(e, "out") != "000": wrong.append(f"round {m[1]}: copy {i} doesn't see all whole at the start: {short(e)}")
                if float(number(e, "far")) >= 1: wrong.append(f"round {m[1]}: copy {i} begins outside the bowl, far {number(e, 'far')}")
        if three and not straight and m[2] == "On" and at - on[m[1]] <= 8 and number(events[0], "out") != "000": wrong.append(f"round {m[1]}: out {number(events[0], 'out')} only {at - on[m[1]]} s after the start")
    if "round" in events[0] and 1 in h["players"] and abs(h["players"][1][1] + 1910) < 6: east = max(east, h["players"][1][0])     # in the gap of the bank
    for i, e in enumerate(events[1:], 1):
        hh, gh = health(events[0]), health(e)
        # a hit may lie between the moments at which two copies write: only what stays different counts
        differs = bool(hh and gh and number(events[0], "round") == number(e, "round") and any(abs(a - b) > .02 for a, b in zip(hh, gh)))
        if differs and i in differed: wrong.append(f"{at} s: copy {i} sees another health than the host for 2 s")
        differed = differed | {i} if differs else differed - {i}
results = [s[2] for s in seen]
for i, r in enumerate(results): print(f"results at {'the host' if i == 0 else f'copy {i}'}:", *r, sep="\n  ")
if any(r != results[0] for r in results): wrong.append("the copies don't agree on the results")
rounds = 2 if three and not straight else 1
if len(results[0]) != rounds and not straight: wrong.append(f"{len(results[0])} of {rounds} rounds ended")
if not straight and not ram and any("winner 0" not in r for r in results[0]): wrong.append("the host didn't win a round in which only it stayed")
print("stages seen:", " ".join(f"{r}:{s}" for r, s in stages))
if [s for _, s in stages] != ["Ready", "On", "Over"] * rounds and not straight: wrong.append("stages")
wall = 2310 + 54.9
print(f"in the way out copy 1 came as far east as {east:.1f}; the wall is at {wall:.1f}")
if east > wall: wrong.append("copy 1 got through the wall")
if east < wall - 6 and not straight and not ram: wrong.append("copy 1 never came to the wall")
# what the recordings of these copies say about everybody who was out
for path in recordings:
    if os.path.getmtime(path) < began: continue
    lines = [l.strip() for l in open(path, errors="replace") if "event drop" in l or "online: event go" in l]
    if lines: print(os.path.basename(path), *lines, sep="\n  ")
if ram:
    # every step down of the host's health, as the host saw it and as the guest saw it
    steps = []
    for s in seen:
        values = [health(s[0][t]["event"]) for t in sorted(s[0]) if "round" in s[0][t]["event"] and " On " in s[0][t]["event"]]
        down = lambda n: [round(a[n] - b[n], 3) for a, b in zip(values, values[1:]) if a[n] - b[n] > .001]
        steps.append((down(0), down(1)))
    once = (15 - 2) * .018
    for i, (lost, guest) in enumerate(steps): print(f"{'host' if i == 0 else 'guest'} saw the host lose {lost}; by the rules {once:.3f} each; the guest lost {guest}")
    # the health comes rounded over the network
    if len(steps[0][0]) != len(steps[1][0]) or any(abs(a - b) > .002 for a, b in zip(steps[0][0], steps[1][0])): wrong.append("the two saw other steps of the host's health")
    # a crash never costs more than its speed says. It may cost less: the host takes the middle of what both told, the one that rams tells a little less than 15 m/s, and not every hit is square.
    # Small steps are the two touching again while the guest still pushes
    if any(l > once * 1.05 for l in steps[0][0][:-1]) or len([l for l in steps[0][0] if l > .1]) < 3: wrong.append(f"a crash cost more than its speed says, or there were fewer than 3: {steps[0][0]}")
    # a scrape right after the crash can push the nose more sideways than back, and then costs up to about .035. Front against front at 15 m/s would be a quarter of a crash
    if any(l > once / 4 * .8 for _, guest in steps for l in guest): wrong.append("the nose that rams lost health by a crash")
    if any("winner 1" not in r for r in results[0]): wrong.append("the guest didn't win")
print("OK" if not wrong else "NOT OK: " + "; ".join(wrong))
sys.exit(0 if not wrong else 1)
