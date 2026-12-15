module CliTests

open Flap
open Haya.Cli
open Haya.Core
open Xunit

// The command tree of the CLI, parsed with Flap's pure `Command.tryParse` (no console, no environment).

let private parse (args: string list) = Command.tryParse args Commands.root

let private parsed (args: string list) : Matches =
    match parse args with
    | Ok m -> m
    | Error e -> failwithf "Expected %A to parse: %s" args (ParseError.render e)

/// The matches of the subcommand named `name`.
let private sub (name: string) (args: string list) : Matches =
    match parsed args |> Matches.trySubcommand name with
    | Some m -> m
    | None -> failwithf "Expected subcommand %s for %A" name args

let private isError (args: string list) = match parse args with Error _ -> true | Ok _ -> false

[<Fact>]
let ``the command tree has no definition errors`` () =
    Assert.Empty(Command.check Commands.root)

[<Fact>]
let ``crc takes one input path`` () =
    let m = sub "crc" [ "crc"; "My.sln" ]
    Assert.Equal<string list>([ "My.sln" ], Matches.getMany Ids.Input m)
    Assert.Equal(0, Matches.count Ids.C4 m)

[<Fact>]
let ``several input paths build one system`` () =
    let m = sub "crc" [ "crc"; "a.sln"; "b.json"; "c.yaml" ]
    Assert.Equal<string list>([ "a.sln"; "b.json"; "c.yaml" ], Matches.getMany Ids.Input m)

[<Fact>]
let ``the input path can come last`` () =
    let m = sub "describe" [ "describe"; "-o"; "out.json"; "-f"; "yaml"; "My.sln" ]
    Assert.Equal<string list>([ "My.sln" ], Matches.getMany Ids.Input m)
    Assert.Equal(Some "out.json", Matches.tryString Ids.Output m)

[<Fact>]
let ``-c counts once and -cc counts twice`` () =
    Assert.Equal(1, Matches.count Ids.C4 (sub "crc" [ "crc"; "-c"; "My.sln" ]))
    Assert.Equal(2, Matches.count Ids.C4 (sub "crc" [ "crc"; "-cc"; "My.sln" ]))

[<Fact>]
let ``--c4 is the long form of -c`` () =
    Assert.Equal(1, Matches.count Ids.C4 (sub "crc" [ "crc"; "--c4"; "My.sln" ]))

[<Fact>]
let ``--include-assembly can be repeated`` () =
    let m = sub "crc" [ "crc"; "--include-assembly"; "A.*"; "--include-assembly"; "B?"; "My.sln" ]
    Assert.Equal<string list>([ "A.*"; "B?" ], Matches.getMany Ids.IncludeAssembly m)

[<Fact>]
let ``--include-references and -v are flags`` () =
    let m = sub "crc" [ "crc"; "--include-references"; "-v"; "My.sln" ]
    Assert.True(Matches.flag Ids.IncludeReferences m)
    Assert.True(Matches.flag Ids.Verbose m)
    let plain = sub "crc" [ "crc"; "My.sln" ]
    Assert.False(Matches.flag Ids.IncludeReferences plain)
    Assert.False(Matches.flag Ids.Verbose plain)

[<Fact>]
let ``-o and --output-path set the output path`` () =
    Assert.Equal(Some "out.md", Matches.tryString Ids.Output (sub "crc" [ "crc"; "-o"; "out.md"; "My.sln" ]))
    Assert.Equal(Some "out.md", Matches.tryString Ids.Output (sub "crc" [ "crc"; "--output-path"; "out.md"; "My.sln" ]))

[<Fact>]
let ``-f, -d and -o have no default so absent flags can be told from explicit ones`` () =
    for command in [ "describe"; "backstage"; "datadog"; "diagram"; "crc" ] do
        let m = sub command [ command; "My.sln" ]
        Assert.Equal(None, Matches.tryString Ids.Output m)
        Assert.Equal(None, Matches.tryString Ids.Format m)
        Assert.Equal(None, Matches.tryString Ids.Detail m)
        Assert.Equal(None, Matches.tryString Ids.DiagramFormat m)

