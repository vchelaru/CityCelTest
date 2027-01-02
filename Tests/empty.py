"""A picture with nothing in it doesn't stop the game (issue 79): python3 Tests/empty.py [FOLDER of the built game, default bin/Debug/net10.0, the OpenGL game: dotnet build -p:DX=false]
Runs the first test (--pair) without a window. Its last shot, "empty" in Capture.cs, looks from so far up that no copy is in the view or in a shadow map."""
import os, subprocess, sys, tempfile

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
dll = os.path.join(sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, "bin", "Debug", "net10.0"), "CityCelTest.dll")
def fail(why): sys.exit("empty: " + why)

with tempfile.TemporaryDirectory() as shots:
    try: ran = subprocess.run(["dotnet", dll, "--hidden", "--pair", "--shots", shots], capture_output=True, text=True, timeout=300, cwd=root)
    except subprocess.TimeoutExpired: fail("the game didn't stop within 300 s")
    if ran.returncode != 0: fail(f"it ended with {ran.returncode}, not 0:\n{ran.stderr[:600]}")
    line = next((l for l in ran.stdout.split("\n") if l.startswith("empty: ")), None)
    if line is None or not os.path.exists(os.path.join(shots, "empty.png")): fail("the empty shot wasn't taken")
    if not line.endswith(" 0 triangles"): fail(f"the shot isn't empty, so it checks nothing: {line}")
    print("empty: a picture with nothing in it is drawn. " + line)
