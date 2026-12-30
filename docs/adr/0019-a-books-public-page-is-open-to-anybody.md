# A Book's public page is open to anybody

A Reader wants to send a friend a book, and the friend may not use ReadingTracker yet. The Book
page cannot be that link: it is one LibraryEntry, addressed by the entry, and holds the Reader's
status, ReadingSessions and Quotes. And everything through the Gateway has needed a sign-in except
`/health` and a widget's address (ADR-0018).

## Decision

A Book gets a **public Book page** at `/books/{bookId}`, which anybody with the address can open,
signed in or not. It shows the Book, which is Catalog's and nobody's: cover, title, authors,
description, categories, edition line, in the jacket's colours. It is addressed by the Book, so
nothing of any shelf can reach it.

- **Two reads are open to a caller with no token:** one Book's details (`GET /api/books/{id}`)
  and the cover endpoint. Searching, listing Books, adding one, and all of Library still need a
  sign-in.
- **The jacket comes through the cover endpoint**, which fetches only from the two hosts covers
  come from, and Open Library's own collections on the Internet Archive when it is sent on
  there, and hands on only plain pictures. Loaded from there by
  the browser itself, it would tell those hosts of everybody the link is sent to. The page's colours
  are read from the same bytes, which the browser has kept.
- **The page asks with no token**, even when somebody is signed in: a stale one would be refused,
  and a page anybody may see should not tell a reader their session has ended.
- **A wrong token is still refused.** A caller who sends none may read these; one whose token does
  not check out gets the 401 it gets everywhere, so a revoked device keeps being told so, and a
  bad token never passes for having sent none.
- **A caller with no reader is paced by address** (ADR-0013, which this amends), behind the Pi's
  nginx by the address it forwards: 60 a minute, which the Book's details and the covers share. A
  reader is paced as themselves.
- **The foot is the only part that knows who is looking.** Nobody signed in is asked to sign in;
  a reader can add the Book to their shelf as any status the shelf's search offers (Want to read,
  Reading, Finished), or open their own Book page when they already have it.

## Considered Options

**Making the Book page itself public.** It is the LibraryEntry; leaving the Reader's part out for
other people would make one page two, by who asks, and the address would still be the entry's.

**Opening all of Catalog.** Search spends the providers' shared quota, and adding a Book by hand
writes to the shared Catalog for good. Neither is something to offer anybody.

**No colours for visitors.** The cover endpoint would stay signed-in only, at the price of a
public page that looks unlike the rest of the app. It is narrow already (two hosts, images, a size
cap), and pacing by address bounds what anybody can do with it.

## Consequences

- Anybody who has a Book's id can read what Catalog knows of it. Ids cannot be guessed (they are
  UUIDv7: 74 random bits, after the time the Book was first stored, which they do give away).
- What they open is what the provider published, except for a Book entered by hand: its title,
  authors and description are what its Reader typed, shown on this app's address to whoever they
  send it to. Its cover can only be from a cover host. It could once be from anywhere, and a
  signed-in reader's browser loaded it from there, which told that server who was looking: now
  Catalog refuses any other, and the site's Content-Security-Policy loads none.
- The first visit to a Book whose longer details were never asked for makes Catalog ask the
  provider for them, on a visitor's request. Each Book is asked for once, then kept.
- The cover endpoint fetches for anybody, up to 60 covers of at most 2 MB a minute per address.
