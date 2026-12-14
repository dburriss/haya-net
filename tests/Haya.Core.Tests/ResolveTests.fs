module ResolveTests

open Haya.Core
open QueryFixture
open Xunit

// Name resolution (Resolve.fs): ids, the noun fixing the kind, tiers, qualification, ambiguity, suggestions.

let private ix = lazy (build ())

let private found (r: Resolve.Resolution) =
    match r with
    | Resolve.Found x -> x
    | other -> failwith $"expected Found, got {other}"

let private resolve noun name = Resolve.resolve ix.Value noun name

[<Fact>]
let ``A full id matches exactly`` () =
    let id = appId ix.Value "Billing" "PaymentsApi"
    Assert.Equal(id, (found (resolve Resolve.Noun.App id)).Id)
    let t = (typeRef ix.Value "PaymentService").Id
    Assert.Equal(t, (found (resolve Resolve.Noun.Type t)).Id)
    Assert.Equal("sys:billing", (found (resolve Resolve.Noun.System "sys:billing")).Id)

[<Fact>]
let ``An id of another kind does not resolve for the noun`` () =
    match resolve Resolve.Noun.System (appId ix.Value "Billing" "PaymentsApi") with
    | Resolve.NotFound _ -> ()
    | other -> failwith $"{other}"

[<Fact>]
let ``The noun fixes the kind`` () =
    // a system and no app is called Billing; a type and no app is called PaymentService
    Assert.Equal("system", (found (resolve Resolve.Noun.System "Billing")).Kind)
    match resolve Resolve.Noun.App "Billing" with
    | Resolve.NotFound m ->
        Assert.Contains(m.Elsewhere, fun r -> r.Kind = "system" && r.Name = "Billing")
    | other -> failwith $"{other}"

[<Fact>]
let ``Names compare ignoring case`` () =
    Assert.Equal("PaymentsApi", (found (resolve Resolve.Noun.App "paymentsapi")).Name)
    Assert.Equal("PaymentsApi", (found (resolve Resolve.Noun.App "PAYMENTSAPI")).Name)
    Assert.Equal("Billing team", (found (resolve Resolve.Noun.Owner "billing TEAM")).Name)

[<Fact>]
let ``An exact name beats a prefix`` () =
    // FraudRule1 .. FraudRule7 share a prefix, FraudCheck is exact for the app; for types "FraudSettings" is exact
    Assert.Equal("FraudSettings", (found (resolve Resolve.Noun.Type "FraudSettings")).Name)
    Assert.Equal("FraudCheck", (found (resolve Resolve.Noun.App "FraudCheck")).Name)

[<Fact>]
let ``A prefix resolves when it is the only one`` () =
    Assert.Equal("PaymentsApi", (found (resolve Resolve.Noun.App "Paym")).Name)
    Assert.Equal("Dispatch", (found (resolve Resolve.Noun.App "disp")).Name)

[<Fact>]
let ``A prefix that matches several is ambiguous, never a guess`` () =
    match resolve Resolve.Noun.Type "FraudRule" with
    | Resolve.Ambiguous many -> Assert.Equal(7, many.Length)
    | other -> failwith $"{other}"

[<Fact>]
let ``A type resolves by a suffix of its full name`` () =
    let r = found (resolve Resolve.Noun.Type "Payments.PaymentService")
    Assert.Equal("PaymentService", r.Name)
    Assert.Equal("Shop.Payments.PaymentService", (ix.Value.ById[r.Id]).FullName)
    Assert.Equal("PaymentService", (found (resolve Resolve.Noun.Type "Shop.Payments.PaymentService")).Name)

[<Fact>]
let ``The tiers go exact, then suffix, then prefix`` () =
    // "Basket" is a prefix of BasketController (type) and not a name: prefix tier. "BasketController" is exact.
    Assert.Equal("BasketController", (found (resolve Resolve.Noun.Type "Basket")).Name)
    // a suffix of the full name wins over a prefix of another name
    let nodes = ix.Value.Entities |> List.filter (fun e -> e.Kind = Index.Type)
    Assert.True(nodes |> List.exists (fun e -> e.Name = "CardGateway"))
    Assert.Equal("CardGateway", (found (resolve Resolve.Noun.Type "Payments.CardGateway")).Name)

