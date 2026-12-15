namespace Haya.Cli

open Flap
open Haya.Core

/// Help and usage text shared by the commands.
module CliText =
    let includeReferencesUsage = "Also read Haya attributes from public types in referenced packages/DLLs that reference Haya"
    let includeAssemblyUsage = "Also read referenced assemblies whose name matches this pattern (* and ? wildcards). Can be repeated"
    let verboseUsage = "Print the referenced assemblies and types that were included, and at members the size of the type graph and the time spent on dependencies"
    let detailUsage = "Level of detail. systems (systems and how they connect), apps (the apps inside their systems), components (the classes inside the apps) or members (also each class's constructors, public members and dependencies). With -f html, components adds the classes to the explorer and members their constructors, members and dependencies; in the Mermaid diagram, members also draws the dependencies between classes (default: systems)"
    let describeDetailUsage = "Level of detail. apps (responsibilities, collaborators and the app), components (the same as apps today: classes are already named on each responsibility and collaborator) or members (adds each annotated class's constructors, public members and dependencies) (default: apps)"
    let metricsUsage = "Measure the size and complexity of the code (lines, cyclomatic and cognitive complexity) of each app and, with --detail members, of each annotated class"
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
    let Layout = "layout"
    [<Literal>]
    let SystemFilter = "system_filter"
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
    let CacheDir = "cache_dir"
    [<Literal>]
    let Search = "search"
    // the query verbs (explore commands)
    [<Literal>]
    let Name = "name"
    [<Literal>]
    let Terms = "terms"
    [<Literal>]
    let OutFormat = "out_format"
    [<Literal>]
    let Json = "json"
    [<Literal>]
    let InputFlag = "input"
    [<Literal>]
    let Refresh = "refresh"
    // describe
    [<Literal>]
    let Metrics = "metrics"
    // site serve
    [<Literal>]
    let Port = "port"
    [<Literal>]
    let Host = "host"
    [<Literal>]
    let Cors = "cors"
    [<Literal>]
    let NoColor = "no_color"
    [<Literal>]
    let ShowIds = "ids"
    [<Literal>]
    let FilterSystem = "system"
    [<Literal>]
    let FilterOwner = "owner"
    [<Literal>]
    let FilterRepo = "repo"
    [<Literal>]
    let FilterLifecycle = "lifecycle"
    [<Literal>]
    let FilterTier = "tier"
    [<Literal>]
    let FilterKind = "kind"
    [<Literal>]
    let FilterTech = "tech"
    [<Literal>]
    let FilterApp = "app"
    [<Literal>]
    let FilterTag = "tag"
    [<Literal>]
    let Unused = "unused"
    [<Literal>]
    let NoUses = "no_uses"
    let ListEdges = "list_edges"
    [<Literal>]
    let Sort = "sort"
    [<Literal>]
    let SortAsc = "asc"
    [<Literal>]
    let SortDesc = "desc"
    [<Literal>]
    let Limit = "limit"
    [<Literal>]
    let Offset = "offset"
    [<Literal>]
    let Depth = "depth"
    [<Literal>]
    let Edges = "edges"
    [<Literal>]
    let Expand = "expand"
    [<Literal>]
    let ThroughEvents = "through_events"
    [<Literal>]
    let Full = "full"
    [<Literal>]
    let Shell = "shell"

