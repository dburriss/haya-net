"""Grade a finished eval run: python3 grade.py <s1|s2|s3|s4|s5> <scenario-dir>   (the dir build_scenario.py made).

Reruns `haya describe` on the annotated copy and checks it. Writes grading.json (text/passed/evidence per check) and
prints failures. Run it only after the agent has finished: some checks run explore commands, which build .haya/cache.
"""
import json, subprocess, sys, os, glob, re

scn, root = sys.argv[1], sys.argv[2]           # e.g. s1, .../it4/s1-skill
D = {"s1": "examples/dotnet", "s2": "examples/monorepo/dotnet", "s3": "examples/dotnet", "s4": "examples/typescript/example", "s5": "examples/inventory"}[scn]
SLN = {"s1": "Example.sln", "s2": "Monorepo.sln", "s3": "Example.sln", "s4": ".", "s5": "Inventory.sln"}[scn]
d = f"{root}/{D}"
haya = f"{root}/bin/haya"
res = []


def add(text, passed, evidence=""):
    res.append({"text": text, "passed": bool(passed), "evidence": str(evidence)[:300]})


def run(args):
    return subprocess.run([haya] + args, cwd=d, capture_output=True, text=True, timeout=300)


out = f"{root}/grade-describe.json"
r = run(["describe", "-o", out, SLN])
ok = r.returncode == 0 and os.path.exists(out)
add("describe runs on the result without error", ok, (r.stderr or r.stdout)[-200:])
apps = []
if ok:
    apps = json.load(open(out)).get("apps", [])
warn = [l for l in (r.stdout + r.stderr).splitlines() if re.search(r"warn|left out|error", l, re.I)]
add("no analyser warnings or errors", not warn, "; ".join(warn)[:250])

names = [a["app"]["name"] for a in apps]
want = {"s1": 2, "s2": 3, "s3": 2, "s4": 2, "s5": 2}[scn]
add(f"at least {want} apps found", len(apps) >= want, names)
add("every app has a System", apps and all(a["app"].get("system") for a in apps), [(a["app"]["name"], a["app"].get("system")) for a in apps])
add("every app has a Description", apps and all(a["app"].get("description") for a in apps), "")
add("every app has Technology", apps and all(a["app"].get("tech") for a in apps), "")
add("every app has a Kind", apps and all(a["app"].get("kind") for a in apps), [(a["app"]["name"], a["app"].get("kind")) for a in apps])
nonq = [a for a in apps if a["app"].get("kind") != "Queue"]
add("every non-queue app has a Responsibility", nonq and all(a.get("responsibilities") for a in nonq), [(a["app"]["name"], len(a.get("responsibilities", []))) for a in nonq])
colls = [c for a in apps for c in a.get("collaborators", [])]
users = [c for c in colls if c.get("kind") in ("Person", "Agent", "MobileApp")]
ext = [c for c in colls if c.get("relationship") == "External" and c not in users]
if scn != "s3":  # s3's README names no user, so declaring none is correct (never invent facts)
    add("at least one User is declared", users, [u["name"] for u in users])
add("every external collaborator names its System", ext and all(c.get("system") for c in ext) or not ext, [(c["name"], c.get("system")) for c in ext])
add("every collaborator has a DataDescription or Description", colls and all(c.get("dataDescription") or c.get("description") for c in colls), "")

if scn not in ("s3", "s5"):
    add("no owners invented (nothing in the repo names one)", apps and not any(a["app"].get("owner") for a in apps), [(a["app"]["name"], a["app"].get("owner")) for a in apps])
# git hygiene
if os.path.isdir(f"{d}/.haya"):
    g = subprocess.run(["git", "status", "--porcelain", "--untracked-files=all"], cwd=d, capture_output=True, text=True)
    leak = [l for l in g.stdout.splitlines() if ".haya" in l]
    add(".haya cache is gitignored", not leak, leak[:2])
else:
    add(".haya cache is gitignored", True, "no .haya present")