[<Fact>]
let ``likec4 takes a layout and a system filter`` () =
    let m = sub "likec4" [ "likec4"; "--layout"; "split"; "--system"; "Shop"; "My.sln" ]
    Assert.Equal(Ok(Some LikeC4Layout.SplitFiles), Matches.tryGetWith Parse.likec4Layout Ids.Layout m)
    Assert.Equal(Some "Shop", Matches.tryString Ids.SystemFilter m)
    let none = sub "likec4" [ "likec4"; "My.sln" ]
    Assert.Equal(Ok None, Matches.tryGetWith Parse.likec4Layout Ids.Layout none)
    Assert.Equal(None, Matches.tryString Ids.SystemFilter none)

[<Fact>]
let ``-f yaml maps to the yaml data format`` () =
    for command in [ "describe"; "backstage"; "datadog" ] do
        let m = sub command [ command; "-f"; "yaml"; "My.sln" ]
        Assert.Equal(Ok(Some DataFormat.Yaml), Matches.tryGetWith Parse.dataFormat Ids.Format m)
    let json = sub "describe" [ "describe"; "--format"; "json"; "My.sln" ]
    Assert.Equal(Ok(Some DataFormat.Json), Matches.tryGetWith Parse.dataFormat Ids.Format json)

[<Fact>]
let ``describe -d members maps to the members detail`` () =
    let m = sub "describe" [ "describe"; "-d"; "members"; "My.sln" ]
    Assert.Equal(Ok(Some Detail.Members), Matches.tryGetWith Parse.describeDetail Ids.Detail m)

[<Fact>]
let ``describe has no systems detail`` () =
    Assert.True(isError [ "describe"; "-d"; "systems"; "My.sln" ])

[<Fact>]
let ``diagram takes all four detail levels`` () =
    for name, expected in [ "systems", Detail.Systems; "apps", Detail.Apps; "components", Detail.Components; "members", Detail.Members ] do
        let m = sub "diagram" [ "diagram"; "--detail"; name; "My.sln" ]
        Assert.Equal(Ok(Some expected), Matches.tryGetWith Parse.detail Ids.Detail m)

[<Fact>]
let ``diagram -f is the diagram format`` () =
    let m = sub "diagram" [ "diagram"; "-f"; "html"; "My.sln" ]
    Assert.Equal(Ok(Some DiagramFormat.Html), Matches.tryGetWith Parse.diagramFormat Ids.DiagramFormat m)
    let long = sub "diagram" [ "diagram"; "--diagram-format"; "mermaid"; "My.sln" ]
    Assert.Equal(Ok(Some DiagramFormat.Mermaid), Matches.tryGetWith Parse.diagramFormat Ids.DiagramFormat long)

[<Fact>]
let ``unknown format and detail values are errors`` () =
    Assert.True(isError [ "describe"; "-f"; "xml"; "My.sln" ])
    Assert.True(isError [ "diagram"; "-d"; "everything"; "My.sln" ])
    Assert.True(isError [ "diagram"; "-f"; "png"; "My.sln" ])

[<Fact>]
let ``a missing input path is an error`` () =
    for command in [ "crc"; "describe"; "backstage"; "datadog"; "diagram" ] do
        Assert.True(isError [ command ], $"{command} without input")
        Assert.True(isError [ command; "-o"; "out" ], $"{command} with only options")

[<Fact>]
let ``an unknown command is an error`` () =
    match parse [ "bogus" ] with
    | Error(UnknownSubcommand("bogus", _, _)) -> ()
    | other -> failwithf "Expected UnknownSubcommand, got %A" other

[<Fact>]
let ``an unknown option is an error`` () =
    Assert.True(isError [ "crc"; "--nope"; "My.sln" ])

[<Fact>]
let ``--help is reported as help and not as a failure`` () =
    for args in [ [ "--help" ]; [ "crc"; "--help" ]; [ "config"; "--help" ] ] do
        match parse args with
        | Error(DisplayHelp _ as e) -> Assert.Equal(0, ParseError.exitCode e)
        | other -> failwithf "Expected DisplayHelp for %A, got %A" args other

