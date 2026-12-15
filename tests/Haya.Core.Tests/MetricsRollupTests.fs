module MetricsRollupTests

// ADR038 in Haya.Core: the roll-up arithmetic, the sharing of a project several apps hold (`Index.attribute`), the system total that
// counts a shared type once, persistence, the describe format and what `show` prints. The analysers are in MetricsTests.fs.

open Haya.Core
open Haya.Core.Analysis
open Xunit

let private m loc lloc cc cogc methods maxCc maxCogC : CodeMetrics =
    { Loc = loc; Lloc = lloc; Cc = cc; CogC = cogc; Methods = methods; MaxCc = maxCc; MaxCogC = maxCogC }

/// A type node whose name is its key and whose source is `<name>.cs`.
let private node key (metrics: CodeMetrics option) (isAbstract: bool) : TypeNode =
    { Key = key; Name = key; Source = key + ".cs"; Abstract = isAbstract; Line = 1; Metrics = metrics }

/// 10 lines, 8 of code, cc 2, cognitive 1, one method.
let private plain key = node key (Some (m 10 8 2 1 1 2 1)) false

let private edge f t : TypeEdge = { From = f; To = t; Inherits = false }
let private inherits f t : TypeEdge = { From = f; To = t; Inherits = true }

let private comp (name: string) : ComponentDetail =
    { Name = name; Source = name + ".cs"; Constructors = []; Members = []; Dependencies = []; Metrics = None }

let private appOf name system (components: ComponentDetail list) : App =
    let meta : AppDescriptor =
        { Name = name; Description = ""; System = system; Repository = ""; Owner = ""; Tech = ""; Kind = AppKind.Unspecified; Lifecycle = ""; Tier = ""; Tags = [] }
    // an annotated class has a descriptor as well as its details
    let annotated =
        components |> List.map (fun c -> Responsibility { Description = "does " + c.Name; ComponentName = c.Name; ComponentSource = c.Source; App = ""; Tags = [] })
    App.ofDescriptors (AppDecl meta :: annotated) |> App.withComponents components

let private partitioned (app: App) projects : PartitionedApp = { App = app; Projects = projects }

let private ownGraph name nodes : Index.TypeGraph = { App = name; Nodes = nodes; Edges = [] }

/// Two apps that share one project (so neither owns a type of it). A1 and B1 are their annotated classes; H is reached by both,
/// HA only by A, O by nobody.
let private scenario () =
    let a = appOf "A" "S" [ comp "A1" ]
    let b = appOf "B" "S" [ comp "B1" ]
    let pool = [ plain "A1"; plain "B1"; plain "H"; plain "HA"; plain "O" ]
    let edges = [ edge "A1" "HA"; edge "A1" "H"; edge "B1" "H" ]
    Index.attribute [ partitioned a []; partitioned b [] ] [ ownGraph "A" []; ownGraph "B" [] ] pool edges

let private appNamed (name: string) (apps: App list) = apps |> List.find (fun a -> a.Info.Value.Name = name)

// ---------------------------------------------------------------------------------------------------------- arithmetic

[<Fact>]
let ``Totals add the raw sums and take the worst of the maxima, and an average is taken from the sums`` () =
    let a = node "a" (Some (m 20 16 10 6 2 7 4)) false
    let b = node "b" (Some (m 40 30 2 1 8 1 1)) false
    let notMeasured = node "c" None false
    let t = Totals.ofNodes (fun n -> n.Key = "a") [ a; b; notMeasured ]
    Assert.Equal(2, t.Types)
    Assert.Equal(1, t.AnnotatedTypes)
    Assert.Equal(16, t.AnnotatedLloc)
    Assert.Equal(46, t.Total.Lloc)
    Assert.Equal(12, t.Total.Cc)
    Assert.Equal(10, t.Total.Methods)
    Assert.Equal(7, t.Total.MaxCc)
    Assert.Equal(4, t.Total.MaxCogC)
    // 12 / 10: not the mean of the two types' averages (5 and 0.25)
    Assert.Equal(Some 1.2, Totals.typicalCc t)
    Assert.Equal(Some (12.0 / 46.0 * 100.0), Totals.densityCc t)
    Assert.Equal(Some 23.0, Totals.meanTypeLloc t)

