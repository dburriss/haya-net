# CLI

Always check `haya --help` and `haya <command> --help` for current flags. Full reference:
https://github.com/dburriss/haya-net/blob/main/docs/reference/cli.md (query commands: `cli-query.md`).

Input is a `.sln` (or a `haya describe` json/yaml file). TypeScript uses the Bun CLI, which takes a directory with a
`tsconfig.json` (or a tsconfig, or a describe file) and has the same commands, flags and cache, except: search is
lexical only, and there is no `mcp`, `completions` or `--include-references`. Pass arguments separately.

## Generate (write files)

| Command | Produces | Use it to |
| --- | --- | --- |
| `crc -c` / `-cc` | `CRC.md`, `-c` adds C4 level 1, `-cc` level 2 | Get the overview; first thing to run |
| `diagram -d <detail> -f <fmt>` | Mermaid or html explorer; detail `systems`, `apps`, `components`, `members` | Share a map or open the explorer |
| `describe -o out.json` | JSON/YAML model | Merge several repos into one system |
| `backstage` / `datadog` | Catalog entities | Publish to Backstage or Datadog |

## Explore (builds `.haya/cache` from the `.sln` (TS: `tsconfig.json`) in the cwd)

`system | app | owner | repo | type` take `ls`, `show`, and `uses`, `used-by`, `impact` (apps/systems). `find <terms>` searches all.

App rows of `ls` and `find` end with `uses N used-by N users N`: direct links, distinct things at the other end, one hop.
`uses` counts apps and external services named only as a system, so `uses 1` does not mean it depends on another app;
`haya app uses <name>` shows what. `used-by` excludes users (people, mobile apps, agents), who are counted in `users`.
`haya app ls --unused` lists apps nothing depends on, `--no-uses` the apps that depend on nothing. Use these before
running `used-by` once per app. `haya app ls --edges` (with the same filters) adds the names each app uses under its
row, so one call replaces `app uses` per app; MCP `find` takes `edges=true`.

```sh
haya app ls --sort density          # most complex apps first (keys: name density density-cc worst size types annotated; --asc/--desc; unmeasured last)
haya app ls --ids                  # ids are app:<system>_<app>, e.g. app:payments_payments_api (types: t:Ns.Class)
haya app show PaymentsApi          # a name works; the noun fixes the kind
haya app show app:payments_payments_api   # full id (copy from --ids): use it when a name is ambiguous (exit code 2)
haya type ls --app PaymentsApi     # type ls needs --app or --system
haya app impact PaymentsApi --through-events   # what breaks if it is down
```

## MCP (`haya mcp`, C# only)

`haya mcp` serves four read-only tools over stdio, answering from `.haya/cache` (built from the single `.sln` in the
folder on the first question; later questions are fast). Registered as `claude mcp add haya -- haya mcp` from the
project root, they appear as `mcp__haya__find|show|relations|impact`. When they are in your tool list, prefer them to
shelling out: each is the CLI command of the same name with arguments instead of flags.

| Tool | Does | Arguments |
| --- | --- | --- |
| `find` | search, or list when `terms` is blank or `*` | `terms`, `entity` (`system`/`app`/`owner`/`repo`/`type`), filters `system`, `owner`, `repo`, `tier`, `lifecycle`, `appKind`, `tech`, `app`, `tag`, `unused`, `noUses`, `edges`, `sort` (`density`, `worst`, `size`, ...), `descending`, `limit` |
| `show` | one thing in detail | `name`, `entity`, `full` |
| `relations` | what it uses / what uses it | `name`, `entity`, `direction` (`uses`/`used-by`/`both`), `depth` (1 or 2), `edges`, `expand` |
| `impact` | what is affected when an app or system is down, and which teams | `name`, `entity` (`app`/`system`), `throughEvents` |

Pass names as written; booleans as `true`/`false`. Errors are answers (`isError`) that say what to do: ambiguity lists
candidates to repeat with, an unknown name lists close ones. Lines such as `Resolved 'x' to ...` and `cache is older
than ...` come in the answer text. Details: `docs/reference/mcp-tools.md`.

Also: `cache`, `config`, `completions`; `--include-references` reads referenced packages (C# only).