[<Fact>]
let ``config needs no input path`` () =
    let m = sub "config" [ "config"; "list" ]
    Assert.Equal<string list>([ "list" ], Matches.getMany Ids.Words m)
    Assert.False(Matches.flag Ids.Local m)
    Assert.False(Matches.flag Ids.Global m)
    Assert.False(Matches.flag Ids.ShowOrigin m)

[<Fact>]
let ``config words and scope flags parse`` () =
    let set = sub "config" [ "config"; "set"; "output.path"; "./docs"; "--local" ]
    Assert.Equal<string list>([ "set"; "output.path"; "./docs" ], Matches.getMany Ids.Words set)
    Assert.True(Matches.flag Ids.Local set)
    let get = sub "config" [ "config"; "--global"; "get"; "output.path" ]
    Assert.Equal<string list>([ "get"; "output.path" ], Matches.getMany Ids.Words get)
    Assert.True(Matches.flag Ids.Global get)
    let list = sub "config" [ "config"; "list"; "--show-origin" ]
    Assert.True(Matches.flag Ids.ShowOrigin list)

[<Fact>]
let ``subcommands are listed in declaration order`` () =
    Assert.Equal<string list>(
        [ "system"; "app"; "owner"; "repo"; "type"; "find"; "crc"; "describe"; "diagram"; "backstage"; "datadog"; "likec4"; "site"; "mcp"; "cache"; "config"; "completions" ],
        Commands.root.Subcommands |> List.map (fun c -> c.Name))

[<Fact>]
let ``site generate takes the output folder and the cache flags`` () =
    let generate (args: string list) = Matches.subcommand (sub "site" ("site" :: args)) |> Option.get
    let (name, m) = generate [ "generate"; "-o"; "out"; "--cache"; "idx"; "--input"; "a.sln"; "--input"; "b.json"; "--refresh" ]
    Assert.Equal("generate", name)
    Assert.Equal(Some "out", Matches.tryString Ids.Output m)
    Assert.Equal(Some "idx", Matches.tryString Ids.CacheDir m)
    Assert.Equal<string list>([ "a.sln"; "b.json" ], Matches.getMany Ids.InputFlag m)
    Assert.True(Matches.flag Ids.Refresh m)
    let (_, bare) = generate [ "generate" ]
    Assert.Equal(None, Matches.tryString Ids.Output bare)
    Assert.False(Matches.flag Ids.Refresh bare)

[<Fact>]
let ``site serve takes the port, host, cors and the cache flags`` () =
    let serve (args: string list) = Matches.subcommand (sub "site" ("site" :: "serve" :: args)) |> Option.get
    let (name, m) = serve [ "--port"; "9000"; "--host"; "0.0.0.0"; "--cors"; "--cache"; "d"; "--input"; "x"; "--refresh" ]
    Assert.Equal("serve", name)
    Assert.Equal(Ok(Some 9000), Matches.tryGetWith Parse.port Ids.Port m)
    Assert.Equal(Some "0.0.0.0", Matches.tryString Ids.Host m)
    Assert.True(Matches.flag Ids.Cors m)
    Assert.Equal(Some "d", Matches.tryString Ids.CacheDir m)
    Assert.Equal<string list>([ "x" ], Matches.getMany Ids.InputFlag m)
    Assert.True(Matches.flag Ids.Refresh m)
    let (_, bare) = serve []
    Assert.Equal(Ok None, Matches.tryGetWith Parse.port Ids.Port bare)
    Assert.Equal(None, Matches.tryString Ids.Host bare)
    Assert.False(Matches.flag Ids.Cors bare)
    Assert.False(Matches.flag Ids.Refresh bare)

[<Fact>]
let ``site serve rejects a port outside 1 to 65535 or not a number`` () =
    for bad in [ "0"; "70000"; "abc"; "-1" ] do
        let (_, m) = Matches.subcommand (sub "site" [ "site"; "serve"; "--port"; bad ]) |> Option.get
        match Matches.tryGetWith Parse.port Ids.Port m with
        | Error _ -> ()
        | other -> failwithf "Expected --port %s to be rejected, got %A" bad other

