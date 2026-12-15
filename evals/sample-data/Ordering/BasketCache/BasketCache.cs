using Haya;

[assembly: App(
    Name = "BasketCache",
    Description = "Fast storage for active baskets",
    System = "Ordering",
    Repository = "shop/basketcache",
    Owner = "Ordering team",
    Technology = "Redis",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "caching", "checkout" })]

namespace Shop.Ordering.BasketCache;

/// <summary>Definition of the Redis keyspace that holds active baskets.</summary>
[Responsibility(Description = "Caches active baskets")]
public class BasketCache
{
    public static readonly KeyPattern Basket = new("basket:{basketId}", "JSON document of the basket", EvictionPolicy.SlidingExpiry);
    public static readonly KeyPattern Owner = new("basket-owner:{customerId}", "Id of the customer's open basket", EvictionPolicy.SlidingExpiry);
    public static readonly KeyPattern CheckoutLock = new("basket-lock:{basketId}", "Set while a checkout runs", EvictionPolicy.FixedExpiry);

    public static IReadOnlyList<KeyPattern> All { get; } = new[] { Basket, Owner, CheckoutLock };

    public static CachePolicy Policy { get; } = new(
        SlidingTtl: TimeSpan.FromHours(72),
        LockTtl: TimeSpan.FromSeconds(30),
        MaxMemoryPolicy: "volatile-lru");
}
