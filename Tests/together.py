"""Three real copies of the game play together by themselves, on this computer only over 127.0.0.1: python3 Tests/together.py FOLDER MINUTES [--storm]
--players N: so many copies, up to 6. --port P: the UDP port that they play at, 47801 without it: give each run that may go beside another one on this computer its own.
No windows open on a Mac or on Windows. Build before: dotnet build -c Release -p:DX=false (the OpenGL game, also on Windows). Every 30 s each copy writes what it needs and sees, see CityTogether.cs. Afterwards the three are compared; "--compare" does only that.
--plane: the second one flies a plane for a minute, see Planes in CityTogether.cs, and FOLDER gets pictures of how the others see it. MINUTES: 1.
--rails: in the rail world of the tests they stand beside a railway over the land, one leaves and joins again, and one goes far away. Each second all trains are compared, and FOLDER gets pictures. MINUTES: 1.
--storm: they stand beside each other in storms, and FOLDER gets a picture of each copy at the same moments.
On several computers, all with the same commit: --copies 0 --host ADDRESS on the host, whose address in the network that is, and --copies 1,2 --host ADDRESS on another one, in any order.
They play at UDP port 47801, so that 47800 stays free for whoever plays; ADDRESS needs no port.
--other DIR: the second copy is the build in that checkout, such as one of another network version. Both need the same world.
--rtc: the guests play through WebRTC channels (Rtc/RtcWire.cs) instead of UDP, with the offers and answers as files in FOLDER. On Windows or a Mac with Apple's chip, and on one computer.
--lan 1,3: with --signal, these guests join over UDP as at home, and the others through the signaling: a game of both kinds.
--signal: the guests find the host by its code through Tests/signaling.py, which this starts on 127.0.0.1, and play through WebRTC channels, as over the internet. On Windows or a Mac with Apple's chip, and on one computer.
Each writes into its own FOLDER. Afterwards, with both on one computer: FOLDER --compare --with OTHERFOLDER"""
import argparse, hashlib, math, os, re, subprocess, sys, time

args = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
args.add_argument("folder", type=os.path.abspath)
args.add_argument("minutes", nargs="?")
args.add_argument("--storm", action="store_true")
args.add_argument("--plane", action="store_true")
args.add_argument("--rails", action="store_true")
args.add_argument("--players", type=int, default=3)
args.add_argument("--port", type=int)
args.add_argument("--lan", type=lambda s: [int(c) for c in s.split(",")], default=[])
args.add_argument("--copies", type=lambda s: [int(c) for c in s.split(",")])
args.add_argument("--host", default="127.0.0.1")
args.add_argument("--rtc", action="store_true")
args.add_argument("--other", type=os.path.abspath)
args.add_argument("--signal", action="store_true")
args.add_argument("--compare", action="store_true")
args.add_argument("--with", dest="other", type=os.path.abspath)
args = args.parse_args()
N = args.players
if args.copies is None: args.copies = list(range(N))
folder, minutes = args.folder, args.minutes
if not args.compare and not minutes: sys.exit("how many minutes?")
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def code():
    """Both computers work it out from the commit, so that nobody has to pass it on. It can be guessed: the host hears only computers in the same house then"""
    sha = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root)
    return "".join("ACDEFGHJKLMNPQRTUVWXY34679"[b % 26] for b in hashlib.sha256(sha.strip()).digest()[:8])

