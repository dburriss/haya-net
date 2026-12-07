using Haya;

namespace Shop.Admin;

[App(
    Name = "AdminPortal",
    Description = "Lets the support team look up orders and refund them",
    System = "Shop",
    Owner = "Support Team",
    Repository = "org/shop",
    Technology = "Razor Pages",
    Kind = AppKind.WebApp,
    Lifecycle = "production",
    Tier = "3",
    Tags = ["internal-tool", "support"])]
[User("Support Agent",
    App = "AdminPortal",
    Kind = AppKind.Agent,
    Relationship = Relationship.Internal,
    Description = "LLM agent that helps the support team",
    Protocol = "MCP",
    DataDescription = "Looks up and refunds orders")]
public class AdminPortal;
