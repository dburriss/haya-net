# Golden cases for code metrics (ADR038)

The one source of truth for the numbers both analysers must give. The C# tests (`MetricsTests.fs`) and the TypeScript tests
(`analyser/metrics.test.ts`) each carry these cases, written once in each language with the same layout, so that `Loc` and
`Lloc` agree too. Expected values are hand counted. If a case here changes, change both tests.

Columns: `loc lloc cc cogc methods maxCc maxCogC`. The measured type is the class or interface named `A` (or `I`).
Layout rule: opening braces on the same line as the declaration (as written below) in both languages.

## Cases in both languages

### c01 empty class
```csharp
class A {
}
```
```ts
class A {
}
```
`2 2 0 0 0 0 0`

### c02 blank and comment lines are not Lloc
```csharp
class A {
  // comment

  void M() {
    /* block
       comment */
    var x = 1;
  }
}
```
```ts
class A {
  // comment

  m() {
    /* block
       comment */
    const x = 1;
  }
}
```
`9 5 1 0 1 1 0`

### c03 if, else if, else
```csharp
class A {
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
```
```ts
class A {
  m(x: number) {
    if (x > 0) {
      x++;
    } else if (x < 0) {
      x--;
    } else {
      x = 0;
    }
  }
}
```
`11 11 3 3 1 3 3` (cc: 1 + if + else if. cogc: if, else if, else, none nested)

### c04 nesting raises cognitive, not cyclomatic
```csharp
class A {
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
```
```ts
class A {
  m(xs: number[]) {
    for (let x of xs) {
      if (x > 0) {
        while (x > 1) {
          x--;
        }
      }
    }
  }
}
```
`11 11 4 6 1 4 6` (cogc: loop 1, if 1+1, while 1+2)

### c05 switch counts once for cognitive, each case for cyclomatic
```csharp
class A {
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
```
```ts
class A {
  m(x: number): string {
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
```
`12 12 3 1 1 3 1`

### c06 runs of like logical operators
```csharp
class A {
  bool M(bool a, bool b, bool c) {
    return a && b && c || a;
  }
}
```
```ts
class A {
  m(a: boolean, b: boolean, c: boolean): boolean {
    return a && b && c || a;
  }
}
```
`5 5 4 2 1 4 2` (cc: 1 + three operators. cogc: the `&&` run 1, the `||` 1)

### c07 ternary counts in both; `??` counts for cyclomatic only
```csharp
class A {
  string M(string s, bool f) {
    return f ? (s ?? "x") : "y";
  }
}
```
```ts
class A {
  m(s: string | undefined, f: boolean): string {
    return f ? (s ?? "x") : "y";
  }
}
```
`5 5 3 1 1 3 1`

### c08 a lambda folds into its member and raises nesting
```csharp
class A {
  int M(int[] xs) {
    return xs.Select(x => x > 0 ? 1 : 0).Sum();
  }
}
```
```ts
class A {
  m(xs: number[]): number {
    return xs.map((x) => (x > 0 ? 1 : 0)).reduce((a, b) => a + b, 0);
  }
}
```
`5 5 2 2 1 2 2` (one member; ternary in the lambda: 1 + nesting 1)

### c09 catch
```csharp
class A {
  void M() {
    try {
      Run();
    } catch (Exception e) {
      Log(e);
    }
  }
}
```
```ts
class A {
  m() {
    try {
      run();
    } catch (e) {
      log(e);
    }
  }
}
```
`9 9 2 1 1 2 1`

### c10 two members: sums and maxima
```csharp
class A {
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
```
```ts
class A {
  p(a: boolean) {
    if (a) {
      run();
    }
  }
  q(a: boolean, b: boolean) {
    if (a) {
      if (b) {
        run();
      }
    }
  }
}
```
`14 14 5 4 2 3 3` (P: cc 2 cogc 1. Q: cc 3 cogc 1 + 2)

### c11 constructor and an accessor with a body; a field and an auto property add no member
```csharp
class A {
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
```
```ts
class A {
  n: number;
  p: number = 0;
  constructor(n: number) {
    if (n < 0) {
      n = 0;
    }
    this.n = n;
  }
  get v(): number { return this.n; }
}
```
`11 11 3 1 2 2 1`

### c12 interface: lines, no members measured
```csharp
interface I {
  void M();
}
```
```ts
interface I {
  m(): void;
}
```
`3 3 0 0 0 0 0`

### c13 loops: for and do
```csharp
class A {
  void M(int n) {
    for (int i = 0; i < n; i++) {
      Run();
    }
    do {
      n--;
    } while (n > 0);
  }
}
```
```ts
class A {
  m(n: number) {
    for (let i = 0; i < n; i++) {
      run();
    }
    do {
      n--;
    } while (n > 0);
  }
}
```
`10 10 3 2 1 3 2`

### c14 `?.` is not counted; `??` is (cyclomatic only)
```csharp
class A {
  int M(string s) {
    return s?.Length ?? 0;
  }
}
```
```ts
class A {
  m(s?: string): number {
    return s?.length ?? 0;
  }
}
```
`5 5 2 0 1 2 0`

## C# only

### c15 switch expression: arms count, the discard arm does not
```csharp
class A {
  string M(int x) {
    return x switch {
      1 => "a",
      2 => "b",
      _ => "c"
    };
  }
}
```
`9 9 3 1 1 3 1`

### c16 a nested unannotated type folds into its owner
```csharp
class A {
  class N {
    void M(bool a) {
      if (a) {
        Run();
      }
    }
  }
}
```
`9 9 2 1 1 2 1`

### c17 a partial class sums its parts (two files)
File 1:
```csharp
partial class A {
  void P(bool a) {
    if (a) {
      Run();
    }
  }
}
```
File 2:
```csharp
partial class A {
  void Q() {
  }
}
```
`11 11 3 1 2 2 1` (7 + 4 lines; P: cc 2 cogc 1. Q: cc 1)

### c18 a nested annotated type is its own entity and is left out of its owner
```csharp
class A {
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
```
The nested annotated type, with its attribute line, is excluded from its owner's `Loc` and `Lloc` as well as its members, so
nothing is counted twice: the 15 lines are 7 for `A` (lines 1 to 6 and 15) and 8 for `N` (lines 7 to 14).
`A`: `7 7 2 1 1 2 1`. `N`: `8 8 2 1 1 2 1`.

## TypeScript only

### t01 a decorated class: the decorator line is part of the span
```ts
@Responsibility("x")
class A {
  m(a: boolean) {
    if (a) {
      run();
    }
  }
}
```
`8 8 2 1 1 2 1`

### t02 an arrow function in a property is an initialiser, not a member
```ts
class A {
  f = (a: boolean) => {
    if (a) {
      run();
    }
  };
}
```
`7 7 0 0 0 0 0` (field initialisers are not measured, like C#)
