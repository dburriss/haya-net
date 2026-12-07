# Concepts

This page explains the vocabulary Haya uses and the thinking behind it. For lookups see the
[attribute reference](../reference/attributes.md); to try it, start with a [tutorial](../tutorials/getting-started-csharp.md).

## Why annotations in the code

Documentation drifts when it lives far from the thing it describes. Haya puts the facts that are hard to recover from
code (what an application is for, who it talks to, who owns it) next to the code, where a reviewer sees them change
in the same pull request. Because they are structured, they can be rendered into human formats (CRC, diagrams) and
machine formats (describe files, a Backstage catalog, Datadog entities) from one source.

It is a floor, not a replacement for good documentation: enough for a new joiner to start exploring.

## The model

- **System**: a collection of applications that work together to provide a service.
- **Application**: a single deployable piece of software. Declared once with `App`.
- **Responsibility**: a use case, feature or capability an application has.
- **Important**: a class worth surfacing, with the reason, without a CRC card. Declared with `Important`.
- **Collaborator**: another application or system it interacts with, with a direction and a relationship.
- **User**: whoever or whatever uses an application: a person, an AI agent or a mobile app. A user is a collaborator that is
  always upstream, and it has no application of its own, so no `App`. Declared with `User`.
- **CRC**: Component, Responsibilities, Collaborators, after the idea of a CRC card. A "component" is the class that carries an annotation. Classes with `Important` appear in the CRC document as a separate "Noteworthy components" table.

## How the model becomes diagrams

- **C4 level 1 (system context)**: systems and the relationships between them, derived from collaborators.
  Collaborators with an `External` relationship are drawn as external systems, and users as people (or, for an agent or a
  mobile app, as a system tagged with its kind), outside the enterprise boundary when `External`.
- **C4 level 2 (containers)**: each application inside its system, labelled with `App.Technology` and shaped by
  `App.Kind`. The naming avoids C4 jargon in the API: the C4 "container" is an *application* here, and the
  `Kind` is an `AppKind`. See [ADR007](../adr/ADR007-container-diagram-and-app-kind.md).

## One application or many

A solution can hold several applications: each project (C#) or package (TypeScript) declares its own with `App` on a class,
and a project can declare several. A class belongs to the application of its own project, or to the one it names with
`App =`: see [which application a class belongs to](../reference/attributes.md#which-application-a-class-belongs-to) and
[ADR027](../adr/ADR027-app-and-user-attributes.md). Describe files let you gather more into one system, merged by system
plus app name. See [ADR006](../adr/ADR006-multi-app-system-model.md) and the
[how-to](../how-to/document-multiple-systems.md). Several applications in one project: see
[Document several apps in one project](../how-to/document-several-apps-in-one-project.md).
