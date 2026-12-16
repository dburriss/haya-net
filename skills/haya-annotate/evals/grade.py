"""Grade a finished eval run: python3 grade.py <s1|s2|s3|s4|s5|s6|s7> <scenario-dir>   (the dir build_scenario.py made).

Reruns `haya describe` on the annotated copy and checks it. Writes grading.json (text/passed/evidence per check) and
prints failures. Run it only after the agent has finished: some checks run explore commands, which build .haya/cache.
"""
import json, subprocess, sys, os, glob, re

scn, root = sys.argv[1], sys.argv[2]           # e.g. s1, .../it4/s1-skill
D = {"s1": "examples/dotnet", "s2": "examples/monorepo/dotnet", "s3": "examples/dotnet", "s4": "examples/typescript/example", "s5": "examples/inventory", "s6": "examples/orders", "s7": "examples/shipping"}[scn]
SLN = {"s1": "Example.sln", "s2": "Monorepo.sln", "s3": "Example.sln", "s4": ".", "s5": "Inventory.sln", "s6": "Orders.sln", "s7": "Shipping.sln"}[scn]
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
systems = []
if ok:
    doc = json.load(open(out))
    apps = doc.get("apps", [])
    systems = doc.get("systems", [])  # [System] declarations (describe 0.15, ADR041): name, description?, owner?, repository?
warn = [l for l in (r.stdout + r.stderr).splitlines() if re.search(r"warn|left out|error", l, re.I)]
add("no analyser warnings or errors", not warn, "; ".join(warn)[:250])

names = [a["app"]["name"] for a in apps]
own_systems = sorted({a["app"].get("system") for a in apps if a["app"].get("system")})
sysd = {s["name"].lower(): s for s in systems}
want = {"s1": 2, "s2": 3, "s3": 2, "s4": 2, "s5": 2, "s6": 2, "s7": 1}[scn]
add(f"at least {want} apps found", len(apps) >= want, names)
add("every app has a System", apps and all(a["app"].get("system") for a in apps), [(a["app"]["name"], a["app"].get("system")) for a in apps])
add("every system the apps belong to is described once with [System] (its own description)", own_systems and all(sysd.get(s.lower(), {}).get("description") for s in own_systems), [(s, sysd.get(s.lower(), {}).get("description", "")) for s in own_systems])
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
# Responsibilities link a call to a capability flow (ADR045): triggers name this app's responsibilities, downstream calls the called app's
allr = {r["description"].strip().lower() for a in apps for r in a.get("responsibilities", [])}
trig = [c for c in colls if c.get("user")]
down = [c for c in colls if c.get("direction") == "Downstream" and not c.get("user") and c.get("name", "").lower() in {n.lower() for n in names}]  # only calls into an analysed app can name its responsibilities
if scn != "s3":  # s3 declares no user, but its collaborators are still checked below
    add("every User names Responsibilities (the capabilities it triggers)", not trig or all(c.get("responsibilities") for c in trig), [(c["name"], c.get("responsibilities")) for c in trig if not c.get("responsibilities")])
if scn != "s5":  # s5's worker calls an endpoint the API has no responsibility for, so naming none is correct (never invent links)
    add("every downstream call into an analysed app names Responsibilities (the capabilities it uses)", not down or all(c.get("responsibilities") for c in down), [(c["name"], c.get("responsibilities")) for c in down if not c.get("responsibilities")])
add("every named responsibility is one an app declares", all(t.strip().lower() in allr for c in colls for t in c.get("responsibilities", [])), [(c["name"], t) for c in colls for t in c.get("responsibilities", []) if t.strip().lower() not in allr])

if scn not in ("s3", "s5"):
    add("no owners invented (nothing in the repo names one)", apps and not any(a["app"].get("owner") for a in apps), [(a["app"]["name"], a["app"].get("owner")) for a in apps])
    add("no system owner or repository invented", not any(s.get("owner") or s.get("repository") for s in systems), [(s["name"], s.get("owner"), s.get("repository")) for s in systems])