[<Fact>]
let ``cache build takes optional inputs, --cache and --search`` () =
    let build (args: string list) = Matches.subcommand (sub "cache" ("cache" :: args)) |> Option.get
    let (name, m) = build [ "build"; "a.sln"; "b.json"; "--cache"; "idx"; "--search"; "hybrid" ]
    Assert.Equal("build", name)
    Assert.Equal<string list>([ "a.sln"; "b.json" ], Matches.getMany Ids.Input m)
    Assert.Equal(Some "idx", Matches.tryString Ids.CacheDir m)
    Assert.Equal(Some "hybrid", Matches.tryString Ids.Search m)
    Assert.Empty(Matches.getMany Ids.Input (snd (build [ "build" ])))

[<Fact>]
let ``cache clear takes --cache`` () =
    let (name, m) = Matches.subcommand (sub "cache" [ "cache"; "clear"; "--cache"; "idx" ]) |> Option.get
    Assert.Equal("clear", name)
    Assert.Equal(Some "idx", Matches.tryString Ids.CacheDir m)
    Assert.Equal(None, Matches.tryString Ids.CacheDir (snd (Matches.subcommand (sub "cache" [ "cache"; "clear" ]) |> Option.get)))

[<Fact>]
let ``cache needs build or clear, and the old index command and --index flag are gone`` () =
    Assert.True(isError [ "cache" ])
    Assert.True(isError [ "cache"; "frob" ])
    Assert.True(isError [ "index" ])
    Assert.True(isError [ "index"; "a.sln" ])
    Assert.True(isError [ "app"; "ls"; "--index"; "idx" ])
    Assert.True(isError [ "cache"; "build"; "--index"; "idx" ])

// ---------------------------------------------------------------- the explore verbs

/// The matches of `<noun> <verb>` (or `find`).
let private verb (args: string list) : Matches =
    match args with
    | [ "find" ] | "find" :: _ -> sub "find" args
    | noun :: _ ->
        match Matches.subcommand (sub noun args) with
        | Some (_, m) -> m
        | None -> failwithf "Expected a verb in %A" args
    | [] -> failwith "no args"

[<Fact>]
let ``every noun has its verbs, and impact only on system and app`` () =
    let verbsOf (noun: string) = (Commands.root.Subcommands |> List.find (fun c -> c.Name = noun)).Subcommands |> List.map (fun c -> c.Name)
    Assert.Equal<string list>([ "ls"; "show"; "uses"; "used-by"; "impact" ], verbsOf "system")
    Assert.Equal<string list>([ "ls"; "show"; "uses"; "used-by"; "impact" ], verbsOf "app")
    Assert.Equal<string list>([ "ls"; "show"; "uses"; "used-by" ], verbsOf "owner")
    Assert.Equal<string list>([ "ls"; "show"; "uses"; "used-by" ], verbsOf "type")

[<Fact>]
let ``every noun and verb parses`` () =
    for noun in [ "system"; "app"; "owner"; "type" ] do
        verb [ noun; "ls" ] |> ignore
        for v in [ "show"; "uses"; "used-by" ] do
            Assert.Equal(Some "Name", Matches.tryString Ids.Name (verb [ noun; v; "Name" ]))
    for noun in [ "system"; "app" ] do
        Assert.Equal(Some "Name", Matches.tryString Ids.Name (verb [ noun; "impact"; "Name" ]))

[<Fact>]
let ``a name with spaces is one argument and System/App is allowed`` () =
    Assert.Equal(Some "Billing team", Matches.tryString Ids.Name (verb [ "owner"; "show"; "Billing team" ]))
    Assert.Equal(Some "Billing/Gateway", Matches.tryString Ids.Name (verb [ "app"; "show"; "Billing/Gateway" ]))

[<Fact>]
let ``a verb that takes a name needs one`` () =
    Assert.True(isError [ "app"; "show" ])
    Assert.True(isError [ "app"; "impact" ])

