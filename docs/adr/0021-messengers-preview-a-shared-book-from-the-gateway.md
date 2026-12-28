# Messengers preview a shared book from the Gateway

A shared Book's link (ADR-0019, ADR-0020) is mostly pasted into a messenger. Telegram, WhatsApp,
iMessage and the rest show a preview under it from the page's Open Graph tags: a title, a line,
a picture. The app is a Blazor WebAssembly page whose `index.html` names no book; a messenger's
fetcher never runs it, so every link previewed as the bare word "ReadingTracker".

## Decision

**The Pi's nginx sends a messenger's fetcher to the Gateway, which answers with the tags and draws
the picture.**

- **Fetchers are known by user agent**, by their own names only: an app's in-app browser that
  says its app's name (Snapchat's does) must not be taken for its fetcher, or the person tapping
  the link would get the tags and never the book. nginx maps the names they give themselves (`TelegramBot`,
  `WhatsApp`, `facebookexternalhit`, `Twitterbot`, `Discordbot`, `Slackbot` and others) and, for
  them alone, rewrites `/books/{id}` to `/api/previews/books/{id}`, keeping `?from=`. Everybody
  else gets the app as before. A fetcher not on the list gets the app's page, which is what every
  fetcher got before.
- **The page is tags and one link.** `og:title` is the Book's title, "Ana recommends
  Frankenstein" when the link's code names somebody for this Book; `og:description` is the author
  and the start of what Catalog says of it; `og:image` is the card; all addresses are absolute,
  on `PublicOrigin`. Every value is HTML-encoded.
- **The card is drawn on the Pi, in the app's look.** SkiaSharp draws 1200×630: the dark page,
  the washes of the jacket's colours (`JacketPalette`, the same reading as `js/coverPalette.js`),
  the frosted card, the cover or its initial, the title and author, and "Ana recommends" in the
  jacket's accent. The logo above them is a see-through white, the same on every book, so that the
  cover and the title are seen first; ReadingTracker's own card has it in gold and green. The title is in Besley 900 with the letter spacing of the title on the book's
  page, so the picture and the page it opens match; everything else is in Inter. Both are built
  into the Gateway, so the card does not depend on the fonts of the machine it runs on. The page's
  copy of Besley has only Latin. The Gateway's has Greek and Cyrillic too, but a title with a letter
  of either is drawn whole in Inter, so that it is never in two fonts and never in a Besley the page
  does not show. A title, author or name in a script Inter does not have (Chinese, Arabic, emoji)
  is left off the picture rather than drawn as boxes; the messenger shows it in the tags beside it. A cover is decoded no larger than the card
  needs, and not at all past 16 megapixels.
- **Nothing of the Reader but the name.** The Gateway asks Catalog for the Book and Library's
  public read for the code (ADR-0020), with no reader, as anybody could. The cover is fetched with
  the cover endpoint's own checks: from a cover host, an image, no larger than a cover.
- **Drawn once.** A card is kept in memory for a day under what it shows; the image's address
  carries a hash of the same, so a changed title or a name taken back is a new address and is
  fetched again. A kept card naming nobody is handed back without asking Catalog or Library
  anything; one naming somebody asks Library each time, so a link taken back (its book off the
  sharer's shelf) stops saying who sent it at once. A cover that did not come is tried again after five minutes. At most two
  cards are drawn at once.
- **An outage is not a preview.** When Catalog or Library does not answer, what is shown (the
  plain ReadingTracker card, or a book's card without its name) is logged and sent as not to be
  kept, since messengers keep previews long.
- **Paced as any caller with no token is**, by address (ReaderPace).

## Considered Options

**Server-side rendering of the app.** Blazor WebAssembly has no server to render on here; adding
one for a handful of tags would change how the whole frontend is built and served.

**Tags written into `index.html` for every visitor.** The page is static and shared by every
address. Writing it per request means a server in front of every visit, not only a messenger's.

**A ready-made card service.** It would be told every book shared and the name on it, which is
more than ADR-0020 lets anybody see, and it is a dependency outside the Pi.

**Plain tags with the cover as the image.** Less to build, but a cover is the wrong shape for
`summary_large_image`, the cover hosts' images are small and some messengers will not fetch them,
and the name would not be on the picture.

## Consequences

- A messenger keeps its own copy of a preview. A link shared before this, or before a change, can
  go on showing the old one; Telegram's @WebpageBot and Facebook's Sharing Debugger refetch.
- A fetcher that does not name itself, or names itself as a browser, gets the plain page. The list
  is in `deploy/pi/web/nginx.conf`.
- The Gateway carries SkiaSharp's native library (`SkiaSharp.NativeAssets.Linux.NoDependencies`,
  which needs no fontconfig) and about 1.4 MB of fonts.
- `/api/` addresses ending in a picture's extension are answered by nginx as the app's files, so
  the card's address has none.
