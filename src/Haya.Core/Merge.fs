namespace Haya.Core

open Haya.Core.Analysis

/// Combines the apps of several describe files / solutions into one system model.
module Merge =

    let private key (app: App) =
        app.Info |> Option.map (fun m -> String.toLower m.System, String.toLower m.Name)

    let private conflict (field: string) (m: AppDescriptor) (a: string) (b: string) =
        if a <> "" && b <> "" && a <> b then
            [ $"Conflicting {field} for {m.System}/{m.Name}: '{a}' and '{b}'; keeping '{a}'" ]
        else []

    let private metaWarnings (x: AppDescriptor) (y: AppDescriptor) =
        conflict "description" x x.Description y.Description
        @ conflict "owner" x x.Owner y.Owner
        @ conflict "repository" x x.Repository y.Repository
        @ conflict "tech" x x.Tech y.Tech
        @ conflict "kind" x (Encode.appKind x.Kind) (Encode.appKind y.Kind)
        @ conflict "lifecycle" x x.Lifecycle y.Lifecycle
        @ conflict "tier" x x.Tier y.Tier

    /// Apps with the same system and app name (case-insensitive) become one: responsibilities and
    /// collaborators are concatenated without duplicates and the first meta wins (conflicting fields are
    /// returned as warnings). Apps without a meta are never merged. Order of first appearance is kept. The system declarations of the
    /// inputs are merged by name as well (`SystemDescriptor.merge`).
    let apps (input: App list) : App list * string list =
        let step (acc: App list, warnings: string list) (app: App) =
            match key app |> Option.bind (fun k -> acc |> List.tryFindIndex (fun x -> key x = Some k)) with
            | None -> acc @ [ app ], warnings
            | Some i ->
                let existing = acc.[i]
                let extra =
                    match existing.Info, app.Info with
                    | Some x, Some y -> metaWarnings x y
                    | _ -> []
                let merged =
                    { Info =
                        match existing.Info, app.Info with
                        | Some x, Some y -> Some { x with Tags = x.Tags @ y.Tags |> Tags.normalise }
                        | info, _ -> info
                      Responsibilities = existing.Responsibilities @ app.Responsibilities |> List.distinct
                      Collaborators = existing.Collaborators @ app.Collaborators |> List.distinct
                      Importants = existing.Importants @ app.Importants |> List.distinct
                      Systems = existing.Systems @ app.Systems
                      Language = if existing.Language <> Language.Unknown then existing.Language else app.Language
                      Components = existing.Components @ app.Components |> List.distinctBy (fun c -> c.Name, c.Source)
                      // the parts of one app analysed apart (two inputs) add up
                      Metrics =
                        match existing.Metrics, app.Metrics with
                        | Some x, Some y -> Some (Totals.combine x y)
                        | x, None -> x
                        | None, y -> y
                      // the shared types are joined by key, so a type that both parts hold counts once in a system (ADR039)
                      Shared =
                        if existing.Shared.IsNone && app.Shared.IsNone then None
                        else
                            match Totals.sharedOf existing, Totals.sharedOf app with
                            | Some x, Some y -> Some (Totals.combineShared x y)
                            | x, None -> x
                            | None, y -> y }
                acc |> List.mapi (fun j x -> if j = i then merged else x), warnings @ extra
        let apps, warnings = input |> List.fold step ([], [])
        // the systems of all the inputs become one set (ADR041), on the first app: first non-empty field wins, a different one is a warning
        match apps with
        | [] -> apps, warnings
        | first :: rest ->
            let systems, systemWarnings = apps |> List.collect (_.Systems) |> SystemDescriptor.merge
            ({ first with Systems = systems } :: (rest |> List.map (fun a -> { a with Systems = [] }))), warnings @ systemWarnings
