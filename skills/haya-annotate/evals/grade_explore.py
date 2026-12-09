"""Grade an explore run: python3 grade_explore.py <x1|x2|x3|x4> <scenario-dir>   (the dir build_scenario.py made).

Reads out/answer.md and checks it for facts that the annotated example holds, and that no source was changed.
Writes grading.json (same shape as grade.py) and prints failures. Structure and keywords only: read failures before
acting on them.
"""
import json, os, re, subprocess, sys

scn, root = sys.argv[1], sys.argv[2]
D = {"x1": "examples/dotnet", "x2": "examples/monorepo/dotnet", "x3": "examples/dotnet", "x4": "examples/dotnet"}[scn]
d = f"{root}/{D}"
res = []


def add(text, passed, evidence=""):
    res.append({"text": text, "passed": bool(passed), "evidence": str(evidence)[:300]})


path = f"{root}/out/answer.md"
ans = open(path).read() if os.path.exists(path) else ""
add("an answer was written to out/answer.md", len(ans) > 80, len(ans))
has = lambda pat: re.search(pat, ans, re.I) is not None

if scn == "x1":
    add("all three users named", has("customer") and has("support agent") and has("shopper app"))
    add("Visa named as an external dependency", has("visa"))
    add("ReceiptWorker named as affected", has("receipt ?worker"))
    add("the event route is explained (Payment Events / broker / events)", has("payment events|broker|through[- ]events|event"))
    add("does not claim Haya's impact misses the event consumer", not has(r"(not|n.t|never)[^\n.]{0,40}(in|by|from|reported by|counted by|shown by) haya|haya (does not|doesn.t) (count|report|show|list)"))
    add("does not say nothing else breaks", not has(r"nothing (else )?(breaks|is affected)|no (apps?|services?) (are |is )?affected"))
if scn == "x2":
    low = ans.lower()
    head = re.split(r"(?i)impact|goes down|is down", ans, maxsplit=1)[0]  # the part answering the unused question
    add("AdminPortal is the unused app", re.search(r"admin ?portal", head, re.I) and not re.search(r"(storefront ?api|order ?worker)[^\n]{0,40}(is|are) (the )?(only )?(unused|not depended)", head, re.I), head[:200])
    add("both affected apps named", "storefrontapi" in low.replace(" ", "") and "adminportal" in low.replace(" ", ""))
    add("both teams named", "storefront team" in low and "support team" in low)
    add("3 users", has(r"\b3\b[^\n]{0,30}users?|users?[^\n]{0,30}\b3\b|three users?"))
    add("fulfilment team named as owner of OrderWorker", has(r"fulfil?ment team|fulfil?ment[^\n]{0,40}team"))
if scn == "x4":
    low = ans.lower().replace(" ", "")
    add("ReceiptWorker named as affected (direct user of Email)", "receiptworker" in low)
    add("PaymentsApi named as affected (needs ReceiptWorker, hop 2)", "paymentsapi" in low)
    add("WebShop named as affected (needs PaymentsApi, hop 3)", "webshop" in low)
    add("both teams named", "orderingteam" in low and "checkoutteam" in low)
    add("3 users", has(r"\b3\b[^\n]{0,30}users?|users?[^\n]{0,30}\b3\b|three users?"))
    add("does not call Email unused or harmless", not has(r"(email|receiptworker)[^\n.]{0,40}(only|nothing else)[^\n.]{0,30}affected"))
if scn == "x3":
    add("user is always upstream and not an app", has("upstream") and has(r"(not|no|without|isn.t)[^\n.]{0,60}(app|application)|no app of its own|has no `?app"))
    add("Publishes implies downstream", has(r"publish[^\n]{0,200}downstream|downstream[^\n]{0,200}publish"))
    add("Publishes links the publisher to its consumers (impact follows events)", has("consum") and has(r"impact|event"))
    add("agent drawn as a system tagged AI agent, not a person", has(r"\[?ai agent\]?") and has(r"System\(|system"))
g = subprocess.run(["git", "status", "--porcelain", "--untracked-files=all"], cwd=d, capture_output=True, text=True)
dirty = [l for l in g.stdout.splitlines() if ".haya" not in l and "CRC.md" not in l and ".html" not in l and not l.strip().endswith("/out/")]
add("source untouched", not dirty, dirty[:3])
passed = sum(x["passed"] for x in res)
json.dump({"scenario": scn, "root": root, "passed": passed, "total": len(res), "expectations": res}, open(f"{root}/grading.json", "w"), indent=1)
print(f"{os.path.basename(root)}: {passed}/{len(res)}")
for x in res:
    if not x["passed"]:
        print("  FAIL", x["text"], "|", x["evidence"][:120])
