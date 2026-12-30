-- Readers to put load on, for the throwaway database tools/perf/compose.yml makes and nowhere else.
--
-- perf-1 to perf-200 are keen readers a few years in: 120 books and 1000 sessions each. perf-heavy
-- has imported a lifetime: 600 books, 6000 sessions. The Catalog holds 20,000 Books with
-- descriptions the length real ones are, all looked up already, so nothing asks a provider.
begin;

create extension if not exists pg_stat_statements;
truncate library."LibraryEntries" cascade;
truncate library."ReadingGoals";
truncate catalog."Books";
truncate gateway."DeviceTokens", gateway."WidgetTokens";

select setseed(0.42);

insert into catalog."Books" ("Id", "Title", "Authors", "Isbn", "CoverUrl", "TotalPages", "Source", "ExternalId", "CreatedAt", "Categories", "Description", "DetailsLookedAt", "Publisher", "PublishedDate")
select md5('book' || n)::uuid,
       'The Book Numbered ' || n || ' of a Long Series',
       array['Author ' || (n % 3000)],
       (9780000000000 + n)::text,
       'https://books.google.com/books/content?id=perf' || n || '&printsec=frontcover&img=1&zoom=1&source=gbs_api',
       150 + n % 600, 'GoogleBooks', 'perf' || n, now(), array['Fiction', 'Fiction / General'],
       -- Hashes rather than one letter repeated, which Postgres would squeeze to nothing.
       (select string_agg(md5(n || '-' || k), ' ') from generate_series(1, 20 + n % 30) k),
       now(), 'A Publisher', '2015-03-01'
from generate_series(1, 20000) n;

create temp table readers as
select 'perf-' || r as reader, 120 as books, 1000 as sessions, r from generate_series(1, 200) r
union all select 'perf-heavy', 600, 6000, 201;

insert into library."LibraryEntries" ("Id", "ReaderId", "BookId", "Status", "TrackingMethod", "AddedAt", "FinishedOn")
select md5(reader || '-' || b)::uuid, reader, md5('book' || (1 + (r * 97 + b * 31) % 20000))::uuid,
       s.status, case when b % 4 = 0 then 'Percentage' else 'Pages' end,
       now() - make_interval(days => b), case when s.status = 'Finished' then current_date - b * 7 end
from readers, generate_series(1, books) b
cross join lateral (select case when b <= 4 then 'Reading' when b % 4 = 1 then 'WantToRead' when b % 20 = 2 then 'Dropped' else 'Finished' end as status) s;

insert into library."ReadingSessions" ("Id", "LibraryEntryId", "Unit", "OccurredAt", "DurationMinutes", "LoggedAt", "Amount", "Source")
select gen_random_uuid(), md5(reader || '-' || (1 + n % books))::uuid,
       case when n % 4 = 0 then 'Percentage' else 'Pages' end,
       now() - make_interval(hours => n * 26), 10 + n % 60, now(), 1 + n % 9,
       case when n % 2 = 0 then 'Device' else 'Reader' end
from readers, generate_series(1, sessions) n;

insert into library."Quotes" ("Id", "LibraryEntryId", "HighlightId", "Passage", "Percent", "SavedAt")
select gen_random_uuid(), md5(reader || '-' || (1 + q % 4))::uuid, 'h' || q, repeat(md5(q::text) || ' ', 6), q, now()
from readers, generate_series(1, 60) q;

insert into library."ReadingGoals" ("ReaderId", "Year", "Books")
select reader, extract(year from now())::int, 40 from readers;

insert into gateway."DeviceTokens" ("Id", "ReaderId", "Name", "SecretHash", "CreatedAt")
select gen_random_uuid(), reader, 'Kindle', encode(sha256(convert_to('rt_' || reader, 'UTF8')), 'hex'), now() from readers;

insert into gateway."WidgetTokens" ("ReaderId", "SecretHash", "TimeZone", "CreatedAt")
select reader, encode(sha256(convert_to('rw_' || reader, 'UTF8')), 'hex'), 'Europe/Kyiv', now() from readers;

commit;
vacuum analyze;
checkpoint;
