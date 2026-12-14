// These tests read or change process-wide state (HAYA_* environment variables, the global config directory), so they
// share one xunit collection and never run at the same time as each other.
[<Xunit.Collection("process-environment")>]
module QueryCommandTests

open System
open System.IO
open Flap
open Haya.Cli
open Haya.Core
open Haya.Tool
open Xunit

// The explore verbs end to end: parsing to a request, the answer and exit code over an in-memory index, format selection,
// the cache lifecycle (first build, inputs, staleness) and name completion.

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

let private run (format: QueryAnswer.Format) (args: string list) =
    let req = request args
    QueryAnswer.answer index.Value "HEADER" (fun _ -> None) format req.Ask

// ---------------------------------------------------------------- depth, find without terms

[<Fact>]
let ``a depth that is not a number or all is a usage error that says what to use instead`` () =
    match Command.tryParse [ "app"; "uses"; "Gateway"; "--depth"; "deep" ] Commands.root with
    | Error e -> failwith (ParseError.render e)
    | Ok m ->
        let (_, sub) = (Matches.subcommand m).Value
        let (v, vm) = (Matches.subcommand sub).Value
        match QueryCommand.mapRequest (Some Resolve.Noun.App) v vm with
        | Ok _ -> failwith "expected an error"
        | Error e ->
            Assert.Contains("Invalid depth 'deep'. Valid: 1, 2, all.", e)
            Assert.Contains("use impact", e)

[<Fact>]
let ``--depth takes a number of 1 or more, or all`` () =
    Assert.Equal(Ok 5, Query.parseDepth "5")
    Assert.Equal(Ok Index.AllDepth, Query.parseDepth "ALL")
    Assert.True(Result.isError (Query.parseDepth "0"))
    let a = run QueryAnswer.Compact [ "app"; "uses"; "PaymentsApi"; "--depth"; "all" ]
    Assert.Equal(0, a.Code)

[<Fact>]
let ``find without terms lists what the filters select, like the MCP find`` () =
    let a = run QueryAnswer.Compact [ "find"; "--kind"; "worker" ]
    Assert.Equal(0, a.Code)
    Assert.Contains("Dispatch", a.Out)
    Assert.DoesNotContain("PaymentsApi", a.Out)

[<Fact>]
let ``find without terms or filters, or with filters no kind shares, is an error`` () =
    let none = run QueryAnswer.Text [ "find" ]
    Assert.Equal(1, none.Code)
    Assert.Contains("find needs terms or a filter to list", none.Err)
    let mixed = run QueryAnswer.Text [ "find"; "--kind"; "worker"; "--app"; "Billing" ]
    Assert.Equal(1, mixed.Code)
    Assert.Contains("No kind takes all of these filters together: kind, app", mixed.Err)

// ---------------------------------------------------------------- exit codes

[<Fact>]
let ``a found name answers with exit 0 and only the answer on stdout`` () =
    let a = run QueryAnswer.Text [ "app"; "show"; "PaymentsApi" ]
    Assert.Equal(0, a.Code)
    Assert.Contains("PaymentsApi", a.Out)
    Assert.Equal("", a.Err)

[<Fact>]
let ``find with no results is still exit 0`` () =
    let a = run QueryAnswer.Text [ "find"; "zzzzqqq" ]
    Assert.Equal(0, a.Code)
    Assert.Equal("", a.Err)

[<Fact>]
let ``a name that does not resolve is exit 2 with suggestions on stderr`` () =
    let a = run QueryAnswer.Text [ "app"; "show"; "Paymnts" ]
    Assert.Equal(2, a.Code)
    Assert.Equal("", a.Out)
    Assert.Contains("No app 'Paymnts'", a.Err)
    Assert.Contains("PaymentsApi", a.Err)

[<Fact>]
let ``an ambiguous name is exit 2 listing the qualified forms`` () =
    let a = run QueryAnswer.Text [ "app"; "uses"; "Gateway" ]
    Assert.Equal(2, a.Code)
    Assert.Contains("Ambiguous", a.Err)
    Assert.Contains("Billing/Gateway", a.Err)
    Assert.Contains("Ordering/Gateway", a.Err)

