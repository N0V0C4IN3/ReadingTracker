-- Takes away the books tools/dev/seed-shelf.sql put on a reader's shelf, and nothing else: only
-- entries stamped as added at 2000-01-01T00:00:00Z, which no real entry is. Their sessions and
-- quotes go with them.
--
-- LOCAL DATABASE ONLY.
--
--   docker compose exec -T postgres sh -lc 'psql -U $POSTGRES_USER -d $POSTGRES_DB -v reader=dev-reader' < tools/dev/unseed-shelf.sql

delete from library."LibraryEntries"
where "ReaderId" = :'reader' and "AddedAt" = timestamptz '2000-01-01T00:00:00Z';
