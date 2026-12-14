# How to explore the system graph

Use this when the level 2 Mermaid diagram has become too big to read. It writes one HTML page that starts small and
lets you open up the parts you care about. It assumes you have [annotated a project](../tutorials/getting-started-csharp.md).

## Generate the page

```bash
haya diagram -f html -o system.html ./Example.sln
```

The default output is `./diagram.html`. For TypeScript, use the Bun CLI with a `tsconfig.json` or its folder. Several
inputs (solutions or describe files) are drawn as one graph: see
[Document several systems together](document-multiple-systems.md).

The page is self-contained: open the file in a browser, attach it to a ticket or serve it from anywhere. It makes no network requests.
The page always covers every system and app. The classes inside the apps are left out unless you ask for them:

```bash
haya diagram -f html --detail components -o system.html ./Example.sln
```

`--detail systems` (the default) and `--detail apps` give the same page. The parts below marked *with `--detail components`*
only appear on a page generated that way (or with `--detail members`).

To also see what each class takes in its constructor, what it offers and which of the app's other classes it reaches in code, ask for members:

```bash
haya diagram -f html --detail members -o system.html ./Example.sln
```

The parts marked *with `--detail members`* only appear on such a page. Members make the page bigger, so leave them off
unless you need them.

**The thin dashed lines between classes need `--detail members`.** Those lines are the code dependencies between an app's
annotated classes (through types that carry no attribute, too). They are worked out by analysing the type graph, which only
happens at `members`, and the page is a snapshot: a page made with `--detail components` shows the classes but no lines
between them, and the browser cannot add them. If classes you expect to be connected look unrelated, export again with
`--detail members`. Lines only join classes of the same app, so a class shared by two apps shows its own lines inside each one.