[<Fact>]
let ``every verb that takes a name exits 2 on a miss`` () =
    for args in [ [ "app"; "show"; "Nope" ]; [ "app"; "uses"; "Nope" ]; [ "app"; "used-by"; "Nope" ]; [ "app"; "impact"; "Nope" ]
                  [ "system"; "show"; "Nope" ]; [ "owner"; "show"; "Nope" ]; [ "type"; "show"; "Nope" ] ] do
        Assert.Equal(2, (run QueryAnswer.Text args).Code)

[<Fact>]
let ``with json a miss prints the resolution object to stdout and still exits 2`` () =
    let a = run QueryAnswer.Json [ "app"; "show"; "Paymnts"; "--json" ]
    Assert.Equal(2, a.Code)
    Assert.Equal("", a.Err)
    Assert.Contains("\"error\": \"not_found\"", a.Out)

[<Fact>]
let ``a filter the noun lacks is exit 1`` () =
    let a = run QueryAnswer.Text [ "owner"; "ls"; "--tier"; "1" ]
    Assert.Equal(1, a.Code)
    Assert.Equal("", a.Out)
    Assert.Contains("--tier", a.Err)

[<Fact>]
let ``type ls without --app or --system is exit 1`` () =
    Assert.Equal(1, (run QueryAnswer.Text [ "type"; "ls" ]).Code)
    Assert.Equal(0, (run QueryAnswer.Text [ "type"; "ls"; "--app"; "FraudCheck" ]).Code)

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
    let a = run QueryAnswer.Text [ "app"; "impact"; "FraudCheck" ]
    Assert.Equal(0, a.Code)
    Assert.Contains("FraudCheck", a.Out)
    Assert.Equal(0, (run QueryAnswer.Text [ "system"; "impact"; "Billing" ]).Code)

// ---------------------------------------------------------------- formats

[<Fact>]
let ``auto is compact when stdout is redirected and text on a terminal`` () =
    Assert.Equal(QueryAnswer.Compact, QueryAnswer.formatOf None false true)
    Assert.Equal(QueryAnswer.Compact, QueryAnswer.formatOf (Some "auto") false true)
    Assert.Equal(QueryAnswer.Text, QueryAnswer.formatOf None false false)
    Assert.Equal(QueryAnswer.Text, QueryAnswer.formatOf (Some "auto") false false)

[<Fact>]
let ``explicit text or compact override auto, and json wins`` () =
    Assert.Equal(QueryAnswer.Text, QueryAnswer.formatOf (Some "text") false true)
    Assert.Equal(QueryAnswer.Compact, QueryAnswer.formatOf (Some "compact") false false)
    Assert.Equal(QueryAnswer.Json, QueryAnswer.formatOf (Some "json") false false)
    Assert.Equal(QueryAnswer.Json, QueryAnswer.formatOf None true true)
    Assert.Equal(QueryAnswer.Json, QueryAnswer.formatOf (Some "text") true false)

[<Fact>]
let ``only compact output starts with the index header`` () =
    let compact = run QueryAnswer.Compact [ "app"; "ls" ]
    Assert.StartsWith("HEADER\n", compact.Out)
    Assert.False((run QueryAnswer.Text [ "app"; "ls" ]).Out.Contains "HEADER")
    let json = run QueryAnswer.Json [ "app"; "ls"; "--json" ]
    Assert.False(json.Out.Contains "HEADER")
    Assert.StartsWith("{", json.Out)

[<Fact>]
let ``text hides ids unless --ids is given`` () =
    Assert.False((run QueryAnswer.Text [ "app"; "ls" ]).Out.Contains "app:")
    Assert.True((run QueryAnswer.Text [ "app"; "ls"; "--ids" ]).Out.Contains "app:")

[<Fact>]
let ``ls filters and limits`` () =
    let a = run QueryAnswer.Text [ "app"; "ls"; "--system"; "Billing"; "--limit"; "1" ]
    Assert.Equal(0, a.Code)
    let deprecated = run QueryAnswer.Text [ "app"; "ls"; "--lifecycle"; "deprecated"; "--lifecycle"; "experimental" ]
    Assert.Contains("Gateway", deprecated.Out)
    Assert.Contains("Dispatch", deprecated.Out)
    Assert.DoesNotContain("BasketApi", deprecated.Out)

