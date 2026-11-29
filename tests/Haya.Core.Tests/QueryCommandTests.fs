module QueryCommandTests

open System
open System.IO
open Flap
open Haya.Cli
open Haya.Core
open Haya.Tool
open Xunit

// The explore verbs end to end: parsing to a request, the answer and exit code over an in-memory index, format selection,
// the index lifecycle (first build, inputs, staleness) and name completion.

let private index = lazy (QueryFixture.build ())

let private request (args: string list) : QueryCommand.Request =
    match Command.tryParse args Commands.root with
    | Error e -> failwithf "Expected %A to parse: %s" args (ParseError.render e)
    | Ok m ->
        match Matches.subcommand m with
        | Some (("system" | "app" | "owner" | "type") as noun, sub) ->
            let (v, vm) = (Matches.subcommand sub).Value
            QueryCommand.mapRequest (Resolve.Noun.tryParse noun) v vm |> Result.defaultWith failwith
        | Some ("find", sub) -> QueryCommand.mapRequest None "find" sub |> Result.defaultWith failwith
        | _ -> failwith "not an explore command"

let private run (format: QueryCommand.Format) (args: string list) =
    let req = request args
    QueryCommand.answer index.Value "HEADER" (fun _ -> None) format req

// ---------------------------------------------------------------- exit codes

[<Fact>]
let ``a found name answers with exit 0 and only the answer on stdout`` () =
    let a = run QueryCommand.Text [ "app"; "show"; "PaymentsApi" ]
    Assert.Equal(0, a.Code)
    Assert.Contains("PaymentsApi", a.Out)
    Assert.Equal("", a.Err)

[<Fact>]
let ``find with no results is still exit 0`` () =
    let a = run QueryCommand.Text [ "find"; "zzzzqqq" ]
    Assert.Equal(0, a.Code)
    Assert.Equal("", a.Err)

[<Fact>]
let ``a name that does not resolve is exit 2 with suggestions on stderr`` () =
    let a = run QueryCommand.Text [ "app"; "show"; "Paymnts" ]
    Assert.Equal(2, a.Code)
    Assert.Equal("", a.Out)
    Assert.Contains("No app 'Paymnts'", a.Err)
    Assert.Contains("PaymentsApi", a.Err)

[<Fact>]
let ``an ambiguous name is exit 2 listing the qualified forms`` () =
    let a = run QueryCommand.Text [ "app"; "uses"; "Gateway" ]
    Assert.Equal(2, a.Code)
    Assert.Contains("Ambiguous", a.Err)
    Assert.Contains("Billing/Gateway", a.Err)
    Assert.Contains("Ordering/Gateway", a.Err)

[<Fact>]
let ``every verb that takes a name exits 2 on a miss`` () =
    for args in [ [ "app"; "show"; "Nope" ]; [ "app"; "uses"; "Nope" ]; [ "app"; "used-by"; "Nope" ]; [ "app"; "impact"; "Nope" ]
                  [ "system"; "show"; "Nope" ]; [ "owner"; "show"; "Nope" ]; [ "type"; "show"; "Nope" ] ] do
        Assert.Equal(2, (run QueryCommand.Text args).Code)

[<Fact>]
let ``with json a miss prints the resolution object to stdout and still exits 2`` () =
    let a = run QueryCommand.Json [ "app"; "show"; "Paymnts"; "--json" ]
    Assert.Equal(2, a.Code)
    Assert.Equal("", a.Err)
    Assert.Contains("\"error\": \"not_found\"", a.Out)

[<Fact>]
let ``a filter the noun lacks is exit 1`` () =
    let a = run QueryCommand.Text [ "owner"; "ls"; "--tier"; "1" ]
    Assert.Equal(1, a.Code)
    Assert.Equal("", a.Out)
    Assert.Contains("--tier", a.Err)

[<Fact>]
let ``type ls without --app or --system is exit 1`` () =
    Assert.Equal(1, (run QueryCommand.Text [ "type"; "ls" ]).Code)
    Assert.Equal(0, (run QueryCommand.Text [ "type"; "ls"; "--app"; "FraudCheck" ]).Code)

[<Fact>]
let ``a bad number is a usage error when mapping`` () =
    match Command.tryParse [ "app"; "ls"; "--limit"; "x" ] Commands.root with
    | Ok m ->
        let (_, sub) = (Matches.subcommand m).Value
        let (v, vm) = (Matches.subcommand sub).Value
        Assert.True(QueryCommand.mapRequest (Some Resolve.Noun.App) v vm |> Result.isError)
    | Error _ -> ()

