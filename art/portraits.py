"""The faces of the dialog box: draws people with the game's own renderer and cuts them to a circle.

Run:  python art/portraits.py [who[:mood] ...]        writes Content/Portraits/<who>_<mood>.png, without names all of FACES,
                                                       and <who>.png, which a line gets without a mood or with one that has no picture
Blender and citycli do the drawing. To add somebody: a line in CAST of cast.py, and one here. The first mood is also <who>.png.
"""
import os
import subprocess
import sys

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BLENDER = os.environ.get("BLENDER", r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe")
# moods; then the middle of the picture (meters) and half its width
FACES = {
    "mom": (("calm", "brave", "happy"), 1.36, .262),
    "dad": (("worried", "pleading", "relieved"), 1.525, .262),
    "neighbor": (("determined", "sleepy", "surprised"), 1.345, .262),
}
DRAWN = {"sleepy": "drowsy"}                    # what people.py calls it, where that differs
SIZE, UP, FAR = 256, 4, 6.0                     # pixels in the game, how much larger it is drawn, and meters from the camera


def main():
    out, work = os.path.join(ROOT, "Content", "Portraits"), os.path.join(ROOT, "out", "portraits")
    os.makedirs(out, exist_ok=True)
    os.makedirs(work, exist_ok=True)
    asked = sys.argv[1:] or list(FACES)
    all_ = [(who, mood) for who, (moods, *_) in FACES.items() for mood in moods if who in asked or f"{who}:{mood}" in asked]
    blender = lambda script, *a: subprocess.run([BLENDER, "-b", "-P", os.path.join(ROOT, "art", script), "--", *a], check=True, stdout=subprocess.DEVNULL)
    blender("people.py", "--export", work, *(f"{who}:face:{DRAWN.get(mood, mood)}" for who, mood in all_))
    blender("sets.py", work, "blue")
    lines = [f"size {SIZE * UP},{SIZE * UP}", "put blue 0,0,300 0"]
    for i, (who, mood) in enumerate(all_):
        x, (_, z, half) = i * 4 - 20, FACES[who]
        lines += [f"put {who}_face_{DRAWN.get(mood, mood)} {x},0,300 0", f"shot {who}_{mood} eye {x},{-FAR},{300 + z} to {x},0,{300 + z} {half / FAR:.5f} lines 1.6"]
    stage = os.path.join(work, "stage.txt")
    with open(stage, "w") as f:
        f.write("\n".join(lines))
    subprocess.run(["dotnet", "run", "--project", os.path.join(ROOT, "CityCli"), "--no-build", "--", "stage", stage, "--hour", "12:00", "--dir", work], check=True, cwd=ROOT)
    n = SIZE * UP
    for who, mood in all_:
        im = Image.open(os.path.join(work, f"{who}_{mood}.png")).convert("RGB")
        circle = Image.new("L", (n, n))
        ImageDraw.Draw(circle).ellipse((0, 0, n - 1, n - 1), fill=255)
        im.putalpha(circle)
        im = im.resize((SIZE, SIZE), Image.LANCZOS)
        for name in (f"{who}_{mood}", who) if mood == FACES[who][0][0] else (f"{who}_{mood}",):
            im.save(os.path.join(out, name + ".png"), optimize=True)


if __name__ == "__main__":
    main()
