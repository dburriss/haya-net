namespace Haya

open System

/// The direction of the data flow or dependency
type Direction =
    /// The data flows from the collaborator to this system/application/component
    Upstream = 1
    /// The data flows from the component to the collaborator
    | Downstream = 2

/// What a collaboration is, beyond who calls whom. `Unspecified` is an ordinary call (`Direction` says who calls whom).
/// `Publishes` and `Consumes` are for a link to a queue, broker, topic, application or system that carries events: they
/// imply the direction and are what `haya app impact --through-events` follows.
type Interaction =
    /// An ordinary call or dependency: `Direction` says who calls whom
    Unspecified = 0
    /// This component publishes events to the collaborator. Implies `Direction.Downstream`.
    | Publishes = 1
    /// This component consumes events from the collaborator. Implies `Direction.Upstream`.
    | Consumes = 2

/// The type of relationship between the team and the application or system
type Relationship = Owned = 1 | Shared = 2 | Internal = 3 | External = 4

/// What kind of application this is. Used to pick the shape of the application in diagrams.
/// On a `User` it says what kind of user it is: `Person` (the default), `Agent` or `MobileApp`.
type AppKind =
    /// Not specified: shown as a generic application
    Unspecified = 0
    /// A backend service
    | Service = 1
    /// A web application or single page app that users interact with
    | WebApp = 2
    /// An API that other applications call
    | Api = 3
    /// A background worker or job that does not serve requests
    | Worker = 4
    /// A data store
    | Database = 5
    /// A message queue or broker
    | Queue = 6
    /// A person who uses the application. The default kind of a `User`: a person has no application of its own, so it is
    /// named with `Name` and does not belong to a system.
    | Person = 7
    /// An AI agent. As a `User` it is an agent that calls the application; as an app it is an agent you build.
    | Agent = 8
    /// A mobile app. As a `User` it is a client of the application with no system of its own; as an app it is one you build.
    | MobileApp = 9

/// The responsibility, usecase, or feature of the component
[<AttributeUsage(AttributeTargets.Class ||| AttributeTargets.Struct, AllowMultiple = true)>]
type ResponsibilityAttribute() =
    inherit Attribute()
    /// A description of the responsibility, usecase, or feature
    member val Description = "" with get,set
    /// Free-form labels, e.g. `Tags = [| "pci"; "payments" |]`. Lowercased and sorted; searchable in the html explorer.
    member val Tags : string[] = [||] with get,set
    /// The name of the application this belongs to. Only needed in a project that declares several applications:
    /// otherwise it belongs to the application of its own project.
    member val App = "" with get,set

/// Marks a class as an important component: it shows up in the explorer, the component diagram and the CRC, with a short reason,
/// without having to describe a responsibility or collaborator.
[<AttributeUsage(AttributeTargets.Class ||| AttributeTargets.Struct, AllowMultiple = false)>]
type ImportantAttribute() =
    inherit Attribute()
    /// A short description of why this component is important
    member val Description = "" with get,set
    /// Free-form labels, e.g. `Tags = [| "pci"; "payments" |]`. Lowercased and sorted; searchable in the html explorer.
    member val Tags : string[] = [||] with get,set
    /// Names the responsibilities this noteworthy component matters for. Matched by text, trimmed and case-insensitive; a name no app has gives a warning.
    member val Responsibilities : string[] = [||] with get,set
    /// The name of the application this belongs to. Only needed in a project that declares several applications:
    /// otherwise it belongs to the application of its own project.
    member val App = "" with get,set

