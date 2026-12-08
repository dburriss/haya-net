This is a multi-repo sample of an online shop, one folder per system.

`haya` answers questions about the architecture and the code from a prebuilt cache. Use it before a change that crosses apps, and when you do not know where something is.
- `haya find <terms>` ranked search of systems, apps, owners and types (`--kind` app kind such as api|worker|database, `--system`, `--owner`, `--lifecycle`, `--tier`, `--tech`, `--app` for types)
- `haya app show <name>` details of one app: owner, description, responsibilities, links (also `haya system show`, `haya owner show`, `haya type show`)
- `haya app uses <name>` what the app depends on, `haya app used-by <name>` what depends on it (`--depth 1|2`)
- `haya app impact <name>` the apps and teams affected, directly or transitively, if the app goes down (`--through-events` also counts the apps that consume events an affected app publishes). Also on `haya system impact`.
- `haya app ls`, `haya system ls`, `haya owner ls` list what exists, with the same filters as `find`. Each app line ends with its direct links: `uses N` (what it depends on), `used-by N` (apps that depend on it), `users N` (people, mobile apps and agents, not apps). `haya app ls --unused` lists apps nothing depends on, `--no-uses` the apps that depend on nothing. Use these instead of running `app used-by` once per app.
Names are accepted as they are: `OrderService`, or `Ordering/OrderService` when two systems have the same app name. A name that does not resolve lists suggestions. Then read the source for the exact code.
Run one command per call: pipes, `;`, `&&` and other shell commands are blocked, so do not add `| head`.
