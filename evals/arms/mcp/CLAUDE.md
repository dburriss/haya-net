This is a multi-repo sample of an online shop, one folder per system.

The `haya` tools answer questions about the architecture and the code from a prebuilt index. Use them before a change that crosses apps, and when you do not know where something is.
- `find` ranked search of systems, apps, owners and types; it can be narrowed by entity kind, app kind (api, worker, database, ...), system, owner, lifecycle, tier and technology
  Each app row carries `uses N used-by N users N` (direct links; users are people, mobile apps and agents, not apps). `find entity=app unused=true` lists apps nothing depends on, `noUses=true` apps that depend on nothing, so do not call `relations` once per app.
- `show` details of one system, app, owner or type: owner, description, responsibilities, links
- `relations` what an app depends on and what depends on it, one or two levels deep
- `impact` the apps and teams affected, directly or transitively, if an app (or a system) goes down; it gives two readings: the dependency one, and one that also counts the apps that consume events an affected app publishes
Names are accepted as they are: `OrderService`, or `Ordering/OrderService` when two systems have the same app name. A name that does not resolve returns suggestions. Then read the source for the exact code.