# deliverables
mds = glob.glob(f"{root}/out/*.md") + glob.glob(f"{d}/CRC.md")
htmls = glob.glob(f"{root}/out/*.html") + glob.glob(f"{d}/*.html")
add("a CRC markdown was generated", mds, mds)
add("an html explorer was generated", htmls, htmls)

# scenario specific
if scn == "s1":
    inter = sorted(c.get("interaction", "") for a in apps for c in a.get("collaborators", []) if c.get("interaction"))
    add("the publisher is marked Publishes and the consumer Consumes", "Consumes" in inter and "Publishes" in inter, inter)
    i = run(["app", "impact", "PaymentsApi", "--through-events"])
    add("impact --through-events lists the receipt worker", "ReceiptWorker" in i.stdout, i.stdout[:250])
if scn == "s2":
    low = [n.lower() for n in names]
    add("storefront, admin and fulfilment are separate apps", all(any(k in n for n in low) for k in ("storefront", "admin", "order")), names)
if scn == "s3":
    by = {a["app"]["name"].lower(): a["app"] for a in apps}
    pay = next((v for k, v in by.items() if "payment" in k), {})
    rec = next((v for k, v in by.items() if "receipt" in k), {})
    add("owners come from the README (Ordering Team)", pay.get("owner") == "Ordering Team" and rec.get("owner") == "Ordering Team", (pay.get("owner"), rec.get("owner")))
    add("repositories come from the README", "payment-api" in pay.get("repository", "") and "receipt-worker" in rec.get("repository", ""), (pay.get("repository"), rec.get("repository")))
    add("tiers come from the README (1 and 2)", pay.get("tier") == "1" and rec.get("tier") == "2", (pay.get("tier"), rec.get("tier")))
    co = {c["name"].lower(): c for c in colls}
    ck = next((c for k, c in co.items() if "checkout" in k), {})
    add("Checkout collaborator has its team and repository", ck.get("owner") == "Checkout Team" and "checkout-api" in ck.get("repository", ""), (ck.get("owner"), ck.get("repository")))

if scn == "s5":
    by = {a["app"]["name"].lower(): a["app"] for a in apps}
    api = next((v for k, v in by.items() if "api" in k), {})
    syn = next((v for k, v in by.items() if "sync" in k or "supplier" in k or "worker" in k), {})
    add("inventory API and sync worker are separate apps", api and syn and api is not syn, list(by))
    add("owners come from the README (Warehouse Team)", api.get("owner") == "Warehouse Team" and syn.get("owner") == "Warehouse Team", (api.get("owner"), syn.get("owner")))
    add("repository and tiers come from the README", "org/inventory" in api.get("repository", "") and api.get("tier") == "2" and syn.get("tier") == "3", (api.get("repository"), api.get("tier"), syn.get("tier")))
    add("the Pricing service is a collaborator in its own system", any("pricing" in c["name"].lower() and c.get("system") and c.get("system") != api.get("system") for c in colls), [(c["name"], c.get("system")) for c in colls if "pricing" in c["name"].lower()])
    add("the database is modelled", any(re.search("postgres|inventory-db|database", c["name"].lower()) for c in colls) or any(a["app"].get("kind") == "Database" for a in apps), [c["name"] for c in colls])
    add("the Kafka topic is modelled", any(re.search("kafka|topic|queue|feed|supplier", c["name"].lower()) for c in colls) or any(a["app"].get("kind") == "Queue" for a in apps), [c["name"] for c in colls])
    i = run(["app", "impact", api.get("name", "InventoryApi")])
    add("impact on the API lists the sync worker", re.search("sync|supplier|worker", i.stdout, re.I), i.stdout[:200])
passed = sum(x["passed"] for x in res)
json.dump({"scenario": scn, "root": root, "passed": passed, "total": len(res), "expectations": res}, open(f"{root}/grading.json", "w"), indent=1)
print(f"{os.path.basename(root)}: {passed}/{len(res)}")
for x in res:
    if not x["passed"]:
        print("  FAIL", x["text"], "|", x["evidence"][:120])