[<Fact>]
let ``an unknown verb on a noun, and a noun without a verb, are usage errors`` () =
    Assert.True(isError [ "app"; "frob" ])
    Assert.True(isError [ "app" ])

[<Fact>]
let ``impact is rejected on owner and type`` () =
    Assert.True(isError [ "owner"; "impact"; "Billing team" ])
    Assert.True(isError [ "type"; "impact"; "Thing" ])

[<Fact>]
let ``the shared flags parse on every verb`` () =
    for args in [ [ "app"; "ls" ]; [ "app"; "show"; "X" ]; [ "type"; "uses"; "X" ]; [ "system"; "impact"; "X" ]; [ "find"; "x" ] ] do
        let m = verb (args @ [ "--format"; "compact"; "--cache"; "idx"; "--input"; "a.sln"; "--input"; "b.json"; "--refresh"; "--no-color"; "--ids" ])
        Assert.Equal(Some "compact", Matches.tryString Ids.OutFormat m)
        Assert.Equal(Some "idx", Matches.tryString Ids.CacheDir m)
        Assert.Equal<string list>([ "a.sln"; "b.json" ], Matches.getMany Ids.InputFlag m)
        Assert.True(Matches.flag Ids.Refresh m)
        Assert.True(Matches.flag Ids.NoColor m)
        Assert.True(Matches.flag Ids.ShowIds m)
        Assert.False(Matches.flag Ids.Json m)
        Assert.True(Matches.flag Ids.Json (verb (args @ [ "--json" ])))

[<Fact>]
let ``--format only takes auto, text, compact or json`` () =
    for f in [ "auto"; "text"; "compact"; "json" ] do
        Assert.Equal(Some f, Matches.tryString Ids.OutFormat (verb [ "app"; "ls"; "--format"; f ]))
    Assert.True(isError [ "app"; "ls"; "--format"; "yaml" ])

[<Fact>]
let ``ls takes terms, repeated filters and paging`` () =
    let m =
        verb [ "app"; "ls"; "pay"; "api"; "--lifecycle"; "deprecated"; "--lifecycle"; "experimental"; "--system"; "Billing"
               "--owner"; "Billing team"; "--tier"; "1"; "--kind"; "api"; "--tech"; ".NET"; "--limit"; "5"; "--offset"; "10" ]
    Assert.Equal<string list>([ "pay"; "api" ], Matches.getMany Ids.Terms m)
    Assert.Equal<string list>([ "deprecated"; "experimental" ], Matches.getMany Ids.FilterLifecycle m)
    Assert.Equal<string list>([ "Billing" ], Matches.getMany Ids.FilterSystem m)
    Assert.Equal<string list>([ "Billing team" ], Matches.getMany Ids.FilterOwner m)
    Assert.Equal<string list>([ "1" ], Matches.getMany Ids.FilterTier m)
    Assert.Equal<string list>([ "api" ], Matches.getMany Ids.FilterKind m)
    Assert.Equal<string list>([ ".NET" ], Matches.getMany Ids.FilterTech m)
    Assert.Equal(Some "5", Matches.tryString Ids.Limit m)
    Assert.Equal(Some "10", Matches.tryString Ids.Offset m)
    Assert.Equal<string list>([ "Billing" ], Matches.getMany Ids.FilterApp (verb [ "type"; "ls"; "--app"; "Billing" ]))

[<Fact>]
let ``find takes terms and the same filters`` () =
    let m = verb [ "find"; "fraud"; "check"; "--system"; "Billing"; "--system"; "Ordering"; "--tier"; "1" ]
    Assert.Equal<string list>([ "fraud"; "check" ], Matches.getMany Ids.Terms m)
    Assert.Equal<string list>([ "Billing"; "Ordering" ], Matches.getMany Ids.FilterSystem m)

[<Fact>]
let ``find terms are optional: the filters can list`` () =
    let m = verb [ "find"; "--kind"; "worker" ]
    Assert.Empty(Matches.getMany Ids.Terms m)
    Assert.Equal<string list>([ "worker" ], Matches.getMany Ids.FilterKind m)

