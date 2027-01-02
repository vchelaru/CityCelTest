"""Issue 105: does the picture move on evenly? Reads what `CityCelTest --stripes SECONDS FOLDER` wrote (StripeRun.cs) and prints the counts; writes FOLDER/stripes.png.
python3 Tests/stripes.py FOLDER"""
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFont

folder = sys.argv[1]
WIDE, ACROSS, PERIOD, SKIP = 2560, 63.0, 11.5, 10          # as in StripeRun.cs; the first frames load
lines = open(os.path.join(folder, "frames.csv"), encoding="utf-8").read().splitlines()
facts = lines[0][2:]
data = np.array([[float(v) for v in l.split(",")] for l in lines[2:]])
update, draw, handed, shown, given, place, active, read, fixed = data[:, 1:].T
n_fixed = int(np.argmax(fixed)) if fixed.any() else len(fixed)          # the first frame moved by 1/60 s
hz = float(facts.split("hz=")[1].split()[0]) or 60
screen = 1000 / hz
per_m = WIDE / ACROSS

def pixel_places(rows):
    """Where the stripes are in each row, in px, from the phase of the stripes' own wave."""
    x = np.arange(WIDE)
    wave = np.exp(-2j * np.pi * x / (PERIOD * per_m)) * np.hanning(WIDE)
    phase = np.unwrap(np.angle((rows - rows.mean(axis=1, keepdims=True)) @ wave))
    return -phase * PERIOD * per_m / (2 * np.pi)

rows = np.fromfile(os.path.join(folder, "rows.bin"), dtype=np.uint8).reshape(-1, WIDE).astype(float)
n_read = len(rows)
seen = np.abs(np.diff(pixel_places(rows)))               # px per frame, as drawn
logged = np.diff(place) * per_m                          # px per frame, as the game meant
took = np.diff(update)                                   # ms between frames by the clock
present = shown - handed
ideal = 15 * screen / 1000 * per_m                       # px per refresh at 15 m/s

def count(name, v, unit, even):
    v = v[SKIP:]
    print(f"{name}: n={len(v)} mean={v.mean():.3f} sd={v.std():.3f} min={v.min():.3f} max={v.max():.3f} {unit}; under half of {even:.2f}: {(v < even / 2).sum()}, over 1.5 times: {((v > even * 1.5) & (v < even * 2.5)).sum()}, over 2.5 times: {(v > even * 2.5).sum()}")

print(facts)
print(f"frames={len(place)} without focus={int((active == 0).sum())} rows read in the first {n_read} frames; one refresh = {screen:.3f} ms = {ideal:.3f} px")
count("shift seen in the pixels", seen, "px", ideal)
count("shift by the logged place, same frames", logged[:n_read - 1], "px", ideal)
d = seen[SKIP:] - logged[SKIP:n_read - 1]
print(f"pixels against logged place: largest difference {np.abs(d).max():.3f} px, sd {d.std():.3f} px")
count("shift by the logged place, all", logged, "px", ideal)
count("time MonoGame gave (ElapsedGameTime)", given[1:], "ms", screen)
count("time by the clock, Update to Update", took, "ms", screen)
d = given[1 + SKIP:] - took[SKIP:]
print(f"given against clock: largest difference {np.abs(d).max():.3f} ms, sd {d.std():.3f} ms")
count("handing the picture over (present)", present[1:], "ms", screen)
half = n_read - 1
step = logged
for name, part in (("MEASURED TIME, REC (red)", slice(SKIP, half)), ("MEASURED TIME (green)", slice(half + 5, n_fixed - 1)), ("FIXED 1/60 (blue)", slice(n_fixed + 1, None))):
    late = [(i + 1, round(float(took[i]), 1), round(float(present[i + 1]), 1), round(float(update[i + 1] - update[0]) / 1000, 2)) for i in range(*part.indices(len(took))) if took[i] > 1.5 * screen or present[i + 1] > 1.5 * screen]
    print(f"{name}: clock mean {took[part].mean():.3f} min {took[part].min():.2f} max {took[part].max():.2f} ms, present min {present[1:][part].min():.2f} max {present[1:][part].max():.2f} ms, steps off by over 10 %: {(np.abs(took[part] - screen) > screen / 10).sum()}; late (frame, ms, present ms, s into the run): {late}; drawn step sd {step[part].std():.3f} px, {step[part].min():.2f} to {step[part].max():.2f}")
    print(f"{name}: clock sd {took[part].std():.3f} ms, frames over 1.5 refreshes {(took[part] > 1.5 * screen).sum()} of {len(took[part])}, present mean {present[1:][part].mean():.2f} ms")