def play():
    os.makedirs(folder, exist_ok=True)
    for f in os.listdir(folder): os.remove(os.path.join(folder, f))
    at = lambda i: args.other if args.other and i == 1 else root
    dll = lambda i: os.path.join(at(i), "bin", "Release", "net10.0", "CityCelTest.dll")
    standin = subprocess.Popen([sys.executable, os.path.join(root, "Tests", "signaling.py")], stdout=subprocess.PIPE, text=True) if args.signal else None
    signal = ["--signal", f"http://127.0.0.1:{int(standin.stdout.readline())}/citycel.php"] if standin else []
    more = ["--players", str(N)] + (["--port", str(args.port)] if args.port else [])
    more += ["--storm"] * args.storm + ["--plane"] * args.plane + ["--rails"] * args.rails + ["--local"] * (args.host == "127.0.0.1") + ["--hidden"] * (sys.platform in ("darwin", "win32")) + ["--rtc", folder] * args.rtc
    copies = [subprocess.Popen(["dotnet", dll(i), "--size", "900x560", "--together", folder, str(i), minutes, code(), args.host] + more + (signal if i not in args.lan else []), cwd=at(i),
                               stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT) for i in args.copies]
    print("started", [c.pid for c in copies], flush=True)
    try:
        end = time.time() + float(minutes) * 60 + (180 + 40 * (N - 3) if len(args.copies) == N else 900)            # until the other computer is there
        while None in (now := [c.poll() for c in copies]) and not any(now) and time.time() < end: time.sleep(.5)
    finally:
        for c in copies:
            if c.poll() is None: c.kill()
        if standin: standin.kill()
    print("ended with", [c.wait() for c in copies])

def read(i):
    """at -> what copy i had then"""
    all, now = {}, None
    name = os.path.join(folder, f"copy{i}.txt")
    for line in open(name if os.path.exists(name) or not args.other else os.path.join(args.other, f"copy{i}.txt")):
        w = line.split()
        if w[0] == "at": now = all[int(w[1])] = dict(players={}, cars={}, went={}, about=dict(zip(w[2::2], w[3::2])), working=int(w[5]))
        elif w[0] == "player":
            m = re.match(r"player (\d) (.*) (\S+ \S+) hits (\d+) at (\S+) (\S+) speed (\S+) (\w+)(?: hit (\S+))?", line)
            now["players"][int(m[1])] = (m[2], m[3], int(m[4]), float(m[5]), float(m[6]), float(m[7]), m[8], float(m[9] or 99))
        elif w[0] == "weather": now["weather"] = line.split()
        elif w[0] == "car": now["cars"][int(w[1])] = dict(doing=w[2], came=w[4], by=w[6], x=float(w[8]), y=float(w[9]), speed=float(w[12]), dents=int(w[14]), since=float(w[16]) if len(w) > 16 else 99)
        elif w[0] == "went": now["went"][int(w[1])] = (float(w[2]), w[3])
        elif w[0] == "traffic": now["clock"] = float(w[3])
    return all

# s in which news of the traffic are still on their way, so that a car which has just come or gone at the host may rightly be missing or left over at a guest: up to Party.Every (0.033)
# until the next packet, the delay (0.01 to 0.04 here), a frame at each end (0.017, on a busy computer 0.08), and the copies don't write at the same moment (their clocks differ by up
# to 0.06). Together under 0.3, and 0.5 leaves room for one slow frame. A car that a guest lacks for longer, or keeps for longer, still counts.
ON_ITS_WAY = .5

def dents():
    """Each car hit the end of a wall that covers only one side of its front, 1 for left. The place has to be on that side, and the same for all.
    A copy that found no such wall drove into none: that is the test's, and is counted apart."""
    all, none, wrong, untested = {}, set(), 0, 0
    for i in range(N):
        name = os.path.join(folder, f"copy{i}.txt")
        for line in open(name if os.path.exists(name) or not args.other else os.path.join(args.other, f"copy{i}.txt")):
            m = re.match(r"dents (\S+) player (\d) (own|seen) left (\S+) right (\S+) hits (.*)", line)
            if m: all.setdefault((int(m[1]), int(m[2])), []).append((i, m[3], float(m[4]), float(m[5]), m[6]))
            m = re.match(r"wall (\S+): none", line)
            if m: none.add((int(m[1]), i))
    for (side, player), seen in sorted(all.items(), reverse=True):
        if any(how == "own" and (side, i) in none for i, how, *_ in seen) and not any(s[4].strip() for s in seen):
            untested += 1
            print(f"wall on the {'left' if side > 0 else 'right'}, player {player}: NOT TESTED, its copy found no wall to drive into")
            continue
        same = len(seen) == N and len({s[4] for s in seen}) == 1 and max(s[2] for s in seen) - min(s[2] for s in seen) < .1 and max(s[3] for s in seen) - min(s[3] for s in seen) < .1
        places = [re.match(r"at \S+ (\S+)", s[4]) for s in seen]
        right = not any(m is None or float(m[1]) * side <= 0 for m in places)
        wrong += not (same and right)
        print(f"wall on the {'left' if side > 0 else 'right'}, player {player}: {'the same for all' if same else 'NOT the same'}, {'on that side' if right else 'NOT on that side'}" + "".join(f"\n            copy {i} {how}: bent left {l} right {r}, {hits}" for i, how, l, r, hits in seen))
    return wrong, untested

