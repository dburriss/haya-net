# ADR037: Repository base URL and default repository, resolved when the descriptors are built

Date: 2026-12-10  
Status: Accepted  
Author: dburriss  
Amended by: [ADR041](ADR041-system-description.md) (an app with no repository takes its system's before the default)  
Builds on: [ADR020](ADR020-layered-config.md) (layered configuration) and [ADR033](ADR033-site-generation.md) (source links on the site)

### Context
`App.Repository` is a free string: a URL (`https://github.com/org/repo`) or a slug (`org/repo`). It is written into the describe file as given and
interpreted later, at render time:

- `SiteModel.sourceUrl` turns a slug into `https://github.com/<slug>` and builds `<root>/blob/HEAD/<source>#L<line>`.
- `Datadog.repositoryUrl` keeps a URL for `codeLocations` and drops a slug.
- `Backstage.fs` does not read `Repository` at all, so it has no say in this decision.

`github.com` is hard-coded. A team on GitHub Enterprise has to write the full URL in every `[App]`. And a codebase that is one repository has
to repeat `Repository = ...` on every `[App]` to get source links.

A base URL setting is the obvious fix, but a setting is read from the config files of the machine that runs a command. Describe files are exported to
other folders and other machines (CI artifacts, a docs repo, the input of `site generate`), where the config file is not there. A render-time lookup would
then silently go back to `github.com`, or produce different links from the same describe file depending on where it is rendered.

### Options considered
- **Read the setting at render time** (in `sourceUrl` and `Datadog`): simple, but the output of the same file depends on the machine. Rejected.
- **Store the base URL beside the repository in the describe file** (a new `repositoryBase` field): the file is self-contained, but every renderer must
  learn to combine the two, and the slug stays ambiguous for any tool that reads the file.
- **Resolve a slug to a full URL when the descriptors are built** (chosen): the describe file only ever carries a full URL, so renderers need no config.

### Decision
Two settings in a new `repository` section of the [config table](../reference/configuration.md). Same sources and precedence as every other setting,
including `HAYA_REPOSITORY__BASEURL` and `HAYA_REPOSITORY__DEFAULT`. They are independent: the base URL works without a default, and the default works
on `github.com` without a base URL.

- **`repository.baseUrl`**: where repositories live, as an `http(s)` URL (default `https://github.com`), plus any install prefix of a self-hosted
  server (`https://example.com/git`). It never includes an owner; the slug supplies `owner/name`. A trailing `/` is trimmed. Anything that is not an
  `http(s)` URL is rejected by the config reader and by `haya config set`.
- **`repository.default`**: the repository of an app that names none, as an `owner/name` slug or a full URL.

Resolution happens in `Haya.Core`, when the app and collaborator descriptors are turned into the describe model, before `Merge` and `Encode`. Both
analysers feed that code, so the C# and TypeScript sides behave the same. In order:

1. An app's own `App.Repository` wins. If it is empty, `repository.default` is used. If both are empty the app has no repository.
2. The default applies to **apps only**. A collaborator's `Repository` describes another app, so it never receives the default.
3. A slug `owner/name` is expanded to `<baseUrl>/owner/name`. A value that is already a URL, or that is not a slug, is kept as written. A trailing `/` or `.git`
   is not removed here; `sourceUrl` still does that.

The join is literal. It does not detect an owner in the base or drop a duplicate: the last segment of a base may be an owner or a sub-path prefix, and
guessing would make one describe file mean different things under different settings. Instead, when the owner segment of a slug equals the last path
segment of the base, describe emits a warning, for example `repository 'dburriss/haya-net' resolved against 'https://github.com/dburriss' gives
'https://github.com/dburriss/dburriss/haya-net'; baseUrl should not include the owner`. Nothing is rewritten. The warning goes through the same channel as the
`Merge` conflict warnings.

The describe file therefore holds a full URL for every app that has a repository, and renders the same anywhere. `SiteModel.sourceUrl` keeps its slug rule with
`https://github.com` as a fallback, for describe files written before this change. Nothing new is read from config at render time.

Not in scope:
- The link layout stays GitHub's `blob/HEAD/<path>#L<line>`, which GitHub Enterprise and Gitea share. GitLab and Bitbucket use other layouts; a link
  template is a separate decision if it is wanted.
- A single owner for many repositories (`repository.owner`, with `Repository = "haya-net"` meaning `<base>/<owner>/haya-net`) would need single-segment values, which the
  slug rule rejects today. Separate decision.
- A path offset for source links (`repository.root`). See the consequence below.

### Consequences
- Describe output changes: a slug becomes a URL. The describe `Version` is bumped, the format reference and examples are updated, and `bun run parity`
  must still pass. Haya is in beta, so there is no compatibility layer.
- Datadog `codeLocations` now includes apps that gave a slug, since it is a URL by then. This is the only visible change to the Datadog and
  Backstage outputs; the Datadog how-to (which says a slug is left out) is updated.
- The slug form is no longer in the describe file. Nothing in Haya reads it (checked: Backstage ignores `Repository`; the site and Datadog take a URL), but an
  outside tool that read the slug from describe output would have to take it from the URL path.
- `Merge` compares repositories after resolution, so `org/repo` in one file and `https://github.com/org/repo` in another are no longer reported as a conflict.
- Changing `repository.baseUrl` affects describe files built from then on; existing ones keep the URL they were written with.
- A default repository makes the assumption behind `sourceUrl` apply to every app: `source` is relative to the analysed root, so a link is right only when that root
  is the repository root. Analysing a subfolder of a monorepo gives wrong links for every app. The docs say so; a `repository.root` offset can follow if it is needed.
- Merging describe files built with different defaults reports the usual repository conflict, which is right: they are different repositories.
