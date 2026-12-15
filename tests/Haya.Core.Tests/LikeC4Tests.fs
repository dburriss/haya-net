module LikeC4Tests

// The LikeC4 export (ADR040): escaping, ids, the system filter and the two layouts.

open Haya.Core
open Haya.Core.Analysis
open Xunit

let private nasty = "Orders, Inc. (EU) says 'hi' \\ back\nslash #1"

let private collaborator system name : CollaboratorDescriptor =
    { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = "HTTPS"; Protocol = "HTTPS"; DataDescription = nasty
      Description = nasty; Name = name; System = system; Relationship = Relationship.External; ComponentName = ""; ComponentSource = ""
      Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] }

let private app system name collaborators : App =
    { Info = Some { Name = name; Description = nasty; System = system; Repository = ""; Owner = "Team"; Tech = ""
                    Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [ "Pay Ment"; "pci" ] }
      Language = Language.Unknown
      Components = []
      Responsibilities = []
      Importants = []
      Collaborators = collaborators
      Metrics = None
      Shared = None; Systems = [] }

// Shop.Web -> Billing (external), Shop.Web and Shop.Admin share a system; Other.Thing is unconnected.
let private apps : App list =
    [ app "Shop" "Web" [ collaborator "Billing" "Billing" ]
      app "Shop" "Admin" []
      app "Other" "1 Thing" [] ]

let private cmd layout system : LikeC4Command =
    { InputPaths = []; OutputPath = "out"; Layout = layout; System = system; CurrentDirectory = "" }

let private single system =
    match LikeC4.generate (cmd LikeC4Layout.SingleFile system) apps with
    | Ok [ (_, text) ] -> text
    | other -> failwith $"{other}"

[<Fact>]
let ``Text is escaped and ids are valid LikeC4 names`` () =
    let text = single None
    Assert.Contains("\\'hi\\'", text)
    Assert.Contains("\\\\ back slash", text)
    // a name starting with a digit gets a leading underscore
    Assert.Contains("api _1_thing '1 Thing'", text)
    Assert.Contains("#pay-ment", text)

[<Fact>]
let ``Apps are nested in their system and relationships use dotted paths`` () =
    let text = single None
    Assert.Contains("system shop 'Shop' {", text)
    Assert.Contains("shop.web -> billing", text)
    Assert.Contains("view shop_view of shop {", text)

[<Fact>]
let ``The system filter keeps the system and its direct connections only`` () =
    let text = single (Some "billing")
    Assert.Contains("system billing", text)
    Assert.Contains("api web", text)
    Assert.DoesNotContain("api admin", text)
    Assert.DoesNotContain("system other", text)
    // the system found by id, whatever the case
    Assert.Contains("system shop", single (Some "SHOP"))

[<Fact>]
let ``An unknown system is an error that lists the known ones`` () =
    match LikeC4.generate (cmd LikeC4Layout.SingleFile (Some "nope")) apps with
    | Error e ->
        Assert.Contains("Unknown system 'nope'", e)
        Assert.Contains("Shop", e)
    | Ok _ -> failwith "expected an error"

[<Fact>]
let ``Split layout writes the same content in three files`` () =
    match LikeC4.generate (cmd LikeC4Layout.SplitFiles None) apps with
    | Ok files ->
        Assert.Equal<string list>([ "out/specification.c4"; "out/model.c4"; "out/views.c4" ], files |> List.map fst)
        let joined = files |> List.map snd |> String.concat "\n"
        for line in (single None).Split('\n') |> Array.filter (fun l -> l <> "" && not (l.StartsWith "//")) do
            Assert.Contains(line, joined)
    | Error e -> failwith e

[<Fact>]
let ``A repository becomes a bare link and only when it is a usable URL`` () =
    let withRepo repo =
        let a = app "Shop" "Web" []
        { a with Info = a.Info |> Option.map (fun i -> { i with Repository = repo }) }
    let text repo =
        match LikeC4.generate (cmd LikeC4Layout.SingleFile None) [ withRepo repo ] with
        | Ok [ (_, t) ] -> t
        | other -> failwith $"{other}"
    Assert.Contains("link https://github.com/org/web\n", text "https://github.com/org/web")
    Assert.DoesNotContain("link ", text "org/web")
    Assert.DoesNotContain("link ", text "https://example.com/a b")
