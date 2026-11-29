namespace Haya.Cli

open Flap
open Haya.Core

/// Help and usage text shared by the commands.
module CliText =
    let includeReferencesUsage = "Also read Haya attributes from public types in referenced packages/DLLs that reference Haya"
    let includeAssemblyUsage = "Also read referenced assemblies whose name matches this pattern (* and ? wildcards). Can be repeated"
    let verboseUsage = "Print the referenced assemblies and types that were included, and at members the size of the type graph and the time spent on dependencies"
    let detailUsage = "Level of detail. systems (systems and how they connect), apps (the apps inside their systems), components (the classes inside the apps) or members (also each class's constructors, public members and dependencies). With -f html, components adds the classes to the explorer and members their constructors, members and dependencies; in the Mermaid diagram, members also draws the dependencies between classes (default: systems)"
    let describeDetailUsage = "Level of detail. apps (responsibilities, collaborators and meta), components (the same as apps today: classes are already named on each responsibility and collaborator) or members (adds each annotated class's constructors, public members and dependencies) (default: apps)"
    let inputUsage = "Path(s) to a solution or haya describe file (json/yaml). Several can be given to build one system"
    let aboutRoot = "Haya is a tool used in combination with the Haya package attributes to generate data about your program and the systems it interacts with."

/// Ids of the arguments, shared by the definitions here and the mappers that read the matches.
module Ids =
    [<Literal>]
    let Input = "input_path"
    [<Literal>]
    let Output = "output_path"
    [<Literal>]
    let Format = "format"
    [<Literal>]
    let Detail = "detail"
    [<Literal>]
    let DiagramFormat = "diagram_format"
    [<Literal>]
    let C4 = "c4"
    [<Literal>]
    let IncludeReferences = "include_references"
    [<Literal>]
    let IncludeAssembly = "include_assembly"
    [<Literal>]
    let Verbose = "verbose"
    [<Literal>]
    let Words = "words"
    [<Literal>]
    let Local = "local"
    [<Literal>]
    let Global = "global"
    [<Literal>]
    let ShowOrigin = "show_origin"
    [<Literal>]
    let IndexDir = "index_dir"
    [<Literal>]
    let Search = "search"

/// Parsers from the values on the command line to the `Haya.Core` types.
module Parse =
    let dataFormat : string -> Result<DataFormat, string> = Value.oneOf [ "json", DataFormat.Json; "yaml", DataFormat.Yaml ]
    let detail : string -> Result<Detail, string> =
        Value.oneOf [ "systems", Detail.Systems; "apps", Detail.Apps; "components", Detail.Components; "members", Detail.Members ]
    /// The levels `describe` takes: it always holds the apps, so there is no `systems`.
    let describeDetail : string -> Result<Detail, string> =
        Value.oneOf [ "apps", Detail.Apps; "components", Detail.Components; "members", Detail.Members ]
    let diagramFormat : string -> Result<DiagramFormat, string> =
        Value.oneOf [ "mermaid", DiagramFormat.Mermaid; "html", DiagramFormat.Html ]

