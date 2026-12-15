#!/usr/bin/env python3
"""Build a throwaway copy of an eval scenario with every Haya annotation stripped out.

    python3 build_scenario.py <s1|s2|s3|s4|s5|s6|s7|x1|x2|x3|x4> <name> <workdir>

s* scenarios strip the annotations and ask the agent to add them. x* scenarios keep the annotations (the repo already
uses Haya) and ask questions: the agent reads the architecture and writes its answer to out/answer.md.

Creates <workdir>/<scenario>-<name>/ holding the stripped project (a throwaway git repo), symlinks to the repo's
src/ and build props so the project references resolve, an empty out/ folder, and bin/haya, a wrapper that
runs the tool. Give the agent that directory; nothing in the real repo is touched.

Environment:
  HAYA_TOOL_DLL  a prebuilt Haya.Tool.dll (`dotnet build src/Haya.Tool -c Release -o <dir>`). Strongly advised:
                 without it the wrapper uses `dotnet run`, which rebuilds each call and can clash on a lock file.
  HAYA_BUN       the built Bun CLI for s4 (default: <repo>/src/Haya.Bun/dist/haya).
"""
import glob, os, re, shutil, subprocess, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
SCN, NAME, WORK = sys.argv[1], sys.argv[2], Path(sys.argv[3]).resolve()
S = WORK / f"{SCN}-{NAME}"

# where each scenario's project lives, relative to the scenario root
LAYOUT = {
    "s1": "examples/dotnet", "s2": "examples/monorepo/dotnet", "s3": "examples/dotnet",
    "s4": "examples/typescript/example", "s5": "examples/inventory", "s6": "examples/orders", "s7": "examples/shipping",
    "x1": "examples/dotnet", "x2": "examples/monorepo/dotnet", "x3": "examples/dotnet", "x4": "examples/dotnet",
}


def rsync(src, dst):
    dst.mkdir(parents=True, exist_ok=True)
    subprocess.run(["rsync", "-a", "--exclude", "bin", "--exclude", "obj", "--exclude", ".haya",
                    "--exclude", "CRC.md", "--exclude", "describe", f"{src}/", f"{dst}/"], check=True)


def strip_cs(root):
    for p in glob.glob(f"{root}/**/*.cs", recursive=True):
        t = open(p).read()
        t = re.sub(r"\[(?:assembly:\s*)?(App|System|Responsibility|Collaborator|User|Important)\((?:.|\n)*?\)\]\n", "", t)
        t = re.sub(r"(?m)^\s*//.*\n", "", t)
        open(p, "w").write(t)


def strip_comments_cs(root):  # keep the annotations; drop comments that spell out the answers
    for p in glob.glob(f"{root}/**/*.cs", recursive=True):
        t = open(p).read()
        open(p, "w").write(re.sub(r"(?m)^\s*//.*\n", "", t))


def strip_ts(root):
    for p in glob.glob(f"{root}/src/**/*.ts", recursive=True):
        t = open(p).read()
        t = re.sub(r"(?m)^@(App|System|Responsibility|Collaborator|User|Important)\((?:.|\n)*?\)\n", "", t)
        t = re.sub(r"(?m)^(app|system)\((?:.|\n)*?\);\n", "", t)
        t = re.sub(r"(?m)^\s*//.*\n", "", t)
        open(p, "w").write(t)


shutil.rmtree(S, ignore_errors=True)
(S / "bin").mkdir(parents=True)
(S / "out").mkdir()
for f in ["src", "Directory.Build.props", "global.json", "nuget.config", "dotnet-tools.json"]:
    os.symlink(REPO / f, S / f)
D = S / LAYOUT[SCN]

if SCN in ("s1", "s3"):
    rsync(REPO / "examples/dotnet", D)
    strip_cs(D)
elif SCN == "s2":
    rsync(REPO / "examples/monorepo/dotnet", D)
    strip_cs(D)
elif SCN in ("x1", "x3", "x4"):  # already annotated: keep as is
    rsync(REPO / "examples/dotnet", D)
    strip_comments_cs(D)
elif SCN == "x2":
    rsync(REPO / "examples/monorepo/dotnet", D)
    strip_comments_cs(D)
elif SCN == "s4":
    rsync(REPO / "examples/typescript/example", D)
    strip_ts(D)
elif SCN == "s5":
    rsync(HERE / "fixtures/s5", D)
    subprocess.run(["dotnet", "new", "sln", "-n", "Inventory", "--format", "sln"], cwd=D, check=True, capture_output=True)
    subprocess.run(["dotnet", "sln", "Inventory.sln", "add", "Inventory.Api/Inventory.Api.csproj",
                    "Inventory.Sync/Inventory.Sync.csproj"], cwd=D, check=True, capture_output=True)

elif SCN == "s6":  # three projects: two apps and a shared core library; Startup classes hold only wiring
    rsync(HERE / "fixtures/s6", D)
    subprocess.run(["dotnet", "new", "sln", "-n", "Orders", "--format", "sln"], cwd=D, check=True, capture_output=True)
    subprocess.run(["dotnet", "sln", "Orders.sln", "add", "Orders.Api/Orders.Api.csproj", "Orders.Core/Orders.Core.csproj",
                    "Orders.Worker/Orders.Worker.csproj"], cwd=D, check=True, capture_output=True)

elif SCN == "s7":  # one app over four layers; every attribute has several plausible classes (see grade.py PLACEMENT)
    rsync(HERE / "fixtures/s7", D)
    subprocess.run(["dotnet", "new", "sln", "-n", "Shipping", "--format", "sln"], cwd=D, check=True, capture_output=True)
    subprocess.run(["dotnet", "sln", "Shipping.sln", "add", *[f"Shipping.{x}/Shipping.{x}.csproj" for x in ("Api", "Application", "Domain", "Infrastructure")]],
                   cwd=D, check=True, capture_output=True)

if SCN == "s1":  # add a broker, a publisher and a consumer
    with open(D / "Example/HayaEcomm.cs", "a") as f:
        f.write((HERE / "fixtures/s1/HayaEcomm.append.cs").read_text())
    with open(D / "Example.Worker/Worker.cs", "a") as f:
        f.write((HERE / "fixtures/s1/Worker.append.cs").read_text())
if SCN == "s3":  # a README that names owners, repos and tiers
    shutil.copy(HERE / "fixtures/s3/README.md", D / "README.md")

(D / ".gitignore").write_text("bin/\nobj/\nnode_modules/\n")
if SCN == "s4":
    tool = os.environ.get("HAYA_BUN", str(REPO / "src/Haya.Bun/dist/haya"))
    wrapper = f'#!/bin/sh\nexec "{tool}" "$@"\n'
elif os.environ.get("HAYA_TOOL_DLL"):
    wrapper = f'#!/bin/sh\nexec dotnet "{os.environ["HAYA_TOOL_DLL"]}" "$@"\n'
else:
    wrapper = f'#!/bin/sh\nexec dotnet run --project "{REPO}/src/Haya.Tool" -- "$@"\n'
(S / "bin/haya").write_text(wrapper)
os.chmod(S / "bin/haya", 0o755)
subprocess.run("git init -q . && git add -A >/dev/null 2>&1 && git -c user.name=eval -c user.email=eval@example.com commit -qm base",
               shell=True, cwd=D, check=True)
print(S)
