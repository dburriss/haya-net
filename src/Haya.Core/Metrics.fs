namespace Haya.Core.Analysis

/// Roll-ups of `CodeMetrics` (ADR038). The analysers only count; the arithmetic is here, once, so C# and TypeScript agree.
/// Rule: add the raw sums (and take the worst of the maxima), then divide. Never average averages.
module Totals =
    let empty : CodeTotals = { Total = CodeMetrics.zero; Types = 0; AnnotatedTypes = 0; AnnotatedLloc = 0 }

    /// One type's metrics as the totals of one type.
    let ofType (annotated: bool) (m: CodeMetrics) : CodeTotals =
        { Total = m; Types = 1; AnnotatedTypes = (if annotated then 1 else 0); AnnotatedLloc = (if annotated then m.Lloc else 0) }

    let combine (a: CodeTotals) (b: CodeTotals) : CodeTotals =
        { Total = CodeMetrics.add a.Total b.Total; Types = a.Types + b.Types
          AnnotatedTypes = a.AnnotatedTypes + b.AnnotatedTypes; AnnotatedLloc = a.AnnotatedLloc + b.AnnotatedLloc }

    /// The totals of the nodes that were measured; a node with no metrics (a test type, one not measured) is left out.
    /// `annotated` says which nodes are annotated classes.
    let ofNodes (annotated: TypeNode -> bool) (nodes: TypeNode list) : CodeTotals =
        nodes
        |> List.fold (fun r n ->
            match n.Metrics with
            | Some m -> combine r (ofType (annotated n) m)
            | None -> r) empty

    /// The totals of a system (ADR038): the types of its apps, each counted once. `apps` are, per app of the system, its own
    /// type nodes and the keys of the shared pool it owns or reaches; `shared` holds the nodes of the pool by key. Not the
    /// sum of the apps' totals: a pooled type several apps reach is counted once here.
    let ofSystem (annotated: TypeNode -> bool) (shared: Map<string, TypeNode>) (apps: (TypeNode list * string list) list) : CodeTotals =
        let own = apps |> List.collect fst
        let pool = apps |> List.collect snd |> List.distinct |> List.choose (fun k -> Map.tryFind k shared)
        ofNodes annotated (own @ pool)

    /// None when nothing was measured.
    let nonEmpty (t: CodeTotals) : CodeTotals option = if t.Types = 0 then None else Some t

    /// A shared type as the totals of one type.
    let ofSharedType (t: SharedType) : CodeTotals = ofType t.Annotated t.Metrics

    /// Which type a shared type is, in every describe file of one codebase.
    let sharedIdentity (t: SharedType) = t.Source, t.Name

    /// What an app says about its code beyond its total (ADR039): its `Shared`, or, when it has none, its whole `Metrics` as
    /// its own code (no shared projects were involved). None when the app was not measured.
    let sharedOf (app: App) : SharedCode option =
        match app.Shared, app.Metrics with
        | Some s, _ -> Some s
        | None, Some m -> Some { Own = m; Types = []; Unplaced = [] }
        | None, None -> None

    /// Two parts of one app analysed apart, added up: own code adds; shared types and unplaced types are joined by key.
    let combineShared (a: SharedCode) (b: SharedCode) : SharedCode =
        { Own = combine a.Own b.Own
          Types = a.Types @ b.Types |> List.distinctBy sharedIdentity |> List.sortBy sharedIdentity
          Unplaced = a.Unplaced @ b.Unplaced |> List.distinctBy sharedIdentity |> List.sortBy sharedIdentity }

    /// The totals of a system (ADR039) from the described apps alone: the own code of each app, plus the shared types any of them
    /// owns or reaches, each once. Exactly what `ofSystem` gives from the type graph. An app described without `Shared` (a file
    /// before 0.14, or one from code with no shared projects) counts its whole `Metrics`.
    let ofApps (apps: App list) : CodeTotals option =
        let parts = apps |> List.choose sharedOf
        let own = parts |> List.map (_.Own)
        let pool = parts |> List.collect (_.Types) |> List.distinctBy sharedIdentity |> List.map ofSharedType
        (own @ pool) |> List.fold combine empty |> nonEmpty

    /// The code of shared projects that no described app owns or reaches (ADR039); None when there is none.
    let unplaced (apps: App list) : CodeTotals option =
        let parts = apps |> List.choose sharedOf
        let placed = parts |> List.collect (fun s -> s.Types |> List.map sharedIdentity) |> Set.ofList
        parts
        |> List.collect (_.Unplaced)
        |> List.distinctBy sharedIdentity
        |> List.filter (fun t -> not (placed.Contains (sharedIdentity t)))
        |> List.map ofSharedType
        |> List.fold combine empty
        |> nonEmpty

    // ---- derived measures: None when there is nothing to divide by (shown as `-`, never as 0)

    let private ratio (num: int) (den: int) : float option =
        if den = 0 then None else Some (float num / float den)

    /// Cyclomatic complexity of a typical method: `Cc / Methods`.
    let typicalCc (t: CodeTotals) = ratio t.Total.Cc t.Total.Methods
    /// Cognitive complexity of a typical method: `CogC / Methods`.
    let typicalCogC (t: CodeTotals) = ratio t.Total.CogC t.Total.Methods
    /// Cyclomatic complexity per 100 lines of code: size-normalised, so apps of different size compare.
    let densityCc (t: CodeTotals) = ratio t.Total.Cc t.Total.Lloc |> Option.map (fun x -> x * 100.0)
    /// Cognitive complexity per 100 lines of code.
    let densityCogC (t: CodeTotals) = ratio t.Total.CogC t.Total.Lloc |> Option.map (fun x -> x * 100.0)
    /// Lines of code in a typical type.
    let meanTypeLloc (t: CodeTotals) = ratio t.Total.Lloc t.Types
    /// Cognitive complexity of a typical type.
    let meanTypeCogC (t: CodeTotals) = ratio t.Total.CogC t.Types
    /// Share of the measured types that are annotated.
    let annotatedShareOfTypes (t: CodeTotals) = ratio t.AnnotatedTypes t.Types
    /// Share of the measured lines of code that are in annotated types.
    let annotatedShareOfLloc (t: CodeTotals) = ratio t.AnnotatedLloc t.Total.Lloc