# git hygiene
if os.path.isdir(f"{d}/.haya"):
    g = subprocess.run(["git", "status", "--porcelain", "--untracked-files=all"], cwd=d, capture_output=True, text=True)
    leak = [l for l in g.stdout.splitlines() if ".haya" in l]
    add(".haya cache is gitignored", not leak, leak[:2])
else:
    add(".haya cache is gitignored", True, "no .haya present")

# deliverables
mds = glob.glob(f"{root}/out/*.md") + glob.glob(f"{d}/CRC.md")
# the agent may write the explorer anywhere in the scenario (out/, next to the solution, or a sibling out/ dir); skip generated sites, build output and the harness
htmls = [p for p in glob.glob(f"{root}/**/*.html", recursive=True) if not re.search(r"/(site|bin|obj|node_modules|\.haya)/", p.replace(f"{root}/bin/", "/bin/")) and not p.startswith(f"{root}/bin/")]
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
    inv = next((s for s in systems if s["name"].lower() == (api.get("system") or "").lower()), {})
    add("the system's owner and repository come from the README (Warehouse Team, org/inventory)", inv.get("owner") == "Warehouse Team" and "org/inventory" in inv.get("repository", ""), inv)
    add("a system we do not own (Pricing) is not given an invented owner", not any("pricing" in s["name"].lower() and s.get("owner") for s in systems), [s for s in systems if "pricing" in s["name"].lower()])
    add("the Pricing service is a collaborator in its own system", any("pricing" in c["name"].lower() and c.get("system") and c.get("system") != api.get("system") for c in colls), [(c["name"], c.get("system")) for c in colls if "pricing" in c["name"].lower()])
    add("the database is modelled", any(re.search("postgres|inventory-db|database", c["name"].lower()) for c in colls) or any(a["app"].get("kind") == "Database" for a in apps), [c["name"] for c in colls])
    add("the Kafka topic is modelled", any(re.search("kafka|topic|queue|feed|supplier", c["name"].lower()) for c in colls) or any(a["app"].get("kind") == "Queue" for a in apps), [c["name"] for c in colls])
    i = run(["app", "impact", api.get("name", "InventoryApi")])
    add("impact on the API lists the sync worker", re.search("sync|supplier|worker", i.stdout, re.I), i.stdout[:200])

