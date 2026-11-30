namespace Haya.Tool

open Haya.Core
open System

/// Name completion for the `<name>` arguments of the explore verbs, per noun (`app` completes apps only). It reads only `names.txt` beside the cache (written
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

    /// How many names completion offers at most (`completion.max`); more than that matching is nothing. 0 is no cap.
    let defaultMax = 20

    /// `completion.max` from config. A broken configuration or value is the default: completion never prints an error.
    let settings (currentDirectory: string) : string * int =
        match Config.load currentDirectory with
        | Ok cfg ->
            Config.text cfg "cache.path" |> Option.defaultValue IndexStore.defaultDir,
            Config.integer cfg "completion.max" |> Option.defaultValue defaultMax
        | Error _ -> IndexStore.defaultDir, defaultMax

    /// The names of `noun` in `dir`'s `names.txt` that start with `typed` (at most `cap` of them, else nothing); nothing
    /// when the file is not there or unreadable.
    let namesIn (dir: string) (cap: int) (noun: string) (typed: string) : string list =
        try
            let file = IndexStore.namesFile dir
            if IO.File.Exists file then Query.complete noun cap typed (IO.File.ReadAllText file) else []
        with _ -> []

    /// The completer handed to the command tree (`Commands.rootWith`): the names of one noun.
    let namesAt (currentDirectory: string) (noun: string) (typed: string) : string list =
        let dir, cap = settings currentDirectory
        namesIn dir cap noun typed

    let names (noun: string) (typed: string) : string list = namesAt Environment.CurrentDirectory noun typed
