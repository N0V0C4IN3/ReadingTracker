# ReadingTracker

A web application for tracking personal reading progress across books — what you're reading, how far you've gotten, and your history of reading activity.

## Language

**Book**:
Catalog metadata for a title — author(s), ISBN, cover image, total page count when known, and, where the provider has them, a description, publisher, publication date and categories — sourced from an external book-data provider, or entered by hand when no provider match exists. A Book is global/shared, not owned by any one Reader, and is cached locally the first time it's referenced rather than re-fetched live on every use; the longer details may arrive later than the rest, looked up in the background once the Book is on a shelf, or when somebody opens it first.
_Avoid_: Title (ambiguous with the `title` field itself), Edition

**Catalog**:
The shared body of Book metadata the whole system draws on — the answer to "what books exist, and what do we know about them" — independent of any particular Reader. Sourced from external book-data providers, or entered by hand when no provider has a match.
_Avoid_: Library (that is one Reader's own collection, which is a different thing)

**Reader**:
A person who uses ReadingTracker: the owner of a Library, of LibraryEntries and of ReadingSessions. Identified by whoever signed in, never by anything the client claims about itself. One Reader's shelf is invisible to every other Reader, and the Books they read are shared while their relationship to those Books is not.
_Avoid_: User (this was the earlier name for exactly this concept; the two were never different things, and everything now says Reader), Account, Profile

**DeviceToken**:
A long-lived secret a Reader mints for one device that cannot sign in with Google — an e-reader, say — and pastes into that device. It acts as that Reader and nothing more: it cannot mint or revoke DeviceTokens, and it never expires on its own; the Reader revokes it by hand. One per device, named, so losing one device signs out only that device.
_Avoid_: API key, API token (they say how, not what), Access token (that is the Google-issued credential the browser holds), Device (the token is the thing the system knows; the device is whatever holds it)

**WidgetToken**:
The secret in the address a Reader gives their phone's home screen widget. Whoever holds the address can read that Reader's widget figures (the Books being read, the Streak, the last thirty days, the year's ReadingGoal and how many Books were finished in it, and the Books finished last) and nothing else: it signs nobody in and changes nothing. A Reader has at most one; a new one replaces it, and it can be revoked. It remembers the Reader's timezone, which the figures' days are in.
_Avoid_: DeviceToken (that acts as the Reader), API key, Share link

**LibraryEntry**:
The association between a Reader and a Book: "this book is in this Reader's library." Holds the current ReadingStatus and the Reader's chosen TrackingMethod for this book. Distinct from the Book itself (shared catalog data) and from a ReadingSession (a record of activity).
_Avoid_: UserBook, Entry (too generic on its own)

**TrackingMethod**:
How a LibraryEntry's progress is expressed: `Pages` or `Percentage`, chosen per-LibraryEntry and changeable at any time. Switching method is a display-time conversion (using the effective page count, which the Reader may override), not a rewrite of past ReadingSessions — each ReadingSession keeps the unit it was actually logged in.
_Avoid_: ProgressUnit

**Effective page count**:
How long a book is *for one reader*: their own page count for the edition in their hands where they have set one, and otherwise the Book's `totalPages` from the Catalog. It is what every percentage and every TrackingMethod conversion is worked out from, and it may still be unknown — a book nobody has a page count for can be tracked, just not as a percentage. A reader's own count belongs to their LibraryEntry and never changes the shared Book.
_Avoid_: Page count (ambiguous — say whose), Total pages (that is the Book's field specifically)

**ReadingSession**:
A discrete, timestamped stretch of reading activity against one LibraryEntry — e.g. "read 22 pages on Tuesday evening." The record of *when and how much* someone read: an amount, in whichever TrackingMethod was active when it was logged, and never the pages it spanned (ADR-0010). It is kept exactly as the Reader stated it, including when that is more than the Book has left in it. Its amount can also be said in pages wherever the effective page count allows, exactly and not stopped at the end of the Book, as the Reader stated it; a ReadingSession in percent of a Book nobody knows the length of has no pages to say. A ReadingSession is either typed in by the Reader or derived from their Bookmark moving forward (past Amount read, for a LibraryEntry tracked in percent), and it remembers which; a device's reports within half an hour of one another are one ReadingSession, growing as the reading goes on, not one each. A LibraryEntry's full reading history is its sequence of ReadingSessions, and re-reading produces new ReadingSessions rather than a new ReadingStatus or a new Book record.
_Avoid_: Log, reading log, entry (these are ambiguous with application/infrastructure logging, which is a separate, non-domain concern), Position (a session says how much, not where), Bookmark (that is where the Reader is now, which is a different thing)

**Amount read**:
How much of a Book a Reader has got through: the sum of their ReadingSessions for that LibraryEntry, worked out on every read rather than stored, so it can never disagree with the history it comes from. Expressed in the LibraryEntry's TrackingMethod where the effective page count allows the conversion, and otherwise in the unit the Reader actually logged. It never exceeds the Book's length — a Reader cannot have read more of a Book than there is of it — so logging past the end tops out at the whole book and is a good moment to ask whether they have finished. Unknown length means nothing to stop at, and it runs on.
_Avoid_: Progress (fine in prose, but ambiguous between this and the percentage shown beside it), Position, Current page, Bookmark (Amount read can only grow; a Bookmark can move backwards)

**Bookmark**:
Where a Reader currently is in a Book, as a percentage, as last reported by a device — the "where", where ReadingSessions are the "how much". A LibraryEntry has at most one, and moving it forward is what a device's reading turns into ReadingSessions; moving it backwards is not reading and records nothing. For a LibraryEntry tracked in pages, forward means past the last Bookmark. For one tracked in percent, it means past Amount read, so after a forward report Amount read is where the device is, and paging back then reading on counts nothing twice (ADR-0015). It feeds Amount read only through the ReadingSessions it makes, so correcting ReadingSessions leaves it alone and vice versa.
_Avoid_: Position, Current page, Progress (that is Amount read), Last synced

**Quote**:
A passage of a Book a Reader chose to keep, in the Book's own words, sent on purpose from the device they were reading it on. It holds the passage, the Reader's note on it if they wrote one, where in the Book it is as a percentage and the chapter when the device knows it, and when it was saved. A Quote belongs to one LibraryEntry, as private as the rest of it, and goes when the LibraryEntry goes. A Quote is a deliberate choice: what a device merely marks while reading is not a Quote until the Reader sends it.
_Avoid_: Highlight (the device's mark on the page, of which only the ones sent become Quotes), Annotation, Clipping (Kindle's word), Note (that is the Reader's own words on a Quote)

**ReadingStatus**:
The current state of a LibraryEntry: `Want to Read`, `Reading`, `Finished`, `On Hold`, or `Dropped`. A LibraryEntry has exactly one current ReadingStatus at a time; it does not itself carry history — history lives in ReadingSessions.
_Avoid_: State (too generic)

**Finished on**:
The day a Reader finished a Book, kept on the LibraryEntry: the Reader's own day when the ReadingStatus becomes `Finished`, or stated outright when the real day is known (an import from elsewhere does), and let go of when the Book is no longer `Finished`. A day, not an instant — it is how a Reader remembers it — and the ReadingGoal counts by the year it falls in. It may be absent on a `Finished` Book whose day nobody knows (an import that says read but not when); such a Book counts toward no year's ReadingGoal. A caller that names no day and no zone gets today's UTC date as a fallback.
_Avoid_: Completed, Read date, Date finished (Hardcover's name for it), FinishedAt

**Pages in a year**:
How much a Reader read in a year: the pages of every ReadingSession in it (the *pages logged*), and the whole effective page count of each Book Finished in the year with no ReadingSession at all, in the month of its Finished on. A Book with any ReadingSession counts by them alone, and one with no known length counts nothing. Whatever is said of days — a streak, an average, the most read Book, the kind of reader — is of the pages logged, since only a ReadingSession has a day, and says so where it gives a share.
_Avoid_: Total pages (that is the Book's field)

**Book page**:
One LibraryEntry in full: the Book's details — description included — and everything the Reader has done with it: status, amount read, Bookmark, every ReadingSession, every Quote, and the pace they add up to. Reached from the Book on the shelf; only a Book on the Reader's shelf has one. Everything the shelf card can do, the Book page can do too.
_Avoid_: About (reads as "about the application"), Book details (that is the Book's own metadata, without the Reader's part), Entry page, Public Book page (that is the Book's alone, for anybody)

**Public Book page**:
One Book as anybody may see it, signed in or not, at an address of the Book's own: what Catalog knows of it, and nothing of any Reader's shelf (ADR-0019). It is the link a Reader sends to someone else. A Reader who opens it can put the Book on their shelf, or go to their own Book page when it is there already.
_Avoid_: Shared page (it is the same page whether or not anybody shared it), Book page (that is a Reader's own LibraryEntry)

**Recommendation**:
A Reader recommending a Book on their shelf to whoever they send its link to: the Public Book page, saying "<name> recommends this book" (ADR-0020). The name is the Reader's choice, kept with the Recommendation rather than in the link, and is all of the Reader the page shows. It is taken back with its Book: when the Book leaves the Reader's shelf, the Recommendation goes and the link shows the Book alone.
_Avoid_: Share (that is the act; the Recommendation is what it makes), Invite, Referral

**ReadingGoal**:
How many Books a Reader means to finish in a calendar year. Set by the Reader, one per year, and only ever the target: how many they have finished is counted from their LibraryEntries' Finished on, never stored, so the two cannot disagree. A year with no ReadingGoal still has a count.
_Avoid_: Challenge (Goodreads' word), Target, Quota

**Streak**:
A run of days one after another on each of which the Reader has a ReadingSession, the days being the Reader's own, midnight to midnight where they are. The one going now counts from today, or from yesterday while today has not been read yet, so a Reader who has not read by breakfast has not lost it. Counted from the ReadingSessions every time, never stored.
_Avoid_: Run (fine in prose, as the page says it), Chain, Habit

**Genre**:
The one of a few plain names (Fantasy, Classics, Programming, …) a Book is counted under when a year is summed up. Worked out from the Book's categories, the provider's own shelf marks, by a fixed rule each time it is shown, never stored or chosen. A Book whose categories say nothing has none.
The Reader's favourite in a year is the one with more books than any other; two level leave none.
_Avoid_: Category or Tag (a Book has several, as its provider gave them), Subject

**Kind of reader**:
What a year of a Reader's ReadingSessions shows about how they read: Weekender, Daily Reader, Juggler, Deep Diver, or Steady Hand when none of the others stands out. Worked out by a fixed rule each time it is shown, never stored or chosen, so it can change as the year goes on. A year with fewer than ten days read has none.
_Avoid_: Role, Badge, Persona
