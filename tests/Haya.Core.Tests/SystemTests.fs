module SystemTests

// ADR041: what is said about a system as a whole: the `[System]` attribute and the `systems` section of the configuration.

open Haya.Core
open Haya.Core.Analysis
open Xunit

let private appDecl system name repository : Descriptor =
    AppDecl { Name = name; Description = ""; System = system; Repository = repository; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }

let private systemDecl name description owner repository : Descriptor =
    SystemDecl { Name = name; Description = description; Owner = owner; Repository = repository }

let private collab system name description : CollaboratorDescriptor =
    { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = ""; Description = description
      Name = name; System = system; Relationship = Relationship.External; ComponentName = "C"; ComponentSource = "C.cs"
      Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] }

let private project name descriptors : ProjectContent = { Project = name; Descriptors = descriptors; AppClasses = []; Uses = [] }

let private none : RepositorySettings = RepositorySettings.none
let private ghe : RepositorySettings = { BaseUrl = "https://ghe.example.com"; Default = "" }

let private partition settings configured projects =
    let apps, diagnostics = Partition.appsWith settings configured projects []
    apps |> List.map (_.App), diagnostics |> List.map (_.Message)

let private systemsOf (apps: App list) = apps |> List.collect (_.Systems)

let private node (name: string) (apps: App list) =
    Graph.ofApps Detail.Apps apps |> fun g -> g.Nodes |> List.find (fun n -> n.Kind = Graph.NodeKind.System && n.Name = name)

// ---------------------------------------------------------------------------------------------- the model

[<Fact>]
let ``A declared system is on the analysis and its own system node says it`` () =
    let apps, diagnostics = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "Sells things" "Shop Team" "" ] ]
    Assert.Empty diagnostics
    let n = node "Shop" apps
    Assert.Equal("Sells things", n.Description)
    Assert.Equal("Shop Team", n.Owner)
    Assert.True n.OwnSystem

[<Fact>]
let ``A system without a declaration has no text`` () =
    let apps, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" "" ] ]
    Assert.Empty (systemsOf apps)
    Assert.Equal("", (node "Shop" apps).Description)

[<Fact>]
let ``The first non-empty value wins and a different one is a warning`` () =
    let apps, diagnostics =
        partition none []
            [ project "A" [ appDecl "Shop" "Web" ""; systemDecl "shop" "" "Team A" "" ]
              project "B" [ systemDecl "Shop" "First" "Team B" ""; systemDecl "SHOP" "Second" "" "" ] ]
    let s = Assert.Single (systemsOf apps)
    Assert.Equal("First", s.Description)
    Assert.Equal("Team A", s.Owner)
    Assert.Contains(diagnostics, fun d -> d.Contains "Conflicting description for system" && d.Contains "keeping 'First'")
    Assert.Contains(diagnostics, fun d -> d.Contains "Conflicting owner for system" && d.Contains "keeping 'Team A'")

[<Fact>]
let ``A system no app or collaborator is in is dropped, with a warning`` () =
    let apps, diagnostics = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Ghost" "Boo" "" "" ] ]
    Assert.Empty (systemsOf apps)
    Assert.Contains(diagnostics, fun d -> d.Contains "'Ghost'" && d.Contains "no app or collaborator")

[<Fact>]
let ``A system that only a collaborator is in can be described`` () =
    let withCollaborator = { App.ofDescriptors [ appDecl "Shop" "Web" ""; Collaborator (collab "Billing" "Invoices" "") ] with Language = Language.Unknown }
    let inCode = [ project "P" (withCollaborator |> fun a -> [ appDecl "Shop" "Web" ""; Collaborator (collab "Billing" "Invoices" "from the collaborator"); systemDecl "Billing" "Bills customers" "" "" ]) ]
    let apps, diagnostics = partition none [] inCode
    Assert.Empty diagnostics
    let n = node "Billing" apps
    Assert.Equal("Bills customers", n.Description)
    Assert.False n.OwnSystem

[<Fact>]
let ``A declaration beats a collaborator's text for a system that is not ours, which fills the gaps`` () =
    let apps, _ =
        partition none []
            [ project "P" [ appDecl "Shop" "Web" ""
                            Collaborator { collab "Billing" "Invoices" "said by a collaborator" with Owner = "Collab Owner" }
                            systemDecl "Billing" "Declared" "" "" ] ]
    let n = node "Billing" apps
    Assert.Equal("Declared", n.Description)
    Assert.Equal("Collab Owner", n.Owner)

[<Fact>]
let ``Without a declaration a collaborator still describes a system that is not ours`` () =
    let apps, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; Collaborator (collab "Billing" "Invoices" "said by a collaborator") ] ]
    Assert.Equal("said by a collaborator", (node "Billing" apps).Description)

// ---------------------------------------------------------------------------------------------- the configuration

let private configured name description owner repository : SystemDescriptor = { Name = name; Description = description; Owner = owner; Repository = repository }

