"""The game as players get it, see .github/workflows/desktop.yml: python3 Tests/published.py FOLDER [PICTURE.png]
FOLDER is what dotnet publish made, and lies outside of this repository, so that the game finds only its own files. Fails if a file of PlayersFiles in CityCelTest.csproj or
one that the start loads is missing, or if the line of the loading screen doesn't name this commit and its time. With a picture it also starts the game, hidden, takes that
picture at the start in Sakura and expects the game to end by itself. That needs a graphics card, which the machines of GitHub lack."""
import glob, os, re, subprocess, sys, tempfile
sys.dont_write_bytecode = True
sys.stdout.reconfigure(errors="replace")

Start = 600                                                     # s. With a graphics card it takes 40
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
folder = os.path.abspath(sys.argv[1])
exe = os.path.join(folder, "CityCelTest.exe")

def fail(why):
    sys.exit("published: " + why)

d = folder
while os.path.dirname(d) != d:
    d = os.path.dirname(d)
    if os.path.exists(os.path.join(d, "city.txt")): fail(f"{folder} lies below {d}, whose files the game would find")

# what the project says players get, and what the start loads besides: the program, .NET, SDL, the shader, the fonts and libdatachannel
project = open(os.path.join(root, "CityCelTest.csproj"), encoding="utf-8").read()
played = [p for line in re.findall(r'<_Played Include="([^"]+)"', project) for p in line.split(";")]
if not played: fail("CityCelTest.csproj has no _Played any more")
names = ["CityCelTest.exe", "CityCelTest.dll", "coreclr.dll", "SDL2.dll", "MonoGame.Framework.dll", "Content/Cel.mgfx", "Content/Hud.xnb", "Content/NotoSansJP-Bold.otf", "Content/Models/car.mesh",
         "datachannel.dll", "licenses/libdatachannel.txt"]               # for games over the internet, see Rtc/win-x64/from.txt. Its licence is to be passed on with it
for pattern in played:
    found = [os.path.relpath(f, root) for f in glob.glob(os.path.join(root, pattern), recursive=True) if os.path.isfile(f)]
    if not found: fail(f"nothing in the repository is {pattern}")
    names += found
missing = [n for n in names if not os.path.isfile(os.path.join(folder, n))]
if missing: fail(f"{len(missing)} of {len(names)} files are missing, such as {', '.join(missing[:5])}")
print(f"published: all {len(names)} files are there")

commit = subprocess.run(["git", "-C", root, "rev-parse", "HEAD"], capture_output=True, text=True, check=True).stdout.strip()
line = subprocess.run([exe, "--version"], capture_output=True, timeout=60, cwd=tempfile.gettempdir()).stdout.decode("ascii", "replace").strip()
if not re.fullmatch(rf"\d{{1,2}} \w{{3}} \d{{4}} \d\d:\d\d . {commit[:8]} . net \d+", line): fail(f"the loading screen would say '{line}', without the time or without the commit {commit[:8]}")
print(f"published: {line}")

if len(sys.argv) > 2:
    picture = os.path.abspath(sys.argv[2])
    with tempfile.TemporaryDirectory() as shots:
        try: ran = subprocess.run([exe, "--shots", shots, "--only", "start", "--size", "640x360"], capture_output=True, timeout=Start, cwd=tempfile.gettempdir())
        except subprocess.TimeoutExpired as e: fail(f"the game didn't end within {Start} s: {(e.stdout or b'').decode('ascii', 'replace')[-2000:]}")
        said = (ran.stdout + ran.stderr).decode("ascii", "replace")[-4000:]
        crashes = glob.glob(os.path.join(folder, "out", "crashes", "*"))
        if crashes: said += "\n" + open(crashes[-1], encoding="utf-8", errors="replace").read()[-4000:]
        shot = os.path.join(shots, "start.png")
        if ran.returncode != 0 or not os.path.isfile(shot): fail(f"the game ended with {ran.returncode} and {'a' if os.path.isfile(shot) else 'no'} picture: {said}")
        if os.path.getsize(shot) < 20000: fail(f"the picture of the start has {os.path.getsize(shot)} bytes, so it shows nothing")
        os.replace(shot, picture)
    print(f"published: it started and ended, {said.strip().splitlines()[-1] if said.strip() else ''}")
