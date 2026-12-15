# Configure Haya

Keep the flags you always pass in a file, per project or for your whole machine. The full list of settings is in the
[configuration reference](../reference/configuration.md).

## Set a value for this project

```bash
haya config set output.path docs/haya
haya config set diagram.format html
haya config set crc.diagram apps
```

This writes `.haya/config.json` in the current directory (or updates the nearest one above it). Commit it so the team and CI share it.
From then on `haya crc ...`, `haya diagram ...` and the others write into `docs/haya`, and `-o`, `-f` and `-c` still override it.

## Set a value for all your projects

```bash
haya config set viewer.detail apps --global
```

The global file is `haya/config.json` in your OS config directory. A project's file overrides it, one setting at a time.

## See what is in effect

```bash
haya config list --show-origin
```

## Change the explorer's colours

The complexity colours start at four stops. Raise them for larger systems:

```bash
haya config set viewer.complexity.systems 10,14,20,30
haya config set viewer.complexity.links 4,6,9,14
haya diagram -f html -o diagram.html Example.sln
```

## Point source links at GitHub Enterprise or another server

A repository written as `org/repo` is taken to be on `github.com`. Set the base URL once instead of writing the full URL in every `App`:

```bash
haya config set repository.baseUrl https://git.example.com
```

`Repository = "org/orders"` now means `https://git.example.com/org/orders`. Give only the host, and the install prefix if the server has one
(`https://example.com/git`); do not add the owner. Haya warns if the base ends in the same name as the slug's owner.

## Describe a system

A system has no text of its own unless you give it some. In code, put `[System("Shop", Description = "...", Owner = "...")]` on any class (TypeScript `@System({ name: "Shop", ... })`); or, without touching the code:

```bash
haya config set systems.Shop.description "The web shop"
haya config set systems.Shop.owner "Shop Team"
```

The attribute wins per field and the configuration fills the gaps. A `Repository` on the system is the repository of every app of it that names none. See the [attribute](../reference/attributes.md#system) and the [configuration](../reference/configuration.md#systems).

## Use one repository for every app

When the codebase is a single repository, set it once and leave `Repository` off each `App`:

```bash
haya config set repository.default org/orders
```

An app that names its own `Repository` keeps it, and collaborators never get the default. Source links on the site are relative to the folder
you analyse, so run from the repository root; analysing a subfolder of a monorepo gives wrong links.

These settings apply when the describe file is built. After changing them, rebuild any cache with `haya cache build` and regenerate describe files.
See the [reference](../reference/configuration.md#repository-resolution).

## Use an environment variable in CI

```bash
HAYA_OUTPUT__PATH=build/docs HAYA_VIEWER__DETAIL=apps haya diagram -f html Example.sln
```

Variables beat both files and are never written by `haya config set`.
