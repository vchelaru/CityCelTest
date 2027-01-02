"""What a player gets when the game stops with an error: python3 Tests/crash.py [FOLDER of the built game, default bin/Debug/net10.0, the OpenGL game: dotnet build -p:DX=false]
Starts the game without a window with --crash, which stops it on purpose at its first picture of the city, and checks the two files and the text.
No window comes up: a hidden run writes the text to the console only. To see the window itself, start the game with --crash and without --hidden."""
import glob, os, re, subprocess, sys

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
dll = os.path.join(sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, "bin", "Debug", "net10.0"), "CityCelTest.dll")
def fail(why): sys.exit("crash: " + why)
def files(kind): return set(glob.glob(os.path.join(root, "out", kind, "*.txt")))

before = {k: files(k) for k in ("sessions", "crashes")}
try: ran = subprocess.run(["dotnet", dll, "--hidden", "--crash", "--size", "640x360"], capture_output=True, text=True, timeout=300, cwd=root)
except subprocess.TimeoutExpired: fail("the game didn't stop within 300 s")
new = {k: sorted(files(k) - before[k]) for k in before}
try:
    if ran.returncode != 1: fail(f"it ended with {ran.returncode}, not 1")
    if any(len(v) != 1 for v in new.values()): fail(f"{len(new['sessions'])} new recordings and {len(new['crashes'])} new files in out/crashes, not one of each")
    recording, error = new["sessions"][0], new["crashes"][0]
    recorded, written = (open(f, encoding="utf-8").read() for f in (recording, error))
    commit = re.search(r"^start=\S+ commit=(\w+)$", recorded, re.M)
    if not commit: fail("the recording doesn't begin with its commit")
    if " ! crash InvalidOperationException: filling the places of everything drawn" not in recorded.rstrip("\n").split("\n")[-1]: fail("the recording doesn't end with the crash")
    if f"commit={commit[1]} recording={os.path.basename(recording)} " not in written.split("\n")[0]: fail("the file of the error doesn't name the commit and the recording")
    sizes = re.search(r"the buffer has room for (\d+), the array has (\d+), and (\d+) of them were to go in", written)
    if not sizes or int(sizes[3]) != int(sizes[2]) + 1: fail("the file of the error doesn't have the sizes of the buffer")
    if "ArgumentOutOfRangeException" not in written or "CelRenderer.Draw" not in written: fail("the file of the error doesn't have MonoGame's own error or the stack")
    text = f"The game stopped because of an error. Please send us these two files, which say what happened:\n\n{recording}\n{error}\n\nVersion: "
    if text not in ran.stderr or commit[1][:8] not in ran.stderr.split(text)[1].split("\n")[0]: fail("the console doesn't have the text for the player, with both paths and the version")
    print(f"crash: both files and the text are there. {sizes[0]}")
finally:
    for f in new["sessions"] + new["crashes"]: os.remove(f)
