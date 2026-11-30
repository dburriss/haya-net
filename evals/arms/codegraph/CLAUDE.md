This is a multi-repo sample of an online shop, one folder per system.

`codegraph` answers questions about the code from a prebuilt index (a tree-sitter symbol and call graph with full-text search). Use it when you do not know where something is, or to follow calls and references across files and apps.
- `codegraph explore <query>` relevant symbols with their source and the call paths between them, in one shot
- `codegraph query <terms>` ranked symbol search (`--kind class|method|interface`, `--limit`)
- `codegraph callers <symbol>` and `codegraph callees <symbol>` who calls or references a symbol, and what it calls
- `codegraph impact <symbol>` the symbols and files affected if a symbol changes (`--depth`)
- `codegraph node <symbol>` one symbol's source with its callers and callees
It indexes C# symbols, calls, references and inheritance; comments and config files are not searched. Then read the source for the exact code.
Run one command per call: pipes, `;`, `&&` and other shell commands are blocked, so do not add `| head`.
