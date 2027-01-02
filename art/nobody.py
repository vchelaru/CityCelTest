"""The face of everybody who has no picture yet: Content/Portraits/nobody.png, a head and shoulders in the colors of the plates.

Run:  python art/nobody.py
Needs neither Blender nor the game. Somebody gets a face of their own in portraits.py.
"""
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SIZE, UP = 256, 4                               # pixels in the game, and how much larger it is drawn
INK, NAVY, BLUE = "#1A1C2C", "#222F64", "#34488C"                       # UI-STYLE.md
GROUND, FILL, LINE, WIDTH = BLUE, NAVY, INK, 5                           # the line's width in pixels of the game


def person(n, grow):
    """The head, the neck and the shoulders, white on black, each `grow` pixels wider than it is."""
    im = Image.new("L", (n, n))
    d, u = ImageDraw.Draw(im), n / 256
    box = lambda x0, y0, x1, y1: (x0 * u - grow, y0 * u - grow, x1 * u + grow, y1 * u + grow)
    d.rounded_rectangle(box(22, 186, 234, 340), radius=62 * u + grow, fill=255)     # shoulders
    d.rectangle(box(104, 140, 152, 200), fill=255)                                  # neck
    d.ellipse(box(68, 34, 188, 174), fill=255)                                      # head
    return im


def main():
    n = SIZE * UP
    im = Image.new("RGB", (n, n), GROUND)
    im.paste(LINE, mask=person(n, 0))
    im.paste(FILL, mask=person(n, -WIDTH * UP))
    circle = Image.new("L", (n, n))
    ImageDraw.Draw(circle).ellipse((0, 0, n - 1, n - 1), fill=255)
    im.putalpha(circle)
    im.resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(ROOT, "Content", "Portraits", "nobody.png"), optimize=True)


if __name__ == "__main__":
    main()
