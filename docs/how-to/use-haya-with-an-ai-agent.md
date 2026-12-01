# How to use Haya with an AI coding agent

`haya mcp` lets a coding agent ask about your architecture through four tools: `find`, `show`, `relations` and `impact`.
The agent asks one question at a time and gets a short answer, instead of reading whole files or a describe document. This
page sets it up in Claude Code. The server is **C# only** for now; `Haya.Bun` has no equivalent yet. The tools are listed in the
[MCP tools reference](../reference/mcp-tools.md).

You need `haya` on your PATH (`dotnet tool install --global Haya.Tool --prerelease`, see the
[C# tutorial](../tutorials/getting-started-csharp.md)) and a solution annotated with Haya attributes.

## 1. Register the server

From the project root, the folder that holds your `.sln`:

```sh
claude mcp add haya -- haya mcp
```

The server works in the folder it starts in, so start Claude Code from the project root. The tools then appear to the agent
as `mcp__haya__find`, `mcp__haya__show`, `mcp__haya__relations` and `mcp__haya__impact`.

## 2. Share it with the team

Commit a `.mcp.json` at the project root, so everyone who opens the repository gets the same server:

```json
{
  "mcpServers": {
    "haya": {
      "type": "stdio",
      "command": "haya",
      "args": ["mcp"]
    }
  }
}
```

Claude Code asks each person to approve a project server before it runs it. If `haya` is not on the PATH that Claude Code sees,
put its full path in `command`.

## 3. The first question builds the cache

The server answers from a cache in `.haya/cache`, relative to the folder it runs in. It does not analyse your source for each
question. When there is no cache yet, the first question builds one from the single `.sln` in that folder. The agent receives
the build lines in front of its answer:

```
Building cache for Example.sln ...
Cached 9 entities in 1.1 s
```

A build that runs longer than 45 seconds does not fail. The agent gets `Cache is building (started 50 s ago), retry in ~30 s`,
the build carries on in the background, and the next question gets the answer.

Add the cache to your `.gitignore`, since it is derived data:

```
.haya/cache/
```

## 4. Choose what is built

Without anything else, the server builds from the single `.sln` in the folder. If the folder has several solutions, or the
solution is elsewhere, say which one to use. Either set it in `.haya/config.json` and commit the file:

```json
{ "cache": { "inputs": ["src/Shop.sln"] } }
```

or pass it to the server (repeat `--input` for several solutions):

```sh
claude mcp add haya -- haya mcp --input src/Shop.sln
```

`--input` and `cache.inputs` are used only to build a cache that does not exist yet (or on the first question with `--refresh`).
`HAYA_CACHE__INPUTS` sets `cache.inputs` from the environment, as a comma-separated list.

To keep the cache somewhere other than `.haya/cache`, pass `--cache <dir>` to the server, or set `cache.path`. The directory
must be the one `haya cache build` writes to.

## 5. Keep the cache current

The cache is a snapshot of your code. When it falls behind, every answer ends with a line like this:

```
cache is older than Example.sln; run haya cache build
```

The answer is still given. To update, run `haya cache build` in a terminal. The running server notices the new `index.json` on
its next question and loads it, so there is no need to restart Claude Code.

To rebuild on the first question of every session instead, add `--refresh` to the server's arguments in `.mcp.json`:
`"args": ["mcp", "--refresh"]`. If you delete the cache while the server runs (`haya cache clear`), the next question builds it again.

## 6. Ask good questions

- **Use names, not ids.** Ask about `PaymentService`, the name you see in the code or in a `find` answer. Case does not matter.
  The answer's `Resolved 'X' to ...` line says when the name was matched loosely (a prefix, say) rather than exactly.
- **Qualify a name that is in two places.** Write `Billing/Gateway` for an app called `Gateway` in the `Billing` system. When a
  name is ambiguous, the answer lists the exact forms to repeat, with `name` and `entity` set.
- **Pick the kind when a name is also something else.** Set `entity` to `app`, `system`, `owner` or `type`.
- **Start with words, then narrow.** `find` with topic words (`payment`, `fraud`) finds candidates. `show` describes one of them,
  `relations` says what it uses and what uses it, and `impact` says what breaks when an app or system goes down.
- **Before a change, ask for `impact`.** It lists the dependent apps by hop and the teams that own them.
- **Read the completeness lines.** `Complete at depth 1: ...` says how much a `relations` answer covers, and `Complete: ...` on an
  `impact` answer gives the count for the other reading (dependency or events) too.

## Messages and what to do

| Message in an answer | Meaning | What to do |
| --- | --- | --- |
| `No cache and nothing to build one from. Run: haya cache build ...` | No cache, and no `--input`, `cache.inputs` or single `.sln` in the folder. | Start the server from the project root, or set `cache.inputs` or `--input`. |
| `No cache, and the current directory has several solutions (...)` | Several `.sln` files and nothing says which. | Set `cache.inputs` or pass `--input`. |
| `cache is older than X.sln; run haya cache build` | An input changed after the cache was built. The answer is still given. | Run `haya cache build`. |
| `Cache is building (started N s ago), retry in ~30 s` | The first build is still running. | Ask again in about 30 seconds. |
| `Cannot read ...index.json...` | The cache is unreadable, for example from an older version. | Run `haya cache clear`, then ask again to rebuild. |
| `haya mcp failed: ...` | An unexpected error. The server keeps running. | Report the message with the command you ran. |

Do not run `haya mcp` in a terminal to test it. It waits for JSON-RPC requests on stdin and prints nothing useful to a person. Use
`haya app ls` or `haya find` to check the cache, as in the [explore how-to](explore-architecture.md).
