using Haya;

[assembly: App(
    Name = "SupplierFeed",
    Description = "Receives the nightly supplier file",
    System = "Catalog",
    Repository = "shop/supplierfeed",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "deprecated",
    Tier = "3",
    Tags = new[] { "legacy", "suppliers", "external-integration" })]

namespace Shop.Catalog.SupplierFeed;

[Responsibility(Description = "Receives supplier files", Tags = new[] { "legacy" })]
public class SupplierFeed
{
    private readonly FeedGate _gate = new();
    private readonly Inbox _inbox = new("/var/supplier-feed/inbox");

    public async Task Receive(byte[] file)
    {
        var verdict = _gate.Check(file);
        if (!verdict.Accepted) throw new InvalidDataException(verdict.Reason);

        var fingerprint = Fingerprint.Of(file);
        if (_inbox.Has(fingerprint)) return;

        await _inbox.Keep(fingerprint, file);
        _inbox.Purge(DateTimeOffset.UtcNow);
    }
}
