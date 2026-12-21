# A shared link names who recommends the book

A Reader sends a friend a book with its public page (ADR-0019), and wants the page to say it came
from them: "Kirill recommends this book". The friend may not use ReadingTracker, and anybody they
pass the link on to sees the same page.

## Decision

A **Recommendation** is a Reader recommending a book on their shelf under a name they choose. It
is kept in Library, belongs to the LibraryEntry it was shared from, and is addressed by a code of
16 random bytes. The link is the Book's public page carrying that code: `/books/{bookId}?from={code}`.

- **The name is kept, not written into the link.** A name in the address could be edited to say
  anybody recommends anything. The page asks Library what a code says, and shows the name only when
  the code names this Book.
- **The name is the Reader's to choose.** Share starts from the first name their Google sign-in
  gives, which they can change or clear before sharing, since the link is public. Cleared, the link
  shows the Book alone. At most 40 characters, with control characters taken out.
- **What anybody may read of one is the Book and the name**, at `GET /api/recommendations/{code}`
  (the third read open to a caller with no token, paced by address as the others are). Never the
  Reader, their entry, status, progress or Quotes.
- **A Reader can see and stop theirs** (the Shared links page). Stopping one deletes it, and so does
  taking the book off the shelf. The link still opens the Book's public page, without a name: what
  was sent cannot be unsent, only unsigned.
- **Share sends the link on at once**: the phone's own share menu on a phone, the clipboard
  elsewhere. A browser allows either only just after a tap, and the link is made first, so where
  it refuses, the Reader is shown the link and a button to send it with a fresh tap.

## Considered Options

**The name in the address, signed.** No storage, but a Reader could not stop a link, and the
address would grow a signature nobody wants to paste.

**The Reader's display name, always.** Simpler, but a Google profile name is a full name, and a
Reader may not want it on a page anybody can pass on.

**Recommendations in the Gateway**, beside widget tokens. A code here is not a credential: it lets
nobody act as the Reader, and the Shared links page shows it again, so it is kept as it is rather
than hashed. It is the Reader's content about a book on their shelf, which is Library's.

## Consequences

- A code reveals nothing by its shape and cannot be guessed; one that names nothing, or another
  Book, is ignored and the Book still shows.
- A Reader has at most 500 at a time.
- Previews of a shared link (#306) name the recommender the same way: asked by the code.
