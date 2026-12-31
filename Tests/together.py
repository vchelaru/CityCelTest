"""Three real copies of the game on this computer play together by themselves, only over 127.0.0.1: python3 Tests/together.py FOLDER MINUTES [--storm]
Windows open. Build before: dotnet build -c Release. Every 30 s each copy writes what it needs and sees, see CityTogether.cs. Afterwards the three are compared; "--compare" does only that.
--storm: they stand beside each other in storms, and FOLDER gets a picture of each copy at the same moments."""
import math, os, re, subprocess, sys, time

folder, minutes = os.path.abspath(sys.argv[1]), sys.argv[2]
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def play():
    os.makedirs(folder, exist_ok=True)
    for f in os.listdir(folder): os.remove(os.path.join(folder, f))
    dll = os.path.join(root, "bin", "Release", "net10.0", "CityCelTest.dll")
    copies = []
    for i in range(3):
        copies.append(subprocess.Popen(["dotnet", dll, "--local", "--size", "900x560", "--together", folder, str(i), minutes] + sys.argv[3:], cwd=root,
                               stdout=open(os.path.join(folder, f"out{i}.txt"), "w"), stderr=subprocess.STDOUT))
        time.sleep(.5)                                                   # two that start in the same millisecond want the same session file
    print("started", [c.pid for c in copies], flush=True)
    try:
        for c in copies: c.wait(float(minutes) * 60 + 180)
    finally:
        for c in copies:
            if c.poll() is None: c.kill()
    print("ended with", [c.returncode for c in copies])

def read(i):
    """at -> what copy i had then"""
    all, now = {}, None
    for line in open(os.path.join(folder, f"copy{i}.txt")):
        w = line.split()
        if w[0] == "at": now = all[int(w[1])] = dict(players={}, cars={}, about=dict(zip(w[2::2], w[3::2])), working=int(w[5]))
        elif w[0] == "player":
            m = re.match(r"player (\d) (.*) (\S+) hits (\d+) at (\S+) (\S+) speed (\S+) (\w+)", line)
            now["players"][int(m[1])] = (m[2], m[3], int(m[4]), float(m[5]), float(m[6]), float(m[7]), m[8])
        elif w[0] == "weather": now["weather"] = line.split()
        elif w[0] == "car": now["cars"][int(w[1])] = dict(doing=w[2], came=w[4], by=w[6], x=float(w[8]), y=float(w[9]), speed=float(w[12]), dents=int(w[14]))
        elif w[0] == "traffic": now["clock"] = float(w[3])
    return all

def compare():
    copies = [read(i) for i in range(3)]
    wrong = 0
    for at in sorted(copies[0]):
        host = copies[0][at]
        for i, copy in enumerate(copies):
            if at not in copy: print(f"{at:5} s copy {i}: nothing"); continue
            a = copy[at]["about"]
            print(f"{at:5} s copy {i}: working {a['working']} MB, managed {a['managed']} MB, frame {a['median']} / p99 {a['p99']} / worst {a['worst']} ms, sent {int(a['sent']) / 30:.0f} bytes/s, {len(copy[at]['cars'])} cars")
        for i in (1, 2):
            guest = copies[i].get(at)
            if not guest: continue
            says = []
            if len(guest["players"]) != len(host["players"]): says.append(f"{len(guest['players'])} players and at the host {len(host['players'])}")
            for n, p in guest["players"].items():
                h = host["players"].get(n)
                if not h: continue
                if p[:3] != h[:3]: says.append(f"player {n}: {p[:3]}, at the host {h[:3]}")
                off = math.dist(p[3:5], h[3:5])
                if off > 2.5 + .4 * max(abs(p[5]), abs(h[5])): says.append(f"player {n} is {off:.1f} m from where the host has it")
            for name, a, b in zip(guest["weather"], guest["weather"][1:], host["weather"][1:]):
                if a == b or not re.match(r"^-?[\d.]+$", a): 
                    if a in ("True", "False") and a != b: says.append(f"hail {a}, at the host {b}")
                    continue
                if abs(float(a) - float(b)) > max(.03, abs(float(b)) * .02): says.append(f"weather {name} {a}, at the host {b}")
            me = guest["players"].get(i) or next((p for p in guest["players"].values() if p[6] == "own"), None)
            same = far = 0
            if me:
                for n, h in host["cars"].items():
                    if math.dist(me[3:5], (h["x"], h["y"])) > 900: continue
                    g = guest["cars"].get(n)
                    if not g: says.append(f"car {n} is missing, {math.dist(me[3:5], (h['x'], h['y'])):.0f} m away"); continue
                    off = math.dist((g["x"], g["y"]), (h["x"], h["y"]))
                    if g["came"] != h["came"]: says.append(f"car {n} came {g['came']}, at the host {h['came']}")
                    elif off > 2.5 + .4 * abs(h["speed"]) and g["doing"] != "Hit": says.append(f"car {n} is {off:.1f} m from where the host has it, {h['doing']} {h['speed']:.0f} m/s, {math.dist(me[3:5], (h['x'], h['y'])):.0f} m away")
                    elif g["dents"] != h["dents"]: says.append(f"car {n} has {g['dents']} dents, at the host {h['dents']}")
                    else: same += 1
                for n in guest["cars"]:
                    if n not in host["cars"]: says.append(f"car {n} isn't there at the host")
            print(f"        guest {i}: {same} cars the same, clock {guest['clock'] - host['clock']:+.2f} s" + "".join(f"\n            {s}" for s in says))
            wrong += len(says)
    print("differences:", wrong)

if "--compare" not in sys.argv: play()
compare()
