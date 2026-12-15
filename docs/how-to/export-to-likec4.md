# How to export to LikeC4

Use this to turn your annotations into a [LikeC4](https://likec4.dev) model: systems with their apps inside, users, and the relationships between them.

```bash
haya likec4 ./Example.sln                  # ./model.c4
haya likec4 -o docs/architecture.c4 ./Example.sln
```

The TypeScript tool takes the same command and flags and writes the same file.

## Split the file

`--layout split` writes `specification.c4`, `model.c4` and `views.c4` into a folder (`./likec4` by default, or the `-o` path). Use it when you hand-edit the views and keep the generated model beside them.

```bash
haya likec4 --layout split -o docs/likec4 ./Example.sln
```

## Keep one system

For a large model, `--system` keeps one system, its apps, and the elements directly connected to them. The neighbours appear inside their own system, without that system's other apps.

```bash
haya likec4 --system WebShop ./Example.sln
```

The name is matched ignoring case, against the system name or id. An unknown name is an error that lists the systems found.

## Sequence views per capability

Besides the system views, the model has a `capability_<slug>` view for each capability that has calls, drawn as a sequence diagram: the apps, systems and users that call in and what the capability calls, in the order the [site](../reference/site.md) shows. Each step is titled with the collaboration's label and the responsibilities it names, for example `Send receipt · Sends a receipt for each paid order`; events end ` (event)`. These steps come from collaborators that name their `Responsibilities`, so a capability whose collaborators name none has no view.

```
dynamic view capability_handles-order-processing {
  variant sequence
  title 'Handles order processing'
  ordering.receipt_worker -> email 'Send receipt · Sends a receipt for each paid order'
}
```

Open one in LikeC4 as below and pick the view named after the capability. The flow stops at 6 app hops, as on the site. With `--system`, only capabilities whose participants are all in the reduced model get a view.

The command now analyses at members detail to find these flows, so it is slower than before on a large codebase. There is no flag to turn the views off.

## Open it

```bash
npx likec4 start docs/likec4        # a folder, or the folder holding model.c4
```

LikeC4 reads every `.c4` file in the folder. The model has an `index` view, one `<system>_view` per system and one sequence view per capability (start with `npx likec4 start`). A system that has a description (the `System` attribute or the `systems` section of the configuration, see [Describe a system](configure-haya.md#describe-a-system)) has it as the `summary` of its element and as the `description` of its view, which is what the view's card in LikeC4 shows.

## Notes

- The file is generated: edit the annotations, then run the command again.
- Classes and members are not exported, only systems, apps, users and relationships. See [ADR040](../adr/ADR040-likec4-export.md).
- To always write elsewhere, set `output.path` in the [configuration](../reference/configuration.md). The command's own file or folder name is kept.
- Flags: see the [CLI reference](../reference/cli.md#likec4).