To see one first, open the [live example](https://dburriss.github.io/haya-net/explorer/), built in CI (the live example is the whole [generated site](https://dburriss.github.io/haya-net/)) from [examples/org-explorer](../../examples/org-explorer).

## Read the page

- It starts with every system **collapsed** to one box with its app count. Dashed boxes are systems outside what is
  documented. Between two boxes there is **one line**: an arrowhead for each direction the relationships go, and a number
  for how many relationships it stands for.
- **Colour flags the heavy ones.** A system's border and the line between two systems stay plain until they get complex, then turn
  yellow, orange and finally a deep red for the most complex. A system is measured by its apps plus its relationships (its panel
  shows the sum); a line by how many relationships there are between the two systems. See
  [Complexity colours](../explanation/complexity-colours.md) for what is counted, the numbers and what the colour does not tell you.
- **Colour by code metric.** When the page carries code metrics, **Colour by** in the top bar switches system and app borders from
  apps + relationships to **Density** (cognitive complexity per 100 lines of code), **Worst** (the worst method) or **Size** (lines
  of code); **None** goes back. The colour is the rank among the systems, or among the apps, so the top is always red. Lines between
  systems keep their relationship colour. The panel of an app or system shows the code rows (Code, Complexity, Per method, Density,
  Annotated), and that of a class its own line. See [Complexity colours](../explanation/complexity-colours.md#colouring-by-code-metrics).
- **Click** a node or line to read its details in the panel on the right. Clicking a node also **mutes** everything with no
  relationship to it: the lines that do not touch it, and the systems and apps only those lines reach. Muted items stay
  clickable. Click the background to clear the selection. A node shows its name and small glyphs: the
  kind, the tier and a lifecycle dot. The **Kind**, **Tier** and **Lifecycle** buttons at the top are the legend for those
  glyphs, and the **Legend** at the bottom left explains the rest.
- An app with its own `[App]` lists its **Responsibilities**. *With `--detail components`* it also lists its **Components**, after its relationships:
  each class that carries a `[Responsibility]`, `[Important]` or `[Collaborator]`, with the source file it is in, and for `[Important]` its description. The panel of such a class shows the description under **Important**.
- A system or app lists its **Inbound** and **Outbound** relationships. A line lists what it carries as bullets,
  `Publish events [AMQP]`, under a header such as `Ordering → Billing`, or `Ordering ↔ Billing` with a list for each
  direction.
- **Double-click a system** to open it: a dashed boundary appears around its apps. While nothing is selected, the open
  systems are the focus for muting (when several are open, what relates to any of them stays). Double-click again to collapse it.
- A system's app list is sorted by kind, then by name. In it, an app that is on the graph has its kind glyph before its name; an app that is in the system
  but not drawn yet has a **closed eye** instead. Click its name to add just that app (screen readers announce it as "hidden").
- **Esc** deselects, so the panel returns to the overview and the muting that came from the selection lifts. In the search box
  Esc closes the search first. Esc does not collapse systems: while one is open, the rest stays muted until you collapse it or press **r**.
- **Enter or Space** does the same as a double-click on the selected node: open or collapse a system, open or close an app,
  or show the apps an app connects to. It is ignored while a button, link or text field has focus, so those keep their usual keys.
- *With `--detail components`*, **double-click an app** with annotated classes to open it: its classes are drawn inside it, the apps it connects to are shown,
  and each line goes to the class the collaborator is on. A line to another of your apps goes to its classes that name this
  app back, or to the app's box when none do. Double-click again (or **Hide classes**) to close it. Click a class for its source
  file, responsibilities and relationships; the class names in an app's panel open it too.
- *With `--detail members`*, a class's panel also has, after its relationships, **Constructor** (the parameters of each
  public constructor), **Depends on** (the other annotated classes of the app it reaches in code, directly or through
  classes and interfaces without a Haya attribute, which are shown muted as `via …`: click a class to select it),
  **Used by** (the classes that depend on it) and **Members** (its public methods, properties, fields and events with their
  types). Click a heading to fold it; it stays folded as you move to other classes. An opened app also draws a thin dashed
  line for each dependency between its classes. Dependencies are best effort: dependency injection registrations,
  reflection, message handlers, TypeScript free functions and dynamic `import()` are not followed (a type alias is). A class that
  can only be reached that way needs an `App =` in a project with several apps. See
  [ADR017](../adr/ADR017-member-detail.md) and [ADR018](../adr/ADR018-component-dependencies.md).
- **Double-click an app** without classes (every app, on a page without `--detail components`) to show the apps it connects to. The panel buttons do the same, and **Hide** removes one app.
- **Search** finds an app or system by name, description, technology, owner or tag, even if it is hidden, and shows just that app. Type `#pci` (or `tag:pci`) to look only at tags: it finds the apps and the classes that carry the tag. The tags of an app or class are shown in its panel as chips: click one to search for it. A result found by a tag shows the tag next to its name. Press **/** to jump to the search box from anywhere on the page (it is ignored while you are typing in a field), and **Esc** to leave it.
- The **Kind, Tier and Lifecycle** buttons all start on. Switch one off to fade the apps that have that value (and the lines
  to them); switch it back on to restore them. **Fit** zooms to everything and **Reset** (or **r**) starts over.
- **Theme** cycles Auto (follows your system), Light and Dark. The choice is remembered in the browser when it allows storage.
- An app with a **?** and a dashed outline is **undocumented**: it is known only because another app declares it as a
  collaborator and has no `[App]` of its own, so the panel shows what the collaborator said about it. The overview lists them
  all, which makes them easy to find and annotate.
- A **user** (declared with `User`) is a rounded node, dashed when it is outside the organisation. A person has a
  head-and-shoulders glyph, an AI agent a robot head and a mobile app a phone, and the panel says which. Users are always on the
  graph, belong to no system, and are not marked undocumented. Double-click one to show the apps it uses. Its panel lists each
  app it uses as `App › Class · what it does` when it is declared on a class. They are listed in the overview.

## Link to a view

The address always holds a link to what you are looking at, so copy it from the address bar to share the view. It records the
apps shown, the apps opened to show their classes, and the selected node or line; the position of boxes is not recorded, so
the layout can differ. You can also write one by hand:
`system.html#open=ordering,billing&show=web_shop_api&classes=ordering_payments_api&select=ordering_payments_api__charge`.

| Part | Meaning |
| --- | --- |
| `open` | systems to open, showing all their apps |
| `show` | individual apps to show |
| `classes` | apps to open so their classes show |
| `select` | a system, app, class or user to select and centre on |
| `edge` | a selected line, as its two ends: `edge=ordering,billing` |

The ids are the lower-case names with `_` between words, as in the Mermaid output (a class is `app__class`). Ids the page
does not know are ignored.

## Know the limits

- It needs JavaScript, so a wiki or ticket system that strips scripts will show nothing. Open the file in a browser instead.
- The page is about 0.6 MB before your data, because the graph library is inside it.
- The graph is drawn on a canvas, so a screen reader cannot read it. The side panel, the search box and the lists in the
  overview are ordinary page content and work with a keyboard; use those.
- Very dense systems are still hard to read when many boxes are open at once. Open one system at a time and select a node: the
  rest is muted.
- Positions are not saved and change a little when the graph grows. There is no export; use `-f mermaid` for a static picture.

## See also

- [Complexity colours](../explanation/complexity-colours.md) for what the border and line colours mean.
- [Graph format](../reference/graph-format.md) for the data the page embeds.

- [Generate C4 diagrams](generate-diagrams.md) for the static Mermaid output.
- [ADR011](../adr/ADR011-interactive-html-explorer.md) for why it is built this way.
