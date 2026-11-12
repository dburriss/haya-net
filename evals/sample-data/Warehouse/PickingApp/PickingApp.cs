using System.Net;
using System.Net.Http.Json;
using Haya;

[assembly: Meta(
    AppName = "PickingApp",
    Description = "Used by pickers on the warehouse floor",
    System = "Warehouse",
    Repository = "shop/pickingapp",
    Owner = "Warehouse team",
    Technology = ".NET 10",
    Kind = AppKind.WebApp,
    Lifecycle = "production",
    Tier = "2")]

namespace Shop.Warehouse.PickingApp;

[Responsibility(Description = "Guides pickers through an order")]
public class PickingApp(StockLevelsClient stockLevels, ShipmentApiClient shipments)
{
    public async Task<PickListView> Open(string orderId, IReadOnlyList<PickLine> lines)
    {
        var levels = await stockLevels.Find(lines.Select(l => l.Sku).Distinct().ToList());
        return PickListView.From(orderId, lines, levels);
    }

    public async Task<PickResult> Confirm(PickList list, PickScan scan)
    {
        var verdict = PickRules.CheckScan(list, scan);
        if (!verdict.Accepted) return PickResult.Rejected(verdict.Reason!);

        list.Record(scan.Sku, scan.Quantity);
        return await FinishIfComplete(list, scan.PickerId);
    }

    public async Task<PickResult> Short(PickList list, string sku, string reason, string pickerId)
    {
        var verdict = PickRules.CheckShort(list, sku);
        if (!verdict.Accepted) return PickResult.HeldForReview(verdict.Reason!);

        list.CloseShort(sku, reason);
        return await FinishIfComplete(list, pickerId);
    }

    private async Task<PickResult> FinishIfComplete(PickList list, string pickerId)
    {
        if (!list.IsComplete) return PickResult.InProgress;

        var reply = await shipments.ConfirmPicked(new PickedConfirmation(list.OrderId, list.Picked(), pickerId));
        return PickResult.Completed(reply.ShipmentId);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Find stock",
    Description = "Reports what is in stock",
    AppName = "StockLevels",
    System = "Warehouse",
    Relationship = Relationship.Internal,
    Repository = "shop/stocklevels",
    Owner = "Warehouse team")]
public class StockLevelsClient(HttpClient http)
{
    // Pickers wait at most this long; after that the lines show as unknown and picking carries on.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public async Task<Dictionary<string, int?>> Find(IReadOnlyList<string> skus)
    {
        using var cts = new CancellationTokenSource(Patience);
        try
        {
            var response = await http.PostAsJsonAsync("stock/levels", new StockLevelsQuery { Skus = skus.ToList() }, cts.Token);
            response.EnsureSuccessStatusCode();
            var reply = await response.Content.ReadFromJsonAsync<StockLevelsReplyDto>(cts.Token) ?? new StockLevelsReplyDto();
            return reply.Lines.ToDictionary(l => l.Sku, l => (int?)l.Available);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return skus.ToDictionary(sku => sku, _ => (int?)null);
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Confirm picked",
    Description = "Creates and tracks shipments",
    AppName = "ShipmentApi",
    System = "Shipping",
    Relationship = Relationship.Internal,
    Repository = "shop/shipmentapi",
    Owner = "Shipping team")]
public class ShipmentApiClient(HttpClient http)
{
    private const int MaxRetries = 3;
    private static readonly TimeSpan RetryStep = TimeSpan.FromMilliseconds(250);

    // The shipment service sheds load with 503 or 429. Those are retried, up to MaxRetries times, waiting 250 ms more each time.
    public async Task<PickedReply> ConfirmPicked(PickedConfirmation confirmation)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await http.PostAsJsonAsync("shipments/picked", confirmation);
            var busy = response.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests;
            if (busy && attempt <= MaxRetries)
            {
                await Task.Delay(RetryStep * attempt);
                continue;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<PickedReply>()
                   ?? throw new InvalidOperationException("Empty shipment reply");
        }
    }
}

[Collaborator(
    Direction = Direction.Upstream,
    Technology = "",
    Protocol = "",
    DataDescription = "Picks orders",
    Description = "Picks and packs orders on the warehouse floor",
    AppName = "Picker",
    System = "",
    Relationship = Relationship.Internal,
    Kind = AppKind.Person)]
public class PickingScreen
{
    public PickScan Read(string barcode, string pickerId)
    {
        var parts = barcode.Split('*', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var quantity))
            throw new FormatException($"'{barcode}' is not a pick code");
        return new PickScan(parts[0], quantity, pickerId);
    }
}
