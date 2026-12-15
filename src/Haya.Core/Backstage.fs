namespace Haya.Core

open Haya.Core.Naming

module Backstage =

    /// A tag as Backstage accepts it (ADR029): lowercase letters, digits, `:`, `+` and `#`, in groups joined by single `-`,
    /// at most 63 characters. Whitespace and `_` become `-`, any other character is dropped, and a tag with nothing left is
    /// left out.
    let tag (t: string) : string =
        let mapped =
            t.ToLowerInvariant()
            |> Seq.map (fun c -> if System.Char.IsWhiteSpace c || c = '_' then '-' else c)
            |> Seq.filter (fun c -> (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c = ':' || c = '+' || c = '#' || c = '-')
            |> Seq.toArray
            |> System.String
        let groups = mapped.Split([| '-' |], System.StringSplitOptions.RemoveEmptyEntries)
        let joined = System.String.Join("-", groups)
        (if joined.Length > 63 then joined.Substring(0, 63).TrimEnd('-') else joined)

    /// An upstream collaborator calls this app, so it is a dependency of this app's `dependencyOf`; a downstream
    /// collaborator is called by this app, so it goes in `dependsOn`. `dependents` are the apps in the same catalog
    /// that call this app; `dependencies` are the apps in the same catalog that this app calls without declaring it
    /// (they list this app as upstream).
    let genComponent (meta: Analysis.AppDescriptor) (collaborators: Analysis.CollaboratorDescriptor list) (dependents: string list) (dependencies: string list) =
        let named (cs: Analysis.CollaboratorDescriptor list) = cs |> List.map Catalog.nameOfCollaborator

        let dependsOn =
            (collaborators |> List.filter (Catalog.isUpstream >> not) |> named) @ dependencies |> List.distinct

        let dependencyOf =
            (collaborators |> List.filter Catalog.isUpstream |> named) @ dependents |> List.distinct

        Encode.backstageComponent
            (Catalog.nameOfApp meta) meta.Name meta.Description
            meta.Owner meta.System
            dependsOn dependencyOf
            (meta.Tags |> List.map tag |> List.filter (fun t -> t <> "") |> List.distinct)

    /// Stubs for collaborators that are not one of the apps in the catalog.
    let genCollaboratorComponents (knownApps: string list) (collaborators: Analysis.CollaboratorDescriptor list) =
        // An Name in the decriptors matches a Backstage System
        // A system in the descriptors matches a Backstage Domain
        // Components seem to be the same
        Catalog.externalCollaborators knownApps collaborators
        |> List.map (fun x ->
            // no upstream (dependsOn) or downstream (dependencyOf) known for external systems
            Encode.backstageComponent
                (Catalog.nameOfCollaborator x) x.Name x.Description
                x.Owner x.System
                [] [] [])

    /// A `Domain` for each system that has been described (ADR041) and has an app in the catalog: what a component's `spec.domain`
    /// names. A system nobody described gets none, so the catalog of an undescribed codebase is as it was.
    let genDomains (apps: Analysis.App list) =
        let described = apps |> List.collect (_.Systems) |> Analysis.SystemDescriptor.merge |> fst
        let inCatalog = Catalog.withInfo apps |> List.map (fun (m, _) -> m.System.ToLowerInvariant()) |> Set.ofList
        described
        |> List.filter (fun s -> inCatalog.Contains (s.Name.ToLowerInvariant()))
        |> List.map (fun s -> Encode.backstageDomain (createName "" s.Name) s.Name s.Description s.Owner)

    let generateCatalog (cmd: BackstageCommand) (apps: Analysis.App list) =
        // apps without a meta have no identity, so only their collaborators are catalogued
        let apps = Catalog.withDefaultSystems apps
        let withInfo = Catalog.withInfo apps
        let knownApps = withInfo |> List.map (fst >> Catalog.nameOfApp)
        let appComponents =
            withInfo
            |> List.map (fun (m, a) ->
                genComponent m a.Collaborators (Catalog.dependentsOf withInfo m) (Catalog.dependenciesOf withInfo m))
        let otherComponents = apps |> List.collect (_.Collaborators) |> genCollaboratorComponents knownApps
        let components = genDomains apps @ appComponents @ otherComponents
        if components |> List.isEmpty then
            ""
        else
            match cmd.Format with
            | DataFormat.Yaml -> components |> List.map Serializer.toYaml |> String.concat "---\n"
            | DataFormat.Json -> components |> List.toArray |> Flexi.Json.JsonValue.Array |> Serializer.toJson
