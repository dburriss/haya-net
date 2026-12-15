namespace Haya.Core

open Haya.Core.Analysis

module Describe =

    /// Version of the describe document. 0.1 introduced the top-level `apps` array (0.0 was a single app).
    /// 0.2 added the optional `tech` and `kind` to an app's `meta`.
    /// 0.3 added the optional `lifecycle` and `tier` to an app's `meta` and the optional `language` of the app.
    /// 0.4 added the optional `kind` of a collaborator (`Person` for a user). The relationship values `InternalUser`
    /// and `ExternalUser` were removed: use `kind: Person` with `Internal` or `External`.
    /// 0.5 added the top-level `detail` (`apps`, `components` or `members`) and, at `members`, the optional per-app
    /// `components` array: each annotated class's constructors and public members.
    /// 0.6 added `components[].dependencies` (ADR018).
    /// 0.7 changed no key: the version moves with graph 0.6, which renamed `dependsOn` to `uses` (ADR022).
    /// 0.8 renamed `appName` to `name` (collaborators and the app block) and an app's `meta` block to `app` (ADR027), and
    /// added the optional boolean `user` of a collaborator (a user: `Person`, `Agent` or `MobileApp`, see `kind`).
    /// 0.9 added the optional per-app `importants` array: the classes marked `[Important]` (ADR028).
    /// 0.10 added the optional `tags` array on responsibilities, collaborators, importants and the app block (ADR029).
    /// 0.11 added the optional `interaction` of a collaborator, `Publishes` or `Consumes` (ADR030).
    /// 0.12 changed no key: a repository is a full URL (a slug is expanded with `repository.baseUrl`, and an app with none takes
    /// `repository.default`) when the describe file is made (ADR037).
    /// 0.13 added the optional `metrics` of an app (size and complexity over its analysed types) and of a class at `--detail members`
    /// (ADR038). Older files are still read: no `metrics` means not measured.
    /// 0.14 added the optional `shared` of an app, written when the analysed code has projects that belong to no single app: the app's
    /// own totals, the measured shared types it owns or reaches and the unplaced ones, so a system's total counts each type once even
    /// when read from describe files alone (ADR039). Older files are still read: a system total is then the sum of the apps' totals.
    /// 0.15 added the optional top-level `systems` array: what is said about a system as a whole, with `name` and the optional
    /// `description`, `owner` and `repository` (ADR041). Older files are still read: no `systems` means none.
    /// 0.16 added the optional `responsibilities` of a collaborator and of an `[Important]` class: the texts of the responsibilities
    /// it is about. Older files are still read: no `responsibilities` means none.
    [<Literal>]
    let Version = "0.16"

    let serialize (cmd: DescribeCommand) (apps: App list) =
        let data = Encode.description Version cmd.Detail apps
        match cmd.Format with
        | DataFormat.Yaml -> data |> Serializer.toYaml
        | DataFormat.Json -> data |> Serializer.toJson
