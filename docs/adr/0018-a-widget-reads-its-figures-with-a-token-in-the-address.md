# A widget reads its figures with a token in the address

A home screen widget on a phone shows what a Reader is reading, their Streak and their last thirty
days. It asks every half hour or so, with nobody there to sign in, and the tools such widgets are
made with have nowhere safe to keep a secret. Everything the Gateway lets in so far arrives with a
bearer token (ADR-0001, ADR-0014). This cannot.

## Decision

The Gateway answers `GET /api/widget/{token}` to anyone, where the token is a **WidgetToken**: a
random 256-bit secret it minted for a signed-in Reader and handed over once, as part of the whole
address. It opens that one answer. It is not a DeviceToken, starts `rw_` rather than `rt_`, and is
refused as a bearer token, so an address that gets out gives away some reading figures and no way
to change or see anything else.

- **One per Reader**, in the Gateway's schema, as a SHA-256 hash (ADR-0014 says why not a password
  hash). A new one replaces the old. Getting, replacing and revoking are in person only.
- **The Reader's timezone is kept with it.** The figures are in days, a day is the Reader's own,
  and until now only their browser knew where they were. There is no browser when a widget asks.
- **Library works out the figures**, asked as the Reader the token stands for (ADR-0007). It is told
  the timezone and never learns of the token.
- **A token that opens nothing is a 404 with no body**, whether it was never minted, replaced,
  revoked or is nonsense. Each token has 60 requests an hour (ADR-0013), counted before it is looked
  up, so running out does not tell a real one from a guess either.
- **The answer carries no ids**, of the Reader, the Books or the entries.
- **Asking changes nothing**, so there is no last-used date as a DeviceToken has.

## Considered Options

**A DeviceToken in the address.** Nothing new to mint, but it acts as the Reader everywhere, and an
address is copied, logged and synced in ways a header is not.

**The timezone as a parameter in the address.** It would save storing it, at the price of one more
thing to get wrong when pasting, and an address that answers differently to whoever edits it.

**Remembering the timezone on the Reader.** Better if more than this ever needs it. There is no
Reader record in any service today, and one column for one caller is not a reason to start one.

## Consequences

- The secret is in a path, and paths get written down. The Pi's nginx keeps no log of these
  requests, and the Gateway does not log paths at the level it runs at. Turning request logging up
  in production would undo that.
- A revoked address may go on answering from a cache for up to five minutes.
- A Reader who moves timezone has to make a new address, and paste it into the widget again.
- The widget shares a session that ran past midnight between its two days, and its best Streak is
  over all time. The web's reading page puts the session on the day it began and looks within one
  year, so the two can differ by a little.
- Minutes are as good as what devices report: a sitting's first report has no length (ADR-0015), so
  they run low.
- When Catalog or Library cannot answer, the widget gets an error rather than zeros, which it would
  have shown for half an hour as though they were true.
