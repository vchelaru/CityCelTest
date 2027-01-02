"""Two real copies of the game, hidden, on this computer only over 127.0.0.1, whose line and whose computer fail: python3 Tests/dropout.py FOLDER [--rtc]
--rtc: the guest plays through a WebRTC channel (Rtc/RtcWire.cs) instead of UDP. This script carries the offer and the answer between the two and names its relay in them as the only way to the other.
Windows only. Build before: dotnet build -c Release -p:DX=false (the OpenGL game, also on Windows). The guest plays through a relay in this script. One copy is stopped as a whole for 1 or 3 s, or the line is dead for 2 or 12 s: after 8 the guest is gone,
and has to come back. Every second both write what they see, see CityTogether.cs. Before and 5 s after each failure they have to see the same. It takes about 2 minutes."""
import ctypes, datetime, os, random, select, socket, string, subprocess, sys, threading, time
sys.dont_write_bytecode = True

Lag = .03                                                       # s one way
Fails = [("the guest stands", 1, 1), ("the guest stands", 1, 3), ("the host stands", 0, 1), ("the host stands", 0, 3), ("no line", None, 2), ("no line", None, 12)]
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
folder = os.path.abspath(sys.argv[1])
rtc = "--rtc" in sys.argv[2:]
dead = over = False

def relay(near, far, host):
    """host: None when it is whoever sends to far, as the guest is whoever sends to near"""
    guest, waiting, known = None, [], host is not None
    while not over:
        for s in select.select([near, far], [], [], .002)[0]:
            try: data, at = s.recvfrom(4096)
            except ConnectionResetError: continue               # nobody listens there
            if s is near: guest = at
            elif not known: host = at
            if not dead: waiting.append((time.perf_counter() + Lag, s is near, data))
        while waiting and waiting[0][0] <= time.perf_counter():
            _, up, data = waiting.pop(0)
            if up and host: far.sendto(data, host)
            elif guest: near.sendto(data, guest)

def pair():
    both = socket.socket(socket.AF_INET, socket.SOCK_DGRAM), socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    for s in both: s.bind(("127.0.0.1", 0))
    return both

def through(text, way):
    """The offer or answer with that socket as the only address of whoever wrote it"""
    lines = [l for l in text.splitlines() if not l.startswith("a=candidate")]
    lines.insert(lines.index("a=end-of-candidates") if "a=end-of-candidates" in lines else len(lines), f"a=candidate:1 1 UDP 2114977791 127.0.0.1 {way.getsockname()[1]} typ host")
    return "\r\n".join(lines) + "\r\n"

def carry(guests, hosts):
    """Each offer of the guest goes to the host and the answer back, with a relay of its own between the two"""
    ways = {}
    def hand(name, to, way):
        with open(name, newline="") as f: text = through(f.read(), way)
        with open(to + ".tmp", "w", newline="") as f: f.write(text)
        os.replace(to + ".tmp", to)
    while not over:
        time.sleep(.05)
        for f in os.listdir(guests):
            if not f.startswith("offer-") or not f.endswith(".txt") or f[6:] in ways: continue
            near, far = pair()
            ways[f[6:]] = near
            threading.Thread(target=relay, args=(near, far, None), daemon=True).start()
            hand(os.path.join(guests, f), os.path.join(hosts, f), far)
        for f in os.listdir(hosts):
            if f.startswith("answer-") and f.endswith(".txt") and not os.path.exists(os.path.join(guests, f)): hand(os.path.join(hosts, f), os.path.join(guests, f), ways[f[7:]])

def stand(process, seconds):
    ctypes.windll.ntdll.NtSuspendProcess(int(process._handle))
    try: time.sleep(seconds)
    finally: ctypes.windll.ntdll.NtResumeProcess(int(process._handle))

def read(i):
    """second -> what copy i saw then"""
    all, now = {}, {}
    for line in open(os.path.join(folder, f"copy{i}.txt")):
        w = line.split(" hit ")[0].split()                       # how long ago the own car was hit is for together.py
        if w[0] == "at": now = all[int(w[1])] = dict(here=float(w[3]), players={}, cars={})
        elif w[0] == "player": now["players"][int(w[1])] = (float(w[-5]), float(w[-4]), float(w[-2]), int(w[-7]), w[-9])
        elif w[0] == "car": now["cars"][int(w[1])] = dict(came=w[4], doing=w[2], x=float(w[8]), y=float(w[9]), speed=float(w[12]), dents=int(w[14]))
    return all

