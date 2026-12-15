namespace Haya.Core

open Flexi.Json
open Haya.Core.Analysis

/// Explicit `JsonValue` encoders for the descriptor model. Property names are camelCase;
/// these are the shapes written by `describe`.
module Encode =

    let private str (s: string) = JsonValue.String s

    let private strings (xs: string list) = xs |> List.map str |> List.toArray |> JsonValue.Array

    let private record (props: (string * JsonValue) list) = props |> List.toArray |> JsonValue.Record

    let direction (d: Direction) =
        match d with
        | Direction.Upstream -> "Upstream"
        | _ -> "Downstream"

    let interaction (i: Interaction) =
        match i with
        | Interaction.Publishes -> "Publishes"
        | Interaction.Consumes -> "Consumes"
        | _ -> "Unspecified"

    let relationship (r: Relationship) =
        match r with
        | Relationship.Owned -> "Owned"
        | Relationship.Shared -> "Shared"
        | Relationship.Internal -> "Internal"
        | _ -> "External"

    let appKind (k: AppKind) =
        match k with
        | AppKind.Service -> "Service"
        | AppKind.WebApp -> "WebApp"
        | AppKind.Api -> "Api"
        | AppKind.Worker -> "Worker"
        | AppKind.Database -> "Database"
        | AppKind.Queue -> "Queue"
        | AppKind.Person -> "Person"
        | AppKind.Agent -> "Agent"
        | AppKind.MobileApp -> "MobileApp"
        | _ -> ""

    let language (l: Language) =
        match l with
        | Language.DotNet -> "dotnet"
        | Language.JavaScript -> "javascript"
        | _ -> ""

    let responsibility (x: ResponsibilityDescriptor) =
        record [
            "description", str x.Description
            "componentName", str x.ComponentName
            "componentSource", str x.ComponentSource
            // optional (0.10): only written when the class has tags
            if not x.Tags.IsEmpty then "tags", x.Tags |> List.map str |> List.toArray |> JsonValue.Array
        ]

    let important (x: ImportantDescriptor) =
        record [
            "description", str x.Description
            "componentName", str x.ComponentName
            "componentSource", str x.ComponentSource
            // optional (0.10): only written when the class has tags
            if not x.Tags.IsEmpty then "tags", x.Tags |> List.map str |> List.toArray |> JsonValue.Array
            // optional (0.16): only written when the class names responsibilities
            if not x.Responsibilities.IsEmpty then "responsibilities", x.Responsibilities |> List.map str |> List.toArray |> JsonValue.Array
        ]

    let collaborator (x: CollaboratorDescriptor) =
        record [
            "direction", str (direction x.Direction)
            // optional (0.11, ADR030): only written when the collaboration publishes or consumes
            if x.Interaction <> Interaction.Unspecified then "interaction", str (interaction x.Interaction)
            "tech", str x.Tech
            "protocol", str x.Protocol
            "dataDescription", str x.DataDescription
            "description", str x.Description
            "name", str x.Name
            "system", str x.System
            "relationship", str (relationship x.Relationship)
            "componentName", str x.ComponentName
            "componentSource", str x.ComponentSource
            "repository", str x.Repository
            "owner", str x.Owner
            // optional: left out when unset so documents without it stay unchanged
            if x.Kind <> AppKind.Unspecified then "kind", str (appKind x.Kind)
            // optional: only a user (ADR027) has it
            if x.User then "user", JsonValue.Boolean true
            if not x.Tags.IsEmpty then "tags", x.Tags |> List.map str |> List.toArray |> JsonValue.Array
            // optional (0.16): only written when the collaboration names responsibilities
            if not x.Responsibilities.IsEmpty then "responsibilities", x.Responsibilities |> List.map str |> List.toArray |> JsonValue.Array
        ]

    let appInfo (x: AppDescriptor) =
        record [
            "name", str x.Name
            "description", str x.Description
            "system", str x.System
            "repository", str x.Repository
            "owner", str x.Owner
            // optional: left out when unset so documents without them stay unchanged
            if x.Tech <> "" then "tech", str x.Tech
            if x.Kind <> AppKind.Unspecified then "kind", str (appKind x.Kind)
            if x.Lifecycle <> "" then "lifecycle", str x.Lifecycle
            if x.Tier <> "" then "tier", str x.Tier
            if not x.Tags.IsEmpty then "tags", x.Tags |> List.map str |> List.toArray |> JsonValue.Array
        ]

    let memberKind (k: MemberKind) =
        match k with
        | MemberKind.Method -> "Method"
        | MemberKind.Property -> "Property"
        | MemberKind.Field -> "Field"
        | _ -> "Event"

    let private array (f: 'a -> JsonValue) (xs: 'a list) = xs |> List.map f |> List.toArray |> JsonValue.Array

    let parameter (x: Parameter) = record [ "name", str x.Name; "type", str x.Type ]

    let constructors (xs: Parameter list list) = xs |> array (array parameter)

    let classMember (x: Member) =
        record [
            "kind", str (memberKind x.Kind)
            "name", str x.Name
            "type", str x.Type
            // methods and indexers only
            if not x.Parameters.IsEmpty || x.Kind = MemberKind.Method then "parameters", x.Parameters |> array parameter
        ]

    /// A dependency of a class on another annotated class of its app (ADR018). `via` is `[]` when direct.
    let dependency (x: ComponentDependency) =
        record [ "name", str x.Name; "source", str x.Source; "via", x.Via |> array str ]

    let private integer (i: int) = JsonValue.Integer (int64 i)

    /// The size and complexity of one class (ADR038).
    let codeMetrics (m: CodeMetrics) =
        record [
            "cc", integer m.Cc
            "cogc", integer m.CogC
            "lloc", integer m.Lloc
            "loc", integer m.Loc
            "maxCc", integer m.MaxCc
            "maxCogC", integer m.MaxCogC
            "methods", integer m.Methods
        ]

    /// The size and complexity of an app, over all its analysed types (ADR038).
    let codeTotals (t: CodeTotals) =
        record [
            "annotatedLloc", integer t.AnnotatedLloc
            "annotatedTypes", integer t.AnnotatedTypes
            "cc", integer t.Total.Cc
            "cogc", integer t.Total.CogC
            "lloc", integer t.Total.Lloc
            "loc", integer t.Total.Loc
            "maxCc", integer t.Total.MaxCc
            "maxCogC", integer t.Total.MaxCogC
            "methods", integer t.Total.Methods
            "types", integer t.Types
        ]

    let private sharedType (t: SharedType) =
        record [
            // optional: only written for an annotated class
            if t.Annotated then "annotated", JsonValue.Boolean true
            "metrics", codeMetrics t.Metrics
            "name", str t.Name
            "source", str t.Source
        ]

    /// The shared-project part of an app's metrics and the unplaced code (0.14, ADR039).
    let sharedCode (s: SharedCode) =
        record [
            "own", codeTotals s.Own
            "types", s.Types |> array sharedType
            "unplaced", s.Unplaced |> array sharedType
        ]

    /// The constructors, public members and dependencies of one annotated class (`describe --detail members`).
    let componentDetail (x: ComponentDetail) =
        record [
            "constructors", constructors x.Constructors
            // optional: left out when the class reaches no other annotated class
            if not x.Dependencies.IsEmpty then "dependencies", x.Dependencies |> array dependency
            "members", x.Members |> array classMember
            // optional (0.13, ADR038): only written when the class was measured
            match x.Metrics with
            | Some m -> "metrics", codeMetrics m
            | None -> ()
            "name", str x.Name
            "source", str x.Source
        ]

    /// A system declaration (0.15, ADR041); the empty fields are left out.
    let systemInfo (x: SystemDescriptor) =
        record [
            "name", str x.Name
            if x.Description <> "" then "description", str x.Description
            if x.Owner <> "" then "owner", str x.Owner
            if x.Repository <> "" then "repository", str x.Repository
        ]

    /// One app of the document written by `describe`. `app` is omitted when there is none.
    let app (x: App) =
        record [
            "collaborators", x.Collaborators |> List.map collaborator |> List.toArray |> JsonValue.Array
            // optional: only written at `--detail members`
            if not x.Components.IsEmpty then "components", x.Components |> array componentDetail
            // optional (0.9): only written when the app has classes marked `[Important]`
            if not x.Importants.IsEmpty then "importants", x.Importants |> array important
            // optional (0.13, ADR038): only written when the app's code was measured
            match x.Metrics with
            | Some t -> "metrics", codeTotals t
            | None -> ()
            // optional (0.14, ADR039): only written when the code has projects that belong to no single app
            match x.Shared with
            | Some sh -> "shared", sharedCode sh
            | None -> ()
            match x.Info with
            | Some m -> "app", appInfo m
            | None -> ()
            "responsibilities", x.Responsibilities |> List.map responsibility |> List.toArray |> JsonValue.Array
            // optional: left out when unknown so documents without it stay unchanged
            if x.Language <> Language.Unknown then "language", str (language x.Language)
        ]

    /// The document written by `describe`: `{ apps: [...], detail, version }`. Below `Detail.Members` the classes'
    /// members are left out, so `detail` always says what the document holds.
    let description (version: string) (detail: Detail) (apps: App list) =
        let apps = if Detail.atLeast Detail.Members detail then apps else apps |> List.map (fun a -> { a with Components = [] })
        // optional (0.15, ADR041): the systems that were described, once each, only when there are any
        let systems = apps |> List.collect (_.Systems) |> SystemDescriptor.merge |> fst
        record [
            "apps", apps |> List.map (fun a -> app { a with Systems = [] }) |> List.toArray |> JsonValue.Array
            "detail", str (Detail.name detail)
            if not systems.IsEmpty then "systems", systems |> array systemInfo
            "version", str version
        ]

    /// Version of the graph document embedded in the interactive html diagram. 0.6 renamed a component's `dependsOn` to `uses` (ADR022).
    /// 0.7 renamed the node kind `person` to `user`, which also holds AI agents and mobile apps (the node's `appKind`, ADR027).
    /// 0.8 added the optional `important` strings of a component: the descriptions of its `[Important]` (ADR028).
    /// 0.9 added the optional `tags` of an app node and of a component (ADR029).
    /// 0.10 added the optional `interaction` of an edge, `Publishes` or `Consumes` (ADR030). Such an edge runs from the app to
    /// what it publishes to or consumes from, whatever its `direction`.
    /// 0.11: optional `metrics` on app and system nodes and on components, raw sums as in describe (ADR038).
    [<Literal>]
    let GraphVersion = "0.11"

    /// The resolved graph the html explorer reads: `{ edges: [...], nodes: [...], version }`. Empty strings and lists
    /// are left out. `Language` is deliberately not part of it.
    let graphWith (viewer: ViewerSettings) (g: Graph.Graph) =
        let optional (name: string) (value: string) = if value = "" then [] else [ name, str value ]
        let node (n: Graph.Node) =
            record [
                yield "id", str n.Id
                yield "kind", str (match n.Kind with
                                   | Graph.NodeKind.System -> "system"
                                   | Graph.NodeKind.User -> "user"
                                   | _ -> "app")
                yield! optional "name" n.Name
                match n.Parent with
                | Some p -> yield "parent", str p
                | None -> ()
                match n.Kind with
                | Graph.NodeKind.System -> yield "ownSystem", JsonValue.Boolean n.OwnSystem
                | Graph.NodeKind.User -> ()
                | _ -> yield "hasMeta", JsonValue.Boolean n.HasMeta
                yield! optional "appKind" (appKind n.AppKind)
                yield "relationship", str (relationship n.Relationship)
                yield! optional "description" n.Description
                yield! optional "tech" n.Tech
                yield! optional "owner" n.Owner
                yield! optional "repository" n.Repository
                yield! optional "tier" n.Tier
                yield! optional "lifecycle" n.Lifecycle
                if not n.Tags.IsEmpty then yield "tags", strings n.Tags
                if not n.Responsibilities.IsEmpty then yield "responsibilities", strings n.Responsibilities
                match n.Metrics with
                | Some t -> yield "metrics", codeTotals t
                | None -> ()
                if not n.Components.IsEmpty then
                    let comp (c: Graph.Component) =
                        record [
                            yield "id", str c.Id
                            yield "name", str c.Name
                            yield! optional "source" c.Source
                            if not c.Responsibilities.IsEmpty then yield "responsibilities", strings c.Responsibilities
                            if not c.Important.IsEmpty then yield "important", strings c.Important
                            // optional (ADR045): the responsibilities the class's `Important` names
                            if not c.NoteworthyFor.IsEmpty then yield "noteworthyFor", strings c.NoteworthyFor
                            if not c.Tags.IsEmpty then yield "tags", strings c.Tags
                            match c.Metrics with
                            | Some m -> yield "metrics", codeMetrics m
                            | None -> ()
                            // optional: only at `--detail members`
                            if not c.Constructors.IsEmpty then yield "constructors", constructors c.Constructors
                            if not c.Uses.IsEmpty then
                                let link (l: Graph.ComponentLink) = record [ "id", str l.Id; "via", l.Via |> array str ]
                                yield "uses", c.Uses |> array link
                            if not c.UsedBy.IsEmpty then yield "usedBy", strings c.UsedBy
                            if not c.Members.IsEmpty then yield "members", c.Members |> array classMember
                        ]
                    yield "components", n.Components |> List.map comp |> List.toArray |> JsonValue.Array
            ]
        let edge (e: Graph.Edge) =
            record [
                yield "from", str e.From
                yield "to", str e.To
                yield "direction", str (direction e.Direction)
                if e.Interaction <> Interaction.Unspecified then yield "interaction", str (interaction e.Interaction)
                yield! optional "protocol" e.Protocol
                yield! optional "label" e.Label
                if not e.FromComponents.IsEmpty then yield "fromComponents", strings e.FromComponents
                if not e.ToComponents.IsEmpty then yield "toComponents", strings e.ToComponents
                // optional (ADR045): the responsibilities the collaborators behind the edge name
                if not e.Responsibilities.IsEmpty then yield "responsibilities", strings e.Responsibilities
            ]
        record [
            yield "edges", g.Edges |> List.map edge |> List.toArray |> JsonValue.Array
            yield "nodes", g.Nodes |> List.map node |> List.toArray |> JsonValue.Array
            // optional, only when the configuration sets something: the page falls back to its own defaults
            let ints (xs: int list) = xs |> List.map (fun i -> JsonValue.Integer (int64 i)) |> List.toArray |> JsonValue.Array
            let complexity =
                [ match viewer.Links with Some xs -> yield "links", ints xs | None -> ()
                  match viewer.Systems with Some xs -> yield "systems", ints xs | None -> () ]
            let settings =
                [ match viewer.Detail with Some d -> yield "detail", str (Detail.name d) | None -> ()
                  if not complexity.IsEmpty then yield "complexity", record complexity ]
            if not settings.IsEmpty then yield "viewer", record settings
            yield "version", str GraphVersion
        ]

    let graph (g: Graph.Graph) = graphWith ViewerSettings.none g

    /// Backstage `Component` entity.
    let backstageComponent
        (name: string) (title: string) (description: string)
        (owner: string) (domain: string)
        (dependsOn: string list) (dependencyOf: string list) (tags: string list) =
        record [
            "apiVersion", str "backstage.io/v1alpha1"
            "dependencyOf", strings dependencyOf
            "dependsOn", strings dependsOn
            "kind", str "Component"
            "metadata", record [
                yield "description", str description
                yield "name", str name
                // optional (ADR029): only when the app has tags
                if not tags.IsEmpty then yield "tags", strings tags
                yield "title", str title ]
            "spec", record [ "domain", str domain; "lifecycle", str "production"; "owner", str owner ]
        ]

    /// Backstage `Domain` entity: what a haya system is in Backstage (a component's `spec.domain` names it, ADR041).
    let backstageDomain (name: string) (title: string) (description: string) (owner: string) =
        record [
            "apiVersion", str "backstage.io/v1alpha1"
            "kind", str "Domain"
            "metadata", record [
                yield "description", str description
                yield "name", str name
                yield "title", str title ]
            "spec", record [ "owner", str owner ]
        ]

    /// What a Datadog Software Catalog (schema v3) entity is written from. Empty strings and lists are left out.
    type DatadogEntity =
        { /// `service`, `datastore`, `queue` or `system`.
          Kind: string
          /// `metadata.name`, which other entities refer to as `kind:name`.
          Name: string
          DisplayName: string
          Description: string
          Owner: string
          Lifecycle: string
          Tier: string
          /// `spec.type`, e.g. `web`. Free text in the schema.
          Type: string
          /// `spec.languages`, only valid on a `service`.
          Languages: string list
          /// `spec.dependsOn` as `kind:name`. Not valid on a `system`.
          DependsOn: string list
          /// `spec.components` as `kind:name`. Only valid on a `system`.
          Components: string list
          /// `datadog.codeLocations[].repositoryURL`.
          RepositoryUrl: string
          /// `metadata.tags` (ADR029).
          Tags: string list }

    /// Datadog Software Catalog `entity.datadog.yaml` entity, schema version v3. Each kind's `spec` rejects keys it
    /// does not define, so callers only fill in what the kind has.
    let datadogEntity (x: DatadogEntity) =
        let optional (name: string) (value: string) = if value <> "" then [ name, str value ] else []
        let optionalList (name: string) (values: string list) = if values.IsEmpty then [] else [ name, strings values ]
        let spec =
            optional "lifecycle" x.Lifecycle
            @ optional "tier" x.Tier
            @ optional "type" x.Type
            @ optionalList "languages" x.Languages
            @ optionalList "dependsOn" x.DependsOn
            @ optionalList "components" x.Components
        record [
            "apiVersion", str "v3"
            "kind", str x.Kind
            "metadata", record (
                [ "name", str x.Name ]
                @ (if x.DisplayName <> x.Name then optional "displayName" x.DisplayName else [])
                @ optional "description" x.Description
                @ optional "owner" x.Owner
                @ optionalList "tags" x.Tags)
            if not spec.IsEmpty then "spec", record spec
            if x.RepositoryUrl <> "" then
                "datadog", record [ "codeLocations", [| record [ "repositoryURL", str x.RepositoryUrl ] |] |> JsonValue.Array ]
        ]
