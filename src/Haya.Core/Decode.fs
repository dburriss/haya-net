namespace Haya.Core

open Flexi.Json
open Flexi.Yaml
open Haya.Core.Analysis

/// Reads a document written by `describe` (JSON or YAML) back into descriptors. Free of reflection so it compiles under Fable.
module Decode =

    let rec private ofYaml (value: YamlValue) : JsonValue =
        match value with
        | YamlValue.Null -> JsonValue.Null
        | YamlValue.Boolean b -> JsonValue.Boolean b
        | YamlValue.Number n -> JsonValue.Float (float n)
        | YamlValue.Float f -> JsonValue.Float f
        | YamlValue.String s -> JsonValue.String s
        | YamlValue.Sequence items -> JsonValue.Array (items |> Array.map ofYaml)
        | YamlValue.Mapping props ->
            props
            |> Array.map (fun (k, v) -> (match k with YamlValue.String s -> s | other -> other.ToString()), ofYaml v)
            |> JsonValue.Record
        | other -> JsonValue.String (other.ToString())

    let private prop (name: string) (value: JsonValue) =
        match value with
        | JsonValue.Record props -> props |> Array.tryFind (fun (k, _) -> k = name) |> Option.map snd
        | _ -> None

    let private str (name: string) (value: JsonValue) =
        match prop name value with
        | Some (JsonValue.String s) -> s
        | _ -> ""

    let private flag (name: string) (value: JsonValue) =
        match prop name value with
        | Some (JsonValue.Boolean b) -> b
        | _ -> false

    let private items (name: string) (value: JsonValue) =
        match prop name value with
        | Some (JsonValue.Array xs) -> xs |> Array.toList
        | _ -> []

    let private intOf (name: string) (value: JsonValue) =
        match prop name value with
        | Some (JsonValue.Integer i) -> Operators.int i
        | Some (JsonValue.Float f) -> Operators.int f
        | _ -> 0

    /// A `metrics` object of a class (ADR038).
    let codeMetricsOf (m: JsonValue) : CodeMetrics =
        { Loc = intOf "loc" m; Lloc = intOf "lloc" m; Cc = intOf "cc" m; CogC = intOf "cogc" m
          Methods = intOf "methods" m; MaxCc = intOf "maxCc" m; MaxCogC = intOf "maxCogC" m }

    /// The optional `metrics` of a class (0.13); missing means not measured.
    let optionalMetrics (v: JsonValue) : CodeMetrics option = prop "metrics" v |> Option.map codeMetricsOf

    /// A `metrics` object of an app, or the `own` of its `shared` (ADR038, ADR039).
    let private totalsOf (m: JsonValue) : CodeTotals =
        { Total = codeMetricsOf m; Types = intOf "types" m
          AnnotatedTypes = intOf "annotatedTypes" m; AnnotatedLloc = intOf "annotatedLloc" m }

    /// The optional `metrics` of an app (0.13); missing means not measured.
    let optionalTotals (v: JsonValue) : CodeTotals option = prop "metrics" v |> Option.map totalsOf

    let private sharedType (v: JsonValue) : SharedType =
        { Name = str "name" v
          Source = str "source" v
          Annotated = (match prop "annotated" v with Some (JsonValue.Boolean b) -> b | _ -> false)
          Metrics = (match prop "metrics" v with Some m -> codeMetricsOf m | None -> CodeMetrics.zero) }

    /// The optional `shared` of an app (0.14, ADR039); missing means no shared projects, or not measured.
    let optionalShared (v: JsonValue) : SharedCode option =
        prop "shared" v
        |> Option.map (fun s ->
            { Own = (match prop "own" s with Some o -> totalsOf o | None -> Totals.empty)
              Types = items "types" s |> List.map sharedType
              Unplaced = items "unplaced" s |> List.map sharedType })

    /// The optional `tags` array (0.10); missing means none.
    let private tags (v: JsonValue) =
        match prop "tags" v with
        | Some (JsonValue.Array xs) -> xs |> Array.choose (function JsonValue.String s -> Some s | _ -> None) |> Tags.normalise
        | _ -> []

    let private direction (s: string) =
        match s with
        | "Upstream" -> Direction.Upstream
        | _ -> Direction.Downstream

    let private interaction (s: string) =
        match s with
        | "Publishes" -> Interaction.Publishes
        | "Consumes" -> Interaction.Consumes
        | _ -> Interaction.Unspecified

    let private relationship (s: string) =
        match s with
        | "Owned" -> Relationship.Owned
        | "Shared" -> Relationship.Shared
        | "Internal" -> Relationship.Internal
        | "External" -> Relationship.External
        // not written: the attribute default
        | "" -> Relationship.Internal
        | other -> failwith $"Unknown relationship '{other}': expected Owned, Shared, Internal or External"

    let private appKind (s: string) =
        match s with
        | "Service" -> AppKind.Service
        | "WebApp" -> AppKind.WebApp
        | "Api" -> AppKind.Api
        | "Worker" -> AppKind.Worker
        | "Database" -> AppKind.Database
        | "Queue" -> AppKind.Queue
        | "Person" -> AppKind.Person
        | "Agent" -> AppKind.Agent
        | "MobileApp" -> AppKind.MobileApp
        | _ -> AppKind.Unspecified

    let private language (s: string) =
        match s with
        | "dotnet" -> Language.DotNet
        | "javascript" -> Language.JavaScript
        | _ -> Language.Unknown

    /// The optional `responsibilities` array (0.16); missing means none.
    let private responsibilityTexts (v: JsonValue) =
        match prop "responsibilities" v with
        | Some (JsonValue.Array items) ->
            items |> Array.toList |> List.choose (function JsonValue.String s -> Some s | _ -> None)
        | _ -> []

    let private responsibility (v: JsonValue) =
        Responsibility { Description = str "description" v
                         ComponentName = str "componentName" v
                         ComponentSource = str "componentSource" v
                         Tags = tags v
                         App = "" }

    let private important (v: JsonValue) =
        Important { Description = str "description" v
                    ComponentName = str "componentName" v
                    ComponentSource = str "componentSource" v
                    Tags = tags v
                    App = ""
                    Responsibilities = responsibilityTexts v }

    /// Before 0.8 (ADR027) the name was `appName`: documents written then are still read, so teams that publish describe
    /// files need not all move at once.
    let private nameOf (v: JsonValue) =
        match str "name" v with
        | "" -> str "appName" v
        | name -> name

    /// The app block: `app` since 0.8, `meta` before.
    let private appBlock (doc: JsonValue) =
        match prop "app" doc with
        | Some _ as found -> found
        | None -> prop "meta" doc

    let private collaborator (v: JsonValue) =
        Collaborator { Direction = direction (str "direction" v)
                       // optional (0.11, ADR030): documents written before it have none
                       Interaction = interaction (str "interaction" v)
                       Tech = str "tech" v
                       Protocol = str "protocol" v
                       DataDescription = str "dataDescription" v
                       Description = str "description" v
                       Name = nameOf v
                       System = str "system" v
                       Relationship = relationship (str "relationship" v)
                       ComponentName = str "componentName" v
                       ComponentSource = str "componentSource" v
                       Repository = str "repository" v
                       Owner = str "owner" v
                       Kind = appKind (str "kind" v)
                       // before `user` (ADR027) a person was a collaborator of kind `Person`: such documents are still read
                       User = flag "user" v || str "kind" v = "Person"
                       Tags = tags v
                       App = ""
                       Responsibilities = responsibilityTexts v }

    let private appInfo (v: JsonValue) =
        AppDecl { Name = nameOf v
                  Description = str "description" v
                  System = str "system" v
                  Repository = str "repository" v
                  Owner = str "owner" v
                  Tech = str "tech" v
                  Kind = appKind (str "kind" v)
                  Lifecycle = str "lifecycle" v
                  Tier = str "tier" v
                  Tags = tags v }

    let private memberKind (s: string) =
        match s with
        | "Property" -> MemberKind.Property
        | "Field" -> MemberKind.Field
        | "Event" -> MemberKind.Event
        | _ -> MemberKind.Method

    let private parameter (v: JsonValue) : Parameter = { Name = str "name" v; Type = str "type" v }

    let private classMember (v: JsonValue) : Member =
        { Name = str "name" v
          Kind = memberKind (str "kind" v)
          Type = str "type" v
          Parameters = items "parameters" v |> List.map parameter }

    let private componentDetail (v: JsonValue) : ComponentDetail =
        { Name = str "name" v
          Source = str "source" v
          Constructors =
              items "constructors" v
              |> List.map (fun c -> match c with
                                    | JsonValue.Array ps -> ps |> Array.toList |> List.map parameter
                                    | _ -> [])
          Members = items "members" v |> List.map classMember
          // 0.6; missing (and in 0.5) means none
          Dependencies =
              items "dependencies" v
              |> List.map (fun d -> { Name = str "name" d; Source = str "source" d; Via = items "via" d |> List.map (fun x -> match x with JsonValue.String s -> s | _ -> "") })
          Metrics = optionalMetrics v }

    let private isApp (doc: JsonValue) =
        match doc with
        | JsonValue.Record _ -> (prop "responsibilities" doc).IsSome || (prop "collaborators" doc).IsSome || (appBlock doc).IsSome
        | _ -> false

    let private ofApp (doc: JsonValue) : App =
        App.ofDescriptors
            [ match appBlock doc with
              | Some m -> appInfo m
              | None -> ()
              yield! items "responsibilities" doc |> List.map responsibility
              yield! items "collaborators" doc |> List.map collaborator
              // 0.9; missing (and before 0.9) means none
              yield! items "importants" doc |> List.map important ]
        |> App.withLanguage (language (str "language" doc))
        // 0.5 at `--detail members`; missing (and in 0.0 to 0.4) means none
        |> App.withComponents (items "components" doc |> List.map componentDetail)
        // 0.13; missing means not measured
        |> fun (a: App) -> { a with Metrics = optionalTotals doc; Shared = optionalShared doc }

    /// 0.15: the optional top-level `systems`. Missing (and before 0.15) means none.
    let private systemDecls (doc: JsonValue) : SystemDescriptor list =
        items "systems" doc
        |> List.map (fun v -> { Name = str "name" v; Description = str "description" v; Owner = str "owner" v; Repository = str "repository" v })
        |> List.filter (fun s -> s.Name <> "")

    /// The systems belong to the document, not to an app: they go on its first app (ADR041).
    let private withSystems (doc: JsonValue) (apps: App list) : App list =
        match apps with
        | first :: rest -> { first with Systems = systemDecls doc } :: rest
        | [] -> []

    /// Version 0.1 documents hold an `apps` array; version 0.0 documents are a single app.
    let private ofDocument (doc: JsonValue) : Result<App list, string> =
        match prop "apps" doc with
        | Some (JsonValue.Array xs) when xs |> Array.forall isApp -> Ok (xs |> Array.toList |> List.map ofApp |> withSystems doc)
        | Some _ -> Error "Not a haya describe document: every entry of 'apps' needs 'responsibilities', 'collaborators' or 'app'"
        | None when isApp doc -> Ok [ ofApp doc ]
        | None -> Error "Not a haya describe document: expected 'apps', 'responsibilities', 'collaborators' or 'app'"

    /// The apps of an already parsed describe document.
    let appsOfJson (doc: JsonValue) : Result<App list, string> = ofDocument doc

    /// Parse describe output. `.yaml`/`.yml` is read as YAML, anything else as JSON.
    let apps (fileName: string) (text: string) : Result<App list, string> =
        let lower = fileName.ToLowerInvariant()
        let isYaml = lower.EndsWith ".yaml" || lower.EndsWith ".yml"
        try
            let doc = if isYaml then ofYaml (YamlValue.Parse text) else JsonValue.Parse text
            appsOfJson doc
        with e -> Error $"Could not parse describe file {fileName}: {e.Message}"

    /// True when the path looks like a describe file rather than a solution or tsconfig.
    let isDescribeFile (path: string) =
        let lower = path.ToLowerInvariant()
        lower.EndsWith ".yaml" || lower.EndsWith ".yml" || (lower.EndsWith ".json" && not (lower.EndsWith "tsconfig.json") && not (lower.EndsWith "jsconfig.json"))
