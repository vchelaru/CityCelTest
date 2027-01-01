"""Two real copies of the game, hidden, on this computer only, play one demolition derby: python3 Tests/event.py FOLDER [list]
Build before: dotnet build -c Release. The host waits in the circle of the bowl, the guest joins, the host presses Enter and Enter again, both are placed and drive into each other, and
after 45 s the guest drives at the way out, where the wall stops it. It wins no more: it is a wreck by the wall, or out over the bank beside it. Says what each copy saw of the round, second by second, and whether they saw the same. About two minutes."""
import math, os, random, re, subprocess, sys, time

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
folder = os.path.abspath(sys.argv[1])
os.makedirs(folder, exist_ok=True)
for f in os.listdir(folder):
    if f.startswith(("copy", "out")): os.remove(os.path.join(folder, f))
code = "".join(random.choices("ACDEFGHJKLMNPQRTUVWXY34679", k=8))
dll = os.path.join(root, "bin", "Release", "net10.0", "CityCelTest.dll")
copies = [subprocess.Popen(["dotnet", dll, "--size", "640x400", "--together", folder, str(i), "1.8", code, sys.argv[2] if len(sys.argv) > 2 else "127.0.0.1", "--two", "--event", "--local", "--hidden"], cwd=root,
                           stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT) for i in (0, 1)]
print("started", [c.pid for c in copies], flush=True)
try:
    end = time.time() + 240
    while None in (now := [c.poll() for c in copies]) and not any(now) and time.time() < end: time.sleep(.2)
finally:
    for c in copies:
        if c.poll() is None: c.kill()
print("ended with", [c.wait() for c in copies])

def read(i):
    all, now, did = {}, None, []
    for line in open(os.path.join(folder, f"copy{i}.txt")):
        w = line.split()
        if w[0] == "at": now = all[int(w[1])] = dict(players={}, event="none")
        elif w[0] == "does": did.append(line.strip())
        elif now is None: continue
        elif w[0] == "player":
            m = re.match(r"player (\d) .* hits (\d+) at (\S+) (\S+) speed (\S+)", line)
            now["players"][int(m[1])] = (float(m[3]), float(m[4]), float(m[5]), int(m[2]))
        elif w[0] == "event" and not w[1].startswith("result"): now["event"] = line.strip()[6:]
    return all, did

(host, did), (guest, _) = read(0), read(1)
print(*did, sep="\n")
short = lambda e: re.sub(r" holds.*", "", e)
stages, wrong, east = [], [], 0
for at in sorted(set(host) & set(guest)):
    h, g = host[at], guest[at]
    where = "  ".join(f"p{n} {p[0]:.0f},{p[1]:.0f} {p[2]:.0f} m/s" for n, p in sorted(h["players"].items()))
    print(f"{at:3} s host:  {h['event']}\n      guest: {g['event']}\n      {where}")
    if (m := re.search(r"round \d+ (\w+)", h["event"])) and (not stages or stages[-1] != m[1]): stages.append(m[1])
    if "round" in h["event"] and 1 in h["players"] and abs(h["players"][1][1] + 1910) < 6: east = max(east, h["players"][1][0])     # in the gap of the bank
    hh, gh = (re.search(r"health (\S+) (\S+)", e) for e in (h["event"], g["event"]))
    if hh and gh and any(abs(float(hh[k]) - float(gh[k])) > .2 for k in (1, 2)): wrong.append(f"{at} s: health differs")
last = [e for e in (host[t]["event"] for t in sorted(host)) if "Over" in e]
print("stages seen:", " ".join(stages))
print("result at the host:", short(last[-1]) if last else "the round did not end")
wall = 2310 + 40.8
print(f"in the way out the guest came as far east as {east:.1f}; the wall is at {wall:.1f}")
if east > wall: wrong.append("the guest got through the wall")
if east < wall - 6: wrong.append("the guest never came to the wall")
ok = stages[:3] == ["Ready", "On", "Over"] and last and "winner 0" in last[-1] and not wrong
print("OK" if ok else "NOT OK: " + "; ".join(wrong or ["stages or winner"]))
sys.exit(0 if ok else 1)
