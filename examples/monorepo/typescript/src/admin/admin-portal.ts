import { App, AppKind, Relationship, User } from "@haya/annotations";

@App({
  name: "AdminPortal",
  description: "Lets the support team look up orders and refund them",
  system: "Shop",
  owner: "Support Team",
  repository: "org/shop",
  technology: "Razor Pages",
  kind: AppKind.WebApp,
  lifecycle: "production",
  tier: "3",
  tags: ["internal-tool", "support"],
})
@User("Support Agent", {
  app: "AdminPortal",
  kind: AppKind.Agent,
  relationship: Relationship.Internal,
  description: "LLM agent that helps the support team",
  protocol: "MCP",
  dataDescription: "Looks up and refunds orders",
})
export class AdminPortal {}
