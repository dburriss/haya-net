module DescribeMetricsTests

// ADR039: a cache built from describe files alone has the totals of one built from source, for the example solutions
// (the multi-app case with a shared project is the monorepo).

open Haya.Core
open Haya.Core.Analysis
open Haya.Tool
open Xunit

let private load (sln: string) : Inputs.Loaded =
    DescriptorTests.useBuildConfiguration ()
    let options = { Inputs.analysisOptions false [] false with Members = true; TypeGraph = true; Metrics = true }
    match Inputs.loadApps options "" [ sln ] |> Async.AwaitTask |> Async.RunSynchronously with
    | Ok loaded -> loaded
    | Error e -> failwith e

let private totalsOf (index: Index.Index) =
    index.Entities
    |> List.filter (fun e -> e.Kind = Index.System || e.Kind = Index.App)
    |> List.map (fun e -> e.Id, e.Totals)

let private describeRoundTrip (format: DataFormat) (apps: App list) =
    let file = if format = DataFormat.Yaml then "x.yaml" else "x.json"
    let text = Describe.serialize { InputPaths = []; OutputPath = ""; Format = format; Detail = Detail.Members; CurrentDirectory = "" } apps
    match Decode.apps file text with
    | Ok back -> back
    | Error e -> failwith e

let private check (sln: string) (sharedExpected: bool) =
    let loaded = load sln
    let fromSource = Index.ofGraph (Graph.ofApps Detail.Members loaded.Apps) loaded.TypeGraphs
    // measured, so there is something to compare
    Assert.All(loaded.Apps, fun a -> Assert.True(a.Metrics.IsSome, "an app was not measured"))
    Assert.True(
        (fromSource.Entities |> List.exists (fun e -> e.Kind = Index.System && e.Totals.IsSome)),
        "no system has totals")
    Assert.Equal(sharedExpected, loaded.Apps |> List.exists (fun a -> a.Shared.IsSome))
    for format in [ DataFormat.Json; DataFormat.Yaml ] do
        let back = describeRoundTrip format loaded.Apps
        Assert.Equal<App list>(loaded.Apps, back)
        let fromDescribe = Index.ofGraph (Graph.ofApps Detail.Members back) []
        Assert.Equal<(string * CodeTotals option) list>(totalsOf fromSource, totalsOf fromDescribe)
        Assert.Equal(fromSource.Unplaced, fromDescribe.Unplaced)
    fromSource

[<Fact>]
let ``The dotnet example: a cache from describe files has the totals of one from source`` () =
    let index = check "../../../../../examples/dotnet/Example.sln" false
    Assert.Equal(None, index.Unplaced)

[<Fact>]
let ``The monorepo: a project shared by three apps counts once in the system, from source or from describe files`` () =
    let index = check "../../../../../examples/monorepo/dotnet/Monorepo.sln" true
    let loaded = load "../../../../../examples/monorepo/dotnet/Monorepo.sln"
    let system = index.Entities |> List.find (fun e -> e.Kind = Index.System && e.Totals.IsSome)
    let summed = loaded.Apps |> List.sumBy (fun a -> a.Metrics.Value.Types)
    // each app counts the types it reaches in the shared project; the system counts them once
    Assert.True(system.Totals.Value.Types < summed, $"{system.Totals.Value.Types} types in the system, {summed} summed over the apps")
    // the system total of a describe-built index is the exact one, not the sum
    let fromDescribe = Index.ofGraph (Graph.ofApps Detail.Members (describeRoundTrip DataFormat.Json loaded.Apps)) []
    Assert.Equal(system.Totals, (fromDescribe.Entities |> List.find (fun e -> e.Id = system.Id)).Totals)
