/// An index whose apps are measured differently (ADR038), for the sorting and the metrics columns of `ls` and `find`, and one with
/// code no app reaches. Built through `Index.attribute` and `Index.ofGraph`, as the analysers' output is.
module MetricsFixture

open Haya.Core
open Haya.Core.Analysis

let private m loc lloc cc cogc methods maxCc maxCogC : CodeMetrics =
    { Loc = loc; Lloc = lloc; Cc = cc; CogC = cogc; Methods = methods; MaxCc = maxCc; MaxCogC = maxCogC }

let private node key (metrics: CodeMetrics option) : TypeNode =
    { Key = key; Name = key; Source = key + ".cs"; Abstract = false; Line = 1; Metrics = metrics }

let private comp (name: string) (metrics: CodeMetrics option) : ComponentDetail =
    { Name = name; Source = name + ".cs"; Constructors = []; Members = []; Dependencies = []; Metrics = metrics }

let private appOf name system owner (components: ComponentDetail list) : App =
    let meta : AppDescriptor =
        { Name = name; Description = "shop app"; System = system; Repository = ""; Owner = owner; Tech = ""; Kind = AppKind.Unspecified
          Lifecycle = ""; Tier = ""; Tags = [] }
    let annotated =
        components |> List.map (fun c -> Responsibility { Description = "does " + c.Name; ComponentName = c.Name; ComponentSource = c.Source; App = ""; Tags = [] })
    App.ofDescriptors (AppDecl meta :: annotated) |> App.withComponents components

let private partitioned (app: App) projects : PartitionedApp = { App = app; Projects = projects }

let private ownGraph name nodes : Index.TypeGraph = { App = name; Nodes = nodes; Edges = []; PoolKeys = []; Shared = false }

let private edge f t : TypeEdge = { From = f; To = t; Inherits = false }

/// Systems Shop (Alpha, Bravo, Charlie, Delta), Tools (Echo) and Legacy (Foxtrot, never measured).
///
/// | app     | lloc | cc | cogc | worst | types | annotated | density | density-cc |
/// | Alpha   | 200  | 20 | 20   | 3     | 2     | 50%       | 10      | 10         |
/// | Bravo   | 50   | 5  | 15   | 9     | 1     | 100%      | 30      | 10         |
/// | Charlie | 300  | 60 | 30   | 6     | 1     | 100%      | 10      | 20         |
/// | Delta   | not measured                                                          |
/// | Echo    | 100  | 10 | 40   | 12    | 1     | 100%      | 40      | 10         |
///
/// Alpha and Charlie tie on density, Alpha and Bravo and Echo on density-cc, Bravo and Charlie (and Echo) on the annotated share. Alpha has
/// three annotated classes of which two are measured (lloc 100 and 20, worst 3 and 8), for `type ls`.
let build () : Index.Index =
    let alphaMetrics = m 100 100 10 20 2 3 3
    let alpha =
        appOf "Alpha" "Shop" "Team X"
            [ comp "A1" (Some alphaMetrics); comp "A2" (Some (m 20 20 2 0 1 1 8)); comp "A3" None ]
    let bravo = appOf "Bravo" "Shop" "Team Y" [ comp "B1" (Some (m 50 50 5 15 1 5 9)) ]
    let charlie = appOf "Charlie" "Shop" "Team X" [ comp "C1" (Some (m 300 300 60 30 3 60 6)) ]
    let delta = appOf "Delta" "Shop" "Team Y" [ comp "D1" None ]
    let echo = appOf "Echo" "Tools" "Team Z" [ comp "E1" (Some (m 100 100 10 40 2 5 12)) ]
    let foxtrot = appOf "Foxtrot" "Legacy" "Team Z" [ comp "F1" None ]
    let apps, graphs =
        Index.attribute
            [ partitioned alpha [ "PA" ]; partitioned bravo [ "PB" ]; partitioned charlie [ "PC" ]
              partitioned delta [ "PD" ]; partitioned echo [ "PE" ]; partitioned foxtrot [ "PF" ] ]
            [ ownGraph "Alpha" [ node "A1" (Some (m 100 100 10 20 1 3 3)); node "AHelper" (Some (m 100 100 10 0 0 0 0)) ]
              ownGraph "Bravo" [ node "B1" (Some (m 50 50 5 15 1 5 9)) ]
              ownGraph "Charlie" [ node "C1" (Some (m 300 300 60 30 3 60 6)) ]
              ownGraph "Delta" [ node "D1" None ]
              ownGraph "Echo" [ node "E1" (Some (m 100 100 10 40 2 5 12)) ]
              ownGraph "Foxtrot" [ node "F1" None ] ]
            [] []
    Index.ofGraph (Graph.ofApps Detail.Members apps) graphs

/// Two apps in one system that share a project, with `O` reached by neither: the system has 4 types, and 1 type (8 lines of code) is unplaced.
let buildUnplaced () : Index.Index =
    let plain key = node key (Some (m 10 8 2 1 1 2 1))
    let a = appOf "A" "S" "" [ comp "A1" None ]
    let b = appOf "B" "S" "" [ comp "B1" None ]
    let pool = [ plain "A1"; plain "B1"; plain "H"; plain "HA"; plain "O" ]
    let apps, graphs =
        Index.attribute [ partitioned a []; partitioned b [] ] [ ownGraph "A" []; ownGraph "B" [] ] pool [ edge "A1" "HA"; edge "A1" "H"; edge "B1" "H" ]
    Index.ofGraph (Graph.ofApps Detail.Members apps) graphs
