using Haya;

namespace Shop.Shared;

// A class that two apps use. It is one class in one file, so it names both apps with one attribute each: it is a component of
// StorefrontApi and a component of AdminPortal, each with its own responsibility.
[Responsibility(App = "StorefrontApi", Description = "Records what customers do", Tags = ["audit", "pii"])]
[Responsibility(App = "AdminPortal", Description = "Records what the support team does")]
public class AuditLog
{
    public Task Record(string who, string what) => Task.CompletedTask;
}
