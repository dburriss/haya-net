namespace Shop.Catalog.SearchIndexer;

public record ChangeProblem(string Sku, string Reason);

public class ChangeValidator
{
    private const int LongestName = 200;

    public ChangeProblem? Check(ProductChanged change)
    {
        if (string.IsNullOrWhiteSpace(change.Sku)) return new ChangeProblem(change.Sku, "No sku");
        if (ChangeReader.IsRemoval(change)) return null;
        if (string.IsNullOrWhiteSpace(change.Name)) return new ChangeProblem(change.Sku, "No name");
        if (change.Name.Length > LongestName) return new ChangeProblem(change.Sku, "Name too long");
        if (change.Type != ChangeTypes.Updated) return new ChangeProblem(change.Sku, $"Unknown change type {change.Type}");
        return null;
    }
}