/// The collaborator, system, or application that the component interacts with.
[<AttributeUsage(AttributeTargets.Class ||| AttributeTargets.Struct, AllowMultiple = true)>]
type CollaboratorAttribute() =
    inherit Attribute()
    /// The direction of the data flow or dependency
    member val Direction = Direction.Downstream with get,set
    /// Whether this publishes events to the collaborator or consumes events from it. `Publishes` implies `Direction.Downstream`
    /// and `Consumes` implies `Direction.Upstream` (a contradicting `Direction` is an error); `Unspecified` is an ordinary call.
    /// `haya app impact --through-events` follows publishers to consumers of the same collaborator. Not for a `User`.
    member val Interaction = Interaction.Unspecified with get,set
    /// Then technology used by the collaborator
    member val Technology = "" with get,set
    /// The technology or protocol used to communicate with the collaborator
    member val Protocol = "HTTPS" with get,set
    /// A description of the data or dependency flowing between the component and the collaborator
    member val DataDescription = "" with get,set
    /// A description of the collaborator, system, or application
    member val Description = "" with get,set
    /// The name of the application being interacted with
    member val Name = "" with get,set
    /// The name of the system being interacted with
    member val System = "" with get,set
    /// The type of relationship between the team and the application or system
    member val Relationship = Relationship.Internal with get,set
    /// The slug of the VCS repository for the collaborator
    member val Repository = "" with get,set
    /// The owner of the system or application
    member val Owner = "" with get,set
    /// What the collaborator is. For a user, declare it with `User`: `Kind = AppKind.Person` on a `Collaborator` is an error.
    member val Kind = AppKind.Unspecified with get,set
    /// Free-form labels, e.g. `Tags = [| "pci"; "payments" |]`. Lowercased and sorted; searchable in the html explorer.
    member val Tags : string[] = [||] with get,set
    /// Names responsibilities of the called application that this call uses (downstream), or responsibilities of this application that the call serves (upstream). Matched by text, trimmed and case-insensitive; a name no app has gives a warning.
    member val Responsibilities : string[] = [||] with get,set
    /// The name of the application this belongs to. Only needed in a project that declares several applications:
    /// otherwise it belongs to the application of its own project.
    member val App = "" with get,set

/// A user of the application: whoever or whatever uses it. A collaborator preset (ADR027): `Name` is required, `Kind` is
/// `AppKind.Person` unless told otherwise (`AppKind.Agent`, `AppKind.MobileApp`) and the direction is always upstream.
/// `Description` is who or what the user is, `DataDescription` the arrow (what the user sends or does).
/// `System`, `Direction` and `Interaction` have no meaning for a user (it only calls the application) and are rejected by the analyser. May be put on any class: on a
/// screen it says where the interaction happens, on the class that carries `[App]` it attaches to the application.
[<AttributeUsage(AttributeTargets.Class ||| AttributeTargets.Struct, AllowMultiple = true)>]
type UserAttribute(name: string) =
    inherit CollaboratorAttribute(Name = name, Kind = AppKind.Person, Direction = Direction.Upstream)
    new() = UserAttribute("")

/// Information about an application: who it is and what it is for. Put it on the application's entry point class, or on the
/// assembly of a project that has one application.
[<AttributeUsage(AttributeTargets.Assembly ||| AttributeTargets.Class)>]
type AppAttribute() =
    inherit Attribute()
    /// The name of this application
    member val Name = "" with get,set
    /// The team responsible for this application
    member val Owner = "" with get,set
    /// A description of this application
    member val Description = "" with get,set
    /// The system this application belongs to
    member val System = "" with get,set
    /// The slug of the VCS repository for this application
    member val Repository = "" with get,set
    /// The technology this application is built with, e.g. ".NET 10 / ASP.NET Core"
    member val Technology = "" with get,set
    /// What kind of application this is. Picks the shape in diagrams.
    member val Kind = AppKind.Unspecified with get,set
    /// The lifecycle stage of this application, e.g. "production" or "experimental"
    member val Lifecycle = "" with get,set
    /// The criticality tier of this application, e.g. "1"
    member val Tier = "" with get,set
    /// Free-form labels of this application, e.g. `Tags = [| "payments" |]`. Lowercased and sorted.
    member val Tags : string[] = [||] with get,set

/// Information about a system: the group of applications that make up a product or a domain (ADR041). An application names its
/// system with `[App(System = "Shop")]`, and this says what that system is. Put it on any class (the entry point of an application
/// is a good place) or on an assembly. Say it once: the first non-empty value of each property wins, and a different one elsewhere
/// is a warning. What it leaves empty can be given in the `systems` section of the configuration.
[<AttributeUsage(AttributeTargets.Assembly ||| AttributeTargets.Class ||| AttributeTargets.Struct, AllowMultiple = true)>]
type SystemAttribute(name: string) =
    inherit Attribute()
    /// The name of the system, as the applications name it with `System`
    member val Name = name with get,set
    /// What the system is for
    member val Description = "" with get,set
    /// The team responsible for the system
    member val Owner = "" with get,set
    /// The slug of the VCS repository of the system. An application of the system that names none has this one.
    member val Repository = "" with get,set
    new() = SystemAttribute("")

