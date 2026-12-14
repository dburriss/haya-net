module QueryTests

open Haya.Core
open QueryFixture
open Xunit

// The query verbs' results (Query.fs): ls, show, uses / used-by with roll-ups, impact, find, owners, names.

let private ix = lazy (build ())

let private ls noun (options: Query.ListOptions) =
    match Query.ls ix.Value noun options with
    | Ok p -> p
    | Error e -> failwith e

let private lsError noun options =
    match Query.ls ix.Value noun options with
    | Ok _ -> failwith "expected an error"
    | Error e -> e

let private filters = Query.Filters.empty
let private opts f : Query.ListOptions = { Query.ListOptions.empty with Filters = f }
let private names noun f = rowNames (ls noun (opts f)).Rows

// ---------------------------------------------------------------- ls

[<Fact>]
let ``ls lists by name and filters by system`` () =
    let p = ls Resolve.Noun.App (opts { filters with Systems = [ "billing" ] })
    Assert.Equal<string list>([ "FraudCheck"; "Gateway"; "PaymentsApi" ], rowNames p.Rows)
    Assert.Equal(3, p.Total)
    Assert.Equal<string list>(
        [ "BasketApi"; "Dispatch"; "FraudCheck"; "Gateway"; "Gateway"; "PaymentsApi" ],
        names Resolve.Noun.App filters)

