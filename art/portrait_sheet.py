"""All faces of the dialog box on one labeled sheet: large, and at the sizes of the game. Run: python art/portrait_sheet.py out.png"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

from portraits import FACES, ROOT

NAVY, INK, RIM, BRIGHT = "#22306A", "#181A28", "#DCE2F0", "#3C54B0"
font = lambda n: ImageFont.truetype("arialbd.ttf", n)


def ring(size, face):
    """The circle of StoryLook.Portrait."""
    k, thin = 4, max(size / 144, .75)
    im = Image.new("RGB", (size * k, size * k), NAVY)
    d = ImageDraw.Draw(im)
    for inside, color in ((0, INK), (4, RIM), (9, INK)):
        a = inside * thin * k
        d.ellipse((a, a, size * k - a, size * k - a), fill=color)
    a = round(11 * thin * k)
    f = face.resize((size * k - 2 * a,) * 2, Image.LANCZOS)
    im.paste(f, (a, a), f)
    return im.resize((size, size), Image.LANCZOS)


def main():
    big, rows = 400, len(FACES)
    sheet = Image.new("RGB", (3 * (big + 10) + 10, rows * (big + 10) + 10 + rows * 200 + 50), NAVY)
    d = ImageDraw.Draw(sheet)
    y0 = rows * (big + 10) + 10
    d.text((14, y0 + 10), "IN THE CIRCLE OF THE DIALOG BOX: 144 AND 74 PIXELS", font=font(22), fill="white")
    for r, (who, (moods, *_)) in enumerate(FACES.items()):
        for c, mood in enumerate(moods):
            x, y, name = 10 + c * (big + 10), 10 + r * (big + 10), f"{who}, {mood}".upper()
            sheet.paste(Image.open(os.path.join(ROOT, "out", "portraits", f"{who}_{mood}.png")).convert("RGB").resize((big, big), Image.LANCZOS), (x, y))
            d.rectangle((x, y, x + d.textlength(name, font(18)) + 16, y + 30), fill=INK)
            d.text((x + 8, y + 5), name, font=font(18), fill="white")
            face, y = Image.open(os.path.join(ROOT, "Content", "Portraits", f"{who}_{mood}.png")), y0 + 50 + r * 200
            sheet.paste(ring(144, face), (x + 40, y))
            sheet.paste(ring(74, face), (x + 220, y + 35))
            d.text((x + 40, y + 152), name, font=font(16), fill="#F8B83C")
    sheet.save(sys.argv[1])


if __name__ == "__main__":
    main()
