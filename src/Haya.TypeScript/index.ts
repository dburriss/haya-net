// Haya annotations for TypeScript (npm package `@haya/annotations`, see ADR005).
//
// The TypeScript counterpart of the C# `Haya` attributes (src/Haya/Library.fs). The functions do nothing at runtime:
// the Haya analyser reads the annotations statically from the source and never runs user code.
//
// Option values must be static: string literals, template literals without substitutions, and `Direction.*` /
// `Interaction.*` / `Relationship.*` / `AppKind.*` members. Anything else is reported as an error by the analyser.

/** The direction of the data flow or dependency. */
export enum Direction {
  Upstream = "Upstream",
  Downstream = "Downstream",
}

/**
 * What a collaboration is, beyond who calls whom. `Unspecified` (the default, leave `interaction` out) is an ordinary call and
 * `direction` says who calls whom. `Publishes` and `Consumes` are for a link to a queue, broker, topic, app or system that
 * carries events: they imply the direction and are what `haya app impact --through-events` follows.
 */
export enum Interaction {
  /** An ordinary call or dependency: `direction` says who calls whom. */
  Unspecified = "Unspecified",
  /** This component publishes events to the collaborator. Implies `Direction.Downstream`. */
  Publishes = "Publishes",
  /** This component consumes events from the collaborator. Implies `Direction.Upstream`. */
  Consumes = "Consumes",
}

/** The type of relationship between the team and the application or system. */
export enum Relationship {
  Owned = "Owned",
  Shared = "Shared",
  Internal = "Internal",
  External = "External",
}

/**
 * What kind of application this is. Used to pick the shape of the application in diagrams.
 * On a `User` it says what kind of user it is: `Person` (the default), `Agent` or `MobileApp`.
 */
export enum AppKind {
  /** A backend service. */
  Service = "Service",
  /** A web application or single page app that users interact with. */
  WebApp = "WebApp",
  /** An API that other applications call. */
  Api = "Api",
  /** A background worker or job that does not serve requests. */
  Worker = "Worker",
  /** A data store. */
  Database = "Database",
  /** A message queue or broker. */
  Queue = "Queue",
  /**
   * A person who uses the application. The default kind of a `User`: a person has no application of its own, so it is
   * named with `name` and does not belong to a system.
   */
  Person = "Person",
  /** An AI agent. As a `User` it is an agent that calls the application; as an app it is an agent you build. */
  Agent = "Agent",
  /** A mobile app. As a `User` it is a client of the application with no system of its own; as an app it is one you build. */
  MobileApp = "MobileApp",
}

/** The responsibility, usecase, or feature of the component. Repeatable. */
export interface ResponsibilityOptions {
  /** A description of the responsibility, usecase, or feature. */
  description: string;
  /** Free-form labels, e.g. `["pci", "payments"]`: lowercased and sorted, and searchable in the html explorer. Must be an array literal of strings. */
  tags?: string[];
  /**
   * The name of the application this belongs to. Only needed in a package that declares several applications: otherwise
   * it belongs to the application of its own package.
   */
  app?: string;
}

/** The collaborator, system, or application that the component interacts with. Repeatable. */
export interface CollaboratorOptions {
  /** The direction of the data flow or dependency (default: Downstream). */
  direction?: Direction;
  /**
   * Whether this publishes events to the collaborator or consumes events from it. `Publishes` implies `Direction.Downstream`
   * and `Consumes` implies `Direction.Upstream` (a `direction` that contradicts it is an error); leave it out for an
   * ordinary call. `haya app impact --through-events` follows a publisher to the consumers of the same collaborator.
   */
  interaction?: Interaction;
  /** The technology used by the collaborator. */
  technology?: string;
  /** The technology or protocol used to communicate with the collaborator (unset is reported as empty). */
  protocol?: string;
  /** A description of the data or dependency flowing between the component and the collaborator. */
  dataDescription?: string;
  /** A description of the collaborator, system, or application. */
  description?: string;
  /** The name of the application being interacted with. */
  name: string;
  /** The name of the system being interacted with. */
  system?: string;
  /** The type of relationship between the team and the application or system (default: Internal). */
  relationship?: Relationship;
  /** The slug of the VCS repository for the collaborator. */
  repository?: string;
  /** The owner of the system or application. */
  owner?: string;
  /** What the collaborator is. `AppKind.Person` makes it a user, as `@User` does, but it says what a collaborator may (direction, system); `@User` is the shorter and stricter form. */
  kind?: AppKind;
  /** Free-form labels, e.g. `["pci", "payments"]`: lowercased and sorted, and searchable in the html explorer. Must be an array literal of strings. */
  tags?: string[];
  /** Names responsibilities of the called application that this call uses (downstream), or responsibilities of this application that the call serves (upstream). Matched by text, trimmed and case-insensitive; a name no app has gives a warning. */
  responsibilities?: string[];
  /**
   * The name of the application this belongs to. Only needed in a package that declares several applications: otherwise
   * it belongs to the application of its own package.
   */
  app?: string;
}

