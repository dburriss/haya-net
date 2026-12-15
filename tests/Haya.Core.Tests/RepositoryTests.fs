module RepositoryTests

// ADR037: a repository is resolved to a full URL when the apps are made, so a describe file holds no slug.

open Haya.Core
open Haya.Core.Analysis
open Xunit

let private appDecl name repository : Descriptor =
    AppDecl { Name = name; Description = ""; System = "S"; Repository = repository; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }

let private collab (cls: string) repository : Descriptor =
    Collaborator
        { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = ""; DataDescription = ""; Description = ""
          Name = "Other"; System = "S"; Relationship = Relationship.Internal; ComponentName = cls; ComponentSource = $"{cls}.cs"
          Repository = repository; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] }

let private project descriptors : ProjectContent = { Project = "P"; Descriptors = descriptors; AppClasses = []; Uses = [] }

let private ghe = { BaseUrl = "https://ghe.example.com"; Default = "" }

let private repositoryOf (settings: RepositorySettings) descriptors =
    let apps, diagnostics = Partition.appsWith settings [] [ project descriptors ] []
    (App.info apps.Head.App).Repository, apps.Head.App.Collaborators |> List.map (_.Repository), diagnostics |> List.map (_.Message)

[<Fact>]
let ``A slug is expanded against the base url`` () =
    let app, _, diagnostics = repositoryOf ghe [ appDecl "Api" "org/api" ]
    Assert.Equal("https://ghe.example.com/org/api", app)
    Assert.Empty diagnostics

[<Fact>]
let ``The built-in settings put a slug on github.com`` () =
    let app, _, _ = repositoryOf RepositorySettings.builtIn [ appDecl "Api" "org/api" ]
    Assert.Equal("https://github.com/org/api", app)

[<Fact>]
let ``A url is kept as written, and so is a value that is not a slug`` () =
    Assert.Equal("https://git.example.org/org/api", (let a, _, _ = repositoryOf ghe [ appDecl "Api" "https://git.example.org/org/api" ] in a))
    Assert.Equal("a/b/c", (let a, _, _ = repositoryOf ghe [ appDecl "Api" "a/b/c" ] in a))
    Assert.Equal("", (let a, _, _ = repositoryOf ghe [ appDecl "Api" "" ] in a))

[<Fact>]
let ``An app with no repository takes the default, which is expanded too`` () =
    let settings = { ghe with Default = "org/shop" }
    let app, _, _ = repositoryOf settings [ appDecl "Api" "" ]
    Assert.Equal("https://ghe.example.com/org/shop", app)
    let url, _, _ = repositoryOf { ghe with Default = "https://git.example.org/org/shop" } [ appDecl "Api" "" ]
    Assert.Equal("https://git.example.org/org/shop", url)

[<Fact>]
let ``An app's own repository beats the default`` () =
    let app, _, _ = repositoryOf { ghe with Default = "org/shop" } [ appDecl "Api" "org/api" ]
    Assert.Equal("https://ghe.example.com/org/api", app)

[<Fact>]
let ``A collaborator gets its slug expanded but never the default`` () =
    let _, collaborators, _ = repositoryOf { ghe with Default = "org/shop" } [ appDecl "Api" ""; collab "A" "org/other"; collab "B" "" ]
    Assert.Equal<string list>([ "https://ghe.example.com/org/other"; "" ], collaborators)

[<Fact>]
let ``Nothing is resolved without settings`` () =
    let apps, _ = Partition.apps [ project [ appDecl "Api" "org/api" ] ] []
    Assert.Equal("org/api", (App.info apps.Head.App).Repository)

[<Fact>]
let ``A base that holds the owner is warned about and not rewritten`` () =
    let app, _, diagnostics = repositoryOf { BaseUrl = "https://github.com/dburriss"; Default = "" } [ appDecl "Api" "dburriss/haya-net" ]
    Assert.Equal("https://github.com/dburriss/dburriss/haya-net", app)
    let warning = Assert.Single diagnostics
    Assert.Contains("repository.baseUrl should not include the owner", warning)
    Assert.Contains("https://github.com/dburriss/dburriss/haya-net", warning)

[<Fact>]
let ``The same warning is given once for an app and its collaborators`` () =
    let _, _, diagnostics = repositoryOf { BaseUrl = "https://github.com/org"; Default = "" } [ appDecl "Api" "org/api"; collab "A" "org/api" ]
    Assert.Single diagnostics |> ignore

[<Fact>]
let ``A slug and its url no longer conflict when two describe inputs are merged`` () =
    let one = Partition.appsWith ghe [] [ project [ appDecl "Api" "org/api" ] ] [] |> fst |> List.map (_.App)
    let two = Partition.appsWith ghe [] [ project [ appDecl "Api" "https://ghe.example.com/org/api" ] ] [] |> fst |> List.map (_.App)
    let _, warnings = Merge.apps (one @ two)
    Assert.DoesNotContain(warnings, fun w -> w.Contains "repository")