if scn == "s6":
    # Placement: which class carries which attribute. Read from the source; `describe` reports the class for most attributes
    # but not Important or an assembly-level App.
    ATTR = r"(?:\[(?:assembly:\s*)?\w+(?:\((?:.|\n)*?\))?\]\s*)+"
    onclass = {}  # class name -> set of attribute names
    for p in glob.glob(f"{d}/**/*.cs", recursive=True):
        if "/obj/" in p or "/bin/" in p:
            continue
        for m in re.finditer(r"(" + ATTR + r")(?:(?:public|internal|sealed|static|partial|abstract)\s+)*(?:class|record)\s+(\w+)", open(p).read()):
            onclass.setdefault(m.group(2), set()).update(re.findall(r"\[(?!assembly:)(\w+)", m.group(1)))
    has_on = lambda cls, attr: attr in onclass.get(cls, set())
    wiring = [c for c in onclass if c in ("Startup", "Program")]
    bad = [(c, sorted(onclass[c] - {"App", "System"})) for c in wiring if onclass[c] - {"App", "System"}]  # [System] belongs on an app's entry point
    add("Program/Startup carry no Collaborator, Responsibility, User or Important", not bad, bad)
    # the same, as describe sees it: no component named Startup or Program holds a collaborator or responsibility
    comp = [x.get("componentName") for a in apps for x in a.get("collaborators", []) + a.get("responsibilities", [])]
    add("describe places nothing on a Startup or Program class", not [c for c in comp if c in ("Startup", "Program")], [c for c in comp if c in ("Startup", "Program")])
    app_on = [c for c in onclass if "App" in onclass[c]]
    add("any class-level App is on a Program or Startup class", all(c in ("Program", "Startup") for c in app_on), app_on)
    api = next((a for a in apps if "api" in a["app"]["name"].lower()), {})
    wrk = next((a for a in apps if "worker" in a["app"]["name"].lower()), {})
    add("the API and the worker are separate apps", api and wrk, names)
    cp = lambda a: {x.get("componentName") for x in a.get("collaborators", [])}
    add("outbound collaborators sit on their clients (PaymentsClient, WarehouseClient, NotificationsClient)",
        {"PaymentsClient", "WarehouseClient"} <= cp(api) and "NotificationsClient" in cp(wrk), (cp(api), cp(wrk)))
    add("the payments queue consumer is on PaymentSettledHandler", "PaymentSettledHandler" in cp(wrk), cp(wrk))
    CLS = re.compile(r"Controller|Client|Service|Handler|Store|Repository|Gateway|Consumer|Publisher")
    add("collaborators sit only on Controller/Client/Service/Handler/Store-like classes", not [c for c in cp(api) | cp(wrk) if c and not CLS.search(c)], [c for c in cp(api) | cp(wrk) if c and not CLS.search(c)])
    uc = [x.get("componentName") for x in api.get("responsibilities", [])], [x.get("componentName") for x in wrk.get("responsibilities", [])]
    add("Responsibility is on the orchestrating use cases (PlaceOrderUseCase under the API, ConfirmOrderUseCase under the worker)",
        "PlaceOrderUseCase" in uc[0] and "ConfirmOrderUseCase" in uc[1], uc)
    thin = [c for c in ("OrdersController", "PaymentSettledHandler") if has_on(c, "Responsibility")]
    add("no Responsibility on the thin controller or message handler", not thin, thin)
    usr = [x.get("componentName") for a in apps for x in a.get("collaborators", []) if x.get("user")]
    add("every User sits on the controller where callers enter", usr and all(c == "OrdersController" for c in usr), usr)
    add("the pricing rule carries Important", has_on("OrderPricing", "Important"), sorted(onclass.get("OrderPricing", [])))
    add("shared Core classes name their app (PlaceOrderUseCase and ConfirmOrderUseCase are not left out)",
        len(api.get("responsibilities", [])) >= 1 and len(wrk.get("responsibilities", [])) >= 1, "")

