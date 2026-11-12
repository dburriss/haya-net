# ReviewsDb

MongoDB database for customer reviews. One collection, `reviews`, plus an audit collection that the moderation tool
writes to.

The schema validator and the indexes here are the last line of defence: the API checks the same rules, but the database
is what actually guarantees them. Migrations are applied by hand.
