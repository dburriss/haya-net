This is a multi-repo sample of an online shop, one folder per system.

`haya query` answers questions about the architecture and the code from a prebuilt index. Use it before a change that crosses apps, and when you do not know where something is.
- `haya query find <terms>` ranked search of systems, apps and types (`--kind system|app|person|type`, `--system`, `--owner`, `--lifecycle`); with a filter the terms are optional, e.g. `haya query find --kind app --lifecycle deprecated`
- `haya query neighbours <id>` what an entity contains, references, inherits, depends on or collaborates with (`--direction in|out|both`, `--edges`, `--depth 1|2`)
- `haya query get <id>` details of one entity (`--full`)
- `haya query impact <id>` the apps and teams affected, directly or transitively, if an app goes down, each with the app it needs and why (`--through-events` also counts the apps that consume events an affected app publishes)
Ids look like `sys:ordering`, `app:ordering_checkout_api`, `t:Shop.Ordering.CheckoutApi.CheckoutApi`. Take them from `find` output. Then read the source for the exact code.
Run one command per call: pipes, `;`, `&&` and other shell commands are blocked, so do not add `| head`.
