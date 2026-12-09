namespace Haya.Tool

open Haya.Core
open System

/// `haya site generate`: loads (or first builds) the cache as the explore verbs do and writes the static site of it
/// (`Site.filesOfPersisted`, Haya.Core) under the output folder. Notes (building, staleness) and errors go to stderr; stdout
/// carries the one result line. Exit codes: 0 written; 1 usage error, unreadable input, internal error.
module SiteCommand =

    let defaultOutput = "./site"
    let defaultHost = "127.0.0.1"
    let defaultPort = 8080

    let generate (currentDirectory: string) (output: string option) (cacheDir: string option) (inputs: string list) (refresh: bool) : int =
        let say (line: string) = eprintfn "%s" line
        let fail (message: string) =
            eprintfn "Error: %s" message
            1
        match Cli.configOf currentDirectory with
        | Error e -> fail e
        | Ok cfg ->
            let dir = cacheDir |> Option.orElse (Config.text cfg "cache.path") |> Option.defaultValue IndexStore.defaultDir
            let includeRefs, globs = Cli.referenceSettings cfg false []
            let options = Inputs.analysisOptions includeRefs globs false
            let loaded =
                IndexStore.loadOrBuild dir refresh options currentDirectory inputs (Config.list cfg "cache.inputs") say
                |> Async.AwaitTask |> Async.RunSynchronously
            match loaded with
            | Error e -> fail e
            | Ok store ->
                // a note, never a rebuild: only the first build and --refresh build
                if not store.Built then IndexStore.staleNote store |> Option.iter say
                IndexStore.emptyNote (IndexStore.age store) store |> Option.iter say
                match Site.filesOfPersisted (Config.viewer cfg) store.Persisted store.Index with
                | Error e -> fail e
                | Ok files ->
                    let folder = output |> Option.defaultWith (fun () -> Config.outputPath cfg "site" defaultOutput)
                    for (path, content) in files do
                        IO.write (IO.combine folder path) content |> ignore
                    printfn "Wrote %d files to %s" files.Length folder
                    0

    /// `haya site serve`: placeholder until the server lands (the next step replaces this body).
    let serve (currentDirectory: string) (cacheDir: string option) (inputs: string list) (refresh: bool) (host: string) (port: int) (cors: bool) : int =
        ignore (currentDirectory, cacheDir, inputs, refresh, host, port, cors)
        eprintfn "Error: site serve is not implemented yet"
        1
