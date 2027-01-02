"""Two real copies of the game, hidden, on this computer only: python3 Tests/derby.py FOLDER [LABEL] [--rtc | --signal]
--signal: the guest finds the host by its code through Tests/signaling.py, which this starts on 127.0.0.1, and plays through a WebRTC channel. Windows only.
--rtc: the guest plays through a WebRTC channel (Rtc/RtcWire.cs) instead of UDP, with the offer and the answer as files in FOLDER. Windows only.
With a label the guest stands before a pyramid of crates, the host drives through it, and the guest writes watch01_1.png, watch12_1.png and watch18_1.png with the label in them.
Build before: dotnet build -c Release -p:DX=false (the OpenGL game, also on Windows). The host drives through the loose things in the bowl of the derby, then the guest joins, and both drive there for 25 s. Compares the cars and where the things lie. About a minute."""
import math, os, random, re, subprocess, sys, time

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
rtc = "--rtc" in sys.argv
if rtc: sys.argv.remove("--rtc")
signal = "--signal" in sys.argv
if signal: sys.argv.remove("--signal")
standin = subprocess.Popen([sys.executable, os.path.join(root, "Tests", "signaling.py")], stdout=subprocess.PIPE, text=True) if signal else None
at = ["--signal", f"http://127.0.0.1:{int(standin.stdout.readline())}/citycel.php"] if standin else []
folder = os.path.abspath(sys.argv[1])
os.makedirs(folder, exist_ok=True)
for f in os.listdir(folder):
    if f.startswith(("copy", "out", "offer-", "answer-")): os.remove(os.path.join(folder, f))
code = "".join(random.choices("ACDEFGHJKLMNPQRTUVWXY34679", k=8))
dll = os.path.join(root, "bin", "Release", "net10.0", "CityCelTest.dll")
copies = [subprocess.Popen(["dotnet", dll, "--size", "640x400", "--together", folder, str(i), ".5", code, "127.0.0.1", "--two", "--derby", "--local", "--hidden"] + (["--watch", sys.argv[2]] if len(sys.argv) > 2 else []) + ["--rtc", folder] * rtc + at, cwd=root,
                           stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT) for i in (0, 1)]
print("started", [c.pid for c in copies], flush=True)
try:
    end = time.time() + 180
    while None in (now := [c.poll() for c in copies]) and not any(now) and time.time() < end: time.sleep(.2)
finally:
    for c in copies:
        if c.poll() is None: c.kill()
    if standin: standin.kill()
print("ended with", [c.wait() for c in copies])

def read(i):
    all, now = {}, None
    for line in open(os.path.join(folder, f"copy{i}.txt")):
        w = line.split()
        if w[0] == "at": now = all[int(w[1])] = dict(players={}, things={})
        elif w[0] == "player":
            m = re.match(r"player (\d) .* hits (\d+) at (\S+) (\S+) speed (\S+)", line)
            now["players"][int(m[1])] = (float(m[3]), float(m[4]), float(m[5]), int(m[2]))
        elif w[0] == "thing": now["things"][int(w[1])] = (tuple(map(float, w[3:6])), tuple(map(float, w[7:9])))
    return all

host, guest = read(0), read(1)
moved = lambda things: {n for n, (at, began) in things.items() if math.dist(at[:2], began) > .3}
for at in sorted(set(host) & set(guest)):
    h, g = host[at], guest[at]
    cars = ", ".join(f"player {n} {math.dist(p[:2], g['players'][n][:2]):.2f} m off at {p[2]:.0f} m/s, hits {p[3]} and {g['players'][n][3]}" for n, p in h["players"].items() if n in g["players"])
    line = f"{at:3} s: {cars}"
    if h["things"]:
        a, b = moved(h["things"]), moved(g["things"])
        offs = sorted(math.dist(h["things"][n][0], g["things"][n][0]) for n in a | b)
        line += f"\n       {len(h['things'])} things, moved at the host {len(a)}, at the guest {len(b)}, at both {len(a & b)}; more than 1 m apart {sum(o > 1 for o in offs)}, median {offs[len(offs) // 2] if offs else 0:.1f} m, most {offs[-1] if offs else 0:.1f} m"
    print(line)
