# ReadingTracker

A web application for tracking personal reading progress across books — what you're reading, how far you've gotten, and your history of reading activity.

Built as a portfolio project, with the weight on the back end: several small services, real integration tests against real infrastructure, and architectural decisions written down rather than implied.

## Status

**Catalog**, **Library**, the **Gateway** and **Web** are built, and run for real on a Raspberry Pi behind Tailscale Funnel (ADR-0012, ADR-0016). A reader signs in, finds a book, puts it on their shelf, records what they read, and watches their progress move — end to end, through the real services. A [KOReader plugin](readingtracker.koplugin/) puts an e-reader on the same shelf: it reports how far through the book the device is, sends a passage the reader highlights and picks as a Quote, and can update itself over wifi.

| Service | What it does | Status |
| --- | --- | --- |
| Catalog | Finds books via Google Books and Open Library, caches them, gives them stable ids | Built |
| Library | A reader's own books: reading status, progress, reading history, the year's goal, and Quotes | Built |
| Gateway | Single entry point; verifies the caller's Google sign-in or DeviceToken and names the reader | Built |
| Web | Blazor WebAssembly front end: the shelf, and everything a reader does to it | Built |
| Identity | Maps a Google account to an internal reader | Designed |

On the shelf, each book carries its reading status, a progress bar derived from what the reader has actually logged, and — behind one click each — logging what was read, with its tracking method, and removal. Each book also has a page of its own, with its reading history, the reader's own page count and edition and its Quotes, and a public page anybody can be sent, at `/books/{bookId}`, with the Book and nothing of the shelf. Progress is never stored: Library adds up the book's ReadingSessions every time it is asked (ADR-0010), so the number and the history behind it cannot disagree.

