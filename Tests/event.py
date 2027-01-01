"""Real copies of the game, hidden, on this computer only, play the demolition derby: python3 Tests/event.py FOLDER [list] [three] [straight] [ram]
Build before: dotnet build -c Release. The host waits in the circle of the bowl, the others join, the host presses Enter and Enter again, all are placed and drive into each other, and
after a while each guest drives at the way out, where the wall stops it. It wins no more: it is a wreck by the wall, or out over the bank beside it. Says what each copy saw of the round, second by second, and whether they saw the same.
Two copies play one round, about two minutes. three: three copies play two rounds in a row, about four minutes. In each round all must begin whole and inside, nobody may be out in the first
8 s, and all three must agree on health, on who is out and why, and on the winner. straight, with three: one round in which the last copy only holds the gas from its place, as somebody
who doesn't steer; it says when and why that one is out, and checks nothing about it. ram, with two: the host stands and the guest drives into its side at 15 m/s again and again;
the host must lose no more than (15 - 2) * 0.018 for a crash, the guest no more than scrapes, both must see the same steps of the health, and the guest wins."""
import glob, os, random, re, subprocess, sys, time

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
folder = os.path.abspath(sys.argv[1])
three = "three" in sys.argv[2:]
straight = "straight" in sys.argv[2:]
ram = "ram" in sys.argv[2:]
address = "list" if "list" in sys.argv[2:] else "127.0.0.1"
n = 3 if three else 2
os.makedirs(folder, exist_ok=True)
for f in os.listdir(folder):
    if f.startswith(("copy", "out")): os.remove(os.path.join(folder, f))
code = "".join(random.choices("ACDEFGHJKLMNPQRTUVWXY34679", k=8))
dll = os.path.join(root, "bin", "Release", "net10.0", "CityCelTest.dll")
began = time.time()
copies = [subprocess.Popen(["dotnet", dll, "--size", "640x400", "--together", folder, str(i), "1.2" if straight else "4.2" if three else "1.8", code, address, *([] if three else ["--two"]), *(["--straight"] if straight else []), *(["--ram"] if ram else []), "--event", "--local", "--hidden"], cwd=root,
                           stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT) for i in range(n)]
print("started", [c.pid for c in copies], flush=True)
try:
    end = time.time() + (480 if three else 240)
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
host, did = seen[0][0], seen[0][1] + seen[1][1]
print(*did, sep="\n")
short = lambda e: re.sub(r" holds.*", "", e)
number = lambda e, what: (m := re.search(what + r" (\S+)", e)) and m[1]
health = lambda e: (m := re.search(r"health (\S+) (\S+) (\S+)", e)) and [float(m[k]) for k in (1, 2, 3)]
stages, wrong, east, on, differed = [], [], 0, {}, set()                                     # on: of each round, the second at which it began to run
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
for path in sorted(glob.glob(os.path.join(root, "out", "sessions", "*.txt"))):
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