[<Fact>]
let ``With nothing to divide by an average is none, not zero`` () =
    let interfaces = Totals.ofNodes (fun _ -> false) [ node "i" (Some (m 3 3 0 0 0 0 0)) false ]
    Assert.Equal(None, Totals.typicalCc interfaces)
    Assert.Equal(None, Totals.typicalCogC interfaces)
    Assert.Equal(None, Totals.nonEmpty Totals.empty)
    Assert.Equal(None, Totals.annotatedShareOfTypes Totals.empty)

[<Fact>]
let ``Two parts of one app add up when apps are merged`` () =
    let part n : App = { appOf "A" "S" [] with Metrics = Totals.ofNodes (fun _ -> false) [ plain n ] |> Totals.nonEmpty }
    let merged, _ = Merge.apps [ part "x"; part "y" ]
    Assert.Equal(1, merged.Length)
    Assert.Equal(2, merged.Head.Metrics.Value.Types)
    Assert.Equal(4, merged.Head.Metrics.Value.Total.Cc)

// ---------------------------------------------------------------------------------------------------------- attribution

[<Fact>]
let ``A type of a shared project counts in each app that owns or reaches it, and in no other`` () =
    let apps, _ = scenario ()
    let a, b = appNamed "A" apps, appNamed "B" apps
    // A: its own class, H and HA. B: its own class and H
    Assert.Equal(3, a.Metrics.Value.Types)
    Assert.Equal(1, a.Metrics.Value.AnnotatedTypes)
    Assert.Equal(2, b.Metrics.Value.Types)
    Assert.Equal<string list>([ "A1"; "H"; "HA" ], (a.Shared.Value.Types |> List.map (_.Name)))
    Assert.Equal<string list>([ "B1"; "H" ], (b.Shared.Value.Types |> List.map (_.Name)))
    // the annotated class is flagged, and the app's own code is what is left of its total
    Assert.Equal<bool list>([ true; false; false ], a.Shared.Value.Types |> List.map (_.Annotated))
    Assert.Equal(0, a.Shared.Value.Own.Types)

[<Fact>]
let ``The types nobody reaches are carried by every app, and the graphs are the apps' own`` () =
    let apps, graphs = scenario ()
    Assert.Equal<string list>([ "O" ], (appNamed "A" apps).Shared.Value.Unplaced |> List.map (_.Name))
    Assert.Equal<string list>([ "O" ], (appNamed "B" apps).Shared.Value.Unplaced |> List.map (_.Name))
    Assert.Equal<string list>([ "A"; "B" ], graphs |> List.map (_.App))

[<Fact>]
let ``The walk stops at an annotated class: what a neighbour app's class reaches is not reached through it`` () =
    let a = appOf "A" "S" [ comp "A1" ]
    let b = appOf "B" "S" [ comp "B1" ]
    let pool = [ plain "A1"; plain "B1"; plain "X" ]
    let edges = [ edge "A1" "B1"; edge "B1" "X" ]
    let apps, _ = Index.attribute [ partitioned a []; partitioned b [] ] [ ownGraph "A" []; ownGraph "B" [] ] pool edges
    Assert.Equal(1, (appNamed "A" apps).Metrics.Value.Types)
    Assert.Equal(2, (appNamed "B" apps).Metrics.Value.Types)

