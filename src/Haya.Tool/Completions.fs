namespace Haya.Tool

open Haya.Core
open System

/// Name completion for the `<name>` arguments of the explore verbs. It reads only `names.txt` beside the cache (written
/// by every cache build): it never decodes the index, never triggers the implicit build, and offers nothing when there
/// is no cache. The shell runs the program on Tab, so this must stay cheap (see `Program.main`, which answers a
/// completion request before any other work).
module Completions =

    /// The cache directory a completion request looks in: `cache.path` from config (or `HAYA_CACHE__PATH`), else the
    /// default. A `--cache` flag on the line being completed is not seen (the completer gets only the typed text).
    let indexDir (currentDirectory: string) : string =
        match Config.load currentDirectory with
        | Ok cfg -> Config.text cfg "cache.path" |> Option.defaultValue IndexStore.defaultDir
        | Error _ -> IndexStore.defaultDir

    /// The lines that start with what was typed, ignoring case (a leading quote is not part of the name). This also
    /// serves the `System/App` form, since those lines are listed whole.
    let filter (typed: string) (lines: string list) : string list =
        let prefix = typed.TrimStart('"', '\'')
        lines |> List.filter (fun l -> l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))

    /// The names in `dir`'s `names.txt` that start with `typed`; nothing when the file is not there or unreadable.
    let namesIn (dir: string) (typed: string) : string list =
        try
            let file = IndexStore.namesFile dir
            if IO.File.Exists file then
                IO.File.ReadAllLines file
                |> Array.map (fun l -> l.Trim())
                |> Array.filter (fun l -> l <> "")
                |> List.ofArray
                |> filter typed
            else []
        with _ -> []

    /// The completer handed to the command tree (`Commands.rootWith`).
    let names (typed: string) : string list = namesIn (indexDir Environment.CurrentDirectory) typed