/// The command tree: Flap definitions only (no I/O, no analysis), so another host can reuse it.
/// -f, -d and -o carry no default on purpose: an explicit flag must be told from an absent one so configuration
/// can layer underneath (ADR020).
module Commands =

    let private input =
        Arg.create Ids.Input |> Arg.positional 1 |> Arg.manyValues |> Arg.required |> Arg.valueName "input_path"
        |> Arg.help CliText.inputUsage

    let private output (help: string) =
        Arg.create Ids.Output |> Arg.short 'o' |> Arg.long "output-path" |> Arg.valueName "output_path" |> Arg.help help

    let private format (help: string) =
        Arg.create Ids.Format |> Arg.short 'f' |> Arg.long "format" |> Arg.valueName "format"
        |> Arg.possibleValues [ "json"; "yaml" ] |> Arg.help help

    let private includeReferences =
        Arg.create Ids.IncludeReferences |> Arg.long "include-references" |> Arg.flag |> Arg.help CliText.includeReferencesUsage

    let private includeAssembly =
        Arg.create Ids.IncludeAssembly |> Arg.long "include-assembly" |> Arg.append |> Arg.valueName "assembly_glob"
        |> Arg.help CliText.includeAssemblyUsage

    let private verbose =
        Arg.create Ids.Verbose |> Arg.short 'v' |> Arg.long "verbose" |> Arg.flag |> Arg.help CliText.verboseUsage

    /// The arguments every analysing command shares.
    let private analysing (c: Command) =
        c |> Command.arg input |> Command.arg includeReferences |> Command.arg includeAssembly |> Command.arg verbose

    let crc =
        Command.create "crc"
        |> Command.about "Generate Components, Responsibilities, and Collaborator documentation"
        |> Command.arg (output "Path to output folder or file (default: ./CRC.md)")
        |> Command.arg (
            Arg.create Ids.C4 |> Arg.short 'c' |> Arg.long "c4" |> Arg.count
            |> Arg.help "Include diagram (markdown only). -c for C4 Level 1, -cc for C4 Level 2")
        |> analysing

    let describe =
        Command.create "describe"
        |> Command.about "Generate Haya solution description"
        |> Command.arg (output "Path to output folder or file (default: ./haya.json)")
        |> Command.arg (format "Output format. json | yaml (default: json)")
        |> Command.arg (
            Arg.create Ids.Detail |> Arg.short 'd' |> Arg.long "detail" |> Arg.valueName "detail"
            |> Arg.possibleValues [ "apps"; "components"; "members" ] |> Arg.help CliText.describeDetailUsage)
        |> analysing

    let diagram =
        Command.create "diagram"
        |> Command.about "Generate diagram files"
        |> Command.arg (output "Path to output folder or file (default: ./c4-system-context.mermaid, or ./diagram.html for -f html)")
        |> Command.arg (
            Arg.create Ids.Detail |> Arg.short 'd' |> Arg.long "detail" |> Arg.valueName "detail"
            |> Arg.possibleValues [ "systems"; "apps"; "components"; "members" ] |> Arg.help CliText.detailUsage)
        |> Command.arg (
            Arg.create Ids.DiagramFormat |> Arg.short 'f' |> Arg.long "diagram-format" |> Arg.valueName "diagram_format"
            |> Arg.possibleValues [ "mermaid"; "html" ]
            |> Arg.help "Output format. mermaid | html (interactive explorer, a self-contained page) (default: mermaid)")
        |> analysing

    let backstage =
        Command.create "backstage"
        |> Command.about "Generate Backstage catalog data"
        |> Command.arg (output "Path to output folder or file (default: ./backstage.yaml)")
        |> Command.arg (format "Output format. json | yaml (default: yaml)")
        |> analysing

    let datadog =
        Command.create "datadog"
        |> Command.about "Generate Datadog Software Catalog entities"
        |> Command.arg (output "Path to output folder or file (default: ./entity.datadog.yaml)")
        |> Command.arg (format "Output format. json | yaml (default: yaml)")
        |> analysing

    let index =
        Command.create "index"
        |> Command.about "Build the code and architecture index that coding agents query (default .haya/index)"
        |> Command.arg (
            Arg.create Ids.Input |> Arg.positional 1 |> Arg.manyValues |> Arg.valueName "input_path"
            |> Arg.help "Solutions and/or haya describe files (json/yaml) to index. Several can be given; one solution is one app. Default: index.inputs from config, then the single *.sln in the current directory")
        |> Command.arg (
            Arg.create Ids.IndexDir |> Arg.long "index" |> Arg.valueName "dir"
            |> Arg.help "Index directory (default: .haya/index, or index.path in config)")
        |> Command.arg (
            Arg.create Ids.Search |> Arg.long "search" |> Arg.valueName "mode" |> Arg.possibleValues [ "lexical"; "hybrid" ]
            |> Arg.help "Search mode: lexical (default) | hybrid (experimental: also builds a semantic index; downloads a ~32 MB model once)")
        |> Command.arg includeReferences |> Command.arg includeAssembly |> Command.arg verbose

    let config =
        Command.create "config"
        |> Command.about "Get and set configuration (env vars, .haya/config.json, global config)"
        |> Command.arg (
            Arg.create Ids.Words |> Arg.positional 1 |> Arg.manyValues |> Arg.valueName "words"
            |> Arg.help "list | get <key> | set <key> <value> | unset <key>")
        |> Command.arg (
            Arg.create Ids.Local |> Arg.long "local" |> Arg.flag
            |> Arg.help "Read or write the nearest .haya/config.json (set and unset default to it; for a new file, the current directory)")
        |> Command.arg (
            Arg.create Ids.Global |> Arg.long "global" |> Arg.flag
            |> Arg.help "Read or write the global file in the OS config directory (haya/config.json)")
        |> Command.arg (
            Arg.create Ids.ShowOrigin |> Arg.long "show-origin" |> Arg.flag
            |> Arg.help "With list: show which file or environment variable each value comes from")

    /// Flap lists subcommands in one flat table, so the groups are hand-written below it.
    let root =
        Command.create "haya"
        |> Command.about CliText.aboutRoot
        |> Command.subcommand crc
        |> Command.subcommand describe
        |> Command.subcommand diagram
        |> Command.subcommand backstage
        |> Command.subcommand datadog
        |> Command.subcommand index
        |> Command.subcommand config
        |> Command.afterHelp "Explore: index\nGenerate: crc, describe, diagram, backstage, datadog\nOther: config"
