"""Which graphics the game is built on, as MSBuild reads the projects, nothing is built: python3 Tests/backend_check.py
On Windows DirectX in bin/dx, elsewhere OpenGL in bin; -p:DX=false gives OpenGL on Windows and -p:VK=true Vulkan; CityCli keeps the game on OpenGL. Ten seconds."""
import json, os, subprocess, sys
sys.dont_write_bytecode = True

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NAMES = ["DX", "DefineConstants", "TargetFramework", "BaseOutputPath"]

def read(project, *more):
    """The properties of a project. OS is what MSBuild has on each system (Windows_NT, Unix), given here so that every computer checks both."""
    out = subprocess.run(["dotnet", "msbuild", os.path.join(ROOT, project), *more, *[f"-getProperty:{n}" for n in NAMES]], capture_output=True, text=True, check=True).stdout
    found = json.loads(out)["Properties"]
    found["DefineConstants"] = "+".join(c for c in ("DX", "VULKAN") if c in found["DefineConstants"].split(";"))      # what the code is compiled for
    return tuple(found[n].replace("\\", "/") for n in NAMES)

CASES = [
    ("the game on Windows", read("CityCelTest.csproj", "-p:OS=Windows_NT"), ("true", "DX", "net10.0-windows", "bin/dx/")),
    ("the game on a Mac or Linux", read("CityCelTest.csproj", "-p:OS=Unix"), ("", "", "net10.0", "bin/")),
    ("-p:DX=false on Windows", read("CityCelTest.csproj", "-p:OS=Windows_NT", "-p:DX=false"), ("false", "", "net10.0", "bin/")),
    ("-p:VK=true on Windows", read("CityCelTest.csproj", "-p:OS=Windows_NT", "-p:VK=true"), ("", "VULKAN", "net10.0", "bin/")),
    ("CityCli on Windows, which hands its DX to the game", read("CityCli/CityCli.csproj", "-p:OS=Windows_NT")[:1], ("false",)),
]
failed = [f"{name}: {got}, expected {wanted}" for name, got, wanted in CASES if got != wanted]
# dotnet build, run and test restore with only what is given as -restoreProperty
if "-restoreProperty:DX=false" not in open(os.path.join(ROOT, "CityCli", "Directory.Build.rsp")).read().split(): failed.append("CityCli/Directory.Build.rsp lacks -restoreProperty:DX=false")
print("\n".join(failed) if failed else f"backend_check: {len(CASES) + 1} ok")
sys.exit(1 if failed else 0)
