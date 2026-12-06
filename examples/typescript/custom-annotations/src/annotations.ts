import { defineCollaborator, defineApp } from "@haya/annotations";

// Organisation-wide annotations: each wraps a Haya annotation and bakes in options. Options written where the
// annotation is used override these defaults.

export const acmeApp = defineApp({ owner: "Acme Team", system: "Acme", technology: ".NET 10 / ASP.NET Core" });

export const CallsPayments = defineCollaborator({ name: "Payments", system: "Acme", protocol: "gRPC", technology: ".NET 10" });
