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

## Open it

```bash
npx likec4 start docs/likec4        # a folder, or the folder holding model.c4
```

LikeC4 reads every `.c4` file in the folder. The model has an `index` view and one `<system>_view` per system. A system that has a description (the `System` attribute or the `systems` section of the configuration, see [Describe a system](configure-haya.md#describe-a-system)) has it as the `summary` of its element and as the `description` of its view, which is what the view's card in LikeC4 shows.

## Notes

- The file is generated: edit the annotations, then run the command again.
- Classes and members are not exported, only systems, apps, users and relationships. See [ADR040](../adr/ADR040-likec4-export.md).
- To always write elsewhere, set `output.path` in the [configuration](../reference/configuration.md). The command's own file or folder name is kept.
- Flags: see the [CLI reference](../reference/cli.md#likec4).