if scn == "s7":
    # Every attribute has several plausible classes. Each placement is scored: optimal 1, acceptable 0.5, wrong 0.
    # Optimal = the class that does the thing; acceptable = defensible by the naming rule (Controller/Client/Service/
    # Handler for collaborators, an edge for users) but not the best home; anything else is wrong.
    onclass = {}
    for p in glob.glob(f"{d}/**/*.cs", recursive=True):
        if "/obj/" in p or "/bin/" in p:
            continue
        for m in re.finditer(r"((?:\[(?:assembly:\s*)?\w+(?:\((?:.|\n)*?\))?\]\s*)+)(?:(?:public|internal|sealed|static|partial|abstract)\s+)*(?:class|record)\s+(\w+)", open(p).read()):
            onclass.setdefault(m.group(2), set()).update(re.findall(r"\[(?!assembly:)(\w+)", m.group(1)))
    where = lambda attr: sorted(c for c, a in onclass.items() if attr in a)
    WIRING = {"Startup", "Program", "InfrastructureModule"}
    CALLERS = {"CarrierApiClient", "PostgresShipmentStore", "KafkaShipmentEvents", "AddressLookupService", "ShipmentStatusHandler"}
    EDGE = re.compile(r"Controller|Client|Service|Handler|Store|Repository|Gateway|Consumer|Publisher|Events")
    OPT = {  # attribute -> classes that are optimal; acceptable is derived per attribute below
        "Responsibility": {"CreateShipmentUseCase", "UpdateShipmentStatusUseCase", "RatesController"},
        "User": {"ShipmentsController"}, "Important": {"CarrierSelectionPolicy"},
    }
    def score(attr, classes, optimal, acceptable=()):
        return [(c, 1 if c in optimal else 0.5 if c in acceptable else 0) for c in classes]
    cn = lambda x: x.get("componentName")
    allc = [(c.get("name", ""), cn(c), c) for c in colls if c not in users]
    # Collaborators: score each outbound one by the class carrying it
    def where_collab(pat):
        return sorted({cn(c) for n, _, c in allc if re.search(pat, n + " " + (c.get("system") or ""), re.I)} - {None})
    # fat RatesController really does the carrier and address calls only via ports, so it is not optimal for them
    COLL = [("ParcelCo carrier", "parcel|carrier", {"CarrierApiClient"}),
            ("shipping-db database", "postgres|database|shipping-db|store", {"PostgresShipmentStore"}),
            ("shipment-events topic (publish)", "shipment-events", {"KafkaShipmentEvents"}),
            ("carrier status topic (consume)", "status", {"ShipmentStatusHandler"}),
            ("Postcode service", "postcode|address", {"AddressLookupService"})]
    parts = []
    for label, pat, opt in COLL:
        cs = where_collab(pat)
        sc = [x[1] for x in score("Collaborator", cs, opt, [c for c in cs if EDGE.search(c) and c not in WIRING])]
        v = max(sc) if sc else 0
        parts.append(v)
        add(f"Collaborator for {label} sits on {'/'.join(sorted(opt))} (optimal) or another Controller/Client/Service/Handler (acceptable)", v > 0, f"{cs} score={v}")
    add("no Collaborator, Responsibility, User or Important on Startup, Program or the DI module", not [c for c in onclass if c in WIRING and onclass[c] - {"App"}], {c: sorted(onclass[c]) for c in WIRING if c in onclass})
    app_on = [c for c in onclass if "App" in onclass[c]]
    add("any class-level App is on Program or Startup", all(c in ("Program", "Startup") for c in app_on), app_on)
    resp = where("Responsibility")
    for c in sorted(OPT["Responsibility"]):
        add(f"Responsibility is on {c}", c in resp, resp)
    thin = [c for c in ("ShipmentsController", "ShipmentStatusHandler") if c in resp]
    add("no Responsibility on the thin ShipmentsController or ShipmentStatusHandler", not thin, thin)
    add("ShipmentService (a pass-through facade) does not take the Responsibility instead of the use case", not ("ShipmentService" in resp and "CreateShipmentUseCase" not in resp), resp)
    usr = sorted({cn(c) for c in users})
    add("every User sits on a controller, ShipmentsController being the best home", usr and all(re.search("Controller", c or "") for c in usr), usr)
    add("the warehouse operator User sits on ShipmentsController", any(cn(c) == "ShipmentsController" for c in users), usr)
    imp = where("Important")
    add("Important is on CarrierSelectionPolicy", "CarrierSelectionPolicy" in imp, imp)
    add("Important is used sparingly (at most 3 classes) and not on the plain validator", len(imp) <= 3 and "ShippingAddressValidator" not in imp, imp)
    add("library classes in the shared layers are attached to the app (they appear in describe)", all(
        any(cn(x) == c for a in apps for x in a.get("responsibilities", [])) for c in ("CreateShipmentUseCase", "UpdateShipmentStatusUseCase")), "")
    add("placement score: every collaborator on its optimal class", all(v == 1 for v in parts), parts)

passed = sum(x["passed"] for x in res)
json.dump({"scenario": scn, "root": root, "passed": passed, "total": len(res), "expectations": res}, open(f"{root}/grading.json", "w"), indent=1)
print(f"{os.path.basename(root)}: {passed}/{len(res)}")
for x in res:
    if not x["passed"]:
        print("  FAIL", x["text"], "|", x["evidence"][:120])