[<Fact>]
let ``The configuration fills what the attribute leaves empty`` () =
    let apps, _ = partition none [ configured "Shop" "From config" "Config Team" "" ] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "From code" "" "" ] ]
    let s = Assert.Single (systemsOf apps)
    Assert.Equal("From code", s.Description)
    Assert.Equal("Config Team", s.Owner)

[<Fact>]
let ``The configuration alone describes a system, and that is not a conflict`` () =
    let apps, diagnostics = partition none [ configured "Shop" "From config" "" "" ] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "From code" "" "" ] ]
    Assert.Empty diagnostics
    Assert.Equal("From code", (Assert.Single (systemsOf apps)).Description)
    let only, _ = partition none [ configured "shop" "From config" "" "" ] [ project "P" [ appDecl "Shop" "Web" "" ] ]
    Assert.Equal("From config", (node "Shop" only).Description)

[<Fact>]
let ``The configuration may name systems this analysis does not have`` () =
    let apps, diagnostics = partition none [ configured "Elsewhere" "x" "" "" ] [ project "P" [ appDecl "Shop" "Web" "" ] ]
    Assert.Empty diagnostics
    Assert.Empty (systemsOf apps)

// ---------------------------------------------------------------------------------------------- repository precedence

let private repositoryOf (apps: App list) (name: string) =
    apps |> List.pick (fun a -> a.Info |> Option.filter (fun i -> i.Name = name) |> Option.map (_.Repository))

[<Fact>]
let ``An app that names no repository takes its system's, then the default`` () =
    let descriptors = [ appDecl "Shop" "Web" ""; appDecl "Other" "Api" ""; systemDecl "Shop" "" "" "org/shop" ]
    let apps, _ = partition { ghe with Default = "org/default" } [] [ project "P" descriptors ]
    Assert.Equal("https://ghe.example.com/org/shop", repositoryOf apps "Web")
    Assert.Equal("https://ghe.example.com/org/default", repositoryOf apps "Api")

[<Fact>]
let ``An app's own repository beats its system's`` () =
    let apps, _ = partition ghe [] [ project "P" [ appDecl "Shop" "Web" "org/web"; systemDecl "Shop" "" "" "org/shop" ] ]
    Assert.Equal("https://ghe.example.com/org/web", repositoryOf apps "Web")
    Assert.Equal("https://ghe.example.com/org/shop", (Assert.Single (systemsOf apps)).Repository)

[<Fact>]
let ``A system's repository from the configuration reaches the apps as well`` () =
    let apps, _ = partition ghe [ configured "Shop" "" "" "org/shop" ] [ project "P" [ appDecl "Shop" "Web" "" ] ]
    Assert.Equal("https://ghe.example.com/org/shop", repositoryOf apps "Web")

[<Fact>]
let ``A collaborator never takes the repository of a system`` () =
    let apps, _ = partition ghe [] [ project "P" [ appDecl "Shop" "Web" ""; Collaborator (collab "Shop" "Other" ""); systemDecl "Shop" "" "" "org/shop" ] ]
    let c = apps |> List.collect (_.Collaborators) |> List.exactlyOne
    Assert.Equal("", c.Repository)

// ---------------------------------------------------------------------------------------------- describe files

let private roundTrip (apps: App list) =
    let text = Describe.serialize { InputPaths = []; OutputPath = ""; Detail = Detail.Apps; Format = DataFormat.Json; CurrentDirectory = "" } apps
    text, Decode.apps "x.json" text |> function Ok a -> a | Error m -> failwith m

[<Fact>]
let ``The systems are written once, in the version 0.15 document, and read back`` () =
    let apps, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; appDecl "Shop" "Admin" ""; systemDecl "Shop" "Sells things" "Shop Team" "https://git.example.com/org/shop" ] ]
    let text, back = roundTrip apps
    Assert.Contains("\"version\": \"0.16\"", text)
    Assert.Equal(1, (text.Split("\"systems\"").Length) - 1)
    let s = Assert.Single (systemsOf back)
    Assert.Equal({ Name = "Shop"; Description = "Sells things"; Owner = "Shop Team"; Repository = "https://git.example.com/org/shop" }, s)

[<Fact>]
let ``A document with no described system has no systems key`` () =
    let apps, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" "" ] ]
    let text, back = roundTrip apps
    Assert.DoesNotContain("systems", text)
    Assert.Empty (systemsOf back)

[<Fact>]
let ``A document written before 0.15 is still read`` () =
    let old = """{ "apps": [ { "app": { "name": "Web", "system": "Shop", "description": "", "repository": "", "owner": "" }, "collaborators": [], "responsibilities": [] } ], "detail": "apps", "version": "0.14" }"""
    match Decode.apps "old.json" old with
    | Ok apps -> Assert.Empty (systemsOf apps); Assert.Equal(1, apps.Length)
    | Error m -> failwith m

