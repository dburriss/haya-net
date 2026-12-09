# ADR033: Site generation: `haya site generate`

Date: 2026-12-09  
Status: Accepted  
Author: dburriss  
Builds on: [ADR011](ADR011-interactive-html-explorer.md) (the explorer), [ADR019](ADR019-viewer-deep-links.md) (deep links), [ADR023](ADR023-agent-query-index.md) (the index), [ADR024](ADR024-query-cli-grammar.md)

### Context
The explorer shows how systems connect, but nothing lets a person browse the organisation by owner, by system or by app: who owns what, what an
app is built with, where its repository is, what its components are responsible for. The index and query layer already hold all of it. A site over
that data should also be servable later (`haya site serve`) as html for people and as json for tools, from the same code.

### Decision
- **A command group `site`** (not a format of `diagram`, per [ADR001](ADR001-separate-commands-per-format.md): it is not a diagram). `site generate`
  writes a static site; `site serve` followed in [ADR034](ADR034-site-serve.md). Both stacks get it, with identical output (`bun run parity`).
- **Owners, not teams.** The site says owner everywhere (urls, labels), as `Query.OwnerInfo` and the `--owner` filter do. An owner has no
  metadata of its own: it is the distinct `Owner` values of the apps.
- **The site is data first.** `Haya.Core` builds a route table `route -> Page` from the index (`Query.owners`, `Query.ls`, `Query.show`), with no
  html in it. Two renderers turn a page into html or json, and one `negotiate` function maps a path and an `Accept` header to a page and a format, so
  the .NET and Bun servers will behave the same. `generate` writes every page in both formats (`index.html` and `index.json`).
- **Pages:** overview, owners list and detail (a table of the owner's apps), systems list and detail (its apps), app detail (a CRC view: tables of responsibilities and
  collaborators with their components, plus tech, owner, repository, tier, lifecycle, tags, uses and used-by), a capabilities page (every responsibility of every app, once per text, searchable, with the apps that provide it), and the existing explorer page.
  Empty metadata is left blank.
- **Navigation and search:** a nav bar and breadcrumbs on every page; a search box over `assets/search.json`, and sort and filter on tables. Pages
  work without JavaScript; it only adds search, sort and filter. Links are relative, so the site works from `file://`. The explorer page gets the same nav and search as the other pages, inlined (styles, script and search data) because the viewer's content security policy blocks `assets/*` and `fetch`; the viewer itself is unchanged.
- **Plain styling for now.** A look shared with the explorer is a later change.
- **Rendering stays in Core, Fable-safe.** There is no markdown renderer in Core, so the CRC is rendered as html from the index data rather than
  from `Crc.fs` markdown.
- **Eru** (dburriss/eru) has a site generator, but it is tied to its document model and Markdig (.NET only), and Core must compile under Fable.
  Sharing the page frame, css and table scripts as a Fable-safe library is possible later; frame, theme and pages are separate modules for that.

### Consequences
- `site serve` needs only a thin server over `Site.negotiate`; the content type decides html or json.
- The json pages are a public format: they carry a version and change like the graph document does.
- Names are slugged for urls; two names that slug alike get a suffix, so a url is stable only while the set of names is.
