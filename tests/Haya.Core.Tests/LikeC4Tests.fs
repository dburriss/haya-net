module LikeC4Tests

// The LikeC4 export (ADR040): escaping, ids, the system filter and the two layouts.

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn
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

// ---------------------------------------------------------------- capability sequence views (ADR045)

let private meta name system : Descriptor =
    AppDecl { Name = name; Description = ""; System = system; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Api
              Lifecycle = ""; Tier = ""; Tags = [] }

let private resp desc comp source : Descriptor =
    Responsibility { Description = desc; ComponentName = comp; ComponentSource = source; Tags = []; App = "" }

let private link name system direction interaction label comp source (rs: string list) : Descriptor =
    Collaborator
        { Direction = direction; Interaction = interaction; Tech = ""; Protocol = ""; DataDescription = label
          Description = ""; Name = name; System = system; Relationship = Relationship.Internal; ComponentName = comp
          ComponentSource = source; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; Tags = []; App = ""
          Responsibilities = rs }

let private classOf name source : ComponentDetail =
    { Name = name; Source = source; Constructors = []; Members = []; Metrics = None; Dependencies = [] }

let private appWith (descriptors: Descriptor list) (classes: (string * string) list) : App =
    App.ofDescriptors descriptors |> App.withComponents (classes |> List.map (fun (n, s) -> classOf n s))

let private generated layout system (apps: App list) =
    match LikeC4.generate { cmd layout system with OutputPath = "out" } apps with
    | Ok files -> files
    | Error e -> failwith e

let private singleOf (apps: App list) = generated LikeC4Layout.SingleFile None apps |> List.exactlyOne |> snd

/// The lines of `dynamic view <id> { ... }`, or None when there is no such view.
let private viewLines (text: string) (id: string) : string list option =
    let lines = text.Split('\n') |> List.ofArray
    match lines |> List.tryFindIndex (fun l -> l.Trim() = $"dynamic view {id} {{") with
    | None -> None
    | Some i -> lines |> List.skip (i + 1) |> List.takeWhile (fun l -> l.Trim() <> "}") |> List.map (fun l -> l.Trim()) |> Some

let private steps (text: string) id =
    viewLines text id |> Option.map (List.filter (fun l -> l.Contains " -> "))

// Shop Web takes orders (OrderService) and calls Shipping Service, which books a courier (Courier) and calls Carrier API.
let private shopAndShipping (shipCall: Descriptor list) =
    let shop =
        appWith
            ([ meta "Shop Web" "Shop"; resp "Takes orders" "OrderService" "web/s.cs" ] @ shipCall)
            [ "OrderService", "web/s.cs" ]
    let shipping =
        appWith
            [ meta "Shipping Service" "Shipping"
              resp "Books a courier" "Courier" "ship/k.cs"
              link "Carrier API" "Carriers" Direction.Downstream Interaction.Unspecified "Book" "Courier" "ship/k.cs" [ "Books a courier" ] ]
            [ "Courier", "ship/k.cs" ]
    [ shop; shipping ]

let private shipDirect =
    [ link "Shipping Service" "Shipping" Direction.Downstream Interaction.Unspecified "Ship order" "OrderService" "web/s.cs" [ "Books a courier" ] ]

[<Fact>]
let ``A capability that crosses apps is a sequence view of its steps in order`` () =
    let text = singleOf (shopAndShipping shipDirect)
    let view = (viewLines text "capability_takes-orders_sequence").Value
    Assert.Contains("variant sequence", view)
    Assert.Contains("title 'Shop / Takes orders / Sequence'", view)
    Assert.Contains("description 'Shop Web'", view)
    Assert.Equal<string list>(
        [ "shop.shop_web -> shipping.shipping_service 'Ship order · Books a courier'"
          "shipping.shipping_service -> carriers 'Book · Books a courier'" ],
        (steps text "capability_takes-orders_sequence").Value)
    // the capability of the other app has its own view, entered from the caller
    Assert.True((viewLines text "capability_books-a-courier_sequence").IsSome)

[<Fact>]
let ``Each capability is also a graph view of the same steps, in the same folder`` () =
    let text = singleOf (shopAndShipping shipDirect)
    let graph = (viewLines text "capability_takes-orders_diagram").Value
    Assert.Contains("variant diagram", graph)
    // LikeC4 folds the title's " / " segments into folders: system > capability > graph | sequence
    Assert.Contains("title 'Shop / Takes orders / Graph'", graph)
    Assert.Equal<string list>((steps text "capability_takes-orders_sequence").Value, (steps text "capability_takes-orders_diagram").Value)

[<Fact>]
let ``An event edge is titled as an event`` () =
    let text = singleOf (shopAndShipping [ link "Shipping Service" "Shipping" Direction.Downstream Interaction.Publishes "OrderPlaced" "OrderService" "web/s.cs" [ "Books a courier" ] ])
    Assert.Contains("shop.shop_web -> shipping.shipping_service 'OrderPlaced · Books a courier (event)'", (steps text "capability_takes-orders_sequence").Value)

[<Fact>]
let ``A system that is entered into an app of it is shown as that app`` () =
    // a collaborator naming only a system, whose app then takes the call
    let text = singleOf (shopAndShipping [ link "" "Shipping" Direction.Downstream Interaction.Unspecified "Ship order" "OrderService" "web/s.cs" [ "Books a courier" ] ])
    let s = (steps text "capability_takes-orders_sequence").Value
    Assert.Contains("shop.shop_web -> shipping.shipping_service 'Ship order · Books a courier'", s)
    Assert.DoesNotContain(s, fun l -> l.Contains "-> shipping '")