# if the screen shows each frame for exactly one refresh, the car is off an even line by this much
off = (logged[SKIP:] - ideal)
print(f"if every frame is shown for one refresh: step off by sd {off.std():.3f} px, largest {np.abs(off).max():.3f} px of {ideal:.2f}; steps off by more than 10 %: {(np.abs(off) > ideal / 10).sum()} of {len(off)}")

# the picture
W, H, L, R = 1600, 1040, 90, 30
img = Image.new("RGB", (W, H), "white"); g = ImageDraw.Draw(img)
try: font, small = ImageFont.truetype("arial.ttf", 20), ImageFont.truetype("arial.ttf", 14)
except OSError: font = small = ImageFont.load_default()
g.text((L, 8), "Striped ground under a car at a constant 15 m/s, seen from the side: how far the picture moves per frame", fill="black", font=font)
g.text((L, 36), facts[:facts.index(" card=")] + " " + facts[facts.index(" fixed="):], fill="black", font=small)
g.text((L, 54), facts[facts.index("card="):facts.index(" fixed=")] + f"   frames={len(place)} without focus={int((active == 0).sum())}   rows of pixels read in frames 0 to {n_read} (grey); moved by 1/60 s per frame from frame {n_fixed} (blue), before that by ElapsedGameTime", fill="black", font=small)

def panel(top, high, title, series, lo, hi, even):
    g.rectangle((L, top, W - R, top + high), outline="black")
    g.text((L + 6, top + 4), title, fill="black", font=small)
    n = len(place)
    X = lambda i: L + (W - R - L) * i / n
    Y = lambda v: top + high - (min(max(v, lo), hi) - lo) / (hi - lo) * high
    g.rectangle((X(0), top + 1, X(n_read), top + high - 1), fill=(238, 238, 238))
    g.rectangle((X(n_fixed), top + 1, X(n), top + high - 1), fill=(225, 238, 255))
    g.text((L + 6, top + 4), title, fill="black", font=small)
    for v in np.linspace(lo, hi, 5):
        g.line((L, Y(v), W - R, Y(v)), fill=(210, 210, 210)); g.text((8, Y(v) - 8), f"{v:.1f}", fill="black", font=small)
    g.line((L, Y(even), W - R, Y(even)), fill=(0, 160, 0))
    for values, color, size in series:
        for i, v in enumerate(values):
            if i >= SKIP: g.rectangle((X(i + 1) - size, Y(v) - size, X(i + 1) + size, Y(v) + size), fill=color)
    for s in range(0, n, 60): g.text((X(s), top + high + 2), str(s), fill="black", font=small)

panel(90, 280, f"px moved per frame. blue: by the logged place, red: measured in the drawn pixels of row 320. green: one refresh = {ideal:.2f} px", [(logged, (40, 90, 220), 2), (seen, (220, 40, 40), 1)], 0, ideal * 2.5, ideal)
panel(410, 280, f"ms per frame. blue: ElapsedGameTime, orange: Stopwatch from Update to Update. green: one refresh = {screen:.2f} ms", [(given[1:], (40, 90, 220), 2), (took, (240, 150, 0), 1)], 0, screen * 2.5, screen)
panel(730, 270, "ms in present (GraphicsDevice.Present inside EndDraw)", [(present[1:], (120, 40, 160), 1)], 0, screen * 2.5, screen)
g.text((L, H - 22), "frame number. The pixels show what the game drew, not when the screen showed it.", fill="black", font=small)
img.save(os.path.join(folder, "stripes.png"))
print("picture:", os.path.join(folder, "stripes.png"))
