# A Bookmark report derives ReadingSessions on the server

A ReadingSession records how much was read, never where the reader is (ADR-0010). An e-reader
knows the opposite: it knows the page it is showing and nothing about how much of that was read
today. For a device to feed the tracker, someone has to turn a stream of positions into sessions,
and ADR-0010 had already named the place a position would live if one were ever needed — "a
bookmark on the LibraryEntry".

## Decision

The LibraryEntry carries a **Bookmark**: where the reader is, as a percentage, as last reported
by a device, with the time of the reading. A device only ever says "I am at 34%", through
`PUT /api/library/{entry}/bookmark`, and Library works out what that means:

- Forward of the Bookmark, the difference is a ReadingSession in percent, stamped as coming from
  a `Device` and dated when the reading happened rather than when the report got through.
- Backward, or no further, is not reading and records nothing; the Bookmark moves anyway.
- The first report, when there is no Bookmark yet, is measured against the reader's Amount read
  as a percentage, so hand-logged reading is neither counted twice nor thrown away. Pages logged
  against a book of unknown length cannot be expressed as a percentage, so that baseline is zero.
- A `Want to Read`, `On Hold` or `Dropped` book moves to `Reading`; a `Finished` one stays
  `Finished`, because a re-read is sessions and not a status (ADR-0010).

The Bookmark is a report of a position, never a source of truth for Amount read. Correcting or
deleting sessions leaves it where the device put it; it feeds the total only through the sessions
it makes.

## Considered Options

**The device keeps the last synced position and posts sessions for the difference.** Simpler
server, and the server's model stays untouched — but the truth then lives on the device. A wiped
Kindle, a second device, or a session corrected in the web app leaves the device's idea of "last
synced" wrong with nothing to correct it, and every device has to get the arithmetic right for
itself.

**Sessions in pages, mapped from the device's percentage through the edition's page count**, as
the Hardcover plugin does. Rejected because editions differ and a reader's Kindle rendering of an
EPUB has its own page numbers that change with the font; the percentage is the one measurement
the device actually has, and the Library already converts between units on the way out.

**Merging consecutive device reports into one session** — a report within half an hour of the
last extending it rather than adding to it — was considered and deferred at first. One report was
one session; the plugin only ever says where it is, so merging could be added later without
touching it. The history looked like a polling interval until then, which was accepted.

## Revisited: reports within a sitting are one session

It was not accepted for long. The plugin reports every five minutes while the reader pages, so an
evening's reading was a dozen device sessions of a percent or two each, which the web app showed
as 0.3 pages, or 0 pages, one after another. The deferred option is now taken, as first
described: a report that moves the Bookmark forward within **half an hour** of where the last
device-reported session left off extends that session — its amount grows by the difference and
its duration becomes the time from the session's first report to this one — rather than adding a
new one. A report after a longer gap starts a new session; so does a late-synced report dated
before the last session began, and a report on an entry whose last device session the reader has
since corrected into pages, which is theirs now and is not written on. The plugin is untouched.

The duration undercounts by the minutes before the first report of a sitting, and is left null
until a second report gives it one. Half an hour is long enough to make a cup of tea and short
enough that morning and evening stay two sittings; it is a constant in Library, not a setting.

## Revisited: in percent, a report is measured against Amount read

Measuring every report against the last Bookmark counted reading twice. Paging back moved the
Bookmark and recorded nothing. Reading on from there then credited the stretch between the two
positions a second time. On the Pi, two books fed only by a Kindle showed 39.07% in the app
against 36.67% on the device, and 101.36% against 100%. A reader tracking in percent sees both
figures side by side, so the gap is plain.

For a LibraryEntry tracked in **Percentage**, a report is now measured against Amount read as a
percentage, not the last Bookmark. After a forward report, Amount read is exactly what the device
said. A report at or below Amount read still records nothing, the Bookmark still moves, and
sessions still never subtract. Reports within a sitting still grow one session. Where Amount read
cannot be put as a percentage (pages logged against a book of unknown length), the Bookmark
stands in as before, and paging back on that book can still be counted twice: with no length
anywhere, there is nothing better to measure against.

A book of known length whose length Catalog cannot be asked for right now is another matter.
A first report was refused (503) then. Now a report is refused when its baseline needs pages
already logged turned into a percent: any report on a percent-tracked book with pages logged, and
the first report on a pages-tracked one with pages logged. Library decides this, not the
endpoint, since the rule is Library's. A report measured percent against percent, or against the
Bookmark, goes through whatever Catalog says.

So a device no longer records a re-read of a percent-tracked book. A re-read's reports are
measured against Amount read like any other, and record nothing until they pass it: nothing at
all once Amount read is the whole book, and only the tail of a book finished short of the end,
from 97% to 99%, say. A re-read is still sessions, not a status (ADR-0010), but for now the reader
logs it by hand. Telling a re-read from paging back by positions alone
was tried and set aside: a Kindle's last page is often 97% or 99%, a reader may log the end by
hand before the device syncs, and a re-read may be given up halfway. Every rule for when a
re-read starts and ends double-counted or lost reading in one of those cases. Recording a re-read
from the device needs the reader to say one has begun, and is left for its own decision.

This goes against the decision above in one respect: for a percent-tracked book, the Bookmark
now decides Amount read after each forward report. It still feeds the total only through the
sessions it makes, and correcting or deleting sessions still leaves it alone. A correction does
not survive the device reading on, though. If a reader shrinks or deletes a device's session, the
next forward report credits Amount read back up to where the device is. A book tracked in
**Pages** keeps the old rule, measured against the last Bookmark. Its reader thinks in pages and
never sees the device's percent beside the total. Books already over-counted are left as they
are.

Amount read is now the baseline, so moving the Bookmark only from where it was read no longer
proves on its own that a difference is credited once. The baseline is therefore worked out after
the Bookmark has moved, inside the same transaction. A report that raced this one has by then
either committed its session, which is counted, or is waiting for this one to finish. That covers
reports racing reports. A session typed in by hand at the same moment takes no lock on the entry
and can be missed from the baseline, crediting the two once each, as a hand log and a device
report always were.

## Consequences

- Every ReadingSession now says whether the reader typed it or a device reported it (`Source`),
  and the web app can show as much. Correcting a device's session keeps it a device's session.
- The server needs the effective page count *before* it can take a first report, since the
  baseline is a percentage, so the endpoint goes to Catalog first rather than alongside — and a
  first report is refused (503) while Catalog cannot be reached, because reading "could not say"
  as "no length" would measure hand-logged pages from zero and count them twice, for good. Later
  reports are percent against percent and take Catalog's absence in their stride.
- The Bookmark is moved only from where it was read, in the same transaction as the session it
  makes, so two reports racing for one book — two devices, or one retrying a request that had not
  failed — credit the difference once; the loser is told to report again (409).
- A device report on a book that was `On Hold` or `Dropped` un-parks it without asking. That is
  the trade: a reader who opens a dropped book on their Kindle to check something will find it
  back under `Reading`, and has the web app to put it back.
- The Bookmark is read-only in the web app. Setting it by hand would make it a second source of
  truth for progress, which is exactly what it is not.