[<Fact>]
let ``impact answers for apps and systems`` () =
    let a = run QueryCommand.Text [ "app"; "impact"; "FraudCheck" ]
    Assert.Equal(0, a.Code)
    Assert.Contains("FraudCheck", a.Out)
    Assert.Equal(0, (run QueryCommand.Text [ "system"; "impact"; "Billing" ]).Code)

// ---------------------------------------------------------------- formats

[<Fact>]
let ``auto is compact when stdout is redirected and text on a terminal`` () =
    Assert.Equal(QueryCommand.Compact, QueryCommand.formatOf None false true)
    Assert.Equal(QueryCommand.Compact, QueryCommand.formatOf (Some "auto") false true)
    Assert.Equal(QueryCommand.Text, QueryCommand.formatOf None false false)
    Assert.Equal(QueryCommand.Text, QueryCommand.formatOf (Some "auto") false false)

[<Fact>]
let ``explicit text or compact override auto, and json wins`` () =
    Assert.Equal(QueryCommand.Text, QueryCommand.formatOf (Some "text") false true)
    Assert.Equal(QueryCommand.Compact, QueryCommand.formatOf (Some "compact") false false)
    Assert.Equal(QueryCommand.Json, QueryCommand.formatOf (Some "json") false false)
    Assert.Equal(QueryCommand.Json, QueryCommand.formatOf None true true)
    Assert.Equal(QueryCommand.Json, QueryCommand.formatOf (Some "text") true false)

[<Fact>]
let ``only compact output starts with the index header`` () =
    let compact = run QueryCommand.Compact [ "app"; "ls" ]
    Assert.StartsWith("HEADER\n", compact.Out)
    Assert.False((run QueryCommand.Text [ "app"; "ls" ]).Out.Contains "HEADER")
    let json = run QueryCommand.Json [ "app"; "ls"; "--json" ]
    Assert.False(json.Out.Contains "HEADER")
    Assert.StartsWith("{", json.Out)

[<Fact>]
let ``text hides ids unless --ids is given`` () =
    Assert.False((run QueryCommand.Text [ "app"; "ls" ]).Out.Contains "app:")
    Assert.True((run QueryCommand.Text [ "app"; "ls"; "--ids" ]).Out.Contains "app:")

[<Fact>]
let ``ls filters and limits`` () =
    let a = run QueryCommand.Text [ "app"; "ls"; "--system"; "Billing"; "--limit"; "1" ]
    Assert.Equal(0, a.Code)
    let deprecated = run QueryCommand.Text [ "app"; "ls"; "--lifecycle"; "deprecated"; "--lifecycle"; "experimental" ]
    Assert.Contains("Gateway", deprecated.Out)
    Assert.Contains("Dispatch", deprecated.Out)
    Assert.DoesNotContain("BasketApi", deprecated.Out)

// ---------------------------------------------------------------- index lifecycle

