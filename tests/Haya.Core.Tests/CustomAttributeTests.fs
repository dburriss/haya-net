module CustomAttributeTests

#nowarn "44"

open System
open System.IO
open Haya
open Haya.Core.Analysis
open Haya.Roslyn
open InMemoryAnalysis
open Microsoft.CodeAnalysis
open Microsoft.CodeAnalysis.CSharp
open Microsoft.CodeAnalysis.Text
open Xunit

// Custom attributes derive from a Haya attribute and bake in defaults with the matching `*Defaults` attribute.
// These tests compile small C# snippets in memory, so no MSBuild is needed.

let private compiled (assemblyName: string) (source: string) = compileLibrary assemblyName true source

/// Analyse `source` as the only document of a C# project that has the given extra references.
let private analyse (extraReferences: MetadataReference list) (source: string) : Descriptor list =
    (analyseWith Roslyn.ReferenceOptions.none extraReferences source).Descriptors

let private collaborators ds = ds |> Descriptor.collaborators
let private responsibilities ds = ds |> Descriptor.responsibilities
let private apps ds = ds |> Descriptor.apps

let private customCollaborator = """
using Haya;
[CollaboratorDefaults(Name = "Payments", Protocol = "gRPC", System = "Acme", Direction = Direction.Upstream, Relationship = Relationship.External)]
public class CallsPaymentsAttribute : CollaboratorAttribute { }
"""

let private usage = """
[CallsPayments(DataDescription = "charge")]
public class OrderService { }
"""

[<Fact>]
let ``A custom collaborator attribute applies its defaults`` () =
    let c = analyse [] (customCollaborator + usage) |> collaborators |> List.exactlyOne
    Assert.Equal("Payments", c.Name)
    Assert.Equal("gRPC", c.Protocol)
    Assert.Equal("Acme", c.System)
    Assert.Equal(Direction.Upstream, c.Direction)
    Assert.Equal(Relationship.External, c.Relationship)
    Assert.Equal("charge", c.DataDescription)
    Assert.Equal("OrderService", c.ComponentName)

let private overrideUsage = """
[CallsPayments(Name = "Refunds", Direction = Direction.Downstream)]
public class RefundService { }
"""

[<Fact>]
let ``Arguments at the usage site override the defaults`` () =
    let c = analyse [] (customCollaborator + overrideUsage) |> collaborators |> List.exactlyOne
    Assert.Equal("Refunds", c.Name)
    Assert.Equal(Direction.Downstream, c.Direction)
    Assert.Equal("gRPC", c.Protocol)

[<Fact>]
let ``A custom attribute class is not reported as an annotation itself`` () =
    Assert.Empty(analyse [] customCollaborator)

let private noDefaults = """
using Haya;
public class CallsAnythingAttribute : CollaboratorAttribute { }
[CallsAnything(Name = "Thing")]
public class Client { }
"""

[<Fact>]
let ``A custom attribute without defaults is found and behaves like the base attribute`` () =
    let c = analyse [] noDefaults |> collaborators |> List.exactlyOne
    Assert.Equal("Thing", c.Name)
    Assert.Equal("Client", c.ComponentName)

let private chained = """
using Haya;
[CollaboratorDefaults(Name = "Base", Protocol = "AMQP", System = "Acme")]
public class BaseCallsAttribute : CollaboratorAttribute { }
[CollaboratorDefaults(Name = "Derived")]
public class DerivedCallsAttribute : BaseCallsAttribute { }
[DerivedCalls]
public class Client { }
"""

[<Fact>]
let ``Defaults are inherited down a chain of custom attributes and derived classes override`` () =
    let c = analyse [] chained |> collaborators |> List.exactlyOne
    Assert.Equal("Derived", c.Name)
    Assert.Equal("AMQP", c.Protocol)
    Assert.Equal("Acme", c.System)

let private customPerson = """
using Haya;
[CollaboratorDefaults(Name = "Customer", Kind = AppKind.Agent, Relationship = Relationship.External, Direction = Direction.Upstream)]
public class UsedByCustomerAttribute : CollaboratorAttribute { }
[UsedByCustomer(DataDescription = "pays")]
public class Checkout { }
[Collaborator(Name = "Support", Kind = AppKind.MobileApp)]
public class Console { }
[Collaborator(Name = "Db")]
public class Repo { }
"""

