# How agents used `haya query`, and what that means for the CLI and the MCP server

Status: notes from the PoC eval transcripts. Companion to [agent-code-context-results.md](agent-code-context-results.md) and
[haya-query-cli-design.md](haya-query-cli-design.md).

Source: raw transcripts in `evals/results/cli-v3-{haiku,sonnet,opus}/raw/`. Sample per task is 1 to 3 runs, so the
sequences below show the typical path. I have not counted how often each variant occurs beyond the totals in the table.

## The tools agents used

| Tool | What the agent asks it | Sonnet calls | Haiku calls |
| --- | --- | ---: | ---: |
| `haya find` | "What is this called, and what is its id?" | 118 | 129 |
| `haya neighbours` | "Who calls or uses this?" | 34 | 125 |
| `haya impact` | "What breaks if this goes down?" | 31 | 54 |
| `haya get` | "Who owns it, and what does it do?" | 12 | 21 |
| `Grep` and `Read` | code questions and fallbacks | 48 and 62 | 108 and 124 |

`find` was the first call in 116 of 123 Sonnet runs, 106 of 123 Haiku runs, and all 16 Opus runs. It is the entry point,
because every other command needs an id.

## Sequences, with the question asked

**1. Ownership lookup: `find` then `get`** (S01, "Which team owns the app that scores orders for fraud risk, and what is
that app called?")

```
haya find fraud risk score  ->  haya get app:billing_fraud_check
```

Haiku and Opus add `get app:billing_fraud_model --full`, to check the neighbouring app.

**2. Direct callers: `find` then `neighbours --direction in`** (S04, "Which apps call OrderService directly?")

```
haya find OrderService  ->  haya neighbours app:ordering_order_service --direction in --edges collaborates
```

**3. Blast radius: `find` then `impact`** (S23, "If OrderService goes down, how many unique applications and teams are
affected?", counting event consumers)

```
Sonnet, Opus:  haya find OrderService  ->  haya impact app:ordering_order_service --through-events
Haiku:         the same, then about 20 more calls: neighbours on each affected app, impact again on each
```

A single `impact` answers it. Haiku does not trust the first answer and re-walks the graph app by app.

**4. Filter lookup: one `find` with filters** (S16, "Which apps in the shop are marked as deprecated?")

```
haya find --kind app --lifecycle deprecated
```

Before `--lifecycle` existed, Haiku called `get` on apps one at a time, averaging 12 calls.

**5. Code location: `find`, then fall back to `Grep` and `Read`** (L02, "Which code rejects a request to cancel an order
that has already been dispatched, and where is the rule it checks?")

```
haya find cancel order dispatched  ->  Grep  ->  Read  ->  Read
```

The index does not help much on code questions. The agent uses `find` first, then grep and read as usual.

## Patterns

- **Ids block everything.** Every second step takes an id such as `app:ordering_order_service`, obtained from the previous
  `find`. Names resolved directly would remove that call.
- **Cost tracks call count, not output size.** Blast-radius cost fell when `impact` started saying why an app is affected
  (results doc, finding 8).
- **Weaker models misuse the surface.** Haiku passes `--edges calls` (the valid kind is `collaborates`), calls `find`
  with no terms, and re-verifies answers by repeating the walk.

## Improvements, by audience

### MCP server (agents: minimal calls and tokens)

- **Accept names everywhere.** `impact("OrderService")` with margin-based resolution removes the `find` step. Test it with
  the strict versus fuzzy arms in the design doc.
- **Small tool set** (`find`, `get`, `impact`, `neighbours`) with typed schemas. That removes flag misuse and the Bash tool
  definition's roughly 1.5K tokens per turn (results doc, finding 8).
- **Answers that say they are complete**, such as "N apps, N teams, complete under the dependency reading, events
  included". This may stop Haiku's re-walks. Untested.
- **Structured candidates on ambiguity**, and an in-band `Resolved X to Y` line.
- **Filters in `find`:** keep `--lifecycle` and add tier and kind. They turned S16 from 48 calls to 1.

### CLI (humans: completeness and exploration)

- **Complete answers over compact ones:** owner, description, links in and out, and responsibilities in `show`.
- **Browsing:** `ls` for "what exists", so humans do not need `find --kind app`.
- **Paths:** `uses` and `used-by` trees to depth 2, and `impact` listing the path to each affected app. Agents rarely need
  the path. Humans need it to trust the answer.
- **Pagination and "N more":** fine for humans, wasted on agents.
- **Completion and fuzzy suggestions:** typing names is a human cost. Agents see ids.

## What to build

The two surfaces share the core (`Haya.Core/Index.fs` and the new resolver) and diverge on defaults:

- **CLI default:** the complete, explained answer, with "why" and paths.
- **MCP default:** the smallest sufficient answer, with in-band resolution and a completeness statement.

The evals measure the agent side only, so the MCP spike is where to iterate. The CLI needs real use on a real codebase.