[<Fact>]
let ``Merging describe files joins their systems and warns about a conflict`` () =
    let a, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "One" "" "" ] ]
    let b, _ = partition none [] [ project "P" [ appDecl "Shop" "Admin" ""; systemDecl "Shop" "Two" "Team" "" ] ]
    let merged, warnings = Merge.apps (a @ b)
    let s = Assert.Single (systemsOf merged)
    Assert.Equal("One", s.Description)
    Assert.Equal("Team", s.Owner)
    Assert.Contains(warnings, fun w -> w.Contains "Conflicting description for system 'Shop'")

// ---------------------------------------------------------------------------------------------- renderers

[<Fact>]
let ``Datadog gives a described system its description and owner`` () =
    let apps, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "Sells things" "Shop Team" "" ] ]
    let system = Datadog.genEntities apps |> List.find (fun e -> e.Kind = "system")
    Assert.Equal("Sells things", system.Description)
    Assert.Equal("Shop Team", system.Owner)

[<Fact>]
let ``Backstage adds a domain only for a described system`` () =
    let cmd : BackstageCommand = { InputPaths = []; OutputPath = ""; Format = DataFormat.Yaml; CurrentDirectory = "" }
    let plain, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" "" ] ]
    Assert.DoesNotContain("kind: Domain", Backstage.generateCatalog cmd plain)
    let described, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "Sells things" "Shop Team" "" ] ]
    let text = Backstage.generateCatalog cmd described
    Assert.Contains("kind: Domain", text)
    Assert.Contains("Sells things", text)

[<Fact>]
let ``LikeC4 shows the description of a described system`` () =
    let apps, _ = partition none [] [ project "P" [ appDecl "Shop" "Web" ""; systemDecl "Shop" "Sells things" "" "" ] ]
    let cmd : LikeC4Command = { InputPaths = []; OutputPath = "out"; Layout = LikeC4Layout.SingleFile; System = None; CurrentDirectory = "" }
    match LikeC4.generate cmd apps with
    | Ok [ (_, text) ] ->
        Assert.Contains("summary 'Sells things'", text)
        // the system's view card shows the view's own description
        Assert.Contains("description 'Sells things'", text)
    | other -> failwithf "unexpected %A" other

// ---------------------------------------------------------------------------------------------- the configuration file

[<Fact>]
let ``The systems section of a config file is read, with names that hold spaces and dots`` () =
    let json = """{ "systems": { "Order Management": { "description": "Takes orders", "owner": "Orders" }, "Acme.Pay": { "repository": "org/pay" } } }"""
    match Config.ofJson json with
    | Error m -> failwith m
    | Ok (layer, warnings) ->
        Assert.Empty warnings
        let cfg : Config.Resolved = { Values = layer |> Map.map (fun _ v -> v, Config.Local "f"); Warnings = [] }
        let systems = Config.systems cfg |> List.sortBy (_.Name)
        Assert.Equal<SystemDescriptor list>(
            [ { Name = "Acme.Pay"; Description = ""; Owner = ""; Repository = "org/pay" }
              { Name = "Order Management"; Description = "Takes orders"; Owner = "Orders"; Repository = "" } ], systems)

[<Fact>]
let ``A wrong field or a value that is not valid in the systems section is reported`` () =
    match Config.ofJson """{ "systems": { "Shop": { "colour": "red" } } }""" with
    | Ok (_, warnings) -> Assert.Contains(warnings, fun w -> w.Contains "systems.Shop.colour")
    | Error m -> failwith m
    match Config.ofJson """{ "systems": { "Shop": { "repository": "not a repository" } } }""" with
    | Error m -> Assert.Contains("systems.Shop.repository", m)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``A system's settings are written back as a nested document`` () =
    match Config.ofJson """{ "output": { "path": "docs" }, "systems": { "Shop": { "description": "Sells" } } }""" with
    | Error m -> failwith m
    | Ok (layer, _) ->
        let text = Serializer.toJson (Config.toJson layer)
        Assert.Contains("\"Shop\"", text)
        Assert.Contains("\"description\": \"Sells\"", text)

[<Fact>]
let ``A system name with a dot is written as one key`` () =
    match Config.ofJson """{ "systems": { "Acme.Pay": { "repository": "org/pay", "owner": "Pay team" } } }""" with
    | Error m -> failwith m
    | Ok (layer, _) ->
        let text = Serializer.toJson (Config.toJson layer)
        Assert.Contains("\"Acme.Pay\"", text)
        Assert.DoesNotContain("\"Acme\"", text)

[<Fact>]
let ``The level 1 diagram says what a described system is, and borrows an app's text otherwise`` () =
    let withApp name (description: string) =
        AppDecl { Name = name; Description = description; System = "Shop"; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }
    let borrowed, _ = partition none [] [ project "P" [ withApp "Web" "An app's text" ] ]
    Assert.Contains("\"An app's text\")", Diagram.sprintMermaidC4L1 borrowed)
    let described, _ = partition none [] [ project "P" [ withApp "Web" "An app's text"; systemDecl "Shop" "The system's text" "" "" ] ]
    let text = Diagram.sprintMermaidC4L1 described
    Assert.Contains("\"The system's text\")", text)
    Assert.DoesNotContain("An app's text", text)