[<Fact>]
let ``Reaching an abstract type by use reaches its implementers`` () =
    let a = appOf "A" "S" [ comp "A1" ]
    let pool = [ plain "A1"; node "IFoo" (Some (m 3 3 0 0 0 0 0)) true; plain "Impl"; plain "Other" ]
    let edges = [ edge "A1" "IFoo"; inherits "Impl" "IFoo" ]
    let apps, _ = Index.attribute [ partitioned a [] ] [ ownGraph "A" [] ] pool edges
    Assert.Equal<string list>([ "A1"; "IFoo"; "Impl" ], (appNamed "A" apps).Shared.Value.Types |> List.map (_.Name))
    Assert.Equal(3, (appNamed "A" apps).Metrics.Value.Types)

[<Fact>]
let ``The types of an app's own projects count in it and need no reaching`` () =
    let a = appOf "A" "S" [ comp "A1" ]
    let own = ownGraph "A" [ plain "A1"; plain "Helper" ]
    let apps, _ = Index.attribute [ partitioned a [ "P" ] ] [ own ] [] []
    Assert.Equal(2, (appNamed "A" apps).Metrics.Value.Types)
    // no shared project: nothing to carry, the total is the app's own
    Assert.Equal(None, (appNamed "A" apps).Shared)

[<Fact>]
let ``Nothing is measured, so nothing is added to the apps`` () =
    let a = appOf "A" "S" [ comp "A1" ]
    let unmeasured key = node key None false
    let apps, _ = Index.attribute [ partitioned a [ "P" ] ] [ ownGraph "A" [ unmeasured "A1"; unmeasured "H" ] ] [] []
    Assert.Equal(None, (appNamed "A" apps).Metrics)

// ---------------------------------------------------------------------------------------------------------- the index

let private indexOfScenario () =
    let apps, graphs = scenario ()
    Index.ofGraph (Graph.ofApps Detail.Members apps) graphs, apps, graphs

[<Fact>]
let ``A system counts a type its apps share once, and the unplaced types are kept apart`` () =
    let index, _, _ = indexOfScenario ()
    let system = index.Entities |> List.find (fun e -> e.Kind = Index.System && e.Name = "S")
    // A1, B1, H and HA: H once, though both apps count it; O is nobody's
    Assert.Equal(4, system.Totals.Value.Types)
    Assert.Equal(1, index.Unplaced.Value.Types)
    let a = index.Entities |> List.find (fun e -> e.Kind = Index.App && e.Name = "A")
    Assert.Equal(3, a.Totals.Value.Types)

[<Fact>]
let ``The types of the shared graph do not become entities`` () =
    let index, _, _ = indexOfScenario ()
    Assert.DoesNotContain(index.Entities, fun e -> e.Name = "H" || e.Name = "O")

[<Fact>]
let ``The index keeps the metrics of types and the shared part of the apps across a write and a read`` () =
    let _, apps, graphs = indexOfScenario ()
    let persisted = Index.persist "t" [] "lexical" apps graphs
    match Index.decode (Index.encode persisted) with
    | Error e -> failwith e
    | Ok back ->
        Assert.Equal<Index.TypeGraph list>(graphs, back.TypeGraphs)
        match Index.apps back with
        | Ok decoded -> Assert.Equal<App list>(apps, decoded)
        | Error e -> failwith e
        // the roll-ups are the same when the index is rebuilt from what was read
        let rebuilt = Index.ofGraph (Graph.ofApps Detail.Members (Index.apps back |> Result.defaultValue [])) back.TypeGraphs
        let system = rebuilt.Entities |> List.find (fun e -> e.Kind = Index.System)
        Assert.Equal(4, system.Totals.Value.Types)
        Assert.Equal(1, rebuilt.Unplaced.Value.Types)

// ---------------------------------------------------------------------------------------------------------- describe

let private measured : App =
    let a = appOf "A" "S" [ { comp "A1" with Metrics = Some (m 12 10 3 2 2 2 1) } ]
    { a with Metrics = Totals.ofNodes (fun _ -> false) [ plain "x" ] |> Totals.nonEmpty }