[<Fact>]
let ``System/App qualifies a name that exists in two systems`` () =
    Assert.Equal("Billing", (found (resolve Resolve.Noun.App "Billing/Gateway")).System)
    Assert.Equal("Ordering", (found (resolve Resolve.Noun.App "ordering/gateway")).System)
    Assert.Equal(appId ix.Value "Ordering" "Gateway", (found (resolve Resolve.Noun.App "Ordering/Gateway")).Id)

[<Fact>]
let ``Types take App/Type and System/App/Type`` () =
    Assert.Equal("PaymentService", (found (resolve Resolve.Noun.Type "PaymentsApi/PaymentService")).Name)
    Assert.Equal("PaymentService", (found (resolve Resolve.Noun.Type "Billing/PaymentsApi/PaymentService")).Name)
    match resolve Resolve.Noun.Type "FraudCheck/PaymentService" with
    | Resolve.NotFound _ -> ()
    | other -> failwith $"{other}"

[<Fact>]
let ``An ambiguous name lists the qualified forms to copy`` () =
    match resolve Resolve.Noun.App "Gateway" with
    | Resolve.Ambiguous many ->
        Assert.Equal<string list>([ "Billing/Gateway"; "Ordering/Gateway" ], many |> List.map (_.Qualified))
        // and each qualified form resolves back to exactly that one
        for m in many do
            Assert.Equal(m.Id, (found (resolve Resolve.Noun.App m.Qualified)).Id)
        let text = QueryText.resolutionText Resolve.Noun.App "Gateway" (Resolve.Ambiguous many)
        Assert.Equal("Ambiguous: 'Gateway' matches 2 apps. Use one of:\n  Billing/Gateway\n  Ordering/Gateway", text)
    | other -> failwith $"{other}"

[<Fact>]
let ``An ambiguous prefix of types qualifies with the system, app and full name`` () =
    match resolve Resolve.Noun.Type "FraudRule" with
    | Resolve.Ambiguous many ->
        Assert.Equal("Billing/FraudCheck/Shop.Fraud.FraudRule1", many.Head.Qualified)
        Assert.Equal(many.Head.Id, (found (resolve Resolve.Noun.Type many.Head.Qualified)).Id)
    | other -> failwith $"{other}"

[<Fact>]
let ``Owners resolve by name`` () =
    Assert.Equal<string list>([ "Billing team"; "Ordering team"; "Shipping team" ], Resolve.ownerNames ix.Value)
    Assert.Equal("Shipping team", (found (resolve Resolve.Noun.Owner "ship")).Name)
    // "team" is a prefix of none and a name of none
    match resolve Resolve.Noun.Owner "team" with
    | Resolve.NotFound _ -> ()
    | other -> failwith $"{other}"

[<Fact>]
let ``A miss suggests the same kind, closest first, for a typo`` () =
    match resolve Resolve.Noun.App "paymnts" with
    | Resolve.NotFound m ->
        Assert.Equal("PaymentsApi", m.Suggestions.Head.Name)
        Assert.All(m.Suggestions, fun r -> Assert.Equal("app", r.Kind))
        Assert.DoesNotContain(m.Suggestions, fun r -> r.Name = "Dispatch")
        let text = QueryText.resolutionText Resolve.Noun.App "paymnts" (Resolve.NotFound m)
        Assert.Equal("No app 'paymnts'.\nDid you mean:\n  Billing/PaymentsApi", text)
    | other -> failwith $"{other}"

[<Fact>]
let ``A qualifier that matches no system does not hide the suggestions`` () =
    match resolve Resolve.Noun.App "billing_payments/PaymentsApi" with
    | Resolve.NotFound m -> Assert.Equal("PaymentsApi", m.Suggestions.Head.Name)
    | other -> failwith $"{other}"
    // a qualifier that does match still narrows: Ordering has no PaymentsApi, so only its own apps are offered
    match resolve Resolve.Noun.App "Ordering/Paymnts" with
    | Resolve.NotFound m -> Assert.All(m.Suggestions, fun r -> Assert.Equal("Ordering", r.System))
    | Resolve.Found _ | Resolve.Ambiguous _ -> ()