def rails():
    """Where each has the trains at the same moment of the shared clock. They write at slightly different moments, which the speed makes up for. How far the clocks are apart is told by
    the time of the computer, and so only when all ran on one.
    Whoever has just joined has its own clock until the first word from the host, and when the host begins anew the others hear of it a moment later: a second for both."""
    def read(i):
        all, now = {}, None
        for line in open(os.path.join(folder, f"copy{i}.txt")):
            w = line.split()
            if w[0] == "at": now = all[int(w[1])] = dict(train={}, crossing={}, solid=[])
            elif w[0] == "trains": now.update(drawn=float(w[2]), clock=float(w[4]), utc=float(w[6]), together=float(w[8]))
            elif w[0] == "train": now["train"][int(w[1]), int(w[2])] = [float(v) for v in w[3:]]
            elif w[0] == "crossing": now["crossing"][int(w[1])] = float(w[2])
            elif w[0] == "solid": now["solid"].append([float(v) for v in w[1:]])
        return all
    copies, wrong, apart, clocks, moments, solid, parts = [read(i) for i in range(N)], 0, [], [], 0, [0] * N, [0] * N
    def later(car, s): return (car[0] + car[3] * s, car[1] + car[4] * s, car[2])
    for at in sorted(copies[0]):
        host = copies[0][at]
        for i, copy in enumerate(copies):
            me, says = copy.get(at), []
            if not me: continue
            if not me["train"]: says.append("no trains")
            # its bodies are where it draws the cars
            for b in me["solid"]:
                solid[i] += 1
                off = min((math.dist(later(c, me["clock"] - me["drawn"]), b) for c in me["train"].values()), default=99)
                if off > .2: says.append(f"a solid car {off:.2f} m from the closest one that is drawn")
            anew = at - 1 in copies[0] and host["clock"] < copies[0][at - 1]["clock"]
            if i and me["together"] > 1 and not anew:
                moments += 1
                parts[i] += 1
                if me["train"].keys() != host["train"].keys(): says.append(f"{len(me['train'])} cars, at the host {len(host['train'])}")
                since = me["drawn"] - host["drawn"]
                for c in me["train"].keys() & host["train"].keys():
                    off = math.dist(later(host["train"][c], since), me["train"][c][:3])
                    apart.append(off)
                    if off > .2 + .5 * since * since: says.append(f"train {c[0]} car {c[1]} is {off:.2f} m from where the host has it")
                if abs(since) < .5:
                    for c, down in me["crossing"].items():
                        if abs(down - host["crossing"].get(c, 9)) > .05 + abs(since): says.append(f"crossing {c} is {down:.2f} down, at the host {host['crossing'].get(c)}")
                if args.host == "127.0.0.1":
                    clocks.append((me["clock"] - me["utc"]) - (host["clock"] - host["utc"]))
                    if abs(clocks[-1]) > .15: says.append(f"its clock is {clocks[-1]:+.2f} s from the host's")
            if says: print(f"{at:5} s copy {i}: " + "; ".join(says[:4]) + (f"; and {len(says) - 4} more" if len(says) > 4 else ""))
            wrong += len(says)
    print(f"trains: {moments} moments and {len(apart)} cars compared, at most {max(apart, default=0):.3f} m apart at the same time; clocks at most {max(map(abs, clocks), default=0):.3f} s apart; solid cars seen by each: {solid}")
    untested = (min(parts[1:]) < 20) + solid.count(0)
    if untested: print("not tested:", untested)
    print("differences:", wrong)