// ---------------------------------------------------------------- index lifecycle

let private withTempDir (f: string -> unit) =
    DescriptorTests.useBuildConfiguration ()
    let dir = Path.Combine(Path.GetTempPath(), "haya-query-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory dir |> ignore
    try f dir finally (try Directory.Delete(dir, true) with _ -> ())

[<Fact>]
let ``the first build takes --input, then the recorded inputs, then cache.inputs, then the single sln`` () =
    let choose explicit recorded configured slns = IndexStore.chooseInputs explicit recorded configured slns
    Assert.Equal(Ok [ "a.sln" ], choose [ "a.sln" ] [ "r.sln" ] [ "c.sln" ] [ "s.sln" ])
    Assert.Equal(Ok [ "r.sln" ], choose [] [ "r.sln" ] [ "c.sln" ] [ "s.sln" ])
    Assert.Equal(Ok [ "c.sln" ], choose [] [] [ "c.sln" ] [ "s.sln" ])
    Assert.Equal(Ok [ "s.sln" ], choose [] [] [] [ "s.sln" ])

[<Fact>]
let ``several solutions or none fail and say to run haya cache build`` () =
    for slns in [ []; [ "a.sln"; "b.sln" ] ] do
        match IndexStore.chooseInputs [] [] [] slns with
        | Error e -> Assert.Contains("haya cache build", e)
        | Ok x -> failwithf "Expected an error, got %A" x

[<Fact>]
let ``with no cache and nothing to build from a query exits 1 and writes nothing`` () =
    withTempDir (fun dir ->
        let notes = ResizeArray<string>()
        let req = request [ "app"; "ls"; "--cache"; Path.Combine(dir, "idx") ]
        let a = QueryCommand.execute notes.Add true dir req |> Async.AwaitTask |> Async.RunSynchronously
        Assert.Equal(1, a.Code)
        Assert.Equal("", a.Out)
        Assert.Contains("haya cache build", a.Err)
        Assert.False(Directory.Exists(Path.Combine(dir, "idx"))))

let private exampleSln = Path.GetFullPath "../../../../../examples/dotnet/Example.sln"

[<Fact>]
let ``the first query builds the cache from --input, says so on stderr, writes names.txt and later queries reuse it`` () =
    withTempDir (fun dir ->
        let idx = Path.Combine(dir, "idx")
        let notes = ResizeArray<string>()
        let go (args: string list) =
            QueryCommand.execute notes.Add true dir (request args) |> Async.AwaitTask |> Async.RunSynchronously
        let first = go [ "app"; "show"; "PaymentsApi"; "--cache"; idx; "--input"; exampleSln ]
        Assert.Equal(0, first.Code)
        Assert.StartsWith("haya index", first.Out)
        Assert.Contains(notes, fun n -> n.StartsWith "Building cache for Example.sln")
        Assert.Contains(notes, fun n -> n.Contains "entities")
        Assert.DoesNotContain("Building cache", first.Out)
        Assert.True(File.Exists(Path.Combine(idx, "index.json")))
        Assert.True(File.Exists(Path.Combine(idx, "names.txt")))
        // names.txt feeds completion without the index
        Assert.Contains("PaymentsApi", Completions.namesIn idx 0 "app" "pay")
        Assert.Empty(Completions.namesIn idx 0 "app" "zzz")
        // a second query neither rebuilds nor repeats the building note
        notes.Clear()
        let second = go [ "app"; "show"; "Nope"; "--cache"; idx ]
        Assert.Equal(2, second.Code)
        Assert.DoesNotContain(notes, fun n -> n.StartsWith "Building cache")
        // a miss through the whole path: json resolution on stdout
        let json = go [ "app"; "show"; "Nope"; "--cache"; idx; "--json" ]
        Assert.Equal(2, json.Code)
        Assert.Contains("not_found", json.Out))

[<Fact>]
let ``a stale cache prints one note and still answers`` () =
    withTempDir (fun dir ->
        let input = Path.Combine(dir, "Billing.sln")
        File.WriteAllText(input, "")
        let persisted = Index.persist "2000-01-01T00:00:00.0000000+00:00" [ input ] "lexical" QueryFixture.apps QueryFixture.typeGraphs
        let store : IndexStore.Store = { Dir = dir; Persisted = persisted; Index = index.Value; Built = false }
        Assert.Equal(Some "cache is older than Billing.sln; --refresh to rebuild", IndexStore.staleNote store)
        // a current index has no note
        let fresh = { store with Persisted = { persisted with CreatedAt = DateTimeOffset.UtcNow.AddDays(1.0).ToString "o" } }
        Assert.Equal(None, IndexStore.staleNote fresh)
        // a missing input is not stale
        File.Delete input
        Assert.Equal(None, IndexStore.staleNote store))

[<Fact>]
let ``editing a source file under the solution makes the cache stale, a file in obj or bin does not`` () =
    withTempDir (fun dir ->
        let input = Path.Combine(dir, "Billing.sln")
        File.WriteAllText(input, "")
        Directory.CreateDirectory(Path.Combine(dir, "Api", "obj")) |> ignore
        let built = DateTimeOffset.UtcNow
        File.SetLastWriteTimeUtc(input, built.UtcDateTime.AddHours(-1.0))
        let persisted = Index.persist (built.ToString "o") [ input ] "lexical" QueryFixture.apps QueryFixture.typeGraphs
        let store : IndexStore.Store = { Dir = dir; Persisted = persisted; Index = index.Value; Built = false }
        Assert.Equal(None, IndexStore.staleNote store)
        // generated files do not count
        let generated = Path.Combine(dir, "Api", "obj", "Gen.cs")
        File.WriteAllText(generated, "")
        File.SetLastWriteTimeUtc(generated, built.UtcDateTime.AddMinutes(5.0))
        Assert.Equal(None, IndexStore.staleNote store)
        // an edited class does
        let edited = Path.Combine(dir, "Api", "Shop.cs")
        File.WriteAllText(edited, "")
        File.SetLastWriteTimeUtc(edited, built.UtcDateTime.AddMinutes(5.0))
        Assert.Equal(Some "cache is older than Api/Shop.cs; --refresh to rebuild", IndexStore.staleNote store))

[<Fact>]
let ``a cache with no entities says so`` () =
    let store : IndexStore.Store = { Dir = "."; Persisted = Unchecked.defaultof<_>; Index = index.Value; Built = false }
    Assert.Equal(None, IndexStore.emptyNote "3m ago" store)
    let empty = { store with Index = { index.Value with Entities = [] } }
    let note = (IndexStore.emptyNote "3m ago" empty).Value
    Assert.Contains("0 entities (built 3m ago)", note)
    Assert.Contains("haya cache build", note)

// ---------------------------------------------------------------- cache clear

let private writeCache (dir: string) =
    Directory.CreateDirectory(Path.Combine(dir, "docs")) |> ignore
    File.WriteAllText(Path.Combine(dir, "index.json"), "{}")
    File.WriteAllText(Path.Combine(dir, "names.txt"), "X\n")

[<Fact>]
let ``cache clear refuses a directory without index.json and deletes nothing`` () =
    withTempDir (fun dir ->
        let other = Path.Combine(dir, "other")
        Directory.CreateDirectory other |> ignore
        File.WriteAllText(Path.Combine(other, "keep.txt"), "x")
        match IndexStore.clear other with
        | IndexStore.Refused reason -> Assert.Contains("index.json", reason)
        | r -> failwithf "Expected a refusal, got %A" r
        Assert.True(File.Exists(Path.Combine(other, "keep.txt"))))

[<Fact>]
let ``cache clear deletes a directory that holds index.json`` () =
    withTempDir (fun dir ->
        let cache = Path.Combine(dir, "cache")
        writeCache cache
        Assert.Equal(IndexStore.Cleared, IndexStore.clear cache)
        Assert.False(Directory.Exists cache))

[<Fact>]
let ``cache clear on a missing directory has nothing to clear`` () =
    withTempDir (fun dir ->
        Assert.Equal(IndexStore.NothingToClear, IndexStore.clear (Path.Combine(dir, "nope"))))

[<Fact>]
let ``cache clear through the command maps --cache and reports Cleared or Nothing to clear`` () =
    withTempDir (fun dir ->
        let cache = Path.Combine(dir, "cache")
        writeCache cache
        let clearWith (args: string list) =
            match Command.tryParse ([ "cache"; "clear" ] @ args) Commands.root with
            | Ok m ->
                let (_, c) = (Matches.subcommand (Matches.trySubcommand "cache" m |> Option.get)).Value
                Cli.mapCacheClear c |> Result.defaultWith failwith |> Cli.execCacheClearAsync |> Async.AwaitTask |> Async.RunSynchronously
            | Error e -> failwithf "parse: %s" (ParseError.render e)
        Assert.Equal(Ok(0, $"Cleared {cache}"), clearWith [ "--cache"; cache ])
        Assert.Equal(Ok(0, $"Nothing to clear ({cache})"), clearWith [ "--cache"; cache ]))

// ---------------------------------------------------------------- completion

let private namesText = lazy (Query.namesText (Query.names index.Value))

[<Fact>]
let ``names.txt lists one noun and name per line, apps also as System/App`` () =
    let lines = namesText.Value.Split('\n') |> List.ofArray
    Assert.Contains("owner\tBilling team", lines)
    Assert.Contains("repo\torg/fraudcheck", lines)
    Assert.Contains("system\tBilling", lines)
    Assert.Contains("app\tPaymentsApi", lines)
    Assert.Contains("app\tBilling/PaymentsApi", lines)
    Assert.Contains("app\tOrdering/Gateway", lines)
    Assert.All(lines, fun l -> Assert.Matches("^(owner|repo|system|app)\t.+", l))

[<Fact>]
let ``each noun completes only its own names`` () =
    let go noun typed = Query.complete noun 0 typed namesText.Value
    // "Bill" is a system, an owner ("Billing team") and the start of System/App for apps
    Assert.Equal<string list>([ "Billing" ], go "system" "Bill")
    Assert.Equal<string list>([ "Billing team" ], go "owner" "Bill")
    Assert.Equal<string list>([ "Billing/FraudCheck"; "Billing/Gateway"; "Billing/PaymentsApi" ], go "app" "Bill" |> List.sort)
    for typed in [ ""; "B"; "Bill"; "Pay"; "Ship" ] do
        Assert.DoesNotContain(go "app" typed, fun n -> n = "Billing" || n.EndsWith " team" || n = "Shipping")
        Assert.DoesNotContain(go "system" typed, fun n -> n = "PaymentsApi" || n.EndsWith " team")
        Assert.DoesNotContain(go "owner" typed, fun n -> n = "Billing" || n = "PaymentsApi")
    // types are not completed, and an unknown noun is nothing
    Assert.Empty(go "type" "")
    Assert.Empty(go "find" "")

[<Fact>]
let ``the prefix filter ignores case and a leading quote, and serves System/App`` () =
    let go typed = Query.complete "app" 0 typed namesText.Value
    Assert.Equal<string list>([ "PaymentsApi" ], go "pay")
    Assert.Equal<string list>([ "PaymentsApi" ], go "PAY")
    Assert.Equal<string list>([ "Billing/PaymentsApi" ], go "billing/p")
    Assert.Equal<string list>([ "PaymentsApi" ], go "\"Pay")
    Assert.Equal<string list>([ "Billing team" ], Query.complete "owner" 0 "'billing t" namesText.Value)
    Assert.Empty(go "zzz")

[<Fact>]
let ``more matches than the cap is nothing, at the cap is all, and 0 is no cap`` () =
    let text = "app\tA1\napp\tA2\napp\tA3\napp\tB1\nowner\tA9\n"
    Assert.Empty(Query.complete "app" 2 "A" text)                     // 3 match, cap 2
    Assert.Equal<string list>([ "A1"; "A2"; "A3" ], Query.complete "app" 3 "A" text)  // at the cap
    Assert.Equal<string list>([ "A1"; "A2"; "A3"; "B1" ], Query.complete "app" 0 "" text)  // no cap
    // the cap counts after the prefix filter, and only the noun's own names
    Assert.Equal<string list>([ "B1" ], Query.complete "app" 1 "B" text)
    Assert.Equal<string list>([ "A9" ], Query.complete "owner" 1 "" text)

[<Fact>]
let ``with no index the completer offers nothing and creates nothing`` () =
    withTempDir (fun dir ->
        let idx = Path.Combine(dir, "nothing")
        Assert.Empty(Completions.namesIn idx 0 "app" "")
        Assert.False(Directory.Exists idx)
        Assert.Empty(Completions.namesAt dir "app" "")
        Assert.False(Directory.Exists(Path.Combine(dir, ".haya"))))

/// A project directory whose config points the cache at `cache` and sets `completion.max` (a JSON value, or none).
let private project (dir: string) (cache: string) (max: string option) =
    let cfgDir = Path.Combine(dir, ".haya")
    Directory.CreateDirectory cfgDir |> ignore
    let cacheJson = cache.Replace("\\", "\\\\")
    let completion = match max with Some m -> $", \"completion\": {{ \"max\": {m} }}" | None -> ""
    File.WriteAllText(Path.Combine(cfgDir, "config.json"), $"{{ \"cache\": {{ \"path\": \"{cacheJson}\" }}{completion} }}")

[<Fact>]
let ``the completer reads completion.max from config: default 20, 0 no cap, an invalid value is 20`` () =
    withTempDir (fun dir ->
        let cache = Path.Combine(dir, "cache")
        Directory.CreateDirectory cache |> ignore
        let apps = [ for i in 1 .. 25 -> "app\tApp" + string i ]
        File.WriteAllText(IndexStore.namesFile cache, String.Join("\n", apps) + "\n")
        let at (max: string option) =
            let p = Path.Combine(dir, "p" + (defaultArg max "none"))
            Directory.CreateDirectory p |> ignore
            project p cache max
            Completions.namesAt p "app" "App"
        Assert.Empty(at None)                       // 25 > the default 20
        Assert.Equal(25, (at (Some "0")).Length)    // no cap
        Assert.Equal(25, (at (Some "25")).Length)   // at the cap
        Assert.Empty(at (Some "24"))
        Assert.Empty(at (Some "\"abc\""))           // invalid: back to 20, no error
        Assert.Empty(at (Some "-3")))

[<Fact>]
let ``a broken completion.max falls back to 20 and keeps the configured cache.path`` () =
    withTempDir (fun dir ->
        let cache = Path.Combine(dir, "cache")
        Directory.CreateDirectory cache |> ignore
        File.WriteAllText(IndexStore.namesFile cache, "app\tAlpha\napp\tAlso\n")
        // only a custom cache.path can find these names: if the bad value threw the whole configuration away, the
        // completer would look in the default directory and return nothing
        for bad in [ "\"abc\""; "-3"; "1.5" ] do
            let p = Path.Combine(dir, "p" + string (abs (bad.GetHashCode())))
            Directory.CreateDirectory p |> ignore
            project p cache (Some bad)
            Assert.Equal<string list>([ "Alpha"; "Also" ], Completions.namesAt p "app" "al")
            Assert.Equal((Path.GetFullPath cache), Path.GetFullPath (fst (Completions.settings p)))
            Assert.Equal(20, snd (Completions.settings p)))

[<Fact>]
let ``an unreadable config file does not stop completion`` () =
    withTempDir (fun dir ->
        let cfgDir = Path.Combine(dir, ".haya")
        Directory.CreateDirectory cfgDir |> ignore
        File.WriteAllText(Path.Combine(cfgDir, "config.json"), "{ this is not json")
        Assert.Equal((IndexStore.defaultDir, 20), Completions.settings dir))

[<Fact>]
let ``under the default cap a short list is offered`` () =
    withTempDir (fun dir ->
        let cache = Path.Combine(dir, "cache")
        Directory.CreateDirectory cache |> ignore
        File.WriteAllText(IndexStore.namesFile cache, "app\tAlpha\napp\tAlso\nowner\tAlpha team\n")
        project dir cache None
        Assert.Equal<string list>([ "Alpha"; "Also" ], Completions.namesAt dir "app" "al")
        Assert.Equal<string list>([ "Alpha team" ], Completions.namesAt dir "owner" "al"))

[<Fact>]
let ``completion.max is a whole number setting, 0 or more`` () =
    let info = (Config.tryKey "completion.max").Value
    Assert.Equal(Ok(Config.VInt 20), Config.parseValue info "20")
    Assert.Equal(Ok(Config.VInt 0), Config.parseValue info " 0 ")
    Assert.True(Result.isError (Config.parseValue info "-1"))
    Assert.True(Result.isError (Config.parseValue info "many"))
    Assert.Equal("HAYA_COMPLETION__MAX", Config.envName "completion.max")

[<Fact>]
let ``names.txt is written for every build and lazily for an older cache`` () =
    withTempDir (fun dir ->
        let idx = Path.Combine(dir, "idx")
        let go (args: string list) =
            QueryCommand.execute ignore true dir (request args) |> Async.AwaitTask |> Async.RunSynchronously
        Assert.Equal(0, (go [ "app"; "show"; "PaymentsApi"; "--cache"; idx; "--input"; exampleSln ]).Code)
        let names = IndexStore.namesFile idx
        let text = File.ReadAllText names
        Assert.Contains("app\tPaymentsApi", text)
        Assert.Contains("owner\t", text)
        Assert.Contains("system\t", text)
        // an index built before names.txt existed (or before it had nouns) gets it on the next query
        File.Delete names
        Assert.Empty(Completions.namesIn idx 0 "app" "pay")
        Assert.Equal(0, (go [ "app"; "show"; "PaymentsApi"; "--cache"; idx ]).Code)
        Assert.Equal(text, File.ReadAllText names)
        Assert.Contains("PaymentsApi", Completions.namesIn idx 0 "app" "pay")
        // the old format (a bare name per line, no noun) is rewritten too
        File.WriteAllText(names, "PaymentsApi\nBilling\n")
        Assert.Equal(0, (go [ "app"; "show"; "PaymentsApi"; "--cache"; idx ]).Code)
        Assert.Equal(text, File.ReadAllText names))

[<Fact>]
let ``a completion request is answered per noun from names.txt`` () =
    withTempDir (fun dir ->
        File.WriteAllText(IndexStore.namesFile dir, "app\tPaymentsApi\napp\tPayroll\nsystem\tPayments\nowner\tPay team\n")
        let root = Commands.rootWith (fun noun typed -> Completions.namesIn dir 0 noun typed)
        let env (name: string) = if name = "HAYA_COMPLETE" then Some "bash" else None
        let ask (args: string list) = Complete.respond env args (App.ofCommand root) |> Option.defaultWith (fun () -> failwith "expected a completion answer")
        let apps = ask [ "app"; "show"; "Pay" ]
        Assert.Contains("PaymentsApi", apps)
        Assert.Contains("Payroll", apps)
        Assert.DoesNotContain("Pay team", apps)
        Assert.DoesNotContain("Payments\n", apps + "\n")
        Assert.Contains("Pay team", ask [ "owner"; "uses"; "Pay" ])
        Assert.DoesNotContain("PaymentsApi", ask [ "owner"; "uses"; "Pay" ])
        Assert.Contains("Payments", ask [ "system"; "impact"; "Pay" ])
        Assert.DoesNotContain("Payroll", ask [ "system"; "impact"; "Pay" ])
        Assert.Contains("PaymentsApi", ask [ "app"; "used-by"; "Pay" ])
        // types, find and ls terms offer no names
        Assert.DoesNotContain("PaymentsApi", ask [ "type"; "show"; "Pay" ])
        Assert.DoesNotContain("PaymentsApi", ask [ "find"; "Pay" ])
        Assert.DoesNotContain("PaymentsApi", ask [ "app"; "ls"; "Pay" ]))

// ---------------------------------------------------------------- --sort, --asc and --desc (ADR038)

let private metricsIndex = lazy (MetricsFixture.build ())

let private runOn (format: QueryAnswer.Format) (args: string list) =
    let req = request args
    QueryAnswer.answer metricsIndex.Value "HEADER" (fun _ -> None) format req.Ask

let private appNames (a: QueryAnswer.Answer) =
    a.Out.Split('\n') |> Array.toList |> List.filter (fun l -> l.Contains "  app  ") |> List.choose (fun l -> l.Split("  ", StringSplitOptions.RemoveEmptyEntries) |> Array.tryItem 2 |> Option.map (fun s -> s.Split(' ')[0]))

let private parseError (args: string list) =
    match Command.tryParse args Commands.root with
    | Error e -> ParseError.render e
    | Ok m ->
        let (noun, sub) = (Matches.subcommand m).Value
        let (v, vm) = match Matches.subcommand sub with Some x -> x | None -> "find", sub
        match QueryCommand.mapRequest (Resolve.Noun.tryParse noun) v vm with
        | Ok _ -> failwith "expected an error"
        | Error e -> e

[<Fact>]
let ``--sort orders an ls, highest first for a metric, and --asc turns it round`` () =
    Assert.Equal<string list>([ "Echo"; "Bravo"; "Alpha"; "Charlie"; "Delta"; "Foxtrot" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--sort"; "density" ]))
    Assert.Equal<string list>([ "Alpha"; "Charlie"; "Bravo"; "Echo"; "Delta"; "Foxtrot" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--sort"; "density"; "--asc" ]))
    Assert.Equal<string list>([ "Echo"; "Bravo"; "Alpha"; "Charlie"; "Delta"; "Foxtrot" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--sort"; "density"; "--desc" ]))
    // the flags can come in any place
    Assert.Equal<string list>([ "Echo"; "Bravo" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--limit"; "2"; "--sort"; "density" ]))
    Assert.Equal<string list>([ "Bravo"; "Alpha" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--sort"; "density"; "--offset"; "1"; "--limit"; "2" ]))

[<Fact>]
let ``name sorts A to Z, and --desc reverses it`` () =
    Assert.Equal<string list>([ "Alpha"; "Bravo"; "Charlie"; "Delta"; "Echo"; "Foxtrot" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--sort"; "name" ]))
    Assert.Equal<string list>([ "Foxtrot"; "Echo"; "Delta"; "Charlie"; "Bravo"; "Alpha" ], appNames (runOn QueryAnswer.Compact [ "app"; "ls"; "--sort"; "name"; "--desc" ]))

[<Fact>]
let ``find takes the sort too, with and without terms`` () =
    let withTerms = runOn QueryAnswer.Compact [ "find"; "shop"; "--sort"; "size" ]
    let names = appNames withTerms
    Assert.Equal<string list>([ "Charlie"; "Alpha"; "Echo"; "Bravo"; "Delta"; "Foxtrot" ], names)
    let listing = runOn QueryAnswer.Compact [ "find"; "--kind"; "unspecified"; "--sort"; "size" ]
    Assert.Equal(0, listing.Code)
    // no terms: the listing of ls, which rejects a key the kind lacks
    let owners = runOn QueryAnswer.Compact [ "owner"; "ls"; "--sort"; "density" ]
    Assert.Equal(1, owners.Code)
    Assert.Equal("Error: owner does not have --sort density. Its sort keys: name.", owners.Err)

[<Fact>]
let ``--asc and --desc together, or without --sort, are usage errors`` () =
    Assert.Equal("--asc and --desc cannot be used together.", parseError [ "app"; "ls"; "--sort"; "size"; "--asc"; "--desc" ])
    Assert.Equal("--asc and --desc need --sort.", parseError [ "app"; "ls"; "--desc" ])
    Assert.Equal("--asc and --desc need --sort.", parseError [ "app"; "ls"; "--asc" ])

[<Fact>]
let ``a sort key that is not one is refused at parsing, naming the choices`` () =
    match Command.tryParse [ "app"; "ls"; "--sort"; "weight" ] Commands.root with
    | Ok _ -> failwith "expected an error"
    | Error e ->
        let text = ParseError.render e
        Assert.Contains("weight", text)
        Assert.Contains("density-cc", text)

[<Fact>]
let ``the system list ends with the unplaced code when the index has some`` () =
    let req = request [ "system"; "ls" ]
    let a = QueryAnswer.answer (MetricsFixture.buildUnplaced ()) "HEADER" (fun _ -> None) QueryAnswer.Compact req.Ask
    Assert.Contains("unplaced: 1 type, 8 lines of code (in shared projects no app reaches)", a.Out)
    Assert.Equal(0, (runOn QueryAnswer.Compact [ "system"; "ls" ]).Code)
    Assert.DoesNotContain("unplaced", (runOn QueryAnswer.Compact [ "system"; "ls" ]).Out)