/**
 * A user of the application: whoever or whatever uses it. A collaborator preset (ADR027): upstream, with no system.
 * `description` is who or what the user is, `dataDescription` the arrow (what the user sends or does).
 */
export interface UserOptions {
  /** The technology used by the user. */
  technology?: string;
  /** The technology or protocol the user talks to the application with (unset is reported as empty). */
  protocol?: string;
  /** What the user sends or does: the arrow to the application. */
  dataDescription?: string;
  /** Who or what the user is. */
  description?: string;
  /** The type of relationship between the team and the user: `External` for a customer, `Internal` for staff (default: Internal). */
  relationship?: Relationship;
  /** The slug of the VCS repository for the user. */
  repository?: string;
  /** The owner of the user. */
  owner?: string;
  /** What kind of user this is (default: `AppKind.Person`). */
  kind?: AppKind;
  /** Free-form labels, e.g. `["pci", "payments"]`: lowercased and sorted, and searchable in the html explorer. Must be an array literal of strings. */
  tags?: string[];
  /** Names responsibilities of the called application that this call uses (downstream), or responsibilities of this application that the call serves (upstream). Matched by text, trimmed and case-insensitive; a name no app has gives a warning. */
  responsibilities?: string[];
  /**
   * The name of the application this belongs to. Only needed in a package that declares several applications: otherwise
   * it belongs to the application of its own package.
   */
  app?: string;
}

/**
 * Information about an application: who it is and what it is for. Put it on the application's entry point class with
 * `@App({...})`, as often as the package has applications, or call `app()` once at the top level of a package that has one.
 */
export interface AppOptions {
  /** The name of this application. */
  name: string;
  /** The team responsible for this application. */
  owner?: string;
  /** A description of this application. */
  description?: string;
  /** The system this application belongs to. */
  system?: string;
  /** The slug of the VCS repository for this application. */
  repository?: string;
  /** The technology this application is built with, e.g. "Bun / TypeScript". */
  technology?: string;
  /** What kind of application this is. Picks the shape in diagrams (unset: a generic application). */
  kind?: AppKind;
  /** The lifecycle stage of this application, e.g. "production" or "experimental". */
  lifecycle?: string;
  /** The criticality tier of this application, e.g. "1". */
  tier?: string;
  /** Free-form labels, e.g. `["pci", "payments"]`: lowercased and sorted, and searchable in the html explorer. Must be an array literal of strings. */
  tags?: string[];
}

/**
 * Information about a system: the group of applications that make up a product or a domain (ADR041). An application names
 * its system with `system` in `@App`, and this says what that system is. Put `@System({...})` on any class, or call
 * `system()` at the top level of a package. Say it once: the first non-empty value of each option wins, and a different one
 * elsewhere is a warning. What it leaves empty can be given in the `systems` section of the configuration.
 */
export interface SystemOptions {
  /** The name of the system, as the applications name it with `system`. */
  name: string;
  /** What the system is for. */
  description?: string;
  /** The team responsible for the system. */
  owner?: string;
  /** The slug of the VCS repository of the system. An application of the system that names none has this one. */
  repository?: string;
}

/**
 * Information about this application or system.
 * @deprecated Use {@link AppOptions} and `app()`. The same options, with `appName` for `name`.
 */
/** A class that matters, with the reason. At most one per class. */
export interface ImportantOptions {
  /** Why the class is important. */
  description: string;
  /** Free-form labels, e.g. `["pci", "payments"]`: lowercased and sorted, and searchable in the html explorer. Must be an array literal of strings. */
  tags?: string[];
  /** Names the responsibilities this noteworthy component matters for. Matched by text, trimmed and case-insensitive; a name no app has gives a warning. */
  responsibilities?: string[];
  /**
   * The name of the application this belongs to. Only needed in a package that declares several applications: otherwise
   * it belongs to the application of its own package.
   */
  app?: string;
}
export interface MetaOptions extends Omit<AppOptions, "name"> {
  /** The name of this application. */
  appName: string;
}

type ClassDecorator = (target: abstract new (...args: any[]) => unknown, context: ClassDecoratorContext) => void;

/** Class decorator: marks the class with a responsibility. */
export const Responsibility = (_options: ResponsibilityOptions): ClassDecorator => () => {};

/** Class decorator: marks the class as important, with the reason. */
export const Important = (_options: ImportantOptions): ClassDecorator => () => {};