[<Theory>]
[<InlineData("x.json")>]
[<InlineData("x.yaml")>]
let ``Describe 0.13 round-trips the metrics of an app and of a class`` (file: string) =
    let format = if file.EndsWith ".yaml" then DataFormat.Yaml else DataFormat.Json
    let text = Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Members; CurrentDirectory = "" } [ measured ]
    Assert.Contains("metrics", text)
    match Decode.apps file text with
    | Ok [ decoded ] -> Assert.Equal(measured, decoded)
    | other -> failwith $"%A{other}"

[<Fact>]
let ``Describe writes no metrics for what was not measured, and the app's still show below members`` () =
    let plainApp = { measured with Metrics = None; Components = [ comp "A1" ] }
    let text = Describe.serialize { InputPaths = []; OutputPath = ""; Format = DataFormat.Json; Detail = Detail.Members; CurrentDirectory = "" } [ plainApp ]
    Assert.DoesNotContain("metrics", text)
    let apps = Describe.serialize { InputPaths = []; OutputPath = ""; Format = DataFormat.Json; Detail = Detail.Apps; CurrentDirectory = "" } [ measured ]
    Assert.Contains("metrics", apps)
    Assert.DoesNotContain("\"components\"", apps)

// ---------------------------------------------------------------------------------------------------------- show

let private showText (e: Index.Entity) (index: Index.Index) =
    QueryText.Human.show QueryText.Human.defaults (Query.show index (Resolve.refOfEntity e)).Value

[<Fact>]
let ``show prints an app's roll-up, with the averages taken from the sums`` () =
    let index, _, _ = indexOfScenario ()
    let text = showText (index.Entities |> List.find (fun e -> e.Kind = Index.App && e.Name = "A")) index
    // three types of 8 lines of code, cc 2, cognitive 1 each, one annotated
    Assert.Contains("3 types (1 annotated), 24 lines of code", text)
    Assert.Contains("cc 6, cognitive 3", text)
    Assert.Contains("cc 2.0, cognitive 1.0 (worst: cc 2, cognitive 1)", text)
    Assert.Contains("cc 25.0, cognitive 12.5", text)
    Assert.Contains("33% of types, 33% of lines", text)

[<Fact>]
let ``show prints the metrics of a class and leaves the line out when it was not measured`` () =
    let a = appOf "A" "S" [ { comp "A1" with Metrics = Some (m 12 10 3 2 2 2 1) }; comp "A2" ]
    let index = Index.ofGraph (Graph.ofApps Detail.Members [ a ]) []
    let typeNamed n = index.Entities |> List.find (fun e -> e.Kind = Index.Type && e.Name = n)
    Assert.Contains("12 lines (10 of code), cc 3, cognitive 2, 2 methods (worst: cc 2, cognitive 1)", showText (typeNamed "A1") index)
    Assert.DoesNotContain("Metrics", showText (typeNamed "A2") index)

[<Fact>]
let ``show in json carries the raw values only`` () =
    let index, _, _ = indexOfScenario ()
    let app = index.Entities |> List.find (fun e -> e.Kind = Index.App && e.Name = "A")
    let json = QueryText.Json.show (Query.show index (Resolve.refOfEntity app)).Value
    let doc = Flexi.Json.JsonValue.Parse json
    match Index.Json.prop "metrics" doc with
    | Some metrics ->
        Assert.Equal(6, Index.Json.getInt "cc" metrics)
        Assert.Equal(3, Index.Json.getInt "types" metrics)
        Assert.Equal(1, Index.Json.getInt "annotatedTypes" metrics)
    | None -> failwith "no metrics"

// ---------------------------------------------------------------------------------------------------------- html graph document

