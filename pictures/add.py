"""Adds a picture or a video (.mp4, .mov) of the game to this folder, for the designer. Needs Pillow; videos need a Mac.

    python3 pictures/add.py <file> <topic> "<one line that says what it shows>" [name]

A topic is one of the .md files here, such as water, or a new one in small letters with dashes. Without arguments it only writes the pages again,
from pictures.tsv: do that after a merge conflict or after editing a line there."""
import datetime
import html
import pathlib
import re
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
LIST = HERE / "pictures.tsv"                # file, caption; the folder is <date>-<topic>, the newest line comes last
WIDEST = 1920
MOST = 15_000_000                           # bytes of a video: git keeps every version forever


def shrink(source, target):
    from PIL import Image
    picture = Image.open(source).convert("RGB")
    if picture.width > WIDEST:
        picture = picture.resize((WIDEST, round(picture.height * WIDEST / picture.width)), Image.LANCZOS)
    picture.save(target, quality=76, subsampling=0, optimize=True, progressive=True)


def film(source, target):
    subprocess.run(["avconvert", "-p", "Preset960x540", "-s", source, "-o", target], check=True, stdout=subprocess.DEVNULL)
    if target.stat().st_size > MOST:
        target.unlink()
        sys.exit(f"{source}: over {MOST // 1_000_000} MB as a video, make it shorter")
    with tempfile.TemporaryDirectory() as folder:
        subprocess.run(["qlmanage", "-t", "-s", "1280", "-o", folder, target], check=True, stdout=subprocess.DEVNULL)
        shrink(next(pathlib.Path(folder).glob("*.png")), target.with_suffix(".jpg"))


def add(source, topic, caption, name=None, date=None):
    source = pathlib.Path(source)
    if not re.fullmatch(r"[a-z]+(-[a-z]+)*", topic):
        sys.exit(f"{topic}: a topic is small letters and dashes")
    video = source.suffix.lower() in (".mp4", ".mov")
    name = re.sub(r"[^a-z0-9]+", "-", (name or source.stem).lower()).strip("-")
    target = HERE / f"{date or datetime.date.today()}-{topic}" / (name + (".mp4" if video else ".jpg"))
    if target.with_suffix(".jpg").exists() or target.exists():
        sys.exit(f"{target} is there already: give another name as the last argument")
    target.parent.mkdir(exist_ok=True)
    (film if video else shrink)(source, target)
    with LIST.open("a", encoding="utf-8") as f:
        f.write(f"{target.relative_to(HERE).as_posix()}\t{' '.join(caption.split())}\n")
    return target


def picture(file, caption, width):
    video = file.endswith(".mp4")
    small = file[:-4] + ".jpg"
    return f'<a href="{file}"><img src="{small}" width="{width}" alt="{html.escape(caption)}"></a><br>\n{html.escape(caption, False)}{" (video)" if video else ""}\n'


def pages():
    topics = {}
    for line in LIST.read_text(encoding="utf-8").splitlines():
        file, caption = line.split("\t")
        date, topic = file[:10], file[11:file.index("/")]
        topics[topic] = topics.pop(topic, []) + [(date, file, caption)]       # the topic with the newest picture comes last
    for list_ in topics.values():
        list_.reverse()
        list_.sort(key=lambda x: x[0], reverse=True)
    order = list(topics)[::-1]
    title = {t: t.replace("-", " ").capitalize() for t in order}
    top = ["# Pictures of the game\n", "Click a topic to see all its pictures, newest first.\n", " · ".join(f"[{title[t]}]({t}.md)" for t in order) + "\n"]
    for t in order:
        date, file, caption = topics[t][0]
        top.append(f'## [{title[t]}]({t}.md)\n\n<a href="{t}.md"><img src="{file[:-4]}.jpg" width="360" alt="{html.escape(caption)}"></a>\n')
        page, day = [f"# {title[t]}\n", "[All topics](README.md)\n"], None
        for date, file, caption in topics[t]:
            if date != day:
                page.append(f"## {date}\n")
                day = date
            page.append(picture(file, caption, 480))
        (HERE / f"{t}.md").write_text("\n".join(page), encoding="utf-8")
    (HERE / "README.md").write_text("\n".join(top), encoding="utf-8")


if __name__ == "__main__":
    if len(sys.argv) not in (1, 4, 5):
        sys.exit(__doc__)
    if len(sys.argv) > 1:
        print(add(*sys.argv[1:]))
    pages()
