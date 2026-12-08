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

`system | app | owner | type` take `ls`, `show`, and `uses`, `used-by`, `impact` (apps/systems). `find <terms>` searches all.

App rows of `ls` and `find` end with `uses N used-by N users N`: direct links, distinct things at the other end, one hop.
`uses` counts apps and external services named only as a system, so `uses 1` does not mean it depends on another app;
`haya app uses <name>` shows what. `used-by` excludes users (people, mobile apps, agents), who are counted in `users`.
`haya app ls --unused` lists apps nothing depends on, `--no-uses` the apps that depend on nothing. Use these before
running `used-by` once per app.

```sh
haya app ls --ids                  # ids are app:<system>_<app>, e.g. app:payments_payments_api (types: t:Ns.Class)
haya app show PaymentsApi          # a name works; the noun fixes the kind
haya app show app:payments_payments_api   # full id (copy from --ids): use it when a name is ambiguous (exit code 2)
haya type ls --app PaymentsApi     # type ls needs --app or --system
haya app impact PaymentsApi --through-events   # what breaks if it is down
```

Also: `cache`, `config`, `mcp` (queries for agents over stdio), `completions`; `--include-references` reads referenced packages (C# only).