[<Fact>]
let ``The graph document carries metrics on an app, a system and a component when measured, and omits them when not`` () =
    let measured = { comp "A1" with Metrics = Some (m 10 8 2 1 1 2 1) }
    let a = appOf "A" "S" [ measured ]
    let b = appOf "B" "S" [ comp "B1" ]
    let apps, _ = Index.attribute [ partitioned a [ "P" ]; partitioned b [ "Q" ] ] [ ownGraph "A" [ plain "A1" ]; ownGraph "B" [] ] [] []
    let json (apps: App list) = Graph.ofApps Detail.Members apps |> Encode.graph |> Serializer.toJson
    let nodeNamed (doc: System.Text.Json.JsonDocument) (name: string) =
        doc.RootElement.GetProperty("nodes").EnumerateArray() |> Seq.find (fun n -> n.GetProperty("name").GetString() = name)
    use doc = System.Text.Json.JsonDocument.Parse (json apps)
    Assert.Equal("0.11", doc.RootElement.GetProperty("version").GetString())
    let app = nodeNamed doc "A"
    Assert.Equal(8, app.GetProperty("metrics").GetProperty("lloc").GetInt32())
    Assert.Equal(8, (nodeNamed doc "S").GetProperty("metrics").GetProperty("lloc").GetInt32())
    let part = app.GetProperty("components").EnumerateArray() |> Seq.head
    Assert.Equal(2, part.GetProperty("metrics").GetProperty("cc").GetInt32())
    // B has nothing measured
    let unmeasuredB = (nodeNamed doc "B")
    Assert.False(unmeasuredB.TryGetProperty("metrics") |> fst)
    // nothing measured at all: no `metrics` anywhere
    let bare = [ appOf "A" "S" [ comp "A1" ] ]
    Assert.DoesNotContain("\"metrics\"", json bare)

[<Fact>]
let ``The html graph's system metrics are the index's totals: a shared type counted once, with or without type graphs`` () =
    let apps, graphs = scenario ()
    let systemTypesAndLloc (graph: Graph.Graph) =
        use doc = System.Text.Json.JsonDocument.Parse (graph |> Encode.graph |> Serializer.toJson)
        let s = doc.RootElement.GetProperty("nodes").EnumerateArray() |> Seq.find (fun n -> n.GetProperty("name").GetString() = "S")
        let metrics = s.GetProperty("metrics")
        metrics.GetProperty("types").GetInt32(), metrics.GetProperty("lloc").GetInt32()
    let index = Index.ofGraph (Graph.ofApps Detail.Members apps) graphs
    let truth = (index.Entities |> List.find (fun e -> e.Kind = Index.System && e.Name = "S")).Totals.Value
    // A has 3 types, B has 2: H is in both, so the system has 4
    Assert.Equal((4, 32), systemTypesAndLloc (Graph.ofApps Detail.Components apps))
    Assert.Equal((truth.Types, truth.Total.Lloc), systemTypesAndLloc (Graph.ofApps Detail.Components apps))

// ---------------------------------------------------------------------------------------------------------- ADR039: from describe files

let private describeText (format: DataFormat) (apps: App list) =
    Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Members; CurrentDirectory = "" } apps

let private readBack (file: string) (text: string) =
    match Decode.apps file text with
    | Ok apps -> apps
    | Error e -> failwith e

[<Theory>]
[<InlineData("x.json")>]
[<InlineData("x.yaml")>]
let ``Describe 0.14 round-trips the shared part of an app, and a describe-built index has the totals of the source-built one`` (file: string) =
    let apps, graphs = scenario ()
    let format = if file.EndsWith ".yaml" then DataFormat.Yaml else DataFormat.Json
    let text = describeText format apps
    Assert.Contains("\"version\": \"0.16\"", describeText DataFormat.Json apps)
    let back = readBack file text
    Assert.Equal<App list>(apps, back)
    let fromSource = Index.ofGraph (Graph.ofApps Detail.Members apps) graphs
    let fromDescribe = Index.ofGraph (Graph.ofApps Detail.Members back) []
    let totals (index: Index.Index) = index.Entities |> List.filter (fun e -> e.Kind = Index.System || e.Kind = Index.App) |> List.map (fun e -> e.Id, e.Totals)
    Assert.Equal<(string * CodeTotals option) list>(totals fromSource, totals fromDescribe)
    Assert.Equal(fromSource.Unplaced, fromDescribe.Unplaced)
    Assert.Equal(4, (totals fromDescribe |> List.find (fun (id, _) -> id.StartsWith "sys:") |> snd).Value.Types)
    Assert.Equal(1, fromDescribe.Unplaced.Value.Types)

