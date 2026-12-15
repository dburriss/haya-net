# Configuration reference

Settings that would otherwise be repeated on every command line. Both CLIs (`Haya.Tool` and `Haya.Bun`) read the same
configuration and the same sources, through the shared `Haya.Core`. See [Configure Haya](../how-to/configure-haya.md) for
how to use it and [ADR020](../adr/ADR020-layered-config.md) for why it is built this way.

## Sources and precedence

Highest wins. Each setting is resolved on its own, so a local file can change one setting and leave the rest to the global file.

| # | Source | Where |
| --- | --- | --- |
| 1 | Command line flag | `-o`, `-f`, `-d`, `-c`, `--include-references`, ... |
| 2 | Environment variable | `HAYA_<SECTION>__<KEY>`, for example `HAYA_OUTPUT__PATH` |
| 3 | Local file | The nearest `.haya/config.json`, looking in the current directory and then its parents |
| 4 | Global file | `haya/config.json` in the OS config directory (below) |
| 5 | Built-in default | As listed in the [CLI reference](cli.md) |

The OS config directory is `~/Library/Application Support` on macOS, `%APPDATA%` on Windows, and `$XDG_CONFIG_HOME` or
`~/.config` elsewhere. Set `HAYA_CONFIG_DIR` to use `$HAYA_CONFIG_DIR/config.json` as the global file instead (used by the
parity check and handy in CI).

## File format

JSON, with one section per area. Language- or tool-specific settings live in a section named for it (`dotnet`).
A setting the other CLI does not use is ignored there without a warning. An unknown key is a warning, a wrong type or value is an error
that names the file.

```json
{
  "dotnet": { "references": { "include": true, "assemblies": ["MyCo.*"] } },
  "output": { "path": "docs/haya", "formats": ["yaml"] },
  "repository": { "baseUrl": "https://git.example.com", "default": "org/orders" },
  "crc": { "diagram": "apps" },
  "diagram": { "format": "html", "detail": "components" },
  "viewer": { "detail": "apps", "complexity": { "systems": [7, 9, 13, 20], "links": [3, 4, 6, 9] } }
}
```

Environment variable names are `HAYA_`, then the key in upper case with `.` written as `__`: `viewer.complexity.systems` is
`HAYA_VIEWER__COMPLEXITY__SYSTEMS`. Lists and the four numbers are comma-separated (`7,9,13,20`). A whole-number setting (`completion.max`) is one number.

## Settings

| Key | Values | Meaning |
| --- | --- | --- |
| `dotnet.references.include` | `true`, `false` | Same as `--include-references` (`Haya.Tool` only). The flag can only turn it on |
| `dotnet.references.assemblies` | list of globs | Same as `--include-assembly`; joined with the flags (`Haya.Tool` only) |
| `output.path` | directory | Where commands write by default. Each command keeps its own file name in it. Missing directories are created |
| `output.formats` | list | Default formats. The first one a command accepts is used (`yaml` for `describe`, `backstage`, `datadog`; `html` for `diagram`) |
| `crc.diagram` | `none`, `systems`, `apps` | C4 diagrams in the CRC document: `systems` is Level 1 (`-c`), `apps` is Level 2 (`-cc`). Uses the `--detail` names |
| `crc.output` | file | Output file of `crc`. Beats `output.path` |
| `diagram.detail`, `describe.detail` | as `--detail` | Default detail (`describe` has no `systems`) |
| `diagram.format` | `mermaid`, `html` | Default `-f` of `diagram`. Beats `output.formats` |
| `describe.format`, `backstage.format`, `datadog.format` | `json`, `yaml` | Default `-f`. Beats `output.formats` |
| `diagram.output`, `describe.output`, `backstage.output`, `datadog.output`, `likec4.output` | file (a folder for `likec4 --layout split`) | Output file of the command. Beats `output.path` |
| `site.output` | directory | Output folder of `site generate`. Beats `output.path` (which gives `<output.path>/site`) |
| `cache.path` | directory | Directory of the agent query cache built by `haya cache build` (default `.haya/cache`) |
| `cache.inputs` | list | Solutions or describe files `haya cache build` reads when none are given |
| `repository.baseUrl` | `http(s)` URL | Where repositories live (default `https://github.com`). A repository written as a slug (`owner/name`) becomes `<baseUrl>/owner/name`. Give the host, plus the install prefix of a self-hosted server (`https://example.com/git`); never the owner. A trailing `/` is trimmed. Anything that is not an `http(s)` URL is an error |
| `repository.default` | `owner/name` slug or `http(s)` URL | The repository of an app whose `App` names none. An app's own `Repository` wins. Never applied to collaborators, whose `Repository` describes another app |
| `completion.max` | whole number, 0 or more | Shell completion offers names only when at most this many match what was typed (default `20`; `0` means no cap). An invalid value is read as `20`. See [Enable shell completion](../how-to/enable-shell-completion.md) |
| `viewer.detail` | `systems`, `apps`, `components`, `members` | How deep the html explorer opens when its address has no view of its own: `systems` collapsed, `apps` every app shown, `components` and `members` also every app opened into its classes (there are classes only if `diagram.detail` includes them) |
| `viewer.complexity.systems` | four ascending numbers | The stops of the colour ramp for a system's border: apps + relationships. See [Complexity colours](../explanation/complexity-colours.md) |
| `viewer.complexity.links` | four ascending numbers | The stops of the colour ramp for a line between two systems: relationships |