/** Class decorator: marks the class as interacting with a collaborator. */
export const Collaborator = (_options: CollaboratorOptions): ClassDecorator => () => {};

/**
 * Class decorator: a user of the application, such as `@User("Customer", { description: "Someone buying from the shop" })`.
 * Repeatable, and valid on any class: on a screen it says where the interaction happens; on a class that carries `@App`
 * it attaches to the application as a whole. Declarations of one name are one user.
 */
export const User = (_name: string, _options?: UserOptions): ClassDecorator => () => {};

/**
 * Class decorator: this class is the entry point of an application. The class is not a component by itself. A package can
 * declare several applications; a class belongs to the application of its own package, or to the one it names with `app`.
 */
export const App = (_options: AppOptions): ClassDecorator => () => {};

/** Class decorator: says what a system is. Repeatable, valid on any class; it does not make the class a component. */
export const System = (_options: SystemOptions): ClassDecorator => () => {};

/** Top level call: says what a system is. May be called more than once in a package, once per system. */
export const system = (_options: SystemOptions): void => {};

/** Top level call: describes the application of this package. The TypeScript equivalent of the C# assembly-level `App`. */
export const app = (_options: AppOptions): void => {};

/**
 * Top level call: describes this application.
 * @deprecated Use `app()`. It is read as `app()`, with `appName` for `name`.
 */
export const meta = (_options: MetaOptions): void => {};

// Custom annotations with defaults.
//
// TypeScript has no attribute inheritance, so a custom annotation is declared with one of the `define*` functions.
// The result is used like the annotation it wraps, and the options written at the usage site override the defaults:
//
//     export const CallsPayments = defineCollaborator({ name: "Payments", protocol: "gRPC" });
//
//     @CallsPayments({ dataDescription: "charge" })
//     export class OrderService {}
//
// The defaults must be static (the same rules as the options of the annotations above) and the `define*` call must be
// the initializer of a `const`, so the analyser can read it without running your code.

/** The keys of `T` that must be provided. */
type RequiredKeys<T> = { [K in keyof T]-?: {} extends Pick<T, K> ? never : K }[keyof T];

/** Options at the usage site: whatever is not already a default is as required as before, defaults can be overridden. */
type UsageOptions<O, D> = Omit<O, keyof D> & Partial<Pick<O, keyof D & keyof O>>;

/** The arguments of a custom annotation: the options object may be left out when the defaults cover everything required. */
type UsageArgs<O, D> = [RequiredKeys<Omit<O, keyof D>>] extends [never] ? [options?: UsageOptions<O, D>] : [options: UsageOptions<O, D>];

/** Declare your own `@Important` with default options. Use as `export const X = defineImportant({...})`. */
export const defineImportant =
  <D extends Partial<ImportantOptions>>(_defaults: D) =>
  (..._options: UsageArgs<ImportantOptions, D>): ClassDecorator => () => {};

/** Declare your own `@Responsibility` with default options. Use as `export const X = defineResponsibility({...})`. */
export const defineResponsibility =
  <D extends Partial<ResponsibilityOptions>>(_defaults: D) =>
  (..._options: UsageArgs<ResponsibilityOptions, D>): ClassDecorator => () => {};

/** Declare your own `@Collaborator` with default options. Use as `export const X = defineCollaborator({...})`. */
export const defineCollaborator =
  <D extends Partial<CollaboratorOptions>>(_defaults: D) =>
  (..._options: UsageArgs<CollaboratorOptions, D>): ClassDecorator => () => {};

/**
 * Declare your own `@User` with default options. Use as `export const X = defineUser({...})`. A `name` in the defaults
 * makes the name optional at the usage site: `@X()` or `@X({ dataDescription: "..." })`.
 */
export const defineUser =
  <D extends Partial<UserOptions & { name: string }>>(_defaults: D) =>
  (..._args: "name" extends keyof D ? [options?: Partial<UserOptions & { name: string }>] | [name: string, options?: UserOptions] : [name: string, options?: UserOptions]): ClassDecorator => () => {};

/** Declare your own `app()` with default options. Use as `export const x = defineApp({...})`, then call `x({...})` once at the top level. */
export const defineApp =
  <D extends Partial<AppOptions>>(_defaults: D) =>
  (..._options: UsageArgs<AppOptions, D>): void => {};

/**
 * Declare your own `meta()` with default options.
 * @deprecated Use `defineApp`. It is read as `defineApp`, with `appName` for `name`.
 */
export const defineMeta =
  <D extends Partial<MetaOptions>>(_defaults: D) =>
  (..._options: UsageArgs<MetaOptions, D>): void => {};