let private withTempDir (f: string -> unit) =
    let dir = Path.Combine(Path.GetTempPath(), "haya-query-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory dir |> ignore
    try f dir finally (try Directory.Delete(dir, true) with _ -> ())

[<Fact>]
let ``the first build takes --input, then the recorded inputs, then index.inputs, then the single sln`` () =
    let choose explicit recorded configured slns = IndexStore.chooseInputs explicit recorded configured slns
    Assert.Equal(Ok [ "a.sln" ], choose [ "a.sln" ] [ "r.sln" ] [ "c.sln" ] [ "s.sln" ])
    Assert.Equal(Ok [ "r.sln" ], choose [] [ "r.sln" ] [ "c.sln" ] [ "s.sln" ])
    Assert.Equal(Ok [ "c.sln" ], choose [] [] [ "c.sln" ] [ "s.sln" ])
    Assert.Equal(Ok [ "s.sln" ], choose [] [] [] [ "s.sln" ])

[<Fact>]
let ``several solutions or none fail and say to run haya index`` () =
    for slns in [ []; [ "a.sln"; "b.sln" ] ] do
        match IndexStore.chooseInputs [] [] [] slns with
        | Error e -> Assert.Contains("haya index", e)
        | Ok x -> failwithf "Expected an error, got %A" x

[<Fact>]
let ``with no index and nothing to build from a query exits 1 and writes nothing`` () =
    withTempDir (fun dir ->
        let notes = ResizeArray<string>()
        let req = request [ "app"; "ls"; "--index"; Path.Combine(dir, "idx") ]
        let a = QueryCommand.execute notes.Add true dir req |> Async.AwaitTask |> Async.RunSynchronously
        Assert.Equal(1, a.Code)
        Assert.Equal("", a.Out)
        Assert.Contains("haya index", a.Err)
        Assert.False(Directory.Exists(Path.Combine(dir, "idx"))))

let private exampleSln = Path.GetFullPath "../../../../../examples/dotnet/Example.sln"

[<Fact>]
let ``the first query builds the index from --input, says so on stderr, writes names.txt and later queries reuse it`` () =
    withTempDir (fun dir ->
        let idx = Path.Combine(dir, "idx")
        let notes = ResizeArray<string>()
        let go (args: string list) =
            QueryCommand.execute notes.Add true dir (request args) |> Async.AwaitTask |> Async.RunSynchronously
        let first = go [ "app"; "show"; "PaymentsApi"; "--index"; idx; "--input"; exampleSln ]
        Assert.Equal(0, first.Code)
        Assert.StartsWith("haya index", first.Out)
        Assert.Contains(notes, fun n -> n.StartsWith "Indexing Example.sln")
        Assert.Contains(notes, fun n -> n.Contains "entities")
        Assert.DoesNotContain("Indexing", first.Out)
        Assert.True(File.Exists(Path.Combine(idx, "index.json")))
        Assert.True(File.Exists(Path.Combine(idx, "names.txt")))
        // names.txt feeds completion without the index
        Assert.Contains("PaymentsApi", Completions.namesIn idx "pay")
        Assert.Empty(Completions.namesIn idx "zzz")
        // a second query neither rebuilds nor repeats the indexing note
        notes.Clear()
        let second = go [ "app"; "show"; "Nope"; "--index"; idx ]
        Assert.Equal(2, second.Code)
        Assert.DoesNotContain(notes, fun n -> n.StartsWith "Indexing")
        // a miss through the whole path: json resolution on stdout
        let json = go [ "app"; "show"; "Nope"; "--index"; idx; "--json" ]
        Assert.Equal(2, json.Code)
        Assert.Contains("not_found", json.Out))

[<Fact>]
let ``a stale index prints one note and still answers`` () =
    withTempDir (fun dir ->
        let input = Path.Combine(dir, "Billing.sln")
        File.WriteAllText(input, "")
        let persisted = Index.persist "2000-01-01T00:00:00.0000000+00:00" [ input ] "lexical" QueryFixture.apps QueryFixture.typeGraphs
        let store : IndexStore.Store = { Dir = dir; Persisted = persisted; Index = index.Value; Built = false }
        Assert.Equal(Some "index is older than Billing.sln; --refresh to rebuild", IndexStore.staleNote store)
        // a current index has no note
        let fresh = { store with Persisted = { persisted with CreatedAt = DateTimeOffset.UtcNow.AddDays(1.0).ToString "o" } }
        Assert.Equal(None, IndexStore.staleNote fresh)
        // a missing input is not stale
        File.Delete input
        Assert.Equal(None, IndexStore.staleNote store))

// ---------------------------------------------------------------- completion

[<Fact>]
let ``the completer filters names.txt by case-insensitive prefix, including System/App`` () =
    withTempDir (fun dir ->
        File.WriteAllText(IndexStore.namesFile dir, "Billing team\nBilling\nPaymentsApi\nBilling/PaymentsApi\nShipping\n")
        Assert.Equal<string list>([ "PaymentsApi" ], Completions.namesIn dir "pay")
        Assert.Equal<string list>([ "Billing team"; "Billing"; "Billing/PaymentsApi" ], Completions.namesIn dir "BILL")
        Assert.Equal<string list>([ "Billing/PaymentsApi" ], Completions.namesIn dir "billing/p")
        Assert.Equal<string list>([ "Billing team" ], Completions.namesIn dir "\"Billing t")
        Assert.Equal(5, (Completions.namesIn dir "").Length)
        Assert.Empty(Completions.namesIn dir "zzz"))

[<Fact>]
let ``with no index the completer offers nothing and creates nothing`` () =
    withTempDir (fun dir ->
        let idx = Path.Combine(dir, "nothing")
        Assert.Empty(Completions.namesIn idx "")
        Assert.False(Directory.Exists idx))

[<Fact>]
let ``a completion request is answered by the tree with the names of names.txt`` () =
    withTempDir (fun dir ->
        File.WriteAllText(IndexStore.namesFile dir, "PaymentsApi\nPayroll\nShipping\n")
        let root = Commands.rootWith (Completions.namesIn dir)
        let env (name: string) = if name = "HAYA_COMPLETE" then Some "bash" else None
        match Complete.respond env [ "app"; "show"; "Pay" ] root with
        | Some text ->
            Assert.Contains("PaymentsApi", text)
            Assert.Contains("Payroll", text)
            Assert.DoesNotContain("Shipping", text)
        | None -> failwith "expected a completion answer")