### Systems

A `systems` section describes systems, for those the code does not annotate or to keep the text out of it ([ADR041](../adr/ADR041-system-description.md)). It is keyed by
system name (compared ignoring case), each with the optional fields `description`, `owner` and `repository` (an `owner/name` slug or an `http(s)` URL):

```json
{ "systems": { "Analytics": { "description": "Turns events into dashboards", "owner": "Data team", "repository": "org/analytics" } } }
```

`haya config set systems.Analytics.description "Turns events into dashboards"` writes it (the name is what lies between the first and the last dot, so
`systems.Acme.Pay.owner` is the system `Acme.Pay`). A name holds spaces and dots, so this section has no environment variables. It is layered per system and field like every
setting: a local file beats the global one. It is applied when the apps are built, so a describe file holds the result. The `System` attribute wins per field and the
configuration fills what it leaves empty, with no warning. A system that nothing in the analysis uses is ignored. Order of the repository of an app: its own `Repository`, then its
system's, then `repository.default`.

### Repository resolution

`repository.baseUrl` and `repository.default` are applied when the apps are built, before describe files are merged or written, so a describe
file holds a full URL for every app that has a repository and renders the same on a machine without your config. They are independent:
the base URL works without a default, and the default works on `github.com` without a base URL. Order for an app: its own `Repository`, then
that of its [system](#systems), then `repository.default`, else none. A slug is expanded against the base URL; a value that is already a URL, or is not a slug, is kept as written.
The join is literal: if the owner of a slug equals the last path segment of the base (`https://github.com/dburriss` with `dburriss/haya-net`),
a warning says `repository.baseUrl should not include the owner`, and nothing is rewritten. Environment variables:
`HAYA_REPOSITORY__BASEURL` and `HAYA_REPOSITORY__DEFAULT`. Decision: [ADR037](../adr/ADR037-repository-base-url.md).

Describe files written before [version 0.12](describe-format.md) keep their slugs; the site still reads those against `github.com`. Changing
either setting affects describe files and caches built from then on: the cache stores the resolved URL, so after a change rebuild it with
`haya cache build` (or `--refresh` on a query or `site` command; see [cli-query](cli-query.md#cache)).

The viewer settings are embedded in the page as the optional `viewer` object of the [graph format](graph-format.md).

## `haya config`

| Command | Does |
| --- | --- |
| `haya config list [--show-origin]` | The effective settings, with the file or variable each came from |
| `haya config get <key> [--local\|--global]` | The effective value, or that file's value. Exit code `1` when unset |
| `haya config set <key> <value> [--local\|--global]` | Validates and writes the value. Default is the nearest local file (a new `.haya/config.json` in the current directory) |
| `haya config unset <key> [--local\|--global]` | Removes the value from a file |

`set` rewrites the file as indented JSON, keeping the other settings. Comments are not kept.