[<Fact>]
let ``A collaborator's Kind is read from the attribute and from custom attribute defaults`` () =
    let cs = analyse [] customPerson |> collaborators
    let kindOf name = (cs |> List.find (fun c -> c.Name = name)).Kind
    Assert.Equal(AppKind.Agent, kindOf "Customer") // from the defaults
    Assert.Equal(AppKind.MobileApp, kindOf "Support")  // written at the usage site
    Assert.Equal(AppKind.Unspecified, kindOf "Db")  // unset
    Assert.Equal(Relationship.External, (cs |> List.find (fun c -> c.Name = "Customer")).Relationship)

let private customResponsibility = """
using Haya;
[ResponsibilityDefaults(Description = "Place orders")]
public class UseCaseAttribute : ResponsibilityAttribute { }
[UseCase]
public class OrderService { }
"""

[<Fact>]
let ``A custom responsibility attribute applies its defaults`` () =
    let r = analyse [] customResponsibility |> responsibilities |> List.exactlyOne
    Assert.Equal("Place orders", r.Description)
    Assert.Equal("OrderService", r.ComponentName)

let private customApp = """
using Haya;
[assembly: AcmeApp(Name = "Shop")]
[AppDefaults(Owner = "Acme Team", System = "Acme", Kind = AppKind.Api, Technology = ".NET 10")]
public class AcmeAppAttribute : AppAttribute { }
"""

[<Fact>]
let ``A custom app attribute applies its defaults at assembly level`` () =
    let m = analyse [] customApp |> apps |> List.exactlyOne
    Assert.Equal("Shop", m.Name)
    Assert.Equal("Acme Team", m.Owner)
    Assert.Equal("Acme", m.System)
    Assert.Equal(AppKind.Api, m.Kind)
    Assert.Equal(".NET 10", m.Tech)

// `Meta` is deprecated (ADR027): it is still read, as an `App` declared on the assembly, with `AppName` for `Name`.
let private deprecatedMeta = """
#pragma warning disable CS0618
using Haya;
[assembly: Meta(AppName = "Shop", Owner = "Acme Team", System = "Acme", Kind = AppKind.Api, Technology = ".NET 10", Lifecycle = "production", Tier = "1")]
"""

let private currentApp = """
using Haya;
[assembly: App(Name = "Shop", Owner = "Acme Team", System = "Acme", Kind = AppKind.Api, Technology = ".NET 10", Lifecycle = "production", Tier = "1")]
"""

[<Fact>]
let ``The deprecated Meta gives the same app as App`` () =
    let old = analyse [] deprecatedMeta |> apps |> List.exactlyOne
    let current = analyse [] currentApp |> apps |> List.exactlyOne
    Assert.Equal(current, old)
    Assert.Equal("Shop", old.Name)

let private deprecatedCustomMeta = """
#pragma warning disable CS0618
using Haya;
[assembly: AcmeMeta(AppName = "Shop")]
[MetaDefaults(Owner = "Acme Team", System = "Acme", Technology = ".NET 10")]
public class AcmeMetaAttribute : MetaAttribute { }
"""

[<Fact>]
let ``An attribute derived from the deprecated Meta still applies its MetaDefaults`` () =
    let m = analyse [] deprecatedCustomMeta |> apps |> List.exactlyOne
    Assert.Equal("Shop", m.Name)
    Assert.Equal("Acme Team", m.Owner)
    Assert.Equal(".NET 10", m.Tech)

[<Fact>]
let ``Marking Meta obsolete is visible to the compiler`` () =
    let obsolete (t: Type) = t.GetCustomAttributes(typeof<ObsoleteAttribute>, false) |> Array.isEmpty |> not
    Assert.True(obsolete typeof<MetaAttribute>)
    Assert.True(obsolete typeof<MetaDefaultsAttribute>)
    Assert.False(obsolete typeof<AppAttribute>)