[<Fact>]
let ``uses and used-by take --depth, --edges and --expand`` () =
    let m = verb [ "system"; "used-by"; "Billing"; "--depth"; "2"; "--edges"; "collaborates,uses"; "--edges"; "references"; "--expand" ]
    Assert.Equal(Some "2", Matches.tryString Ids.Depth m)
    Assert.Equal<string list>([ "collaborates"; "uses"; "references" ], Matches.getMany Ids.Edges m)
    Assert.True(Matches.flag Ids.Expand m)
    // a depth other than 1 or 2 parses; mapRequest answers it with advice (QueryCommandTests)
    Assert.Equal(Some "3", Matches.tryString Ids.Depth (verb [ "app"; "uses"; "X"; "--depth"; "3" ]))
    Assert.True(isError [ "app"; "uses"; "X"; "--expand" ])
    Assert.True(isError [ "type"; "uses"; "X"; "--expand" ])

[<Fact>]
let ``impact takes --through-events and type show takes --full`` () =
    Assert.True(Matches.flag Ids.ThroughEvents (verb [ "app"; "impact"; "X"; "--through-events" ]))
    Assert.False(Matches.flag Ids.ThroughEvents (verb [ "app"; "impact"; "X" ]))
    Assert.True(Matches.flag Ids.Full (verb [ "type"; "show"; "X"; "--full" ]))

[<Fact>]
let ``the old query group is gone`` () =
    Assert.True(isError [ "query"; "find"; "x" ])

[<Fact>]
let ``every flag of the explore verbs has help text and the tree has no container jargon`` () =
    let rec walk (c: Command) : Command list = c :: (c.Subcommands |> List.collect walk)
    for c in walk Commands.root do
        for a in c.Args do
            Assert.False(System.String.IsNullOrWhiteSpace(a.HelpText |> Option.defaultValue ""), $"{c.Name} --{a.Id} has no help")
        Assert.DoesNotContain("container", c.Name.ToLowerInvariant())

[<Fact>]
let ``--edges rejects an unknown kind`` () =
    Assert.True(Parse.edges [ "nope" ] |> Result.isError)
    Assert.Equal<Index.LinkKind list>([ Index.Collaborates; Index.Uses ], (Parse.edges [ "collaborates,uses" ] |> Result.defaultValue []))

[<Fact>]
let ``the root help lists the explore and generate groups`` () =
    let help = match parse [ "--help" ] with Error e -> ParseError.render e | Ok _ -> failwith "expected help"
    for heading in [ "Explore:"; "Generate:"; "Other:" ] do
        Assert.Contains(heading, help)
    let at (word: string) = help.IndexOf("\n  " + word + " ")
    Assert.True(at "system" > help.IndexOf "Explore:" && at "system" < help.IndexOf "Generate:")
    Assert.True(at "crc" > help.IndexOf "Generate:" && at "crc" < help.IndexOf "Other:")
    Assert.True(at "cache" > help.IndexOf "Other:")

// ---------------------------------------------------------------- completions command

[<Fact>]
let ``the completions command takes one of the five shells`` () =
    for shell in [ "bash"; "zsh"; "fish"; "powershell"; "nushell" ] do
        let m = sub "completions" [ "completions"; shell ]
        Assert.True(Result.isOk (Matches.getWith Parse.shell Ids.Shell m), shell)

[<Fact>]
let ``an unknown or missing shell is a usage error`` () =
    Assert.True(isError [ "completions"; "tcsh" ])
    Assert.True(isError [ "completions" ])

[<Fact>]
let ``each shell yields a script that calls back into haya for names`` () =
    for shell, parsedShell in Parse.shells do
        let script = Completions.generate parsedShell (App.ofCommand (Commands.rootWith (fun _ _ -> [])))
        Assert.False(System.String.IsNullOrWhiteSpace script, shell)
        Assert.Contains("HAYA_COMPLETE", script)

[<Fact>]
let ``the root help lists completions under Other`` () =
    match parse [ "--help" ] with
    | Error e ->
        let help = ParseError.render e
        Assert.True(help.IndexOf "completions " > help.IndexOf "Other:")
    | Ok _ -> failwith "expected help"

