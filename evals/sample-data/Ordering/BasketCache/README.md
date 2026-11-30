# BasketCache

The Redis instance (with sentinel) that holds active baskets. Three key families: the basket document, the
customer-to-basket pointer and a short lock taken while a checkout runs. Eviction is `volatile-lru` so only keys that
carry a TTL can be dropped under memory pressure.
