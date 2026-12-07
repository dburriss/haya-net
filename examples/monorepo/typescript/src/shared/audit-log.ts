import { Responsibility } from "@haya/annotations";

// A class that two apps use. It is one class in one file, so it names both apps with one decorator each: it is a component of
// StorefrontApi and a component of AdminPortal, each with its own responsibility.
@Responsibility({ app: "StorefrontApi", description: "Records what customers do", tags: ["audit", "pii"] })
@Responsibility({ app: "AdminPortal", description: "Records what the support team does" })
export class AuditLog {
  record(who: string, what: string): Promise<void> {
    return Promise.resolve();
  }
}
