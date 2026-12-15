// Bridge from the analyser's plain objects to the Fable-compiled `Haya.Core` model.
// Enums are ints in Fable output (see Haya.Core/Model.fs) and lists are fable-library lists.
import {
  AppModule_ofDescriptors,
  Partition_appsWith,
  ProjectContent,
  AppClass,
  ClassUse,
  AppModule_withComponents,
  AppModule_withLanguage,
  ComponentDetail,
  CodeMetrics,
  Member,
  Parameter,
  type App,
  CollaboratorDescriptor,
  Descriptor_Collaborator,
  Descriptor_AppDecl,
  Descriptor_SystemDecl,
  Descriptor_Responsibility,
  Descriptor_Important,
  AppDescriptor,
  SystemDescriptor,
  ResponsibilityDescriptor,
  ImportantDescriptor,
  type Descriptor_$union,
} from "../fable_output/Haya.Core/Model.ts";
import { RepositorySettingsModule_none, type RepositorySettings } from "../fable_output/Haya.Core/Types.ts";
import { repository as Config_repository, systems as Config_systems, type Resolved } from "../fable_output/Haya.Core/Config.ts";
import { Dependencies_attach, TypeEdge, TypeNode } from "../fable_output/Haya.Core/Dependencies.ts";
import { some, value as unwrapOption } from "../fable_output/fable_modules/fable-library-ts.5.27.0/Option.ts";
import { attribute as Index_attribute, TypeGraph } from "../fable_output/Haya.Core/Index.ts";
import { empty, ofArray, type FSharpList } from "../fable_output/fable_modules/fable-library-ts.5.27.0/List.ts";
import type { CodeMetricsInfo } from "./metrics.ts";
import type { Analysis, AppKind, ComponentInfo, Direction, DescriptorInfo, Interaction, MemberKind, ParameterInfo, Relationship } from "./analyser.ts";

const DIRECTION: Record<Direction, number> = { Upstream: 1, Downstream: 2 };
const INTERACTION: Record<Interaction, number> = { Unspecified: 0, Publishes: 1, Consumes: 2 };
const RELATIONSHIP: Record<Relationship, number> = {
  Owned: 1,
  Shared: 2,
  Internal: 3,
  External: 4,
};

/** `Language.JavaScript` of `Haya.Core.Analysis` (an F# enum, so a number under Fable). */
const LANGUAGE_JAVASCRIPT = 2;

const APP_KIND: Record<AppKind | "Unspecified", number> = {
  Unspecified: 0,
  Service: 1,
  WebApp: 2,
  Api: 3,
  Worker: 4,
  Database: 5,
  Queue: 6,
  Person: 7,
  Agent: 8,
  MobileApp: 9,
};

export const toFableDescriptor = (d: DescriptorInfo): Descriptor_$union => {
  switch (d.kind) {
    case "responsibility":
      return Descriptor_Responsibility(new ResponsibilityDescriptor(d.description, d.componentName, d.componentSource, ofArray(d.tags), d.app));
    case "important":
      return Descriptor_Important(new ImportantDescriptor(d.description, d.componentName, d.componentSource, ofArray(d.tags), d.app, ofArray(d.responsibilities)));
    case "collaborator":
      return Descriptor_Collaborator(
        new CollaboratorDescriptor(
          DIRECTION[d.direction],
          INTERACTION[d.interaction],
          d.tech,
          d.protocol,
          d.dataDescription,
          d.description,
          d.name,
          d.system,
          RELATIONSHIP[d.relationship],
          d.componentName,
          d.componentSource,
          d.repository,
          d.owner,
          APP_KIND[d.appKind],
          d.user,
          ofArray(d.tags),
          d.app,
          ofArray(d.responsibilities),
        ),
      );
    case "system":
      return Descriptor_SystemDecl(new SystemDescriptor(d.name, d.description, d.owner, d.repository));
    case "app":
      return Descriptor_AppDecl(new AppDescriptor(d.name, d.description, d.system, d.repository, d.owner, d.tech, APP_KIND[d.appKind], d.lifecycle, d.tier, ofArray(d.tags)));
  }
};

