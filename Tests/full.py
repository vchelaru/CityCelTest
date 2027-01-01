"""Runs both full test sets at once, CityCli/Tests as two halves, and lists what failed. On Windows and on the Mac:

    python3 Tests/full.py

The logs and results are in out/tests/. HALF names the classes of the first half, the second takes every test that the first doesn't name.
When one half takes much longer than the other, move a class: the times of the largest are at the end of what this prints."""
import collections
import os
import pathlib
import shutil
import subprocess
import sys
import time
import xml.etree.ElementTree as xml

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "out" / "tests"
TESTS, CITYCLI = ROOT / "Tests" / "Tests.csproj", ROOT / "CityCli" / "Tests" / "CityCli.Tests.csproj"
# Each half has some of the collection "pictures", which runs beside its other tests
HALF = ["LandGroundTests", "TreeSwitchTests", "NightPictureTests", "WindowStripesTests", "FadeTests"]
RUNS = {
    "Tests": (TESTS, None),
    "CityCli-1": (CITYCLI, "|".join(f"FullyQualifiedName~{c}." for c in HALF)),
    "CityCli-2": (CITYCLI, "&".join(f"FullyQualifiedName!~{c}." for c in HALF)),
}


def start(name):
    project, tests = RUNS[name]
    command = ["dotnet", "test", str(project), "--no-build", "-c", "Release", "--logger", f"trx;LogFileName={name}.trx", "--results-directory", str(OUT)]
    return subprocess.Popen(command + (["--filter", tests] if tests else []), stdout=open(OUT / f"{name}.log", "w"), stderr=subprocess.STDOUT, env={**os.environ, "GAMES": "1"})


def seconds(text):
    h, m, s = text.split(":")
    return int(h) * 3600 + int(m) * 60 + float(s)


def report(name):
    """Prints the counts, the failures and the slowest classes. Whether all passed."""
    file = OUT / f"{name}.trx"
    if not file.exists():
        print(f"{name}: no results, see {OUT / name}.log")
        return False
    space = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
    results = list(xml.parse(file).getroot().iter(space + "UnitTestResult"))
    failed = [r for r in results if r.get("outcome") != "Passed"]
    print(f"{name}: {len(results) - len(failed)} of {len(results)} passed")
    for r in failed:
        message = r.find(f".//{space}Message")
        print(f"  {r.get('outcome')}: {r.get('testName')}\n    {' '.join((message.text if message is not None else '').split())[:300]}")
    classes = collections.Counter()
    for r in results:
        classes[r.get("testName").split("(")[0].rsplit(".", 2)[-2]] += seconds(r.get("duration"))
    print("  slowest: " + ", ".join(f"{c} {t:.0f} s" for c, t in classes.most_common(8)))
    return not failed and len(results) > 0


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    shutil.rmtree(OUT, ignore_errors=True)
    OUT.mkdir(parents=True)
    for project in (TESTS, CITYCLI):                    # one after the other, since they write the same files
        subprocess.run(["dotnet", "build", str(project), "-c", "Release", "-nologo", "-v", "q", "-clp:ErrorsOnly"], check=True)
    began = time.time()
    left = {name: start(name) for name in RUNS}
    while left:
        for name in [n for n, p in left.items() if p.poll() is not None]:
            del left[name]
            print(f"{name} took {time.time() - began:.0f} s", flush=True)
        time.sleep(.5)
    sys.exit(0 if all([report(name) for name in RUNS]) else 1)


main()