[<Fact>]
let ``Different filters AND, a repeated filter ORs`` () =
    let or' = names Resolve.Noun.App { filters with Lifecycles = [ "deprecated"; "experimental" ] }
    Assert.Equal<string list>([ "Dispatch"; "Gateway" ], or')
    let both = names Resolve.Noun.App { filters with Lifecycles = [ "deprecated"; "experimental" ]; Systems = [ "Billing" ] }
    Assert.Equal<string list>([ "Gateway" ], both)
    Assert.Empty(names Resolve.Noun.App { filters with Lifecycles = [ "deprecated" ]; Owners = [ "Shipping team" ] })

[<Fact>]
let ``App filters: owner, tier, kind, tech`` () =
    Assert.Equal<string list>([ "BasketApi"; "PaymentsApi" ], names Resolve.Noun.App { filters with Tiers = [ "1" ] })
    Assert.Equal<string list>([ "BasketApi"; "Gateway" ], names Resolve.Noun.App { filters with Owners = [ "ordering TEAM" ] })
    Assert.Equal<string list>([ "Dispatch" ], names Resolve.Noun.App { filters with Kinds = [ "worker" ] })
    Assert.Equal<string list>([ "FraudCheck" ], names Resolve.Noun.App { filters with Techs = [ "node.js" ] })

[<Fact>]
let ``A filter a noun does not have is rejected, naming noun and filter`` () =
    let e = lsError Resolve.Noun.System (opts { filters with Lifecycles = [ "production" ] })
    Assert.Contains("system does not have --lifecycle", e)
    Assert.Contains("app does not have --app", lsError Resolve.Noun.App (opts { filters with Apps = [ "X" ] }))
    Assert.Contains("owner does not have --owner", lsError Resolve.Noun.Owner (opts { filters with Owners = [ "X" ] }))
    Assert.Contains("type does not have --kind", lsError Resolve.Noun.Type (opts { filters with Systems = [ "Billing" ]; Kinds = [ "api" ] }))

[<Fact>]
let ``system and owner ls take their filters`` () =
    Assert.Equal<string list>([ "Billing" ], names Resolve.Noun.System { filters with Owners = [ "billing team" ] })
    Assert.Equal<string list>([ "Billing team"; "Ordering team" ], names Resolve.Noun.Owner { filters with Systems = [ "Billing"; "Ordering" ] })
    Assert.Equal<string list>([ "Shipping team" ], names Resolve.Noun.Owner { filters with Systems = [ "Shipping" ] })

[<Fact>]
let ``type ls needs --app or --system`` () =
    let e = lsError Resolve.Noun.Type (opts filters)
    Assert.Contains("type ls needs --app or --system", e)
    Assert.Equal<string list>([ "AttemptStore"; "CardGateway"; "PaymentService" ], names Resolve.Noun.Type { filters with Apps = [ "Billing/PaymentsApi" ] })
    Assert.Equal<string list>([ "BasketController" ], names Resolve.Noun.Type { filters with Systems = [ "ordering" ] })
    Assert.Equal<string list>([ "BasketController" ], names Resolve.Noun.Type { filters with Apps = [ "BasketApi" ] })

[<Fact>]
let ``type filters owner, lifecycle and tier come from the type's app`` () =
    let sys = { filters with Systems = [ "Billing" ] }
    Assert.Equal<string list>([ "AttemptStore"; "CardGateway"; "PaymentService" ], names Resolve.Noun.Type { sys with Tiers = [ "1" ] })
    Assert.Equal(9, (names Resolve.Noun.Type { sys with Tiers = [ "2" ] }).Length) // FraudCheck's nine
    Assert.Empty(names Resolve.Noun.Type { sys with Lifecycles = [ "deprecated" ] }) // Billing/Gateway holds no types
    Assert.Empty(names Resolve.Noun.Type { sys with Owners = [ "Ordering team" ] })
    Assert.Equal(12, (names Resolve.Noun.Type { sys with Owners = [ "billing team" ] }).Length)

[<Fact>]
let ``ls with terms ranks by relevance and drops non matches`` () =
    let p = ls Resolve.Noun.App { Query.ListOptions.empty with Terms = [ "pay" ] }
    Assert.Equal<string list>([ "PaymentsApi" ], rowNames p.Rows)
    // the name beats the summary: "fraud" is in FraudCheck's name, and nowhere else matches
    let q = ls Resolve.Noun.App { Query.ListOptions.empty with Terms = [ "check" ] }
    Assert.Equal<string list>([ "FraudCheck" ], rowNames q.Rows)

[<Fact>]
let ``ls takes a pre-ranked id list and keeps its order`` () =
    let a = appId ix.Value "Ordering" "BasketApi"
    let b = appId ix.Value "Billing" "FraudCheck"
    let p = ls Resolve.Noun.App { Query.ListOptions.empty with Terms = [ "anything" ]; Ranking = Some [ b; a; "app:unknown" ] }
    Assert.Equal<string list>([ "FraudCheck"; "BasketApi" ], rowNames p.Rows)

[<Fact>]
let ``ls pages with limit and offset and reports the total`` () =
    let all = ls Resolve.Noun.App (opts filters)
    let page = ls Resolve.Noun.App { Query.ListOptions.empty with Limit = Some 2; Offset = 1 }
    Assert.Equal(6, page.Total)
    Assert.Equal(1, page.Offset)
    Assert.Equal<string list>(all.Rows |> List.skip 1 |> List.truncate 2 |> rowNames, rowNames page.Rows)
    Assert.Empty((ls Resolve.Noun.App { Query.ListOptions.empty with Offset = 50 }).Rows)

[<Fact>]
let ``Rows carry counts: a system's apps and types`` () =
    let billing = (ls Resolve.Noun.System (opts filters)).Rows |> List.find (fun r -> r.Name = "Billing")
    Assert.Equal(3, billing.Apps)
    Assert.Equal(12, billing.Types)
    let pay = (ls Resolve.Noun.App (opts filters)).Rows |> List.find (fun r -> r.Name = "PaymentsApi")
    Assert.Equal(3, pay.Types)
    Assert.Equal("Billing/PaymentsApi", pay.Qualified)

// ---------------------------------------------------------------- owners

[<Fact>]
let ``Owners are derived: systems, apps, counts by lifecycle and tier`` () =
    let owners = Query.owners ix.Value
    Assert.Equal<string list>([ "Billing team"; "Ordering team"; "Shipping team" ], owners |> List.map (_.Name))
    let billing = owners.Head
    Assert.Equal<string list>([ "Billing" ], billing.Systems)
    Assert.Equal<string list>([ "FraudCheck"; "Gateway"; "PaymentsApi" ], billing.Apps |> List.map (_.Name))
    // grouped, not summed
    Assert.Equal<(string * int) list>([ "production", 2; "deprecated", 1 ], billing.ByLifecycle)
    Assert.Equal<(string * int) list>([ "1", 1; "2", 1; "3", 1 ], billing.ByTier)
    Assert.Equal(12, billing.Types)

// ---------------------------------------------------------------- show

let private show (r: Resolve.Ref) = (Query.show ix.Value r).Value

[<Fact>]
let ``app show lists both sides, without class level links`` () =
    let s = show (appRef ix.Value "Billing" "FraudCheck")
    Assert.Equal<string list>([ "BasketApi"; "Gateway" ], s.UsedBy |> List.map (fun (_, e) -> e.Name) |> List.sort)
    Assert.Empty(s.Uses)
    Assert.Equal(9, s.TypeCount)
    Assert.Equal("Billing", s.SystemRef.Value.Name)
    let pay = show (appRef ix.Value "Billing" "PaymentsApi")
    Assert.Equal<string list>([ "Gateway" ], pay.Uses |> List.map (fun (_, e) -> e.Name))
    Assert.Equal<string list>([ "BasketApi" ], pay.UsedBy |> List.map (fun (_, e) -> e.Name))

[<Fact>]
let ``type show has full detail: responsibilities, members, dependencies both ways, collaborators, location`` () =
    let svc = show (typeRef ix.Value "PaymentService")
    let e = svc.Entity.Value
    Assert.Equal<string list>([ "Takes payments" ], e.Responsibilities)
    Assert.Equal("Payments.cs", e.Source)
    Assert.Equal(10, e.Line)
    Assert.Equal("Pay", e.Members.Head.Name)
    Assert.Equal<string list>([ "CardGateway" ], svc.Uses |> List.map (fun (_, x) -> x.Name))
    Assert.Equal<string list>([ "Gateway" ], svc.Collaborators |> List.map (fun (_, x) -> x.Name))
    Assert.Equal<string list>([ "AttemptStore" ], svc.Structure |> List.map (fun (_, x) -> x.Name))
    let gw = show (typeRef ix.Value "CardGateway")
    Assert.Equal<string list>([ "PaymentService" ], gw.UsedBy |> List.map (fun (_, x) -> x.Name))
    Assert.Equal("PaymentsApi", gw.AppRef.Value.Name)

[<Fact>]
let ``system show has its apps, owners and type count`` () =
    let s = show (systemRef ix.Value "Billing")
    Assert.Equal<string list>([ "FraudCheck"; "Gateway"; "PaymentsApi" ], rowNames s.Apps)
    Assert.Equal<string list>([ "Billing team" ], s.Owners)
    Assert.Equal(12, s.TypeCount)

[<Fact>]
let ``owner show has the derived info and roll-ups`` () =
    let s = show (Resolve.ownerRef "Ordering team")
    Assert.Equal<string list>([ "BasketApi"; "Gateway" ], rowNames s.Apps)
    Assert.Equal<(string * int) list>([ "Billing team", 3; "Shipping team", 1 ], s.UsesRollup |> List.map (fun r -> r.Other.Name, r.Count))
    Assert.Equal<(string * int) list>([ "Shipping team", 1 ], s.UsedByRollup |> List.map (fun r -> r.Other.Name, r.Count))
    Assert.True((Query.show ix.Value (Resolve.ownerRef "Nobody")).IsNone)

// ---------------------------------------------------------------- uses / used-by

let private relation way (r: Resolve.Ref) options = (Query.relation ix.Value way r options).Value
let private defaults = Query.RelationOptions.defaults

[<Fact>]
let ``app uses and used-by are its collaborations`` () =
    let basket = appRef ix.Value "Ordering" "BasketApi"
    let uses = relation Index.Out basket defaults
    Assert.Equal<string list>([ "Dispatch"; "FraudCheck"; "PaymentsApi" ], uses.Branches |> List.map (fun b -> b.Entity.Name) |> List.sort)
    let by = relation Index.In basket defaults
    Assert.Equal<string list>([ "Dispatch" ], by.Branches |> List.map (fun b -> b.Entity.Name))
    // no class level entities, and none under a root's own types
    Assert.All(uses.Branches @ by.Branches, fun b -> Assert.NotEqual(Index.Type, b.Entity.Kind))

[<Fact>]
let ``depth 2 follows one more step, deeper depths are kept`` () =
    let dispatch = appRef ix.Value "Shipping" "Dispatch"
    let d1 = relation Index.Out dispatch defaults
    Assert.Equal<string list>([ "BasketApi" ], d1.Branches |> List.map (fun b -> b.Entity.Name))
    Assert.True(d1.Branches.Head.Children.IsEmpty)
    let d2 = relation Index.Out dispatch { defaults with Depth = 2 }
    let second = d2.Branches.Head.Children |> List.map (fun b -> b.Entity.Name) |> List.sort
    Assert.Equal<string list>([ "FraudCheck"; "PaymentsApi" ], second)
    Assert.Equal(9, (relation Index.Out dispatch { defaults with Depth = 9 }).Depth)

[<Fact>]
let ``edges overrides the link kinds followed`` () =
    let pay = appRef ix.Value "Billing" "PaymentsApi"
    let contains = relation Index.Out pay { defaults with Edges = [ Index.Contains ] }
    Assert.Equal(3, contains.Branches.Length)
    Assert.All(contains.Branches, fun b -> Assert.Equal(Index.Type, b.Entity.Kind))

[<Fact>]
let ``type uses and used-by are component dependencies`` () =
    let svc = typeRef ix.Value "PaymentService"
    Assert.Equal<string list>([ "CardGateway" ], (relation Index.Out svc defaults).Branches |> List.map (fun b -> b.Entity.Name))
    Assert.Equal<string list>([ "PaymentService" ], (relation Index.In (typeRef ix.Value "CardGateway") defaults).Branches |> List.map (fun b -> b.Entity.Name))

[<Fact>]
let ``system roll-up counts app edges and leaves out the edges inside`` () =
    let billing = systemRef ix.Value "Billing"
    let by = relation Index.In billing defaults
    Assert.Equal<(string * int) list>([ "Ordering", 3 ], by.Rollups |> List.map (fun r -> r.Other.Name, r.Count))
    // PaymentsApi -> Billing/Gateway is inside Billing: not shown either way
    Assert.Empty((relation Index.Out billing defaults).Rollups)
    let ordering = systemRef ix.Value "Ordering"
    Assert.Equal<(string * int) list>([ "Billing", 3; "Shipping", 1 ], (relation Index.Out ordering defaults).Rollups |> List.map (fun r -> r.Other.Name, r.Count))
    Assert.Equal<(string * int) list>([ "Shipping", 1 ], (relation Index.In ordering defaults).Rollups |> List.map (fun r -> r.Other.Name, r.Count))

[<Fact>]
let ``expand lists the underlying app edges`` () =
    let by = relation Index.In (systemRef ix.Value "Billing") { defaults with Expand = true }
    let edges = by.Rollups.Head.Edges
    Assert.Equal(3, edges.Length)
    Assert.Equal<string list>([ "BasketApi"; "BasketApi"; "Gateway" ], edges |> List.map (fun e -> e.From.Name) |> List.sort)
    Assert.Contains(edges, fun e -> e.From.Name = "BasketApi" && e.To.Name = "FraudCheck" && e.Link.Label = "Score order")
    // without expand there are counts only
    Assert.Empty((relation Index.In (systemRef ix.Value "Billing") defaults).Rollups.Head.Edges)

[<Fact>]
let ``owner roll-up groups by the other owner`` () =
    let uses = relation Index.Out (Resolve.ownerRef "Ordering team") { defaults with Expand = true }
    Assert.Equal<(string * int) list>([ "Billing team", 3; "Shipping team", 1 ], uses.Rollups |> List.map (fun r -> r.Other.Name, r.Count))
    // Billing team's own edge (PaymentsApi -> Gateway) is inside the owner
    Assert.Empty((relation Index.Out (Resolve.ownerRef "Billing team") defaults).Rollups)
    Assert.Equal<(string * int) list>([ "Ordering team", 3 ], (relation Index.In (Resolve.ownerRef "Billing team") defaults).Rollups |> List.map (fun r -> r.Other.Name, r.Count))

[<Fact>]
let ``relation of an unknown ref is None`` () =
    let nope = { appRef ix.Value "Billing" "PaymentsApi" with Id = "app:nope" }
    Assert.True((Query.relation ix.Value Index.Out nope defaults).IsNone)

// ---------------------------------------------------------------- impact

let private affectedNames (i: Index.Impact) = i.Affected |> List.map (fun a -> a.Entity.Id) |> Set.ofList

[<Fact>]
let ``app impact is who depends on it`` () =
    let i = (Query.impact ix.Value false (appRef ix.Value "Billing" "FraudCheck")).Value
    Assert.Equal<string list>([ "BasketApi"; "Gateway"; "Dispatch" ] |> List.sort,
                              i.Affected |> List.map (fun a -> a.Entity.Name) |> List.sort)
    Assert.Equal(2, (i.Affected |> List.find (fun a -> a.Entity.Name = "Dispatch")).Hop)

[<Fact>]
let ``system impact is the union of its apps' impact, without the apps inside it`` () =
    let billing = systemRef ix.Value "Billing"
    let sys = (Query.impact ix.Value false billing).Value
    let apps = [ "FraudCheck"; "Gateway"; "PaymentsApi" ] |> List.map (fun n -> appRef ix.Value "Billing" n)
    let union =
        apps
        |> List.collect (fun a -> (Query.impact ix.Value false a).Value.Affected |> List.map (fun x -> x.Entity.Id))
        |> Set.ofList
    let inside = apps |> List.map (_.Id) |> Set.ofList
    Assert.Equal<Set<string>>(Set.difference union inside, affectedNames sys)
    Assert.Equal<string list>([ "BasketApi"; "Dispatch"; "Gateway" ], sys.Affected |> List.map (fun a -> a.Entity.Name) |> List.sort)

[<Fact>]
let ``owner and type have no impact`` () =
    Assert.True((Query.impact ix.Value false (Resolve.ownerRef "Billing team")).IsNone)
    Assert.True((Query.impact ix.Value false (typeRef ix.Value "PaymentService")).IsNone)

// ---------------------------------------------------------------- find

let private find terms options =
    match Query.find ix.Value terms options with
    | Ok f -> f
    | Error e -> failwith e

[<Fact>]
let ``find groups apps, systems, owners then the top 5 types`` () =
    let f = find [ "fraud" ] Query.FindOptions.defaults
    Assert.Equal<string list>([ "FraudCheck" ], rowNames f.Apps.Rows)
    Assert.Equal(5, f.Types.Rows.Length)
    Assert.Equal(9, f.Types.Total)
    Assert.Equal(4, f.TypesMore)
    Assert.Equal("--app Billing/FraudCheck", f.TypesScope)
    Assert.Empty(f.Systems.Rows)
    Assert.Empty(f.Owners.Rows)

[<Fact>]
let ``find matches systems and owners by name`` () =
    let f = find [ "billing" ] Query.FindOptions.defaults
    Assert.Equal<string list>([ "Billing" ], rowNames f.Systems.Rows)
    Assert.Equal<string list>([ "Billing team" ], rowNames f.Owners.Rows)
    // an exact name comes first
    let g = find [ "Gateway" ] Query.FindOptions.defaults
    Assert.Equal<string list>([ "Gateway"; "Gateway" ], rowNames g.Apps.Rows)
    Assert.Equal<string list>([ "CardGateway" ], rowNames g.Types.Rows)

[<Fact>]
let ``find narrows by noun and drops a noun that lacks a set filter`` () =
    let types = find [ "fraud" ] { Query.FindOptions.defaults with Nouns = [ Resolve.Noun.Type ] }
    Assert.Empty(types.Apps.Rows)
    Assert.Equal(5, types.Types.Rows.Length)
    // --lifecycle has no meaning for a system or owner: they are left out, apps and types stay
    let f = find [ "billing" ] { Query.FindOptions.defaults with Filters = { filters with Lifecycles = [ "deprecated" ] } }
    Assert.Empty(f.Systems.Rows)
    Assert.Empty(f.Owners.Rows)

[<Fact>]
let ``find uses a pre-ranked list for systems, apps and types`` () =
    let a = appId ix.Value "Ordering" "BasketApi"
    let f = find [ "x" ] { Query.FindOptions.defaults with Ranking = Some [ a ] }
    Assert.Equal<string list>([ "BasketApi" ], rowNames f.Apps.Rows)
    Assert.Empty(f.Types.Rows)

[<Fact>]
let ``find without terms is an error`` () =
    Assert.True((Query.find ix.Value [ " " ] Query.FindOptions.defaults |> Result.isError))

// ---------------------------------------------------------------- names

[<Fact>]
let ``names holds what completion needs, one per line`` () =
    let n = Query.names ix.Value
    Assert.Equal<string list>([ "Billing"; "Ordering"; "Shipping" ], n.Systems)
    Assert.Equal<string list>([ "BasketApi"; "Dispatch"; "FraudCheck"; "Gateway"; "PaymentsApi" ], n.Apps)
    Assert.Contains("Billing/Gateway", n.QualifiedApps)
    Assert.Contains("Ordering/Gateway", n.QualifiedApps)
    Assert.Equal<string list>([ "Billing team"; "Ordering team"; "Shipping team" ], n.Owners)
    let text = Query.namesText n
    Assert.Equal(text.Split('\n').Length, (text.Split('\n') |> Array.distinct).Length)
    Assert.Contains("app\tBilling/PaymentsApi", text.Split('\n'))
    Assert.Contains("owner\tBilling team", text.Split('\n'))

// ---------------------------------------------------------------- sorting (ADR038)

module Sorting =
    let private mx = lazy (MetricsFixture.build ())

    let private options sort descending : Query.ListOptions =
        { Query.ListOptions.empty with Sort = Some sort; Descending = descending }

    let private order noun (o: Query.ListOptions) =
        match Query.ls mx.Value noun o with
        | Ok p -> rowNames p.Rows
        | Error e -> failwith e

    let private apps sort descending = order Resolve.Noun.App (options sort descending)

    [<Fact>]
    let ``--sort parses the seven keys and rejects another`` () =
        Assert.Equal<string list>([ "name"; "density"; "density-cc"; "worst"; "size"; "types"; "annotated" ], Query.SortKey.names)
        for k in Query.SortKey.all do
            Assert.Equal(Ok k, Query.SortKey.parse (Query.SortKey.name k))
        Assert.Equal(Ok Query.SortKey.DensityCc, Query.SortKey.parse "Density-CC")
        match Query.SortKey.parse "weight" with
        | Error e -> Assert.Equal("Unknown sort key 'weight'. Keys: name, density, density-cc, worst, size, types, annotated.", e)
        | Ok _ -> failwith "expected an error"

    [<Fact>]
    let ``a metric key lists the highest first, a tie in name order, and what is not measured last`` () =
        Assert.Equal<string list>([ "Echo"; "Bravo"; "Alpha"; "Charlie"; "Delta"; "Foxtrot" ], apps Query.SortKey.Density None)
        Assert.Equal<string list>([ "Charlie"; "Alpha"; "Bravo"; "Echo"; "Delta"; "Foxtrot" ], apps Query.SortKey.DensityCc None)
        Assert.Equal<string list>([ "Echo"; "Bravo"; "Charlie"; "Alpha"; "Delta"; "Foxtrot" ], apps Query.SortKey.Worst None)
        Assert.Equal<string list>([ "Charlie"; "Alpha"; "Echo"; "Bravo"; "Delta"; "Foxtrot" ], apps Query.SortKey.Size None)
        Assert.Equal<string list>([ "Alpha"; "Bravo"; "Charlie"; "Echo"; "Delta"; "Foxtrot" ], apps Query.SortKey.Types None)
        Assert.Equal<string list>([ "Bravo"; "Charlie"; "Echo"; "Alpha"; "Delta"; "Foxtrot" ], apps Query.SortKey.Annotated None)

    [<Fact>]
    let ``ascending reverses the metric but not the tie order, and what is not measured stays last`` () =
        Assert.Equal<string list>([ "Alpha"; "Charlie"; "Bravo"; "Echo"; "Delta"; "Foxtrot" ], apps Query.SortKey.Density (Some false))
        Assert.Equal<string list>([ "Alpha"; "Bravo"; "Echo"; "Charlie"; "Delta"; "Foxtrot" ], apps Query.SortKey.DensityCc (Some false))
        Assert.Equal<string list>([ "Bravo"; "Charlie"; "Echo"; "Alpha"; "Delta"; "Foxtrot" ], apps Query.SortKey.Annotated (Some true))
        Assert.Equal<string list>([ "Alpha"; "Charlie"; "Bravo"; "Echo"; "Delta"; "Foxtrot" ], apps Query.SortKey.Worst (Some false))
        // an explicit descending is the default of a metric
        Assert.Equal<string list>(apps Query.SortKey.Size None, apps Query.SortKey.Size (Some true))

    [<Fact>]
    let ``name is A to Z unless descending, and then a full reversal`` () =
        let all = [ "Alpha"; "Bravo"; "Charlie"; "Delta"; "Echo"; "Foxtrot" ]
        Assert.Equal<string list>(all, apps Query.SortKey.Name None)
        Assert.Equal<string list>(all, apps Query.SortKey.Name (Some false))
        Assert.Equal<string list>(List.rev all, apps Query.SortKey.Name (Some true))

    [<Fact>]
    let ``limit and offset cut after the sort`` () =
        let page = { options Query.SortKey.Density None with Limit = Some 2 }
        Assert.Equal<string list>([ "Echo"; "Bravo" ], order Resolve.Noun.App page)
        Assert.Equal<string list>([ "Bravo"; "Alpha" ], order Resolve.Noun.App { page with Offset = 1 })
        let p = match Query.ls mx.Value Resolve.Noun.App page with Ok p -> p | Error e -> failwith e
        Assert.Equal(6, p.Total)

    [<Fact>]
    let ``sorting applies to the matches of a filter`` () =
        let o = { options Query.SortKey.Size None with Filters = { Query.Filters.empty with Systems = [ "Shop" ] } }
        Assert.Equal<string list>([ "Charlie"; "Alpha"; "Bravo"; "Delta" ], order Resolve.Noun.App o)

    [<Fact>]
    let ``sort replaces the ranking of search terms in ls`` () =
        // all four match "shop" by summary, so the ranking is by name; the sort says otherwise
        let o = { options Query.SortKey.Size None with Terms = [ "shop" ]; Filters = { Query.Filters.empty with Systems = [ "Shop" ] } }
        Assert.Equal<string list>([ "Charlie"; "Alpha"; "Bravo"; "Delta" ], order Resolve.Noun.App o)

    [<Fact>]
    let ``systems sort on their own totals, which count a shared type once`` () =
        Assert.Equal<string list>([ "Tools"; "Shop"; "Legacy" ], order Resolve.Noun.System (options Query.SortKey.Density None))
        Assert.Equal<string list>([ "Shop"; "Tools"; "Legacy" ], order Resolve.Noun.System (options Query.SortKey.Size None))
        Assert.Equal<string list>([ "Tools"; "Shop"; "Legacy" ], order Resolve.Noun.System (options Query.SortKey.Worst None))
        Assert.Equal<string list>([ "Tools"; "Shop"; "Legacy" ], order Resolve.Noun.System (options Query.SortKey.Size (Some false)))

    [<Fact>]
    let ``types sort on size and worst, and what is not measured is last`` () =
        let o sort descending =
            { options sort descending with Filters = { Query.Filters.empty with Apps = [ "Shop/Alpha" ] } }
        Assert.Equal<string list>([ "A1"; "A2"; "A3"; "AHelper" ], order Resolve.Noun.Type (o Query.SortKey.Size None))
        Assert.Equal<string list>([ "A2"; "A1"; "A3"; "AHelper" ], order Resolve.Noun.Type (o Query.SortKey.Size (Some false)))
        Assert.Equal<string list>([ "A2"; "A1"; "A3"; "AHelper" ], order Resolve.Noun.Type (o Query.SortKey.Worst None))
        Assert.Equal<string list>([ "A1"; "A2"; "A3"; "AHelper" ], order Resolve.Noun.Type (o Query.SortKey.Worst (Some false)))
        Assert.Equal<string list>([ "AHelper"; "A3"; "A2"; "A1" ], order Resolve.Noun.Type (o Query.SortKey.Name (Some true)))

    [<Fact>]
    let ``a metric key an owner or a type lacks is rejected, naming the keys it has`` () =
        let err noun sort =
            let filters = if noun = Resolve.Noun.Type then { Query.Filters.empty with Apps = [ "Shop/Alpha" ] } else Query.Filters.empty
            match Query.ls mx.Value noun { options sort None with Filters = filters } with
            | Error e -> e
            | Ok _ -> failwith "expected an error"
        Assert.Equal("owner does not have --sort density. Its sort keys: name.", err Resolve.Noun.Owner Query.SortKey.Density)
        Assert.Equal("type does not have --sort density. Its sort keys: name, worst, size.", err Resolve.Noun.Type Query.SortKey.Density)
        Assert.Equal("type does not have --sort types. Its sort keys: name, worst, size.", err Resolve.Noun.Type Query.SortKey.Types)
        Assert.Equal<string list>([ "Team X"; "Team Y"; "Team Z" ], order Resolve.Noun.Owner (options Query.SortKey.Name None))
        Assert.Equal<string list>([ "Team Z"; "Team Y"; "Team X" ], order Resolve.Noun.Owner (options Query.SortKey.Name (Some true)))

    [<Fact>]
    let ``rows carry the raw totals of apps and systems and the metrics of a type`` () =
        let rows noun = (Query.ls mx.Value noun { Query.ListOptions.empty with Filters = { Query.Filters.empty with Apps = (if noun = Resolve.Noun.Type then [ "Shop/Alpha" ] else []) } }) |> Result.defaultWith failwith
        let alpha = (rows Resolve.Noun.App).Rows |> List.find (fun r -> r.Name = "Alpha")
        Assert.Equal(200, alpha.Totals.Value.Total.Lloc)
        Assert.Equal(None, alpha.Metrics)
        let delta = (rows Resolve.Noun.App).Rows |> List.find (fun r -> r.Name = "Delta")
        Assert.Equal(None, delta.Totals)
        Assert.True((rows Resolve.Noun.System).Rows |> List.forall (fun r -> r.Name = "Legacy" || r.Totals.IsSome))
        Assert.True((rows Resolve.Noun.Owner).Rows |> List.forall (fun r -> r.Totals.IsNone && r.Metrics.IsNone))
        let a1 = (rows Resolve.Noun.Type).Rows |> List.find (fun r -> r.Name = "A1")
        Assert.Equal(100, a1.Metrics.Value.Lloc)
        Assert.Equal(None, a1.Totals)

    [<Fact>]
    let ``only the system list carries the unplaced code, and only when some was measured`` () =
        let unplaced = MetricsFixture.buildUnplaced ()
        let page noun (index: Index.Index) = Query.ls index noun Query.ListOptions.empty |> Result.defaultWith failwith
        Assert.Equal(1, (page Resolve.Noun.System unplaced).Unplaced.Value.Types)
        Assert.Equal(8, (page Resolve.Noun.System unplaced).Unplaced.Value.Total.Lloc)
        Assert.Equal(None, (page Resolve.Noun.App unplaced).Unplaced)
        // nothing unplaced in the other fixtures, and none where nothing is measured
        Assert.Equal(None, (page Resolve.Noun.System mx.Value).Unplaced)
        Assert.Equal(None, (Query.ls ix.Value Resolve.Noun.System Query.ListOptions.empty |> Result.defaultWith failwith).Unplaced)

    [<Fact>]
    let ``find with a sort orders each group before the cap and replaces the relevance`` () =
        let found o = Query.find mx.Value [ "shop" ] o |> Result.defaultWith failwith
        let byRelevance = found Query.FindOptions.defaults
        Assert.Equal<string list>([ "Alpha"; "Bravo"; "Charlie"; "Delta"; "Echo"; "Foxtrot" ], rowNames byRelevance.Apps.Rows)
        let bySize = found { Query.FindOptions.defaults with Sort = Some Query.SortKey.Size }
        Assert.Equal<string list>([ "Charlie"; "Alpha"; "Echo"; "Bravo"; "Delta"; "Foxtrot" ], rowNames bySize.Apps.Rows)
        // the cap cuts what the sort put first
        let capped = found { Query.FindOptions.defaults with Sort = Some Query.SortKey.Size; Limit = 2 }
        Assert.Equal<string list>([ "Charlie"; "Alpha" ], rowNames capped.Apps.Rows)
        Assert.Equal(6, capped.Apps.Total)
        let ascending = found { Query.FindOptions.defaults with Sort = Some Query.SortKey.Size; Descending = Some false }
        Assert.Equal<string list>([ "Bravo"; "Echo"; "Alpha"; "Charlie"; "Delta"; "Foxtrot" ], rowNames ascending.Apps.Rows)

    [<Fact>]
    let ``in a search of several kinds the groups without the key fall back to name order`` () =
        let found = Query.find mx.Value [ "team" ] { Query.FindOptions.defaults with Sort = Some Query.SortKey.Density } |> Result.defaultWith failwith
        Assert.Equal<string list>([ "Team X"; "Team Y"; "Team Z" ], rowNames found.Owners.Rows)
        // types take size and worst only: density leaves them in name order
        let types = Query.find mx.Value [ "a1" ] { Query.FindOptions.defaults with Sort = Some Query.SortKey.Density } |> Result.defaultWith failwith
        Assert.NotEmpty(types.Types.Rows)

    [<Fact>]
    let ``a search of one kind that lacks the key is an error`` () =
        let one noun sort = Query.find mx.Value [ "team" ] { Query.FindOptions.defaults with Nouns = [ noun ]; Sort = Some sort }
        match one Resolve.Noun.Owner Query.SortKey.Density with
        | Error e -> Assert.Equal("owner does not have --sort density. Its sort keys: name.", e)
        | Ok _ -> failwith "expected an error"
        Assert.True(Result.isOk (one Resolve.Noun.Owner Query.SortKey.Name))

// ---------------------------------------------------------------- repos

let private repoRef (name: string) =
    match Resolve.resolve ix.Value Resolve.Noun.Repo name with
    | Resolve.Found r -> r
    | other -> failwithf "expected %s to resolve, got %A" name other

[<Fact>]
let ``Repos are derived from the apps: one per distinct repository, with a url`` () =
    let repos = Query.repos ix.Value
    Assert.Equal<string list>(
        [ "org/basketapi"; "org/dispatch"; "org/fraudcheck"; "org/gateway"; "org/paymentsapi" ],
        repos |> List.map (_.Name))
    let gateway = repos |> List.find (fun r -> r.Name = "org/gateway")
    Assert.Equal("https://github.com/org/gateway", gateway.Url)
    // one repository holding two apps that sit in two systems
    Assert.Equal(2, gateway.Apps.Length)
    Assert.Equal<string list>([ "Billing"; "Ordering" ], gateway.Systems)

[<Fact>]
let ``repo ls lists rows with the url as id, and filters by system and owner`` () =
    let p = ls Resolve.Noun.Repo (opts filters)
    Assert.Equal(5, p.Total)
    Assert.Equal("https://github.com/org/basketapi", p.Rows.Head.Id)
    Assert.Equal<string list>(
        [ "org/fraudcheck"; "org/gateway"; "org/paymentsapi" ],
        names Resolve.Noun.Repo { filters with Systems = [ "Billing" ] })
    Assert.Equal<string list>([ "org/dispatch" ], names Resolve.Noun.Repo { filters with Owners = [ "shipping team" ] })
    Assert.Contains("repo does not have --repo", lsError Resolve.Noun.Repo (opts { filters with Repos = [ "x" ] }))

[<Fact>]
let ``--repo filters apps, systems and owners by repository url, org/repo or name`` () =
    Assert.Equal<string list>([ "FraudCheck" ], names Resolve.Noun.App { filters with Repos = [ "org/fraudcheck" ] })
    Assert.Equal<string list>([ "FraudCheck" ], names Resolve.Noun.App { filters with Repos = [ "fraudcheck" ] })
    Assert.Equal<string list>([ "FraudCheck" ], names Resolve.Noun.App { filters with Repos = [ "https://github.com/org/fraudcheck.git" ] })
    Assert.Equal<string list>([ "Gateway"; "Gateway" ], names Resolve.Noun.App { filters with Repos = [ "ORG/Gateway" ] })
    Assert.Equal<string list>([ "Billing"; "Ordering" ], names Resolve.Noun.System { filters with Repos = [ "gateway" ] })
    Assert.Equal<string list>([ "Shipping team" ], names Resolve.Noun.Owner { filters with Repos = [ "dispatch" ] })

[<Fact>]
let ``repo names resolve by url, org/repo and the name at the end`` () =
    let r = repoRef "org/fraudcheck"
    Assert.Equal("https://github.com/org/fraudcheck", r.Id)
    Assert.Equal(r, repoRef "fraudcheck")
    Assert.Equal(r, repoRef "https://github.com/org/fraudcheck")
    match Resolve.resolve ix.Value Resolve.Noun.Repo "nothing/here" with
    | Resolve.NotFound _ -> ()
    | other -> failwithf "expected NotFound, got %A" other

[<Fact>]
let ``repo show lists its apps, owners and systems`` () =
    let s = show (repoRef "gateway")
    Assert.Equal<string list>([ "Gateway"; "Gateway" ], s.Apps |> List.map (_.Name))
    Assert.Equal<string list>([ "Billing team"; "Ordering team" ], s.Owners)
    Assert.Equal("https://github.com/org/gateway", s.Repo.Value.Url)

[<Fact>]
let ``repo uses and used-by roll the app edges up to the repos at the other end`` () =
    let rel way name expand =
        (Query.relation ix.Value way (repoRef name) { Query.RelationOptions.defaults with Expand = expand }).Value
    let uses = rel Index.Out "basketapi" false
    Assert.Equal<string list>([ "org/dispatch"; "org/fraudcheck"; "org/paymentsapi" ], uses.Rollups |> List.map (fun r -> r.Other.Name))
    let usedBy = rel Index.In "basketapi" true
    Assert.Equal<string list>([ "org/dispatch" ], usedBy.Rollups |> List.map (fun r -> r.Other.Name))
    Assert.Equal(1, usedBy.Rollups.Head.Edges.Length)

[<Fact>]
let ``repository text is normalised: slug expanded, .git and trailing slash dropped`` () =
    let norm = RepositorySettings.normalise
    Assert.Equal("https://github.com/org/x", norm RepositorySettings.builtIn "org/x")
    Assert.Equal("https://github.com/org/x", norm RepositorySettings.builtIn " https://github.com/org/x.git/ ")
    Assert.Equal("https://git.example.com/org/x", norm { BaseUrl = "https://git.example.com"; Default = "" } "org/x")
    Assert.Equal("org/x", norm RepositorySettings.none "org/x")
    Assert.Equal("", norm RepositorySettings.builtIn "")
    Assert.Equal("org/x", RepositorySettings.shortName "https://github.com/org/x")
    Assert.Equal("github.com", RepositorySettings.shortName "https://github.com")
