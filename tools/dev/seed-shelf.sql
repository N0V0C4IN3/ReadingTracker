-- A full shelf for trying the shelf locally: books from the catalog put on a reader's shelf until
-- it holds about fifty, with covers, spread over the statuses the way a real shelf is. A shelf of
-- one or two books hides what a long one costs to draw (#285).
--
-- LOCAL DATABASE ONLY. Never run it against the Pi.
--
--   docker compose exec -T postgres sh -lc 'psql -U $POSTGRES_USER -d $POSTGRES_DB -v reader=dev-reader' < tools/dev/seed-shelf.sql
--
-- Optional: -v books=50 (how many the shelf should hold in all).
--
-- Every entry it makes is stamped as added at 2000-01-01T00:00:00Z, which no real entry is, so
-- running it again replaces its own entries and tools/dev/unseed-shelf.sql takes them away
-- without touching anything the reader shelved themselves. Run seed-reading.sql afterwards to give
-- the books some reading.

\if :{?books}
\else
\set books 50
\endif

begin;

delete from library."LibraryEntries"
where "ReaderId" = :'reader' and "AddedAt" = timestamptz '2000-01-01T00:00:00Z';

with wanted as (
    select greatest(0, :books - count(*)) as more
    from library."LibraryEntries"
    where "ReaderId" = :'reader'
),
picked as (
    select b."Id", row_number() over (order by random()) as n
    from catalog."Books" b
    where b."CoverUrl" is not null
      and not exists (
          select 1 from library."LibraryEntries" e
          where e."ReaderId" = :'reader' and e."BookId" = b."Id")
)
insert into library."LibraryEntries" ("Id", "ReaderId", "BookId", "Status", "TrackingMethod", "AddedAt", "FinishedOn")
select
    gen_random_uuid(),
    :'reader',
    p."Id",
    s.status,
    case when p.n % 4 = 0 then 'Percentage' else 'Pages' end,
    timestamptz '2000-01-01T00:00:00Z',
    case when s.status = 'Finished' then current_date - (p.n * 9)::int end
from picked p
cross join lateral (
    select (array['Reading', 'Reading', 'WantToRead', 'WantToRead', 'Finished', 'Finished', 'Finished', 'OnHold', 'Dropped'])[1 + p.n % 9] as status
) s
where p.n <= (select more from wanted);

select "Status", count(*) from library."LibraryEntries" where "ReaderId" = :'reader' group by 1 order by 1;

commit;
