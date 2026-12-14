/// The C# half of the golden cases of ADR038 (tests/Haya.Core.Tests/metrics-cases.md): the hand-counted numbers for
/// `Loc Lloc Cc CogC Methods MaxCc MaxCogC`. The analysis is syntactic, so the snippets need not compile.
module MetricsTests

open Haya.Core.Analysis
open Haya.Roslyn
open InMemoryAnalysis
open Microsoft.CodeAnalysis
open Microsoft.CodeAnalysis.Text
open Xunit

/// The platform references without the test frameworks the test host itself uses: a project that references one is a test project.
let private references =
    platformReferences
    |> List.filter (fun r ->
        let name = System.IO.Path.GetFileNameWithoutExtension(r.Display)
        not (name.StartsWith "xunit" || name.StartsWith "nunit" || name.StartsWith "MSTest" || name.StartsWith "Microsoft.VisualStudio.TestPlatform"))

/// Analyse projects `(name, [(file, source)])` with only the metrics switched on; the nodes of the type graph by type name.
let private analyse (projects: (string * (string * string) list) list) =
    let workspace = new AdhocWorkspace()
    let solution =
        projects
        |> List.fold (fun (solution: Solution) (assemblyName, files) ->
            let projectId = ProjectId.CreateNewId()
            let info =
                ProjectInfo.Create(projectId, VersionStamp.Create(), assemblyName, assemblyName, LanguageNames.CSharp)
                    .WithMetadataReferences(references @ [ hayaReference ])
            files
            |> List.fold (fun (s: Solution) (file, source) ->
                s.AddDocument(
                    DocumentInfo.Create(
                        DocumentId.CreateNewId projectId, file, null, SourceCodeKind.Regular,
                        TextLoader.From(TextAndVersion.Create(SourceText.From("using Haya; " + source), VersionStamp.Create())),
                        filePath = $"/virtual/{assemblyName}/{file}"))) (solution.AddProject info)) workspace.CurrentSolution
    let analysis =
        Descriptors.getAnalysisWithOptions { Members = false; TypeGraph = false; Metrics = true } Roslyn.ReferenceOptions.none "/virtual" Descriptors.attributeNames solution
        |> Async.AwaitTask |> Async.RunSynchronously
    let nodes, edges = analysis.TypeGraph.Value
    nodes, edges

let private measure (projects: (string * (string * string) list) list) =
    let nodes, _ = analyse projects
    fun (name: string) -> nodes |> List.filter (fun (n: TypeNode) -> n.Name = name)

let private expect (name: string) (loc, lloc, cc, cogc, methods, maxCc, maxCogC) (found: TypeNode list) =
    match found with
    | [ node ] ->
        let expected : CodeMetrics = { Loc = loc; Lloc = lloc; Cc = cc; CogC = cogc; Methods = methods; MaxCc = maxCc; MaxCogC = maxCogC }
        Assert.Equal(Some expected, node.Metrics)
    | other -> failwith $"expected one node named {name}, found {other.Length}"