/** `MemberKind` of `Haya.Core.Analysis` (an F# enum, so a number under Fable). */
const MEMBER_KIND: Record<MemberKind, number> = { Method: 1, Property: 2, Field: 3, Event: 4 };

const toFableParameters = (ps: ParameterInfo[]) => ofArray(ps.map((p) => new Parameter(p.name, p.type)));

/** `CodeMetrics option` of Haya.Core: `undefined` for None, the record for Some (fable-library `some` leaves a record as it is). */
const toFableMetrics = (m: CodeMetricsInfo | undefined) =>
  m === undefined ? undefined : some(new CodeMetrics(m.loc, m.lloc, m.cc, m.cogc, m.methods, m.maxCc, m.maxCogC));

export const toFableComponent = (c: ComponentInfo): ComponentDetail =>
  new ComponentDetail(
    c.name,
    c.source,
    ofArray(c.constructors.map(toFableParameters)),
    ofArray(c.members.map((m) => new Member(m.name, MEMBER_KIND[m.kind], m.type, toFableParameters(m.parameters)))),
    empty(),
    toFableMetrics(c.metrics),
  );

/** Fill each component's dependencies from the type graph, with the walk shared with .NET (`Dependencies.attach`, ADR018). */
const withDependencies = (components: ComponentInfo[], graph: Analysis["typeGraph"] | undefined): FSharpList<ComponentDetail> => {
  const cs = ofArray(components.map(toFableComponent));
  if (!graph) return cs;
  const nodes = ofArray(graph.nodes.map((n) => new TypeNode(n.key, n.name, n.source, n.abstract, n.line, toFableMetrics(n.metrics))));
  const edges = ofArray(graph.edges.map((e) => new TypeEdge(e.from, e.to, e.inherits)));
  return Dependencies_attach(nodes, edges, cs);
};

export const toFableDescriptors = (ds: DescriptorInfo[]): FSharpList<Descriptor_$union> => ofArray(ds.map(toFableDescriptor));

/**
 * One analysed project becomes one app (the counterpart of `App.ofDescriptors` on the .NET side). `components` holds
 * the classes' constructors and members, and `typeGraph` what their dependencies are walked over, only at
 * `--detail members`; Haya.Core puts them in order.
 */
export const toFableApp = (ds: DescriptorInfo[], components: ComponentInfo[] = [], typeGraph?: Analysis["typeGraph"]): App =>
  AppModule_withComponents(
    withDependencies(components, typeGraph),
    AppModule_withLanguage(LANGUAGE_JAVASCRIPT, AppModule_ofDescriptors(toFableDescriptors(ds))),
  );

/** What `toFableApps` found: the apps, in the order of `Haya.Core` (by name), and the problems met on the way. */
export interface PartitionResult {
  apps: App[];
  /** Warnings and errors of working out which app each class belongs to (ADR027). An error stops the command. */
  diagnostics: { isError: boolean; message: string }[];
  /**
   * The type graph of each app, for the cache's index: a node is in the app of its package, the same sharing as
   * `Inputs.loadOne` on the .NET side. `App` is the app's name, "" for one that declares none. Empty when the analysis
   * holds no type graph.
   */
  typeGraphs: TypeGraph[];
}

/** What the configuration says that the analysis needs: where repositories live (ADR037) and the systems it describes (ADR041). */
export interface AnalysisSettings {
  repository: RepositorySettings;
  systems: FSharpList<SystemDescriptor>;
}

export const noSettings: AnalysisSettings = { repository: RepositorySettingsModule_none, systems: empty() };

export const settingsOf = (cfg: Resolved): AnalysisSettings => ({ repository: Config_repository(cfg), systems: Config_systems(cfg) });