[<Fact>]
let ``Suggestions never cross kinds`` () =
    match resolve Resolve.Noun.System "Paymnts" with
    | Resolve.NotFound m ->
        // PaymentsApi is an app, not a system: nothing to suggest
        Assert.Empty(m.Suggestions)
    | other -> failwith $"{other}"
    match resolve Resolve.Noun.Type "FraudSetings" with
    | Resolve.NotFound m ->
        Assert.Equal("FraudSettings", m.Suggestions.Head.Name)
        Assert.All(m.Suggestions, fun r -> Assert.Equal("type", r.Kind))
    | other -> failwith $"{other}"

[<Fact>]
let ``A miss that is an exact name of another kind says so`` () =
    match resolve Resolve.Noun.App "Billing" with
    | Resolve.NotFound m ->
        let text = QueryText.resolutionText Resolve.Noun.App "Billing" (Resolve.NotFound m)
        Assert.StartsWith("No app 'Billing'.\nThere is a system 'Billing': haya system show Billing", text)
    | other -> failwith $"{other}"
    match resolve Resolve.Noun.System "Billing team" with
    | Resolve.NotFound m ->
        let text = QueryText.resolutionText Resolve.Noun.System "Billing team" (Resolve.NotFound m)
        Assert.Contains("There is an owner 'Billing team': haya owner show \"Billing team\"", text)
    | other -> failwith $"{other}"

[<Fact>]
let ``An empty name is a miss`` () =
    match resolve Resolve.Noun.App "  " with
    | Resolve.NotFound m -> Assert.Empty(m.Suggestions)
    | other -> failwith $"{other}"

[<Fact>]
let ``similarity ranks a typo above an unrelated name`` () =
    Assert.True(Resolve.similarity "paymnts" "PaymentsApi" > Resolve.similarity "paymnts" "PaymentGateway")
    Assert.True(Resolve.similarity "paymnts" "PaymentGateway" > Resolve.similarity "paymnts" "Dispatch")
    Assert.Equal(1.0, Resolve.similarity "payments_api" "PaymentsApi")

// ---------------------------------------------------------------- no noun given (resolveAny)

let private any name = Resolve.resolveAny ix.Value name

[<Fact>]
let ``resolveAny finds the one kind that matches`` () =
    let r = found (any "Dispatch")
    Assert.Equal("app", r.Kind)
    Assert.Equal("Shipping/Dispatch", r.Qualified)
    Assert.Equal("type", (found (any "FraudSettings")).Kind)
    Assert.Equal("owner", (found (any "Shipping team")).Kind)

[<Fact>]
let ``resolveAny reads an exact name in one kind over a prefix match in another`` () =
    // Billing is a system; Billing team is an owner that merely starts with it
    let r = found (any "Billing")
    Assert.Equal("system", r.Kind)
    Assert.Equal("Billing", r.Name)

[<Fact>]
let ``resolveAny takes the app when an app and its main type share an exact name`` () =
    let node : Index.TypeGraph =
        { App = "Dispatch"
          Nodes = [ { Key = "Dispatch::global::Shop.Dispatch"; Name = "Dispatch"; Source = "Dispatch.cs"; Abstract = false; Line = 1; Metrics = None } ]
          Edges = [] ; PoolKeys = []; Shared = false }
    let both = Index.ofGraph (Graph.ofApps Detail.Members apps) (node :: typeGraphs)
    Assert.Equal("app", (found (Resolve.resolveAny both "Dispatch")).Kind)
    // the type is still reachable by naming the kind
    Assert.Equal("type", (found (Resolve.resolve both Resolve.Noun.Type "Dispatch")).Kind)
    // the qualified form the tools print (System/App) is exact for the app, not a prefix of the type's qualified name
    Assert.Equal("app", (found (Resolve.resolveAny both "Shipping/Dispatch")).Kind)

[<Fact>]
let ``resolveAny lists a name found in several kinds`` () =
    match any "payments" with
    | Resolve.Ambiguous refs ->
        Assert.Equal<string list>([ "app"; "type" ], refs |> List.map (_.Kind))
        Assert.Equal("Billing/PaymentsApi", refs.Head.Qualified)
    | other -> failwith $"{other}"

[<Fact>]
let ``resolveAny lists a name ambiguous inside one kind`` () =
    match any "Gateway" with
    | Resolve.Ambiguous refs ->
        Assert.Equal<string list>([ "Billing/Gateway"; "Ordering/Gateway" ], refs |> List.map (_.Qualified))
        Assert.All(refs, fun r -> Assert.Equal("app", r.Kind))
    | other -> failwith $"{other}"

