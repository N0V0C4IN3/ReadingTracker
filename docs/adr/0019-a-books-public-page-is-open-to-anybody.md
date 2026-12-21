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
  and the cover endpoint, whose bytes the page takes its colours from. Searching, listing Books,
  adding one, and all of Library still need a sign-in.
- **A wrong token is still refused.** A caller who sends none may read these; one whose token does
  not check out gets the 401 it gets everywhere, so a revoked device keeps being told so, and a
  bad token never passes for having sent none.
- **A caller with no reader is paced by address** (ADR-0013), behind the Pi's nginx by the address
  it forwards, as for every other such caller. A reader is paced as themselves.
- **The foot is the only part that knows who is looking.** Nobody signed in is asked to sign in;
  a reader can add the Book to their shelf, or open their own Book page when they already have it.

## Considered Options

**Making the Book page itself public.** It is the LibraryEntry; leaving the Reader's part out for
other people would make one page two, by who asks, and the address would still be the entry's.

**Opening all of Catalog.** Search spends the providers' shared quota, and adding a Book by hand
writes to the shared Catalog for good. Neither is something to offer anybody.

**No colours for visitors.** The cover endpoint would stay signed-in only, at the price of a
public page that looks unlike the rest of the app. It is narrow already (two hosts, images, a size
cap), and pacing by address bounds what anybody can do with it.

## Consequences

- Anybody who has, or guesses, a Book's id can read what Catalog knows of it. Ids are random, and
  what they open is what the provider published anyway.
- The first visit to a Book whose longer details were never asked for makes Catalog ask the
  provider for them, on a visitor's request. Each Book is asked for once, then kept.
- The cover endpoint fetches for anybody, a few a minute per address.