/// Information about this application or system.
/// Deprecated: use <see cref="AppAttribute"/>. It is read as an `App` declared on the assembly, with `AppName` for `Name`.
[<Obsolete("Use App")>]
[<AttributeUsage(AttributeTargets.Assembly)>]
type MetaAttribute() =
    inherit Attribute()
    /// The name of this application
    member val AppName = "" with get,set
    /// The team responsible for this application
    member val Owner = "" with get,set
    /// A description of this application
    member val Description = "" with get,set
    /// The system this application belongs to
    member val System = "" with get,set
    /// The slug of the VCS repository for this application
    member val Repository = "" with get,set
    /// The technology this application is built with, e.g. ".NET 10 / ASP.NET Core"
    member val Technology = "" with get,set
    /// What kind of application this is. Picks the shape in diagrams.
    member val Kind = AppKind.Unspecified with get,set
    /// The lifecycle stage of this application, e.g. "production" or "experimental"
    member val Lifecycle = "" with get,set
    /// The criticality tier of this application, e.g. "1"
    member val Tier = "" with get,set

// ---------------------------------------------------------------------------------------------------------------
// Defaults for custom attributes.
//
// To create your own attribute with some values baked in, derive from one of the attributes above and put the
// matching `*Defaults` attribute on it:
//
//     [CollaboratorDefaults(Name = "Payments", Protocol = "gRPC")]
//     public class CallsPaymentsAttribute : CollaboratorAttribute { }
//
// The Haya analyser reads the defaults from the attribute class and applies them underneath whatever is written at
// the usage site. They are separate types (not derived from the attributes above) so that the custom attribute
// class itself is not reported as a responsibility, collaborator, or app.
// ---------------------------------------------------------------------------------------------------------------

/// Default values for a custom attribute derived from <see cref="ResponsibilityAttribute"/>.
[<AttributeUsage(AttributeTargets.Class, Inherited = false)>]
type ResponsibilityDefaultsAttribute() =
    inherit Attribute()
    /// A description of the responsibility, usecase, or feature
    member val Description = "" with get,set
    /// Free-form labels (see the attribute this is the defaults of)
    member val Tags : string[] = [||] with get,set
    /// The name of the application this belongs to (only needed in a project that declares several)
    member val App = "" with get,set

/// Default values for a custom attribute derived from <see cref="ImportantAttribute"/>.
[<AttributeUsage(AttributeTargets.Class, Inherited = false)>]
type ImportantDefaultsAttribute() =
    inherit Attribute()
    /// A short description of why this component is important
    member val Description = "" with get,set
    /// Free-form labels (see the attribute this is the defaults of)
    member val Tags : string[] = [||] with get,set
    /// Names the responsibilities this noteworthy component matters for. Matched by text, trimmed and case-insensitive; a name no app has gives a warning.
    member val Responsibilities : string[] = [||] with get,set
    /// The name of the application this belongs to (only needed in a project that declares several)
    member val App = "" with get,set

/// Default values for a custom attribute derived from <see cref="CollaboratorAttribute"/>.
[<AttributeUsage(AttributeTargets.Class, Inherited = false)>]
type CollaboratorDefaultsAttribute() =
    inherit Attribute()
    /// The direction of the data flow or dependency
    member val Direction = Direction.Downstream with get,set
    /// Whether the collaborator is published to or consumed from (see <see cref="CollaboratorAttribute"/>)
    member val Interaction = Interaction.Unspecified with get,set
    /// Then technology used by the collaborator
    member val Technology = "" with get,set
    /// The technology or protocol used to communicate with the collaborator
    member val Protocol = "HTTPS" with get,set
    /// A description of the data or dependency flowing between the component and the collaborator
    member val DataDescription = "" with get,set
    /// A description of the collaborator, system, or application
    member val Description = "" with get,set
    /// The name of the application being interacted with
    member val Name = "" with get,set
    /// The name of the system being interacted with
    member val System = "" with get,set
    /// The type of relationship between the team and the application or system
    member val Relationship = Relationship.Internal with get,set
    /// The slug of the VCS repository for the collaborator
    member val Repository = "" with get,set
    /// The owner of the system or application
    member val Owner = "" with get,set
    /// What the collaborator is. For a user, declare it with `User`: `Kind = AppKind.Person` on a `Collaborator` is an error.
    member val Kind = AppKind.Unspecified with get,set
    /// Free-form labels (see the attribute this is the defaults of)
    member val Tags : string[] = [||] with get,set
    /// Names responsibilities of the called application that this call uses (downstream), or responsibilities of this application that the call serves (upstream). Matched by text, trimmed and case-insensitive; a name no app has gives a warning.
    member val Responsibilities : string[] = [||] with get,set
    /// The name of the application this belongs to (only needed in a project that declares several)
    member val App = "" with get,set