module Cases =

    [<Fact>]
    let ``c01 empty class`` () =
        let source = """class A {
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (2, 2, 0, 0, 0, 0, 0) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c02 blank and comment lines are not Lloc`` () =
        let source = """class A {
  // comment

  void M() {
    /* block
       comment */
    var x = 1;
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (9, 5, 1, 0, 1, 1, 0) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c03 if, else if, else`` () =
        let source = """class A {
  void M(int x) {
    if (x > 0) {
      x++;
    } else if (x < 0) {
      x--;
    } else {
      x = 0;
    }
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (11, 11, 3, 3, 1, 3, 3) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c04 nesting raises cognitive, not cyclomatic`` () =
        let source = """class A {
  void M(int[] xs) {
    foreach (var x in xs) {
      if (x > 0) {
        while (x > 1) {
          x--;
        }
      }
    }
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (11, 11, 4, 6, 1, 4, 6) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c05 switch counts once for cognitive, each case for cyclomatic`` () =
        let source = """class A {
  string M(int x) {
    switch (x) {
      case 1:
        return "a";
      case 2:
        return "b";
      default:
        return "c";
    }
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (12, 12, 3, 1, 1, 3, 1) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c06 runs of like logical operators`` () =
        let source = """class A {
  bool M(bool a, bool b, bool c) {
    return a && b && c || a;
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (5, 5, 4, 2, 1, 4, 2) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c07 ternary counts in both; `??` counts for cyclomatic only`` () =
        let source = """class A {
  string M(string s, bool f) {
    return f ? (s ?? "x") : "y";
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (5, 5, 3, 1, 1, 3, 1) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c08 a lambda folds into its member and raises nesting`` () =
        let source = """class A {
  int M(int[] xs) {
    return xs.Select(x => x > 0 ? 1 : 0).Sum();
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (5, 5, 2, 2, 1, 2, 2) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c09 catch`` () =
        let source = """class A {
  void M() {
    try {
      Run();
    } catch (Exception e) {
      Log(e);
    }
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (9, 9, 2, 1, 1, 2, 1) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c10 two members: sums and maxima`` () =
        let source = """class A {
  void P(bool a) {
    if (a) {
      Run();
    }
  }
  void Q(bool a, bool b) {
    if (a) {
      if (b) {
        Run();
      }
    }
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (14, 14, 5, 4, 2, 3, 3) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c11 constructor and an accessor with a body; a field and an auto property add no member`` () =
        let source = """class A {
  int _n;
  int P { get; set; }
  A(int n) {
    if (n < 0) {
      n = 0;
    }
    _n = n;
  }
  int N { get { return _n; } }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (11, 11, 3, 1, 2, 2, 1) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c12 interface: lines, no members measured`` () =
        let source = """interface I {
  void M();
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (3, 3, 0, 0, 0, 0, 0) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c13 loops: for and do`` () =
        let source = """class A {
  void M(int n) {
    for (int i = 0; i < n; i++) {
      Run();
    }
    do {
      n--;
    } while (n > 0);
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (10, 10, 3, 2, 1, 3, 2) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c14 `?.` is not counted; `??` is (cyclomatic only)`` () =
        let source = """class A {
  int M(string s) {
    return s?.Length ?? 0;
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (5, 5, 2, 0, 1, 2, 0) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c15 switch expression: arms count, the discard arm does not`` () =
        let source = """class A {
  string M(int x) {
    return x switch {
      1 => "a",
      2 => "b",
      _ => "c"
    };
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (9, 9, 3, 1, 1, 3, 1) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c16 a nested unannotated type folds into its owner`` () =
        let source = """class A {
  class N {
    void M(bool a) {
      if (a) {
        Run();
      }
    }
  }
}
"""
        let name = if source.StartsWith "interface" then "I" else "A"
        expect name (9, 9, 2, 1, 1, 2, 1) (measure [ "Test", [ "A.cs", source ] ] name)

    [<Fact>]
    let ``c17 a partial class sums its parts (two files)`` () =
        let part1 = """partial class A {
  void P(bool a) {
    if (a) {
      Run();
    }
  }
}
"""
        let part2 = """partial class A {
  void Q() {
  }
}
"""
        expect "A" (11, 11, 3, 1, 2, 2, 1) (measure [ "Test", [ "A1.cs", part1; "A2.cs", part2 ] ] "A")

    [<Fact>]
    let ``c18 a nested annotated type is its own entity and is left out of its owner`` () =
        let source = """class A {
  void M(bool a) {
    if (a) {
      Run();
    }
  }
  [Responsibility("n")]
  class N {
    void K(bool a) {
      if (a) {
        Run();
      }
    }
  }
}
"""
        let result = measure [ "Test", [ "A.cs", source ] ]
        expect "A" (7, 7, 2, 1, 1, 2, 1) (result "A")
        expect "N" (8, 8, 2, 1, 1, 2, 1) (result "N")

    [<Fact>]
    let ``a project named X.Tests is not measured`` () =
        let source = "class A { void M(bool a) { if (a) { Run(); } } }"
        let found = measure [ "Shop.Tests", [ "A.cs", source ] ] "A"
        Assert.Equal(1, found.Length)
        Assert.Equal(None, found.Head.Metrics)
        for name in [ "Shop.Test"; "Shop.UnitTests" ] do
            Assert.Equal(None, (measure [ name, [ "A.cs", source ] ] "A").Head.Metrics)

    [<Fact>]
    let ``a project that references a test framework is not measured`` () =
        let framework = compileLibrary "xunit.core" false "namespace Xunit { public class FactAttribute : System.Attribute { } }"
        let workspace = new AdhocWorkspace()
        let projectId = ProjectId.CreateNewId()
        let info =
            ProjectInfo.Create(projectId, VersionStamp.Create(), "Shop.Checks", "Shop.Checks", LanguageNames.CSharp)
                .WithMetadataReferences(references @ [ hayaReference; framework ])
        let solution =
            workspace.CurrentSolution.AddProject(info).AddDocument(
                DocumentInfo.Create(
                    DocumentId.CreateNewId projectId, "A.cs", null, SourceCodeKind.Regular,
                    TextLoader.From(TextAndVersion.Create(SourceText.From "class A { void M() { } }", VersionStamp.Create())),
                    filePath = "/virtual/A.cs"))
        let analysis =
            Descriptors.getAnalysisWithOptions { Members = false; TypeGraph = false; Metrics = true } Roslyn.ReferenceOptions.none "/virtual" Descriptors.attributeNames solution
            |> Async.AwaitTask |> Async.RunSynchronously
        let nodes, _ = analysis.TypeGraph.Value
        Assert.Equal(None, (nodes |> List.find (fun (n: TypeNode) -> n.Name = "A")).Metrics)

    [<Fact>]
    let ``without the Metrics switch no type is measured`` () =
        let analysis =
            Descriptors.getAnalysisWithOptions { Members = false; TypeGraph = true; Metrics = false } Roslyn.ReferenceOptions.none "/virtual" Descriptors.attributeNames
                (let ws = new AdhocWorkspace()
                 let pid = ProjectId.CreateNewId()
                 ws.CurrentSolution
                   .AddProject(ProjectInfo.Create(pid, VersionStamp.Create(), "Shop", "Shop", LanguageNames.CSharp).WithMetadataReferences(references @ [ hayaReference ]))
                   .AddDocument(DocumentId.CreateNewId pid, "A.cs", SourceText.From "class A { }", filePath = "/virtual/A.cs"))
            |> Async.AwaitTask |> Async.RunSynchronously
        let nodes, _ = analysis.TypeGraph.Value
        Assert.All(nodes, fun n -> Assert.Equal(None, n.Metrics))