[<Fact>]
let ``A describe file without shared code writes no shared key, and an old file reads with the apps' totals summed`` () =
    let plainApp = { measured with Metrics = measured.Metrics }
    Assert.DoesNotContain("\"shared\"", describeText DataFormat.Json [ plainApp ])
    let a = { measured with Info = Some { measured.Info.Value with Name = "A" } }
    let b = { measured with Info = Some { measured.Info.Value with Name = "B" } }
    // each app has 1 type of 8 lines; with no shared part the system is the sum of the apps
    let index = Index.ofGraph (Graph.ofApps Detail.Members [ a; b ]) []
    let system = index.Entities |> List.find (fun e -> e.Kind = Index.System)
    Assert.Equal(2, system.Totals.Value.Types)
    Assert.Equal(None, index.Unplaced)
    // an app that was not measured has no totals, and a system of such apps has none either
    let bare = Index.ofGraph (Graph.ofApps Detail.Members [ { a with Metrics = None; Components = [] } ]) []
    Assert.Equal(None, (bare.Entities |> List.find (fun e -> e.Kind = Index.System)).Totals)

[<Fact>]
let ``Merging describe files of two teams counts a shared type once and places what the other file reaches`` () =
    // team 1 analysed A with a shared project it reaches H and X in; team 2 analysed B, which reaches H, and the same project
    let shared key annotated : SharedType = { Name = key; Source = key + ".cs"; Annotated = annotated; Metrics = m 10 8 2 1 1 2 1 }
    let own1 = Totals.ofType true (m 10 8 2 1 1 2 1)
    let own2 = Totals.ofType true (m 10 8 2 1 1 2 1)
    let fileA = { appOf "A" "S" [] with
                    Metrics = Some (Totals.combine own1 (Totals.combine (Totals.ofSharedType (shared "H" false)) (Totals.ofSharedType (shared "X" false))))
                    Shared = Some { Own = own1; Types = [ shared "H" false; shared "X" false ]; Unplaced = [ shared "O" false; shared "Y" false ] } }
    let fileB = { appOf "B" "S" [] with
                    Metrics = Some (Totals.combine own2 (Totals.ofSharedType (shared "H" false)))
                    Shared = Some { Own = own2; Types = [ shared "H" false ]; Unplaced = [ shared "O" false; shared "X" false ] } }
    let merged, _ = Merge.apps [ fileA; fileB ]
    let system = Totals.ofApps merged
    // A1, B1, H once, X: 4 types, where adding the apps' totals gives 5
    Assert.Equal(4, system.Value.Types)
    Assert.Equal(5, (fileA.Metrics.Value.Types + fileB.Metrics.Value.Types))
    // O is unplaced in both files and still nobody's; Y is only unplaced; X was unplaced for B, but A reaches it
    Assert.Equal(2, (Totals.unplaced merged).Value.Types)
    Assert.Equal(2, (Totals.unplaced [ fileA ]).Value.Types)
    // the same app in two files: the parts add up, and a type both parts hold is one
    let again, _ = Merge.apps [ fileA; { fileA with Shared = Some { fileA.Shared.Value with Own = own2 } } ]
    Assert.Equal(1, again.Length)
    Assert.Equal<string list>([ "H"; "X" ], again.Head.Shared.Value.Types |> List.map (_.Name))
    Assert.Equal(2, again.Head.Shared.Value.Own.Types)