[<Fact>]
let ``A custom attribute from a compiled reference applies its defaults`` () =
    let library = compiled "Acme.HayaAttributes" customCollaborator
    let c = analyse [ library ] usage |> collaborators |> List.exactlyOne
    Assert.Equal("Payments", c.Name)
    Assert.Equal("gRPC", c.Protocol)
    Assert.Equal("charge", c.DataDescription)

// ADR029: `Tags` is an array argument, which Roslyn reads apart from the single-valued ones.

[<Fact>]
let ``Tags are read from every attribute, normalised, and a usage site replaces the defaults`` () =
    let source = """
using Haya;
[ResponsibilityDefaults(Tags = new[] { "baked", "Shared" })]
public class SharesAttribute : ResponsibilityAttribute { }

[Shares(Description = "default tags")]
public class A { }

[Shares(Description = "own tags", Tags = new[] { " PCI ", "card", "pci" })]
public class B { }

[Responsibility(Description = "none")]
[Important(Description = "why", Tags = new[] { "legacy" })]
[Collaborator(Name = "Db", Tags = new[] { "storage" })]
[User("Customer", Tags = new[] { "web" })]
public class C { }

[App(Name = "Shop", Tags = new[] { "payments" })]
public class ShopApp { }
"""
    let ds = analyse [] source
    let tagsOf cls = ds |> responsibilities |> List.find (fun r -> r.ComponentName = cls) |> (_.Tags)
    Assert.Equal<string list>([ "baked"; "shared" ], tagsOf "A")
    Assert.Equal<string list>([ "card"; "pci" ], tagsOf "B")
    Assert.Empty(tagsOf "C")
    Assert.Equal<string list>([ "legacy" ], (ds |> Descriptor.importants |> List.exactlyOne).Tags)
    Assert.Equal<string list list>([ [ "storage" ]; [ "web" ] ], ds |> collaborators |> List.map (_.Tags) |> List.sort)
    Assert.Equal<string list>([ "payments" ], (ds |> apps |> List.exactlyOne).Tags)

// ADR045: `Responsibilities` is an array argument too, kept as written, and a usage site replaces the defaults.
[<Fact>]
let ``Responsibilities are read from Collaborator, User and Important, and a usage site replaces the defaults`` () =
    let ds =
        analyse [] """
using Haya;
[CollaboratorDefaults(Name = "Db", Responsibilities = new[] { "Stores" })]
public class CallsDbAttribute : CollaboratorAttribute { }
[UserDefaults(Name = "Shopper", Responsibilities = new[] { "Stores" })]
public class ShopperAttribute : UserAttribute { public ShopperAttribute() : base("") { } }
[ImportantDefaults(Responsibilities = new[] { "Stores" })]
public class CoreAttribute : ImportantAttribute { }
[CallsDb]
[Shopper]
[Core(Description = "default")]
public class A { }
[CallsDb(Responsibilities = new[] { "Bills" })]
[Shopper(Responsibilities = new string[0])]
[Core(Description = "own", Responsibilities = new[] { "Bills", "Takes orders" })]
public class B { }
[Collaborator(Name = "Plain", Responsibilities = new[] { "Takes orders" })]
[User("Customer", Responsibilities = new[] { "Bills" })]
public class C { }
"""
    let cs = ds |> collaborators
    let rsOf cls name = (cs |> List.find (fun c -> c.ComponentName = cls && c.Name = name)).Responsibilities
    Assert.Equal<string list>([ "Stores" ], rsOf "A" "Db")
    Assert.Equal<string list>([ "Stores" ], rsOf "A" "Shopper")
    Assert.Equal<string list>([ "Bills" ], rsOf "B" "Db")
    Assert.Empty(rsOf "B" "Shopper")
    Assert.Equal<string list>([ "Takes orders" ], rsOf "C" "Plain")
    Assert.Equal<string list>([ "Bills" ], rsOf "C" "Customer")
    let importants = ds |> Descriptor.importants
    Assert.Equal<string list>([ "Stores" ], (importants |> List.find (fun i -> i.ComponentName = "A")).Responsibilities)
    Assert.Equal<string list>([ "Bills"; "Takes orders" ], (importants |> List.find (fun i -> i.ComponentName = "B")).Responsibilities)
