# SearchApi

Product search for the storefront. A request is cleaned, normalised and handed to the search indexer service, which
owns the Elasticsearch index. This service does not talk to Elasticsearch itself.

## Endpoints

- `GET /search?q=&page=` returns up to 20 hits per page.

## Notes

- Synonyms live in `Synonyms.cs`. They are a code change on purpose: marketing asked for a review step.
- The result cache holds first pages only. Deeper pages are rare and cheap enough to ask for.
- Ranking boosts are listed in `appsettings.json` for documentation; the index applies its own copy.
- Old `category:` queries are still parsed in `Legacy.cs` for bookmarks.
