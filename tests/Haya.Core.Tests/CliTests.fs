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
        [ "crc"; "describe"; "diagram"; "backstage"; "datadog"; "index"; "config" ],
        Commands.root.Subcommands |> List.map (fun c -> c.Name))

[<Fact>]
let ``index takes optional inputs, --index and --search`` () =
    let m = sub "index" [ "index"; "a.sln"; "b.json"; "--index"; "idx"; "--search"; "hybrid" ]
    Assert.Equal<string list>([ "a.sln"; "b.json" ], Matches.getMany Ids.Input m)
    Assert.Equal(Some "idx", Matches.tryString Ids.IndexDir m)
    Assert.Equal(Some "hybrid", Matches.tryString Ids.Search m)
    Assert.Empty(Matches.getMany Ids.Input (sub "index" [ "index" ]))