> **Everything through the Gateway now needs a verified token.** It verifies a Google token against Google's published keys, or a DeviceToken against the ones it minted (ADR-0014), discards whatever `X-Reader-Id` the caller sent, and sets that header itself from the token's subject. Only `/health`, a widget's own address (ADR-0018), and what a Book's public page reads (one Book's details and its cover, ADR-0019) answer without one. Locally you sign in without a Google account at all — see [Signing in locally](#signing-in-locally-without-a-google-account).

## What it looks like

The shelf, grouped by status, with the book being read large at the top in its own jacket's colours, and the tabs and the year's goal beside it. A book read on an e-reader also shows where the device last reported it:

![The shelf on the All tab: at the left the status tabs with a count each and a ring for the year's goal; beside them a search field, a large card for the first book being read, with its percentage, pages left, pages a day and when it will be done, then a smaller card for each of the others; one also says how far through the book the e-reader is](docs/screenshots/shelf.png)

Logging a session is one form on the card: say where you stopped.

![A shelf card with the Log reading form open across its foot: the page reached on a slider with buttons either side, Track by set to pages, the day and the minutes under it, and a button saying Log 12 pages](docs/screenshots/log-reading.png)

Each book has a page of its own: the description, the pace and when it will be done at it, the last three weeks of reading, its Quotes, and the sessions behind its progress, each to correct or delete.

![A book's page in its jacket's colours: the cover at the left and under it Log reading, the status, Settings and Remove; beside them the title, author, publisher and genres, how far through, then cards for pages a day, days read and the day it will be finished at this pace, then the description and a bar chart of pages a day in one column, the first Quotes and the history of sessions in the other](docs/screenshots/book.png)

A Quote is a passage highlighted on the e-reader and sent from KOReader's highlight menu with **Save to ReadingTracker**. A book's Quotes open over its page, in book order, under a line marking where each falls and where the reader is now. An opened Quote shows its note, chapter and day, with Copy, Edit note and Delete:

<p>
  <img src="docs/screenshots/quotes.png" width="520" alt="The Quotes side sheet over a book's page on a wide screen: a line from Start to End with a mark where each Quote falls, then the passages with how far into the book each is" />
  <img src="docs/screenshots/quotes-phone.png" width="300" alt="The same Quotes on a phone, in a window slid up over the page, one Quote opened: its passage, its chapter and the day it was saved, and Copy, Add note and Delete" />
</p>

The year of reading at a glance, a tile for each answer:

![Your stats: a yellow banner to play the year as a story, and under it tiles for the longest streak, pages by month, the days read, the days of the week read most, the most read book, the genres, the books finished and the kind of reader, each with a small picture](docs/screenshots/reading.png)

The same year plays as a story, a card at a time over the whole window, and its last three cards can be shared as pictures:

![A card of the story: "This year you are a Weekender", with three reasons, a ray for every day of the year, and Share at the foot](docs/screenshots/story.png)

Finished books say when, and sit in that order; the year's goal opens from the ring beside the shelf, and from the header everywhere else:

![The Finished tab: cards each saying Read, with the day it was finished, newest first](docs/screenshots/finished.png)

![The reading goal menu, open under the shelf's ring: a ring filled by the books finished, the pace and what is left beside it, and the goal between a minus and a plus](docs/screenshots/goal.png)

A device token puts an e-reader on the shelf without a Google sign-in:

![Your devices: two panels under pictures of an e-reader and a phone, with My e-reader listed as Never used and its freshly minted token shown once beneath, and the home screen widget beside them](docs/screenshots/devices.png)

An export from Hardcover, Goodreads or StoryGraph lands in one go, and the shelf goes back out as one CSV all three take in:

![Import and export, with Goodreads picked: the steps to export, the file's books counted by status and one button to import them, then the export; on the right the file's books grouped by status with their authors and finish days](docs/screenshots/import.png)

The shelf on a phone, and the account menu:

<p>
  <img src="docs/screenshots/phone.png" width="300" alt="The shelf on a phone, on the Reading tab: the same cards in one column, each with a wide Log reading button and a round one to remove it, and a round search button in the corner" />
  <img src="docs/screenshots/account-menu.png" width="420" alt="The account menu: who is signed in, then Your shelf, Your stats, Devices and Import and export, each with an icon, a Language row with a switch between EN and UA, and Sign out under them" />
</p>

The site is in English and Ukrainian. The switch is in the account menu, and at the top of the welcome page:

![The same shelf in Ukrainian: Ваша полиця at the top left, the status tabs under it, and the book being read with its pages left, pages a day and when it will be done](docs/screenshots/shelf-ukrainian.png)

Turned on its side, a phone shows the shelf as a row of covers to swipe through, the one in front named below:

![The shelf on a phone held sideways: the covers of the books being read and wanted in a curved row with their reflections, one in front and its title and author under it](docs/screenshots/phone-landscape.png)

Signed out, the welcome page is a book read from 0% to 100%: a line runs down it as the reader scrolls, past the app's own cards, to a saying about reading at the end:

![The top of the welcome page: "From the first page to the last" in gold, the dev sign-in, a fan of book covers with one in front and named, and the line starting down the page, past Put it on the shelf at 0% and Say where you stopped at 31%, each beside a card from the app](docs/screenshots/welcome.png)

The pictures are of a local run with the dev sign-in and a made-up shelf; the token shown was revoked as soon as the picture was taken.

## Running it locally

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download) and Docker.

```bash
# 1. Start Postgres
docker compose up -d

# 2. Configure the Google Books API key (see below)
cp .env.example .env   # then fill in GOOGLE_BOOKS_API_KEY

# 3. Run the services, each in its own terminal
dotnet run --project src/ReadingTracker.Catalog   # http://localhost:5103
dotnet run --project src/ReadingTracker.Library   # http://localhost:5110
dotnet run --project src/ReadingTracker.Gateway   # http://localhost:5100
dotnet run --project src/ReadingTracker.Web       # http://localhost:5200
```

> **Port 5200 is not arbitrary.** It is the JavaScript origin registered with this project's Google OAuth client, and sign-in fails from anywhere else. The same goes for the redirect path `/authentication/login-callback`.

**Or, all four services in one command:**

```bash
docker compose --profile services up --build
```

This still starts Postgres — `--profile services` adds the four .NET services on top, each in its own container, each still on the ports above. `--build` picks up code changes; drop it once the images already reflect what you're running. Plain `docker compose up` (no profile) starts Postgres only, because container rebuilds are slower than `dotnet run`'s edit/rebuild loop, and the four containers would just be in the way while actively changing one service's code.

### Signing in locally, without a Google account

Run either way above and Web greets you with a **"Sign in (dev)" button**, not Google, which signs
you in as `dev-reader`. To be someone else, open `/authentication/login` and type any reader id —
`ada`, anything: your own shelf, your own entries, invisible to every other reader. Sign out and
back in as another to watch that hold. Nobody needs a Google account, and nothing touches a real one.

This is on because both halves opt in, and both are local-only. The Gateway mints these tokens only
when it is in the Development environment *and* `DevSignIn:Enabled` is set (ADR-0008) — `dotnet run`
and `docker compose` each set both. Web swaps Google's sign-in out for it only when served in the
Development environment, via `wwwroot/appsettings.Development.json` (ADR-0009). Neither condition
can hold in a deployed environment, and neither works without the other.

Two things follow from tokens being minted per Gateway process:

- **Restarting the Gateway invalidates the token your browser is holding** — its signing key is
  generated fresh every start and never written down. Web notices the `401`, mints a replacement
  and retries, so in practice a restart is invisible. You do not need to sign in again.
- **To drive the API by hand**, get a token the same way Web does:

  ```bash
  TOKEN=$(curl -s -X POST http://localhost:5100/dev/sign-in \
    -H 'Content-Type: application/json' -d '{"readerId":"ada"}' | jq -r .idToken)

  curl http://localhost:5100/api/library -H "Authorization: Bearer $TOKEN"
  ```

**To exercise the real Google sign-in instead**, set `DevSignIn.Enabled` to `false` in
`src/ReadingTracker.Web/wwwroot/appsettings.Development.json`. The two are alternatives — with dev
sign-in on, Google's OIDC stack is not registered at all, which is the point of it being a switch.

Anybody with a Google account can sign in. The OAuth client is in Google's *Testing* status, which lets in only the test users listed there, but [not when an app asks for no more than a name, an email address and a profile](https://support.google.com/cloud/answer/15549945), as this one does: then anybody may, and with no warning. Nothing here keeps a list either. Each reader has a shelf of their own, so a stranger who signs in sees only an empty one. Asking Google for any more than those three scopes would bring the list back.

With the Gateway up, one address reaches everything: `/api/books/…` goes to Catalog and `/api/library/…` to Library — but only with a token it has verified, so `curl` alone gets you a `401`. Sign in through Web, or mint a dev token as above, to see it work.

Web talks to the Gateway across origins, so the Gateway only answers requests from Web's own origin — `AllowedOrigins` in its configuration — rather than from anywhere. Web itself never talks to Catalog or Library directly; it only knows the Gateway's address.

Web sends the **ID token** Google issued at sign-in, not an access token: Google's *Web application* OAuth client type cannot complete the authorisation-code exchange from a public client such as a browser (there is no client secret to send, and Google — unlike most OIDC providers — has no PKCE-only exception for this client type), so sign-in uses the implicit `id_token` flow instead. That token is also exactly what the Gateway needs, since ADR-0001 has it validating ID tokens.

The two services can still be called directly on their own ports, which is how you drive them by hand locally. That is exactly what must be impossible once deployed: anything that can reach them directly can claim to be any reader by setting a header. See ADR-0007.

Each service exposes `/health`, and each answers `{"status":"Healthy","version":"1.2.0+2a90984"}` (its build, docs/releasing.md) only when it can actually reach its own database. Catalog, Library and the Gateway share one Postgres instance but own separate schemas and never read each other's tables; the Gateway's holds DeviceTokens and WidgetTokens and nothing else (ADR-0014, ADR-0018).

> **Ports.** Postgres is on **55432**, deliberately off the default port so it doesn't collide with anything already installed locally. Every port in `docker-compose.yml` answers this machine only, since anybody who can reach them can be any reader; another device needs something in between, such as `tailscale serve`.

### The Google Books API key

You need one. Google quotas *keyless* access to the Books API at **zero** requests per day, so book search cannot reach the live API without a key.

1. Create a project at [console.cloud.google.com](https://console.cloud.google.com/).
2. Enable the [Books API](https://console.cloud.google.com/apis/library/books.googleapis.com).
3. **APIs & Services → Credentials → Create credentials → API key**.
4. Put it in `.env` as `GOOGLE_BOOKS_API_KEY`.

`.env` is gitignored. Deployed environments supply configuration directly rather than through a file. Open Library needs no key and is used as a fallback.

### A home screen widget's address

`GET /api/widget/{token}` answers without a sign-in, for a phone widget to ask every half hour: the books being read, today, the streak, the last 30 days, the year's goal and the books finished last (ADR-0018). Get the address from **Devices → Home screen widget → Get widget URL**. It is shown once; **New URL** replaces it and **Revoke** ends it. Its days are in the timezone of the browser it was made in.

Locally, by hand, with the `TOKEN` from above:

```bash
curl -s -X POST http://localhost:5100/api/widget-token -H "Authorization: Bearer $TOKEN" \
  -H 'Content-Type: application/json' -d '{"timeZone":"Europe/Kyiv"}' | jq -r .url
```

## The Catalog API

| Endpoint | Purpose |
| --- | --- |
| `GET /health` | Healthy only when the database is reachable, with the build's version |
| `GET /api/books/search?isbn=` | Find a specific edition |
| `GET /api/books/search?title=&author=` | Find candidates; author narrows the search |
| `GET /api/books/{bookId}` | Read a stored book |
| `POST /api/books` | Add a book by hand when no provider has it |

Search consults Google Books first, then Open Library. Three outcomes are deliberately distinct:

- **`200` with results** — found.
- **`200` with an empty list** — the providers answered, and nobody has this book.
- **`503`** — no provider could be reached, so we genuinely don't know. Reporting "no results" here would tell you a book doesn't exist when we simply couldn't ask.

Books are cached the first time they're referenced, so repeat lookups don't hit a provider again, and every book gets a stable id that other services can point at. The longer details of a book on somebody's shelf (description, publisher, categories) are looked up in the background, before it is opened (ADR-0022).

## Tests

```bash
dotnet test
```

Integration tests boot the real application in-process against a throwaway Postgres (via Testcontainers), and drive it over HTTP rather than reaching into internals. External book providers are stubbed at the network boundary, so the real provider code — including how it parses each provider's JSON — runs under test while no test ever touches the live APIs.

Docker must be running.

### Building and testing before each commit

There is a pre-commit hook that runs the same build and tests, so a broken build is caught locally
rather than in CI several minutes later. It is opt-in per clone — git will not run a hook out of a
tracked directory unless you point it there:

```bash
git config core.hooksPath .githooks
```

It skips documentation-only commits, and `git commit --no-verify` bypasses it for a work-in-progress
commit. It builds into `artifacts/` rather than `bin/`, so it neither fights a locally running
service for its own assemblies nor disturbs your incremental build state.

CI still runs build and test on every PR regardless — the hook is the fast local echo of it, not a
replacement.

### A restore that fails on a vulnerable package

`Directory.Build.props` turns NuGet's audit on for every project and makes a high or critical
advisory — on a package referenced directly or pulled in transitively — a restore *error*
(`NU1903`, `NU1904`). So a restore can fail, locally or in CI, on a commit that changed nothing:
an advisory was published against something already in use. That is the gate doing its job. The
fix is to move to the patched version (`dotnet list package --vulnerable --include-transitive`
names it), and Dependabot usually has the pull request for it open already — it watches the NuGet
packages, the Dockerfiles' base images and the workflows' Actions weekly.

## Design documentation

- [`CONTEXT.md`](./CONTEXT.md) — the domain glossary. Worth reading first: it defines every term used here, from `Book` and `LibraryEntry` to `Bookmark` and `Quote`, and is deliberately free of implementation detail.
- [`docs/adr/`](./docs/adr/) — architectural decisions and, more usefully, why the alternatives were rejected.
