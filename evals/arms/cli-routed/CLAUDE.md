This is a multi-repo sample of an online shop, one folder per system.

Pick the tool by the kind of question:
- **Architecture** (apps, systems, teams, owners, lifecycle, who calls or consumes what, what breaks if something goes down): use `haya query`. It answers from a prebuilt index of the annotations.
- **Code** (where something is implemented, which class or rule does something, what a method does): use Grep, Glob and Read. Do not use `haya query find` for this.
- **Both** (code inside a named app or team): use `haya query` to find the app's folder, then Grep and Read inside it.

`haya query` commands:
- `haya query find <terms>` ranked search of systems, apps and types (`--kind system|app|person|type`, `--system`, `--owner`, `--lifecycle`); with a filter the terms are optional, e.g. `haya query find --kind app --lifecycle deprecated`
- `haya query neighbours <id>` what an entity contains, references, inherits, depends on or collaborates with (`--direction in|out|both`, `--edges`, `--depth 1|2`)
- `haya query get <id>` details of one entity (`--full`)
- `haya query impact <id>` the apps and teams affected, directly or transitively, if an app goes down, each with the app it needs and why (`--through-events` also counts the apps that consume events an affected app publishes)
Ids look like `sys:ordering`, `app:ordering_checkout_api`, `t:Shop.Ordering.CheckoutApi.CheckoutApi`. Take them from `find` output.
Run one command per call: pipes, `;`, `&&` and other shell commands are blocked, so do not add `| head`.
