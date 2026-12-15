module DiagramPunctuationTests

// Punctuation in names and descriptions must not break the Mermaid C4 diagrams: ids are plain, every text is a quoted
// string and a double quote inside a text is escaped.

open System.Text.RegularExpressions
open Haya.Core
open Haya.Core.Analysis
open Xunit

let private nasty = "Orders, Inc. (EU) says \"hi\": a; b #1"

let private collaborator system name direction : CollaboratorDescriptor =
    { Direction = direction; Interaction = Interaction.Unspecified; Tech = nasty; Protocol = nasty; DataDescription = nasty; Description = nasty
      Name = name; System = system; Relationship = Relationship.External; ComponentName = "Home"; ComponentSource = "Home.cs"
      Repository = ""; Owner = ""; Kind = AppKind.Unspecified; User = false; App = ""; Tags = []; Responsibilities = [] }

let private apps : App list =
    let user = { collaborator "" "Big, Bad \"User\"" Direction.Upstream with User = true; Kind = AppKind.Person }
    [ { Info = Some { Name = nasty; Description = nasty; System = "Shop, (Main)"; Repository = ""; Owner = "Team"; Tech = nasty
                      Kind = AppKind.Api; Lifecycle = ""; Tier = ""; Tags = [] }
        Language = Language.Unknown
        Components = []
        Responsibilities = []
        Importants = []
        Collaborators = [ user; collaborator "Pay, ment (ext)" "Gateway: \"X\"" Direction.Downstream ] ; Metrics = None; Shared = None; Systems = [] } ]


/// A line with its quoted strings removed: what is left is ids and punctuation of the syntax only.
let private skeleton (line: string) = Regex.Replace(line, "\"[^\"]*\"", "\"\"")

[<Theory>]
[<InlineData(0)>]
[<InlineData(1)>]
[<InlineData(2)>]
let ``Punctuation in names and descriptions leaves every element well formed`` (level: int) =
    let diagram =
        match level with
        | 0 -> Diagram.sprintMermaidC4L1 apps
        | 1 -> Diagram.sprintMermaidC4L2 apps
        | _ -> Diagram.sprintMermaidC4L3 Detail.Components apps
    let elements = diagram.Split('\n') |> Array.map (fun l -> l.Trim()) |> Array.filter (fun l -> Regex.IsMatch(l, @"^[A-Z][A-Za-z_]*\("))
    Assert.NotEmpty elements
    for line in elements do
        // element name, then arguments that are an id or a quoted string, optionally followed by the boundary brace
        let ok = Regex.IsMatch(skeleton line, @"^[A-Za-z_]+\(([a-z0-9_]+|""""|Enterprise)(, ([a-z0-9_]+|""""|Enterprise))*\)( \{)?$")
        Assert.True(ok, $"malformed: {line}")

[<Theory>]
[<InlineData(2)>] // Owned
[<InlineData(3)>] // Internal
[<InlineData(4)>] // External
let ``The system context draws every system that a relationship names, whatever its relationship`` (relationship: int) =
    let other = { collaborator "Vanessa" "Erp" Direction.Upstream with Relationship = enum<Relationship> relationship }
    let app = { apps.Head with Collaborators = [ other ] }
    let diagram = Diagram.sprintMermaidC4L1 [ app ]
    let declared = Regex.Matches(diagram, @"^\s*System(_Ext)?\((\w+),", RegexOptions.Multiline) |> Seq.map (fun m -> m.Groups[2].Value) |> Seq.toList
    let related = Regex.Matches(diagram, @"^Rel\((\w+), (\w+),", RegexOptions.Multiline) |> Seq.collect (fun m -> [ m.Groups[1].Value; m.Groups[2].Value ]) |> Seq.distinct |> Seq.toList
    Assert.NotEmpty related
    for id in related do Assert.True(List.contains id declared, $"{id} is related but not declared:\n{diagram}")
    Assert.Equal<string list>(declared |> List.distinct, declared)