/// Parsers from the values on the command line to the `Haya.Core` types.
module Parse =
    let dataFormat : string -> Result<DataFormat, string> = Value.oneOf [ "json", DataFormat.Json; "yaml", DataFormat.Yaml ]
    let detail : string -> Result<Detail, string> =
        Value.oneOf [ "systems", Detail.Systems; "apps", Detail.Apps; "components", Detail.Components; "members", Detail.Members ]
    /// The levels `describe` takes: it always holds the apps, so there is no `systems`.
    let describeDetail : string -> Result<Detail, string> =
        Value.oneOf [ "apps", Detail.Apps; "components", Detail.Components; "members", Detail.Members ]
    /// The shells `haya completions` writes a script for.
    let shells : (string * Shell) list =
        [ "bash", Bash; "zsh", Zsh; "fish", Fish; "powershell", PowerShell; "nushell", Nushell ]
    let shell : string -> Result<Shell, string> = Value.oneOf shells
    let diagramFormat : string -> Result<DiagramFormat, string> =
        Value.oneOf [ "mermaid", DiagramFormat.Mermaid; "html", DiagramFormat.Html ]
    let likec4Layout : string -> Result<LikeC4Layout, string> =
        Value.oneOf [ "single", LikeC4Layout.SingleFile; "split", LikeC4Layout.SplitFiles ]

    /// `--port`: a tcp port, 1 to 65535 (0, which would pick a free one, is not allowed on the command line).
    let port (value: string) : Result<int, string> =
        match System.Int32.TryParse value with
        | true, n when n >= 1 && n <= 65535 -> Ok n
        | _ -> Error ("Invalid port '" + value + "'. Use a number from 1 to 65535")

    /// `--edges`: the link kinds to follow, comma separated or repeated.
    let edges (values: string list) : Result<Index.LinkKind list, string> =
        let kinds = [ "contains"; "references"; "inherits"; "uses"; "collaborates" ]
        values
        |> List.collect (fun v -> v.Split(',') |> List.ofArray)
        |> List.map (fun v ->
            match Index.LinkKind.tryParse v with
            | Some k -> Ok k
            | None -> Error ("Unknown edge kind '" + v + "'. Use: " + String.concat ", " kinds))
        |> List.fold (fun acc r ->
            match acc, r with
            | Error e, _ -> Error e
            | _, Error e -> Error e
            | Ok xs, Ok k -> Ok (xs @ [ k ])) (Ok [])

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
        |> Command.arg (Arg.create Ids.Metrics |> Arg.long "metrics" |> Arg.flag |> Arg.help CliText.metricsUsage)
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

    let likec4 =
        Command.create "likec4"
        |> Command.about "Generate a LikeC4 model (.c4)"
        |> Command.arg (output "Path to output file, or folder with --layout split (default: ./model.c4, or ./likec4 with --layout split)")
        |> Command.arg (
            Arg.create Ids.Layout |> Arg.long "layout" |> Arg.valueName "layout"
            |> Arg.possibleValues [ "single"; "split" ]
            |> Arg.help "single: one .c4 file. split: specification.c4, model.c4 and views.c4 in a folder (default: single)")
        |> Command.arg (
            Arg.create Ids.SystemFilter |> Arg.long "system" |> Arg.valueName "system"
            |> Arg.help "Only this system, its apps and what they are directly connected to")
        |> analysing

    let private cacheDirArg =
        Arg.create Ids.CacheDir |> Arg.long "cache" |> Arg.valueName "dir"
        |> Arg.help "Cache directory (default: .haya/cache, or cache.path in config)"

    let cacheBuild =
        Command.create "build"
        |> Command.about "Build the code and architecture cache that coding agents query (default .haya/cache)"
        |> Command.arg (
            Arg.create Ids.Input |> Arg.positional 1 |> Arg.manyValues |> Arg.valueName "input_path"
            |> Arg.help "Solutions and/or haya describe files (json/yaml) to cache. Several can be given; one solution is one app. Default: cache.inputs from config, then the single *.sln in the current directory")
        |> Command.arg cacheDirArg
        |> Command.arg (
            Arg.create Ids.Search |> Arg.long "search" |> Arg.valueName "mode" |> Arg.possibleValues [ "lexical"; "hybrid" ]
            |> Arg.help "Search mode: lexical (default) | hybrid (experimental: also builds a semantic index; downloads a ~32 MB model once)")
        |> Command.arg includeReferences |> Command.arg includeAssembly |> Command.arg verbose

    let cacheClear =
        Command.create "clear"
        |> Command.about "Delete the cache directory (only when it holds an index.json)"
        |> Command.arg cacheDirArg

    let cache =
        Command.create "cache"
        |> Command.about "Manage the cache the explore commands read (default .haya/cache)"
        |> Command.subcommandRequired
        |> Command.subcommand cacheBuild
        |> Command.subcommand cacheClear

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

    // ------------------------------------------------------------------------------------------ explore

    let private outFormat =
        Arg.create Ids.OutFormat |> Arg.long "format" |> Arg.valueName "format"
        |> Arg.possibleValues [ "auto"; "text"; "compact"; "json" ]
        |> Arg.help "Output format. auto | text | compact | json (default: auto, which is compact when the output is redirected and text on a terminal)"

    /// The flags every explore verb shares.
    let private shared (c: Command) =
        c
        |> Command.arg outFormat
        |> Command.arg (Arg.create Ids.Json |> Arg.long "json" |> Arg.flag |> Arg.help "Shorthand for --format json")
        |> Command.arg cacheDirArg
        |> Command.arg (
            Arg.create Ids.InputFlag |> Arg.long "input" |> Arg.append |> Arg.valueName "path"
            |> Arg.help "Solution or haya describe file to build the cache from when there is none yet. Can be repeated (default: cache.inputs from config, then the single *.sln in the current directory)")
        |> Command.arg (
            Arg.create Ids.Refresh |> Arg.long "refresh" |> Arg.flag
            |> Arg.help "Rebuild the cache from its inputs before answering")
        |> Command.arg (
            Arg.create Ids.ShowIds |> Arg.long "ids" |> Arg.flag
            |> Arg.help "Text format only: show ids next to names")

    /// `complete` gives the names to offer for the typed text; a noun without one (type) completes nothing.
    let private nameArg (noun: string) (complete: (string -> string list) option) =
        Arg.create Ids.Name |> Arg.positional 1 |> Arg.required |> Arg.valueName "name"
        |> Arg.help $"The {noun}: a name, or System/App to pick one of several with the same name. A name with spaces needs quotes"
        |> fun a -> match complete with Some c -> a |> Arg.completerValues c | None -> a

    let private repeatable (id: string) (flag: string) (help: string) =
        Arg.create id |> Arg.long flag |> Arg.append |> Arg.valueName flag |> Arg.help (help + ". Can be repeated (any of them matches)")

    /// The filters of `ls` and `find`. Every noun gets the flags; one it lacks is rejected with the reason (see `Query.ls`).
    let private filters (c: Command) =
        c
        |> Command.arg (repeatable Ids.FilterSystem "system" "Only things in this system (not for systems)")
        |> Command.arg (repeatable Ids.FilterOwner "owner" "Only things owned by this team (not for owners)")
        |> Command.arg (repeatable Ids.FilterRepo "repo" "Only things in this repository: its url, org/repo or the repository name (not for repos and types)")
        |> Command.arg (repeatable Ids.FilterLifecycle "lifecycle" "Only apps and types in apps with this lifecycle (not for systems, owners and repos)")
        |> Command.arg (repeatable Ids.FilterTier "tier" "Only apps and types in apps with this tier (not for systems, owners and repos)")
        |> Command.arg (repeatable Ids.FilterKind "kind" "Only apps of this kind, such as api, worker or database (apps only)")
        |> Command.arg (repeatable Ids.FilterTech "tech" "Only apps using this technology (apps only)")
        |> Command.arg (repeatable Ids.FilterTag "tag" "Only apps and types with this tag (not for systems, owners and repos)")
        |> Command.arg (
            Arg.create Ids.Unused |> Arg.long "unused" |> Arg.flag
            |> Arg.help "Only apps that no other app depends on: used-by is 0 (apps only)")
        |> Command.arg (
            Arg.create Ids.NoUses |> Arg.long "no-uses" |> Arg.flag
            |> Arg.help "Only apps that depend on no other app: uses is 0 (apps only)")
        |> Command.arg (
            Arg.create Ids.ListEdges |> Arg.long "edges" |> Arg.flag
            |> Arg.help "Add the names each app uses, as `app uses` lists them: one call for every listed app, instead of `app uses` per app (apps only)")
        |> Command.arg (repeatable Ids.FilterApp "app" "Only types in this app, App or System/App (types only)")

    /// `--sort`, `--asc` and `--desc` of `ls` and `find` (ADR038): the order, instead of by name or relevance.
    let private sorting (c: Command) =
        c
        |> Command.arg (
            Arg.create Ids.Sort |> Arg.long "sort" |> Arg.valueName "key" |> Arg.possibleValues Query.SortKey.names
            |> Arg.help "Order by this instead of by name or relevance: name, density (cognitive complexity per 100 lines of code), density-cc (cyclomatic), worst (worst single method), size (lines of code), types, annotated (share of the code that is annotated). Metrics are for systems and apps; things with no measure come last")
        |> Command.arg (
            Arg.create Ids.SortAsc |> Arg.long "asc" |> Arg.flag
            |> Arg.help "With --sort: lowest first (the default for name is A to Z)")
        |> Command.arg (
            Arg.create Ids.SortDesc |> Arg.long "desc" |> Arg.flag
            |> Arg.help "With --sort: highest first (the default for the metric keys), or Z to A for name")

    let private lsVerb (noun: string) =
        Command.create "ls"
        |> Command.about $"List {noun}s, by name or ranked by the search terms"
        |> Command.arg (
            Arg.create Ids.Terms |> Arg.positional 1 |> Arg.manyValues |> Arg.valueName "terms"
            |> Arg.help "Rank by these terms instead of listing by name")
        |> filters
        |> sorting
        |> Command.arg (
            Arg.create Ids.Limit |> Arg.long "limit" |> Arg.valueName "n" |> Arg.help "Show at most this many")
        |> Command.arg (
            Arg.create Ids.Offset |> Arg.long "offset" |> Arg.valueName "n" |> Arg.help "Skip this many first (with --limit, to page)")
        |> shared

    let private showVerb (noun: string) (complete: (string -> string list) option) (withFull: bool) =
        Command.create "show"
        |> Command.about $"Show what is known about this {noun}"
        |> Command.arg (nameArg noun complete)
        |> fun c ->
            if withFull then
                c |> Command.arg (
                    Arg.create Ids.Full |> Arg.long "full" |> Arg.flag
                    |> Arg.help "Compact format: also list every member, responsibility and dependency (text always shows them)")
            else c
        |> shared

    let private relationVerb (verb: string) (about: string) (noun: string) (complete: (string -> string list) option) (withExpand: bool) =
        Command.create verb
        |> Command.about about
        |> Command.arg (nameArg noun complete)
        |> Command.arg (
            Arg.create Ids.Depth |> Arg.long "depth" |> Arg.valueName "n"
            |> Arg.help "How many steps to follow: 1 (default), 2, more, or all for the whole chain. For the apps and teams a failure reaches, use impact")
        |> Command.arg (
            Arg.create Ids.Edges |> Arg.long "edges" |> Arg.append |> Arg.delimiter ',' |> Arg.valueName "kinds"
            |> Arg.help "Link kinds to follow: contains, references, inherits, uses, collaborates (comma separated; default: an app's collaborations, a type's component dependencies)")
        |> fun c ->
            if withExpand then
                c |> Command.arg (
                    Arg.create Ids.Expand |> Arg.long "expand" |> Arg.flag
                    |> Arg.help "List the app-to-app edges behind each rolled-up line")
            else c
        |> shared

    let private impactVerb (noun: string) (complete: (string -> string list) option) =
        Command.create "impact"
        |> Command.about $"Show what breaks, and which teams are affected, if the {noun} goes down"
        |> Command.arg (nameArg noun complete)
        |> Command.arg (
            Arg.create Ids.ThroughEvents |> Arg.long "through-events" |> Arg.flag
            |> Arg.help "Also follow events: apps that consume from a queue an affected app publishes to are affected too")
        |> shared

    /// A noun: `ls`, `show`, `uses`, `used-by`, and `impact` where it applies. `rolledUp` nouns (system, owner) take `--expand`.
    let private noun (name: string) (about: string) (complete: (string -> string list) option) (hasImpact: bool) (rolledUp: bool) =
        Command.create name
        |> Command.about about
        |> Command.subcommandRequired
        |> Command.subcommand (lsVerb name)
        |> Command.subcommand (showVerb name complete (name = "type"))
        |> Command.subcommand (relationVerb "uses" $"Show what the {name} uses" name complete rolledUp)
        |> Command.subcommand (relationVerb "used-by" $"Show what uses the {name}" name complete rolledUp)
        |> fun c -> if hasImpact then c |> Command.subcommand (impactVerb name complete) else c

    let find =
        Command.create "find"
        |> Command.about "Search systems, apps, owners, repos and types for some terms"
        |> Command.arg (
            Arg.create Ids.Terms |> Arg.positional 1 |> Arg.manyValues |> Arg.valueName "terms"
            |> Arg.help "What to search for; optional when a filter is given (lists what matches the filters)")
        |> filters
        |> sorting
        |> shared

    /// The explore nouns. `complete noun typed` gives the names of that noun to offer for a `<name>` argument (the tree
    /// itself does no I/O). Types are not completed: there are too many.
    let nouns (complete: string -> string -> string list) : Command list =
        [ noun "system" "Explore systems" (Some (complete "system")) true true
          noun "app" "Explore apps" (Some (complete "app")) true false
          noun "owner" "Explore owners (the teams named on apps and systems)" (Some (complete "owner")) false true
          noun "repo" "Explore repositories (the repositories named on apps)" (Some (complete "repo")) false true
          noun "type" "Explore types (the classes inside apps)" None false false ]

    let completions =
        Command.create "completions"
        |> Command.about "Print the shell completion script for a shell (bash, zsh, fish, powershell or nushell)"
        |> Command.arg (
            Arg.create Ids.Shell |> Arg.positional 1 |> Arg.required |> Arg.valueName "shell"
            |> Arg.possibleValues (List.map fst Parse.shells)
            |> Arg.help "The shell to write the script for. Load it as described in docs/how-to/enable-shell-completion.md")

    let mcp =
        Command.create "mcp"
        |> Command.about "Serve find, show, relations and impact to coding agents as an MCP server over stdio (reads the cache; see claude mcp add)"
        |> Command.arg cacheDirArg
        |> Command.arg (
            Arg.create Ids.InputFlag |> Arg.long "input" |> Arg.append |> Arg.valueName "path"
            |> Arg.help "Solution or haya describe file to build the cache from when there is none yet. Can be repeated (default: cache.inputs from config, then the single *.sln in the current directory)")
        |> Command.arg (
            Arg.create Ids.Refresh |> Arg.long "refresh" |> Arg.flag
            |> Arg.help "Rebuild the cache from its inputs when the first question arrives")

    let private indexInputFlag =
        Arg.create Ids.InputFlag |> Arg.long "input" |> Arg.append |> Arg.valueName "path"
        |> Arg.help "Solution or haya describe file to build the cache from when there is none yet. Can be repeated (default: cache.inputs from config, then the single *.sln in the current directory)"

    let siteGenerate =
        Command.create "generate"
        |> Command.about "Write a static html and json site (owners, systems, apps and the explorer) from the cache"
        |> Command.arg (output "Path to the output folder (default: ./site)")
        |> Command.arg cacheDirArg
        |> Command.arg indexInputFlag
        |> Command.arg (
            Arg.create Ids.Refresh |> Arg.long "refresh" |> Arg.flag
            |> Arg.help "Rebuild the cache from its inputs before generating")

    let siteServe =
        Command.create "serve"
        |> Command.about "Serve the site from memory over http, rebuilding when the cache goes stale"
        |> Command.arg cacheDirArg
        |> Command.arg indexInputFlag
        |> Command.arg (
            Arg.create Ids.Refresh |> Arg.long "refresh" |> Arg.flag
            |> Arg.help "Rebuild the cache from its inputs before serving")
        |> Command.arg (
            Arg.create Ids.Port |> Arg.long "port" |> Arg.valueName "port"
            |> Arg.help "Port to listen on, 1 to 65535 (default: 8080)")
        |> Command.arg (
            Arg.create Ids.Host |> Arg.long "host" |> Arg.valueName "host"
            |> Arg.help "Address to listen on (default: 127.0.0.1, so localhost only unless given)")
        |> Command.arg (
            Arg.create Ids.Cors |> Arg.long "cors" |> Arg.flag
            |> Arg.help "Send Access-Control-Allow-Origin: * and answer preflight requests (default: off)")

    /// The `site` group.
    let site =
        Command.create "site"
        |> Command.about "Browse owners, systems and apps as a site"
        |> Command.subcommandRequired
        |> Command.subcommand siteGenerate
        |> Command.subcommand siteServe

    let private explore (c: Command) = c |> Command.helpHeading "Explore"
    let private generate (c: Command) = c |> Command.helpHeading "Generate"
    let private other (c: Command) = c |> Command.helpHeading "Other"

    /// Help colours itself on a terminal (Flap); `--no-color` and `NO_COLOR` turn it off.
    let rootWith (complete: string -> string -> string list) =
        Command.create "haya"
        |> Command.about CliText.aboutRoot
        |> Command.arg (
            Arg.create Ids.NoColor |> Arg.long "no-color" |> Arg.flag |> Arg.global'
            |> Arg.help "Never use colour in help and errors (also off when piped, with NO_COLOR set, or TERM=dumb)")
        |> Command.subcommands (nouns complete |> List.map explore)
        |> Command.subcommand (explore find)
        |> Command.subcommand (generate crc)
        |> Command.subcommand (generate describe)
        |> Command.subcommand (generate diagram)
        |> Command.subcommand (generate backstage)
        |> Command.subcommand (generate datadog)
        |> Command.subcommand (generate likec4)
        |> Command.subcommand (generate site)
        |> Command.subcommand (other mcp)
        |> Command.subcommand (other cache)
        |> Command.subcommand (other config)
        |> Command.subcommand (other completions)

    /// The tree without name completion (for hosts and tests that do no I/O).
    let root = rootWith (fun _ _ -> [])
