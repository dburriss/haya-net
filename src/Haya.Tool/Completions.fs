namespace Haya.Tool

open Haya.Core
open System

/// Name completion for the `<name>` arguments of the explore verbs, per noun (`app` completes apps only). It reads only `names.txt` beside the cache (written
/// by every cache build): it never decodes the index, never triggers the implicit build, and offers nothing when there
/// is no cache. The shell runs the program on Tab, so this must stay cheap (see `Program.main`, which answers a
/// completion request before any other work).
module Completions =

    /// How many names completion offers at most (`completion.max`); more than that matching is nothing. 0 is no cap.
    let defaultMax = 20

    /// The cache directory and the cap for a completion request in `currentDirectory`: `cache.path` and `completion.max`
    /// from config and `HAYA_*` variables, else the defaults. Each setting stands on its own: completion never prints an
    /// error, and a broken value (or file) only loses that value, not the rest (`Config.loadLenient`). A `--cache` flag on the
    /// line being completed is not seen (the completer gets only the typed text).
    let settings (currentDirectory: string) : string * int =
        let cfg = Config.loadLenient currentDirectory
        Config.text cfg "cache.path" |> Option.defaultValue IndexStore.defaultDir,
        Config.integer cfg "completion.max" |> Option.defaultValue defaultMax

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