def compare(t):
    """What isn't the same at that second, and in a few words what is. A car that has just come or gone may be there for only one of them."""
    if t not in hosts or t not in guests: return [f"nothing was written at {t} s"], ""
    host, guest, before = hosts[t], guests[t], hosts.get(t - 1, hosts[t])["cars"]
    wrong, apart = [], abs(host["here"] - guest["here"])
    far = lambda a, b: ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** .5
    if len(host["players"]) != 2 or len(guest["players"]) != 2: return [f"{len(host['players'])} players at the host, {len(guest['players'])} at the guest"], ""
    offs, between = [], far(*host["players"].values())           # those farther away are shown .1 s late, see Smooth.Lead
    for n, h in host["players"].items():
        g = guest["players"][n]
        offs.append(far(h, g))
        if offs[-1] > 1 + (apart + (.05 if between < 40 else .25)) * max(abs(h[2]), abs(g[2])): wrong.append(f"player {n} is {offs[-1]:.1f} m off")
        if h[4] != g[4]: wrong.append(f"player {n} is painted {h[4]} at the host, {g[4]} at the guest")
        if h[3] != g[3]: wrong.append(f"player {n} has {h[3]} hits at the host, {g[3]} at the guest")
    same = dents = 0
    for n, h in host["cars"].items():
        me = far(guest["players"][1], (h["x"], h["y"]))
        if me > 900: continue
        g = guest["cars"].get(n)
        off = far((h["x"], h["y"]), (g["x"], g["y"])) if g else 0
        if not g:
            if n in before and before[n]["came"] == h["came"]: wrong.append(f"car {n} is missing, {me:.0f} m away")
        elif g["came"] != h["came"]: wrong.append(f"car {n} is another one")
        elif off > 2.5 + .4 * abs(h["speed"]): wrong.append(f"car {n} is {off:.1f} m off, {h['doing']}, {me:.0f} m away")
        elif g["dents"] != h["dents"]: wrong.append(f"car {n} has {h['dents']} dents at the host, {g['dents']} at the guest")
        else: same += 1; dents += h["dents"]
    wrong += [f"car {n} isn't there at the host" for n in guest["cars"] if n not in host["cars"] and n not in before]
    return wrong, f"players {', '.join(f'{o:.2f}' for o in offs)} m off, painted {' and '.join(p[4] for p in host['players'].values())}, their hits {[p[3] for p in host['players'].values()]}, {same} cars the same with {dents} dents, {apart * 1000:.0f} ms between"

os.makedirs(folder, exist_ok=True)
for f in os.listdir(folder):
    if f.startswith(("copy", "out")): os.remove(os.path.join(folder, f))
near, far = pair()
sides = [os.path.join(folder, "host"), os.path.join(folder, "guest")]
if rtc:
    for side in sides:
        os.makedirs(side, exist_ok=True)
        for f in os.listdir(side): os.remove(os.path.join(side, f))
    threading.Thread(target=carry, args=(sides[1], sides[0]), daemon=True).start()
else: threading.Thread(target=relay, args=(near, far, ("127.0.0.1", 47801)), daemon=True).start()
code = "".join(random.choices("ACDEFGHJKLMNPQRTUVWXY34679", k=8))
minutes = (sum(f[2] + 12 for f in Fails) + 8) / 60
dll = os.path.join(root, "bin", "Release", "net10.0", "CityCelTest.dll")
copies = [subprocess.Popen(["dotnet", dll, "--size", "640x400", "--together", folder, str(i), f"{minutes:.3f}", code, f"127.0.0.1:{near.getsockname()[1]}", "--two", "--local", "--hidden"] + ["--rtc", sides[i]] * rtc, cwd=root,
                           stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT) for i in (0, 1)]
print("started", [c.pid for c in copies], flush=True)
did, wrong = [], 0
try:
    began, end = None, time.time() + 180
    while began is None:
        time.sleep(.2)
        if time.time() > end or any(c.poll() is not None for c in copies): sys.exit("they didn't begin")
        for line in open(os.path.join(folder, "copy0.txt")) if os.path.exists(os.path.join(folder, "copy0.txt")) else []:
            if line.startswith("start "): began = datetime.datetime.strptime(line.split()[1][:26], "%Y-%m-%dT%H:%M:%S.%f").replace(tzinfo=datetime.timezone.utc).timestamp()
    at = 10
    for what, who, seconds in Fails:
        time.sleep(max(0, began + at + .3 - time.time()))
        if who is None: dead = True; time.sleep(seconds); dead = False
        else: stand(copies[who], seconds)
        did.append((what, seconds, at, at + .3 + seconds))
        at += seconds + 12
    while any(c.poll() is None for c in copies) and time.time() < began + minutes * 60 + 20: time.sleep(.2)
finally:
    over = True
    for c in copies:
        if c.poll() is None: c.kill()
print("ended with", [c.wait() for c in copies])
hosts, guests = read(0), read(1)
for what, seconds, before, after in did:
    print(f"\n{what} for {seconds} s, from {before + .3:.1f} s on")
    for name, t in (("before", before), ("5 s after", int(after + 5) + 1)):
        says, same = compare(t)
        wrong += len(says)
        print(f"  {name}: {same}" + "".join(f"\n    WRONG {s}" for s in says))
    good = next((t for t in range(int(after) + 1, int(after) + 12) if not compare(t)[0]), None)
    print(f"  the same again {good - after:.1f} s after at the latest" if good else "  never the same again")
for name, n, saw in (("host", 1, hosts), ("guest", 0, guests)):         # a look that came while a dent was worked out, see CityTogether.Paints. One second may be the moment of the work itself
    late = [t for t in saw if t + 1 in saw and all(n in saw[s]["players"] and saw[s]["players"][n][4].endswith("/old") for s in (t, t + 1))]
    if late: wrong += 1; print(f"\n  WRONG at the {name} a bent car kept its old paint at {late} s")
print("\nwrong:", wrong)
sys.exit(wrong > 0)