def compare():
    copies = [read(i) for i in range(N)]
    wrong, untested = dents()
    for at in sorted(copies[0]):
        host = copies[0][at]
        for i, copy in enumerate(copies):
            if at not in copy: print(f"{at:5} s copy {i}: nothing"); continue
            a = copy[at]["about"]
            print(f"{at:5} s copy {i}: working {a['working']} MB, managed {a['managed']} MB, frame {a['median']} / p99 {a['p99']} / worst {a['worst']} ms, sent {int(a['sent']) / 30:.0f} bytes/s, delay {a['delay']} ms, {len(copy[at]['cars'])} cars")
        for i in range(1, N):
            guest = copies[i].get(at)
            if not guest: continue
            says = []
            if len(guest["players"]) != len(host["players"]): says.append(f"{len(guest['players'])} players and at the host {len(host['players'])}")
            way = []
            for n, p in guest["players"].items():
                h = host["players"].get(n)
                if not h: continue
                own = next((c[at]["players"][n] for c in copies if at in c and c[at]["players"].get(n, h)[6] == "own"), h)
                if p[:2] == h[:2] and p[2] != h[2] and own[7] < ON_ITS_WAY: way.append(f"player {n} was hit {own[7]:.2f} s ago: {p[2]} hits, at the host {h[2]}")          # a hit shows when the car is seen to do it, Smooth.Late after its news
                elif p[:3] != h[:3]: says.append(f"player {n}: {p[:3]}, at the host {h[:3]}")
                off = math.dist(p[3:5], h[3:5])
                if off > 2.5 + .4 * max(abs(p[5]), abs(h[5])): says.append(f"player {n} is {off:.1f} m from where the host has it")
            for name, a, b in zip(guest["weather"], guest["weather"][1:], host["weather"][1:]):
                if a == b or not re.match(r"^-?[\d.]+$", a): 
                    if a in ("True", "False") and a != b: says.append(f"hail {a}, at the host {b}")
                    continue
                if abs(float(a) - float(b)) > max(.03, abs(float(b)) * .02): says.append(f"weather {name} {a}, at the host {b}")
            me = next((p for p in guest["players"].values() if p[6] == "own"), None)           # not number i: whoever joins first is 1
            same = far = 0
            if me:
                for n, h in host["cars"].items():
                    if math.dist(me[3:5], (h["x"], h["y"])) > 900: continue
                    g = guest["cars"].get(n)
                    if h["since"] < ON_ITS_WAY and (not g or g["came"] != h["came"]): way.append(f"car {n} came at the host {h['since']:.2f} s ago"); continue
                    if not g:
                        gone = guest["went"].get(n)
                        says.append(f"car {n} is missing, {math.dist(me[3:5], (h['x'], h['y'])):.0f} m away, at the host for {h['since']:.1f} s" + (f", went here {gone[0]:.2f} s ago: {gone[1]}" if gone else ""))
                        continue
                    off = math.dist((g["x"], g["y"]), (h["x"], h["y"]))
                    if g["came"] != h["came"]: says.append(f"car {n} came {g['came']}, at the host {h['came']}")
                    elif off > 2.5 + .4 * abs(h["speed"]) and g["doing"] != "Hit": says.append(f"car {n} is {off:.1f} m from where the host has it, {h['doing']} {h['speed']:.0f} m/s, {math.dist(me[3:5], (h['x'], h['y'])):.0f} m away")
                    elif g["dents"] != h["dents"]: says.append(f"car {n} has {g['dents']} dents, at the host {h['dents']}")
                    else: same += 1
                for n, g in guest["cars"].items():
                    if n in host["cars"]: continue
                    gone = host["went"].get(n)
                    if gone and gone[0] < ON_ITS_WAY: way.append(f"car {n} went at the host {gone[0]:.2f} s ago")
                    else: says.append(f"car {n} isn't there at the host" + (f", where it went {gone[0]:.2f} s ago" if gone else "") + f", here for {g['since']:.1f} s")
            print(f"        guest {i}: {same} cars the same, clock {guest['clock'] - host['clock']:+.2f} s" + "".join(f"\n            {s}" for s in says) + "".join(f"\n            on its way: {s}" for s in way))
            wrong += len(says)
    if untested: print("not tested:", untested)
    print("differences:", wrong)

if not args.compare: play()
if args.compare or len(args.copies) == N: rails() if args.rails else compare()
