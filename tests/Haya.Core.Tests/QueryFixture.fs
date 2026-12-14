/// A small three system index for the query tests (Resolve, Query, QueryText).
///
///   Billing:  PaymentsApi (Billing team, tier 1), FraudCheck (Billing team, tier 2), Gateway (Billing team, deprecated, tier 3)
///   Ordering: BasketApi (Ordering team, tier 1), Gateway (Ordering team, tier 2)
///   Shipping: Dispatch (Shipping team, a worker, experimental, tier 3)
///
/// Collaborations (From depends on To): BasketApi -> FraudCheck, BasketApi -> PaymentsApi, BasketApi -> Dispatch,
/// Ordering/Gateway -> FraudCheck, Dispatch -> BasketApi, and inside Billing PaymentsApi -> Billing/Gateway.
module QueryFixture

open Haya.Core
open Haya.Core.Analysis
open Haya.Roslyn

let private collaborator (target: string) (system: string) (what: string) (component': string) : CollaboratorDescriptor =
    { Direction = Direction.Downstream; Interaction = Interaction.Unspecified; Tech = ""; Protocol = "HTTPS"; DataDescription = what; Description = what
      Name = target; System = system; Relationship = Relationship.Internal; ComponentName = component'
      ComponentSource = "Payments.cs"; Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = [] }

let private app name system owner kind lifecycle tier tech (extra: Descriptor list) (collabs: (string * string * string) list) : App =
    let meta : AppDescriptor =
        { Name = name; Description = name + " does things"; System = system; Repository = "org/" + name.ToLowerInvariant()
          Owner = owner; Tech = tech; Kind = kind; Lifecycle = lifecycle; Tier = tier; Tags = [] }
    App.ofDescriptors
        [ yield AppDecl meta
          yield! extra
          for (target, targetSystem, what) in collabs -> Collaborator (collaborator target targetSystem what "") ]

let private tnode (key: string) name source line : TypeNode =
    { Key = key; Name = name; Source = source; Abstract = false; Line = line; Metrics = None }

let private payments =
    let resp name text : Descriptor =
        Responsibility { Description = text; ComponentName = name; ComponentSource = "Payments.cs"; App = ""; Tags = [] }
    let paymentService = Collaborator (collaborator "Gateway" "Billing" "Authorise" "PaymentService")
    let detail name deps : ComponentDetail =
        { Name = name; Source = "Payments.cs"; Constructors = [ [ { Name = "gateway"; Type = "CardGateway" } ] ]
          Members = [ { Name = "Pay"; Kind = MemberKind.Method; Type = "Task"; Parameters = [ { Name = "id"; Type = "string" } ] } ]
          Dependencies = deps; Metrics = None }
    app "PaymentsApi" "Billing" "Billing team" AppKind.Api "production" "1" ".NET"
        [ resp "PaymentService" "Takes payments"; resp "CardGateway" "Talks to the card network"; paymentService ]
        []
    |> App.withComponents
        [ detail "PaymentService" [ { Name = "CardGateway"; Source = "Payments.cs"; Via = [] } ]
          detail "CardGateway" [] ]

let apps : App list =
    [ payments
      app "FraudCheck" "Billing" "Billing team" AppKind.Api "production" "2" "Node.js" [] []
      app "Gateway" "Billing" "Billing team" AppKind.Api "deprecated" "3" ".NET" [] []
      app "BasketApi" "Ordering" "Ordering team" AppKind.Api "production" "1" ".NET" []
          [ "FraudCheck", "Billing", "Score order"; "PaymentsApi", "Billing", "Take payment"; "Dispatch", "Shipping", "Ship order" ]
      app "Gateway" "Ordering" "Ordering team" AppKind.Api "production" "2" ".NET" []
          [ "FraudCheck", "Billing", "Screen order" ]
      app "Dispatch" "Shipping" "Shipping team" AppKind.Worker "experimental" "3" "Go" []
          [ "BasketApi", "Ordering", "Notify" ] ]

let typeGraphs : Index.TypeGraph list =
    let rules = [ for i in 1 .. 7 -> tnode $"Fraud::global::Shop.Fraud.FraudRule{i}" $"FraudRule{i}" "Rules.cs" i ]
    [ { App = "PaymentsApi"
        Nodes =
          [ tnode "Pay::global::Shop.Payments.PaymentService" "PaymentService" "Payments.cs" 10
            tnode "Pay::global::Shop.Payments.CardGateway" "CardGateway" "Payments.cs" 20
            tnode "Pay::global::Shop.Payments.AttemptStore" "AttemptStore" "Payments.cs" 30 ]
        Edges = [ { From = "Pay::global::Shop.Payments.PaymentService"; To = "Pay::global::Shop.Payments.AttemptStore"; Inherits = false } ] ; PoolKeys = []; Shared = false }
      { App = "FraudCheck"
        Nodes =
          tnode "Fraud::global::Shop.Fraud.FraudSettings" "FraudSettings" "Fraud.cs" 12
          :: tnode "Fraud::global::Shop.Fraud.FraudHealth" "FraudHealth" "Fraud.cs" 40
          :: rules
        Edges = [] ; PoolKeys = []; Shared = false }
      { App = "BasketApi"
        Nodes = [ tnode "Basket::global::Shop.Basket.BasketController" "BasketController" "Basket.cs" 5 ]
        Edges = [] ; PoolKeys = []; Shared = false } ]

let build () : Index.Index = Index.ofGraph (Graph.ofApps Detail.Members apps) typeGraphs

/// The id of the app `name` in `system`.
let appId (ix: Index.Index) (system: string) (name: string) : string =
    (ix.Entities |> List.find (fun e -> e.Kind = Index.App && e.System = system && e.Name = name)).Id

/// The pointer for the app `name` in `system`.
let appRef (ix: Index.Index) (system: string) (name: string) : Resolve.Ref =
    Resolve.refOfEntity ix.ById[appId ix system name]

let systemRef (ix: Index.Index) (name: string) : Resolve.Ref =
    Resolve.refOfEntity (ix.Entities |> List.find (fun e -> e.Kind = Index.System && e.Name = name))

let typeRef (ix: Index.Index) (name: string) : Resolve.Ref =
    Resolve.refOfEntity (ix.Entities |> List.find (fun e -> e.Kind = Index.Type && e.Name = name))

let rowNames (rows: Query.Row list) = rows |> List.map (fun r -> r.Name)