[<Fact>]
let ``A capability that calls nothing gets no view`` () =
    let text = singleOf [ appWith [ meta "Shop Web" "Shop"; resp "Takes orders" "OrderService" "web/s.cs" ] [ "OrderService", "web/s.cs" ] ]
    Assert.DoesNotContain("dynamic view", text)
    Assert.DoesNotContain("variant sequence", text)

[<Fact>]
let ``Capabilities with the same slug get numbered ids, and every id is a valid name`` () =
    let apps =
        [ appWith
            [ meta "Shop Web" "Shop"
              resp "Takes orders" "A" "a.cs"
              resp "Takes-orders" "B" "b.cs"
              resp "2fa login" "C" "c.cs"
              resp "Index" "D" "d.cs"
              link "Shipping Service" "Shipping" Direction.Downstream Interaction.Unspecified "Go" "A" "a.cs" [ "Takes orders"; "Takes-orders"; "2fa login"; "Index" ]
              link "Shipping Service" "Shipping" Direction.Downstream Interaction.Unspecified "Go" "B" "b.cs" [ "Takes orders"; "Takes-orders"; "2fa login"; "Index" ]
              link "Shipping Service" "Shipping" Direction.Downstream Interaction.Unspecified "Go" "C" "c.cs" [ "Takes orders"; "Takes-orders"; "2fa login"; "Index" ]
              link "Shipping Service" "Shipping" Direction.Downstream Interaction.Unspecified "Go" "D" "d.cs" [ "Takes orders"; "Takes-orders"; "2fa login"; "Index" ] ]
            [ "A", "a.cs"; "B", "b.cs"; "C", "c.cs"; "D", "d.cs" ]
          appWith
            [ meta "Shipping Service" "Shipping"
              resp "Takes orders" "X" "x.cs"
              resp "Takes-orders" "X" "x.cs"
              resp "2fa login" "X" "x.cs"
              resp "Index" "X" "x.cs" ]
            [ "X", "x.cs" ] ]
    let text = singleOf apps
    let ids =
        text.Split('\n')
        |> Array.choose (fun l -> let t = l.Trim() in if t.StartsWith "dynamic view " then Some (t.Substring(13).Split(' ').[0]) else None)
        |> List.ofArray
    Assert.Contains("capability_takes-orders_sequence", ids)
    Assert.Contains("capability_takes-orders-2_sequence", ids)
    // a leading digit is covered by the prefix; the capability called "Index" does not take the overview's name
    Assert.Contains("capability_2fa-login_sequence", ids)
    Assert.Contains("capability_index_sequence", ids)
    Assert.Equal(ids.Length, (List.distinct ids).Length)
    let valid (id: string) = id <> "" && not (System.Char.IsDigit id.[0]) && id |> Seq.forall (fun c -> System.Char.IsLetterOrDigit c || c = '-' || c = '_')
    Assert.All(ids, fun id -> Assert.True(valid id, id))

[<Fact>]
let ``The system filter omits views whose participants are not in the model`` () =
    let apps = shopAndShipping shipDirect
    // Carriers is only reached from Shipping, so filtering to Shop drops it and with it the whole takes-orders view
    let filtered = generated LikeC4Layout.SingleFile (Some "Shop") apps |> List.exactlyOne |> snd
    Assert.DoesNotContain("system carriers", filtered)
    Assert.True((viewLines filtered "capability_takes-orders_sequence").IsNone)
    // unfiltered, the same view is there
    Assert.True((viewLines (singleOf apps) "capability_takes-orders_sequence").IsSome)
    // every step of a kept view names elements that are in the model
    for line in filtered.Split('\n') |> Array.filter (fun l -> l.Contains " -> " && l.StartsWith "    ") do
        Assert.DoesNotContain("carriers", line)

[<Fact>]
let ``Split layout puts the capability views in views.c4 only`` () =
    let files = generated LikeC4Layout.SplitFiles None (shopAndShipping shipDirect) |> Map.ofList
    Assert.Contains("dynamic view capability_takes-orders_sequence {", files.["out/views.c4"])
    Assert.DoesNotContain("dynamic view", files.["out/model.c4"])
    Assert.DoesNotContain("variant sequence", files.["out/model.c4"])
    Assert.DoesNotContain("dynamic view", files.["out/specification.c4"])

let private exampleApps =
    lazy (
        task {
            let! sln = "../../../../../examples/dotnet/Example.sln" |> Roslyn.openSolutionWith [ "Configuration", DescriptorTests.configuration ]
            return! sln |> Descriptors.getAnalysisWithOptions { Members = true; TypeGraph = false; Metrics = false } Roslyn.ReferenceOptions.none "" Descriptors.attributeNames
        } |> Async.AwaitTask |> Async.RunSynchronously
        |> fun a -> Partition.apps a.Projects a.Components |> fst |> List.map (_.App))

[<Fact>]
let ``The example's order processing view steps into the receipt worker`` () =
    let text = singleOf exampleApps.Value
    let view = (viewLines text "capability_handles-order-processing_sequence").Value
    Assert.Contains("variant sequence", view)
    Assert.Contains("ordering.payment_events -> ordering.receipt_worker 'PaymentCompleted · Turns each completed payment into a receipt to send (event)'", view)