/**
 * The apps of one analysed project (ADR027): the descriptors are grouped by package and handed to `Partition.apps` in
 * Haya.Core, the same rules the .NET tool uses for its projects. The type graph is walked over the whole analysis, so a
 * class reaches the annotated classes behind it whichever package they are in; the partition then drops a dependency
 * that crosses to another app.
 */
export const toFableApps = (analysis: Analysis, settings: AnalysisSettings = noSettings): PartitionResult => {
  // what each annotated class reaches: the dependencies are walked over bare components when the analysis holds no members
  const identities = analysis.annotated.map((c) => ({ name: c.name, source: c.source, constructors: [], members: [] }) satisfies ComponentInfo);
  const walked = Array.from(withDependencies(identities, analysis.typeGraph));
  const projectOfClass = new Map(analysis.annotated.map((c) => [`${c.name}\u0000${c.source}`, c.project]));
  const projects = [...new Set(analysis.descriptors.map((d) => d.project))].map(
    (project) =>
      new ProjectContent(
        project,
        toFableDescriptors(analysis.descriptors.filter((d) => d.project === project)),
        ofArray(analysis.appClasses.filter((c) => c.project === project).map((c) => new AppClass(c.app, c.name, c.source))),
        ofArray(
          walked
            .filter((c) => projectOfClass.get(`${c.Name}\u0000${c.Source}`) === project)
            .flatMap((c) => Array.from(c.Dependencies).map((d) => new ClassUse(c.Name, c.Source, d.Name, d.Source))),
        ),
      ),
  );
  const [partitioned, diagnostics] = Partition_appsWith(settings.repository, settings.systems, ofArray(projects), withDependencies(analysis.components, analysis.typeGraph));
  const graph = analysis.typeGraph;
  const partitionedApps = Array.from(partitioned);
  // the same sharing as `Inputs.loadOne` on the .NET side: the types of an app's own packages are its graph; the types of the packages
  // that belong to no single app are the pool, and `Index.attribute` in Haya.Core gives each app those it owns or reaches and adds up
  // the metrics of every app (ADR038)
  let apps = partitionedApps.map((p) => p.App);
  let typeGraphs: TypeGraph[] = [];
  if (graph.nodes.length > 0) {
    const nodeOf = (n: Analysis["typeGraph"]["nodes"][number]) =>
      new TypeNode(n.key, n.name, n.source, n.abstract, n.line, toFableMetrics(n.metrics));
    const edgeOf = (e: Analysis["typeGraph"]["edges"][number]) => new TypeEdge(e.from, e.to, e.inherits);
    const own = partitionedApps.map((p) => {
      const projectsOfApp = new Set(p.Projects);
      const mine = graph.nodes.filter((n) => projectsOfApp.has(n.project));
      const keys = new Set(mine.map((n) => n.key));
      return new TypeGraph(
        p.App.Info === undefined ? "" : unwrapOption(p.App.Info).Name,
        ofArray(mine.map(nodeOf)),
        ofArray(graph.edges.filter((e) => keys.has(e.from)).map(edgeOf)),
      );
    });
    const inSomeApp = new Set(partitionedApps.flatMap((p) => Array.from(p.Projects)));
    const pool = graph.nodes.filter((n) => !inSomeApp.has(n.project));
    const [attributedApps, attributedGraphs] = Index_attribute(partitioned, ofArray(own), ofArray(pool.map(nodeOf)), ofArray(graph.edges.map(edgeOf)));
    apps = Array.from(attributedApps);
    typeGraphs = Array.from(attributedGraphs);
  }
  return {
    apps: apps.map((a) => AppModule_withLanguage(LANGUAGE_JAVASCRIPT, a)),
    diagnostics: Array.from(diagnostics).map((d) => ({ isError: d.IsError, message: d.Message })),
    typeGraphs,
  };
};