[<Fact>]
let ``resolveAny suggests across kinds when nothing matches`` () =
    match any "Paymnts" with
    | Resolve.NotFound m ->
        Assert.Equal("Paymnts", m.Input)
        Assert.NotEmpty(m.Suggestions)
        Assert.True(m.Suggestions.Length <= Resolve.MaxSuggestions)
        Assert.Contains(m.Suggestions, fun r -> r.Kind = "app" && r.Name = "PaymentsApi")
    | other -> failwith $"{other}"
    match any "zzzzqqq" with
    | Resolve.NotFound m -> Assert.Empty(m.Suggestions)
    | other -> failwith $"{other}"

[<Fact>]
let ``resolveAny accepts an id and ignores blank input`` () =
    let id = appId ix.Value "Billing" "PaymentsApi"
    Assert.Equal(id, (found (any id)).Id)
    match any "   " with
    | Resolve.NotFound _ -> ()
    | other -> failwith $"{other}"

[<Fact>]
let ``resolveAmong tries only the kinds given`` () =
    match Resolve.resolveAmong [ Resolve.Noun.App; Resolve.Noun.System ] ix.Value "payments" with
    | Resolve.Found r -> Assert.Equal("app", r.Kind)
    | other -> failwith $"{other}"

// ---- ids without their kind prefix

let private bare (id: string) = id.Substring(id.IndexOf ':' + 1)

[<Fact>]
let ``A bare app id resolves to the app`` () =
    let id = appId ix.Value "Billing" "PaymentsApi"
    Assert.Equal(id, (found (resolve Resolve.Noun.App (bare id))).Id)

[<Fact>]
let ``A bare system id and a bare type id resolve`` () =
    let s = (systemRef ix.Value "Billing").Id
    Assert.Equal(s, (found (resolve Resolve.Noun.System (bare s))).Id)
    let t = (typeRef ix.Value "PaymentService").Id
    Assert.Equal(t, (found (resolve Resolve.Noun.Type (bare t))).Id)

[<Fact>]
let ``A bare id is the whole slug, not a prefix of it`` () =
    let id = bare (appId ix.Value "Billing" "PaymentsApi")
    match resolve Resolve.Noun.App (id.Substring(0, id.Length - 2)) with
    | Resolve.Found r -> Assert.NotEqual<string>(id, bare r.Id) // a name prefix at most, never the id route
    | _ -> ()

[<Fact>]
let ``A bare id of another kind is NotFound for the noun, with the elsewhere hint`` () =
    let id = bare (appId ix.Value "Billing" "PaymentsApi")
    match resolve Resolve.Noun.System id with
    | Resolve.NotFound _ -> ()
    | other -> failwith $"{other}"
    // an app whose bare id equals its name elsewhere: the system 'Billing' is named, the bare id of a system is not an app
    let s = bare (systemRef ix.Value "Billing").Id
    match resolve Resolve.Noun.App s with
    | Resolve.NotFound m -> Assert.Contains(m.Elsewhere, fun r -> r.Kind = "system" && r.Name = "Billing")
    | other -> failwith $"{other}"

[<Fact>]
let ``resolveAny resolves a bare id to the one kind that has it`` () =
    let id = appId ix.Value "Billing" "PaymentsApi"
    let r = found (Resolve.resolveAny ix.Value (bare id))
    Assert.Equal(id, r.Id)
    Assert.Equal("app", r.Kind)

[<Fact>]
let ``A bare id that is also an exact name keeps the name rule`` () =
    // rename Dispatch to the bare id of PaymentsApi: the exact name wins over the bare id, for the noun and for resolveAny
    let payments = appId ix.Value "Billing" "PaymentsApi"
    let dispatch = appId ix.Value "Shipping" "Dispatch"
    let renamed = { ix.Value.ById[dispatch] with Name = bare payments }
    let idx =
        { ix.Value with
            Entities = ix.Value.Entities |> List.map (fun e -> if e.Id = dispatch then renamed else e)
            ById = ix.Value.ById |> Map.add dispatch renamed }
    Assert.Equal(dispatch, (found (Resolve.resolve idx Resolve.Noun.App (bare payments))).Id)
    Assert.Equal(dispatch, (found (Resolve.resolveAny idx (bare payments))).Id)
