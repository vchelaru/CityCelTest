"""Holds the comparison of Tests/together.py to its rules with made-up copies, no game: python3 Tests/together_check.py
News that are still on their way between two computers are no difference, and what stays different is one. A second."""
import os, re, subprocess, sys, tempfile
sys.dont_write_bytecode = True

WEATHER = "weather hour 14.255 much 0.400 foot 680 wind 11.14 4.46 rain 0.000 hail False drifted 556.6 222.6 haze 0 550 0.450 damp 0.000 washed 0.000 falls 0.000 blows 3.60"

def copy(own, hits, cars, more=()):
    """What one copy wrote at 30 s. own: its player. hits: of player 1, then s since its last one where that is its own car. cars: number -> s since it came. more: other lines."""
    lines = ["at 30 here 30.010 working 1 managed 1 gc 0/0/0 frames 1 median 16.00 p99 17.00 worst 18.0 sent 1 late 0 delay 10.0"]
    for n, name in enumerate(("Host", "Ann")):
        lines.append(f"player {n} {name} cars/kei.txt -/-/- hits {hits[0] if n == 1 else 0} at {100 + n}.00 200.00 speed 0.0 " + ("own hit " + (f"{hits[1]:.2f}" if n == 1 else "99.00") if n == own else "seen"))
    lines += [WEATHER, "traffic 70 clock 50.00 away 0"]
    lines += [f"car {n} Driving came 1 by 0 at {150 + n}.00 200.00 7.00 speed 0.0 dents 0 since {since:.2f}" for n, since in cars.items()]
    return "\n".join(lines + list(more) + ["end"]) + "\n"

def differences(host, guest, *more):
    with tempfile.TemporaryDirectory() as folder:
        for i, text in enumerate((host, guest)): open(os.path.join(folder, f"copy{i}.txt"), "w").write(text)
        said = subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "together.py"), folder, "--compare", "--players", "2", *more], capture_output=True, text=True).stdout
    return int(re.search(r"differences: (\d+)", said)[1]), int((re.search(r"not tested: (\d+)", said) or [0, 0])[1]), said

DENTS = ["dents -1 player 0 {} left 0.00 right 0.00 hits ", "dents -1 player 1 {} left 5.00 right 50.00 hits at 1.40 -2.23 way -1.00 0.05 speed 8.2 wide 4.6"]
def dents(own): return [d.format("own" if n == own else "seen") for n, d in enumerate(DENTS)]

wrong = 0
def check(what, host, guest, expected, *more):
    global wrong
    d, untested, said = differences(host, guest, *more)
    ok = (d, untested) == expected
    wrong += not ok
    print(("ok    " if ok else "WRONG ") + what + ("" if ok else f": {d} differences and {untested} not tested, not {expected}\n{said}"))

same = {1: 50, 2: 50}
check("the same at both", copy(0, (0, 99), same), copy(1, (0, 99), same), (0, 0))
check("a car that came at the host 0.1 s ago is on its way", copy(0, (0, 99), same | {5: .1}), copy(1, (0, 99), same), (0, 0))
check("one that the guest lacks after 5 s is missing", copy(0, (0, 99), same | {5: 5}), copy(1, (0, 99), same), (1, 0))
check("a car that went at the host 0.2 s ago is on its way", copy(0, (0, 99), same, ["went 6 0.20 -"]), copy(1, (0, 99), same | {6: 50}), (0, 0))
check("one that the guest keeps after 3 s is left over", copy(0, (0, 99), same, ["went 6 3.00 -"]), copy(1, (0, 99), same | {6: 50}), (1, 0))
check("one that the host never had", copy(0, (0, 99), same), copy(1, (0, 99), same | {6: 50}), (1, 0))
check("a hit 0.1 s ago is on its way to the host", copy(0, (0, 99), same), copy(1, (1, .1), same), (0, 0))
check("a hit that the host lacks after 9 s", copy(0, (0, 99), same), copy(1, (1, 9), same), (1, 0))
check("the host found no wall: not tested, and no difference", copy(0, (0, 99), same, ["wall -1: none in 5 tries"] + dents(0)), copy(1, (0, 99), same, dents(1)), (0, 1))
check("the host found one and has no dent from it", copy(0, (0, 99), same, dents(0)), copy(1, (0, 99), same, dents(1)), (1, 0))

def trains(late=0., off=0., clock=0., together=50., down=0., solid=0., cars=3):
    """30 s of one copy with a train that runs east at 20 m/s. late: s that it writes after the other. off: m that its cars are wrong. clock: s that its clock is wrong, and its trains with it."""
    lines = []
    for at in range(30):
        t = at + late + clock
        lines += [f"at {at} here {at}", f"trains drawn {t:.4f} clock {t + .005:.4f} utc {1000 + at + late:.4f} together {together}"]
        lines += [f"train 0 {n} {20 * t + off - 20 * n:.3f} 5.000 1.000 20.000 0.000" for n in range(cars)]
        lines += [f"crossing 0 {down:.3f}", f"solid {20 * (t + .005) + off + solid:.3f} 5.000 1.000"]
    return "\n".join(lines + ["end"]) + "\n"

check("trains: the same, written .03 s later", trains(), trains(late=.03), (0, 0), "--rails")
check("trains: 1 m from where the host has them", trains(), trains(off=1), (90, 0), "--rails")
check("trains: a clock that is .5 s behind", trains(), trains(clock=-.5), (30, 0), "--rails")
check("trains: a car less", trains(), trains(cars=2), (30, 0), "--rails")
check("trains: a crossing that is open", trains(down=1), trains(), (30, 0), "--rails")
check("trains: solid beside where they are drawn", trains(), trains(solid=.5), (30, 0), "--rails")
check("trains: one that has just joined has its own clock", trains(), trains(clock=-9, together=.5), (0, 1), "--rails")
sys.exit(1 if wrong else 0)