/// Default values for a custom attribute derived from <see cref="UserAttribute"/>.
[<AttributeUsage(AttributeTargets.Class, Inherited = false)>]
type UserDefaultsAttribute() =
    inherit Attribute()
    /// The name of the user
    member val Name = "" with get,set
    /// A description of the user: who or what it is
    member val Description = "" with get,set
    /// What the user sends or does: the arrow to the application
    member val DataDescription = "" with get,set
    /// The technology or protocol used to talk to the application
    member val Protocol = "HTTPS" with get,set
    /// Then technology used by the user
    member val Technology = "" with get,set
    /// The type of relationship between the team and the user: `External` for a customer, `Internal` for staff
    member val Relationship = Relationship.Internal with get,set
    /// The slug of the VCS repository for the user
    member val Repository = "" with get,set
    /// The owner of the user
    member val Owner = "" with get,set
    /// What kind of user this is
    member val Kind = AppKind.Person with get,set
    /// Free-form labels (see the attribute this is the defaults of)
    member val Tags : string[] = [||] with get,set
    /// Names responsibilities of the called application that this call uses (downstream), or responsibilities of this application that the call serves (upstream). Matched by text, trimmed and case-insensitive; a name no app has gives a warning.
    member val Responsibilities : string[] = [||] with get,set
    /// The name of the application this belongs to (only needed in a project that declares several)
    member val App = "" with get,set

/// Default values for a custom attribute derived from <see cref="AppAttribute"/>.
[<AttributeUsage(AttributeTargets.Class, Inherited = false)>]
type AppDefaultsAttribute() =
    inherit Attribute()
    /// The name of this application
    member val Name = "" with get,set
    /// The team responsible for this application
    member val Owner = "" with get,set
    /// A description of this application
    member val Description = "" with get,set
    /// The system this application belongs to
    member val System = "" with get,set
    /// The slug of the VCS repository for this application
    member val Repository = "" with get,set
    /// The technology this application is built with, e.g. ".NET 10 / ASP.NET Core"
    member val Technology = "" with get,set
    /// What kind of application this is. Picks the shape in diagrams.
    member val Kind = AppKind.Unspecified with get,set
    /// The lifecycle stage of this application, e.g. "production" or "experimental"
    member val Lifecycle = "" with get,set
    /// The criticality tier of this application, e.g. "1"
    member val Tier = "" with get,set
    /// Free-form labels (see the attribute this is the defaults of)
    member val Tags : string[] = [||] with get,set

/// Default values for a custom attribute derived from <see cref="MetaAttribute"/>.
/// Deprecated: use <see cref="AppDefaultsAttribute"/>.
[<Obsolete("Use AppDefaults")>]
[<AttributeUsage(AttributeTargets.Class, Inherited = false)>]
type MetaDefaultsAttribute() =
    inherit Attribute()
    /// The name of this application
    member val AppName = "" with get,set
    /// The team responsible for this application
    member val Owner = "" with get,set
    /// A description of this application
    member val Description = "" with get,set
    /// The system this application belongs to
    member val System = "" with get,set
    /// The slug of the VCS repository for this application
    member val Repository = "" with get,set
    /// The technology this application is built with, e.g. ".NET 10 / ASP.NET Core"
    member val Technology = "" with get,set
    /// What kind of application this is. Picks the shape in diagrams.
    member val Kind = AppKind.Unspecified with get,set
    /// The lifecycle stage of this application, e.g. "production" or "experimental"
    member val Lifecycle = "" with get,set
    /// The criticality tier of this application, e.g. "1"
    member val Tier = "" with get,set
