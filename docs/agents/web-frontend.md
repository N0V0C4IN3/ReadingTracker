# What the web frontend already has

Most review findings on `ReadingTracker.Web` PRs are a second copy of something that already exists: status colours copied a fourth time, `ReaderDays.Of` written again inline, a second cover flow beside `CoverFlow.razor`. Before writing a helper, a rule, a JS module or a style, find its row here and use the existing piece. If you add a new shared piece, add its row.

## What the site says (`Words/`)

Every text a reader reads or hears lives here, and `tools/check-web.sh` fails on one written anywhere else (ADR-0023). A new text is a member of its part's class, named for what it says, with both languages in it: `Say("Log reading", "Записати читання")`. The page has `@ShelfWords.Empty`.

| Job | Use |
| --- | --- |
| A text for a part of the site | That part's class: `ShelfWords`, `BookWords`, `ProgressWords`, `LogWords`, `QuoteWords`, `ShareWords`, `SearchWords`, `GoalWords`, `StoryWords` (Your stats), `KindWords`, `PosterWords`, `DeviceWords`, `ImportWords`, `SignInWords`, `WelcomeWords`, `PageWords` (the account menu and the page that is not there); `CommonWords` for Save, Cancel, Today and "could not be reached" |
| A text with an amount, a status or a title in it | A function given the thing itself (`LogWords.Log(36, "Pages")`), never an English phrase already made of it: another language words the whole of it differently |
| A sentence with one part set apart, a link or a name in bold | A `Phrase`, drawn with `<Marked In="@X" Context="words"><a …>@words</a></Marked>` |
| A text to show later: why something failed, a note | Keep what to say, not the text: `Func<string>? _problem = () => CommonWords.Unreachable`, or the problem itself. A `static readonly` or a parameter's default holds no text either |
| Numbers as text: "12.5", "36 pages", "12%", "5 books", "under a page", "3 weeks ago", durations, "186 of 490 pages", a rate, a day | `Figures` (`Much` for an amount in the unit it was logged in) |
| A genre in words; `Genre.Of` gives its key | `GenreWords` |
| The language now, and changing it under a page already drawn | `Spoken` (`Now`, `Switch`). A component hears of it by being a `SpokenComponent`, which `_Imports.razor` makes every one; a base class of your own starts from it |
| The reader picking a language; which one a visit starts in | `LanguageSwitch`; `ChosenLanguage` and the script in `index.html`'s head |
| A word beside a number, in Ukrainian | `Noun` in `Words/Ukrainian.cs`: `Noun.Page.For(n)` beside it, `Of(n)` after "з", `After(n)` after a verb, and `Count…` for both together; `Ukrainian.By` for anything else that has forms |
| A day, a month, a time, a weekday | `Dates` (`Short`, `Long`, `WithYear`, `Weekday`, …), never `ToString("d MMM")`, which writes in English whatever the page is in |
| A number on the page, in a field, and typed by a reader | `Figures.Trim` or `Whole`; `Figures.InField`; `Figures.Typed`, which takes a comma and a point, or `TypedPages`, which also takes "1,234" and "1 234". In a style, a path or an address: `StoryCardView.Percent` or `CultureInfo.InvariantCulture`, never `Figures` |
| A style only Ukrainian needs | `:lang(uk)` beside the rule it changes. A heading with a letter-spacing has `calc(… * var(--tight))` (`css/type.css`) |
| Words in `index.html` itself | `data-uk` beside the English |
| Words a script writes itself | `js/words.js` |

## Rules and numbers (`Services/`)

| Job | Use |
| --- | --- |
| The day a session belongs to (the reader's zone, not UTC) | `ReaderDays.Of` |
| A status's words, the full list, what a book can be added as, "wanted and not begun" | `ReadingStatuses` (`Label`, `All`, `AddableAs`, `NotBegun`; `Standing` for a status and how far through, in a line) |
| Shelf order: grouping by status, finished books newest first | `ShelfOrder` (`ByStatus`, `Rank`) |
| What the shelf shows: a status tab's books, or what a search on the shelf finds | `ShelfView` (`OnTab`, `Matching`; `Large` for the one book a wide shelf shows large, `CountOn` for a tab's count) |
| Which build this is, as a label (`v1.2.0 · 2a90984`) | `BuildVersion.Current`, `BuildVersion.Label` (docs/releasing.md) |
| How much of a book is read (pages, percent, nothing, unknown length) | `AmountRead`. Library works it out; a display only reads it |
| Where an open Log reading form stands: the place said, kept through a change of unit, the amount to send and the button's words | `LogPlace`; a stop's range is `StopRange` |
| A History day being restated, and a day as Library is told it | `StatedDay` (`Midnight`) |
| The colour a book in hand has got to, green to amber | `Warmth.Of`, put on a card as `--warmth` |
| A Quote as text to paste somewhere: the passage in quotes, then author and title, never the note | `QuoteText.ForCopy` |
| Authors and imprint as a byline, the edition line's facts, the letter on a cover with no picture; a search result's title, authors and length, each in words when it is not known | `BookText` (`Byline`, `EditionFacts`, `Initial`; `Title`, `Authors`, `Length`) |
| Adding a book as the status the reader picked (Finished meaning today), and what to tell them when the status did not take | `GatewayLibraryClient.AddAsPickedAsync`, `Shelved.NoteFor` |
| Whether one Book is on the reader's shelf, without reading the shelf | `GatewayLibraryClient.GetEntryForBookAsync` |
| A shared book's address (the public page and a recommendation's code), and sharing one: made, read | `ShareLinks.For`; `GatewayLibraryClient.RecommendAsync`, `ReadRecommendationAsync` |
| A request anybody may make, sent with no token (a Book's public page) | `GatewayAuthorizationHandler.Anonymously`; `GatewayCatalogClient.CoverAddress` for a jacket from the allowed hosts only |
| A cover URL inside a `style` attribute | `CoverCss.Url` |
| A cover drawn larger than on the shelf, where Google's 128-pixel thumbnail blurs | `LargeCover.Of` |
| The one plain genre a book is counted under, out of its many categories | `Genre.Of` |
| Every cover on the shelf, once each, in shelf order (what gets fetched ahead of the reader) | `ShelfCovers.Of` |
| Sessions grouped by day, one day's pages, a year of reading | `SessionDays`, `DailyPages`, `ReadingYear` |
| Another site's export coming in (Hardcover, Goodreads, StoryGraph) | `LibraryExport.Parse` |
| The shelf going out: whole or not at all, then as Goodreads' CSV | `ShelfFile.Of` (file, empty, not loaded, signed out); `GoodreadsCsv.Write`, whose columns and status-to-shelf table the importer's Goodreads entry reads too |
| CSV cells, quoted and unquoted, either way | `Csv` (`Read`, `Write`) |
| An ISBN's shape, and its ten- and thirteen-digit forms | `Isbn` (`Normalise`, `TenOf`, `ThirteenOf`) |
| The day a book was finished, while it still is | `ShelfOrder.FinishedOn` |
| Finishing a book, and which day: the Reader's today, a stated day, or unknown | `GatewayLibraryClient.FinishAsync` / `AddAsFinishedAsync` with a `FinishedDay` (`Today`, `On`, `Unknown`; `FromExport` for an import's blank-or-dated day). `SetStatusAsync` / `AddAsAsync` take every other status and refuse Finished |
| What went wrong on the Devices page, in words | `DeviceProblems.Said` |
| Goal pace, reading pace | `GoalPace`, `ReadingPace` |
| "The shelf changed", for the header's goal badge | `ShelfChanges`. `GatewayLibraryClient` already raises it after a status change or a removal |
| The longest search Catalog takes | `BookSearch.MaxQueryLength` |
| The shelf as the reader left it: its tab, its books, the cover flow's; and where they were down it | `ShelfMemory`; `ShelfPlaceKeeper` |
| A phone held on its side | `Orientation` (scoped; watches the phone turning) |
| A window wide enough for the wide layouts, where a stylesheet cannot do it alone (which card is large, how many days fit) | `WideScreen` (scoped; `Services/MatchedMedia.cs`) |
| Whether what opens is a phone's sheet or a wider window's panel or menu, where the two hold different things | `PhoneScreen` (scoped; `Services/MatchedMedia.cs`) |
| The year's goal, wherever it shows: loaded once, kept in step with the shelf | `GoalKeeper` (scoped; `StartAsync`, `Shown`, `Changed`) |
| A book's jacket flying between the shelf and its page (open, back arrow, browser back, the deck) | `js/coverFlight.js` (view transition `book-cover`); a page that lands it gives its cover `data-entry` |

## Components

| Job | Use |
| --- | --- |
| Jackets at an angle, steerable | `FlowStage`. `CoverFlow` (welcome) and `ShelfDeck` (sideways shelf) both wrap it |
| The shelf's cards upright: the open tab or a search, cards kept across both | `ShelfCards`, each card a `ShelfEntry`: its status, Log reading and Remove, and nothing else to press. What is done to a book less often is on its page |
| Finding a book on a phone: the round button and its window, the shelf narrowed as it is typed in and the library under it | `FindBook`; a book is a card, its words `FindRow`, a book not on the shelf yet, opened in it, `FindPage`. A wide screen's field and results are Home's own |
| Why the library could not be searched, in words; a book added by hand | `SearchProblem`, `AddByHand` (both searches use them) |
| What opens over the page | `Sheet`, `Popup`, `CardPanel`, `Question` (`ui-overlays.md` says which), with `CloseButton`, and `Problem` for why something did not take |
| One of two (Track by, Today or Yesterday); a number between − and + | `Choice`; `NumberStep` |
| The icons on buttons and rows | `Icons`, one set of lines: add to it rather than writing a path in a page |
| Log reading, the same on a card and on the Book page | `LogReading`, behind `LogButton`; the slider is `StopSlider` |
| A History, on the Book page only: its days; on a phone one of them and its correction, as steps of a sheet | `SessionHistory`; `DaySheet` |
| A status picker; its rows alone | `StatusSelect`; `StatusRows` |
| Progress bar, pace stripe, pages chart | `ProgressBar`, `PaceStripe`, `PagesChart`. Wide, a book's figures are a row instead: `BookFigures` on its page, `BigCard` on the shelf's large card, both from `ReadingPace` |
| A device's row; its glyph (or the widget's phone); its state as a pill; when it was used and added, in words | `DeviceRow`, `DeviceGlyph`, `DevicePill`, `Services/DeviceDates`. What a row asks before it takes something away is `DeviceQuestion` |
| What can be done to a row, behind a ⋯ on a phone: a `Sheet` of rows, with what it is about at its head if wanted (a device, the widget URL) | `MoreMenu`, its rows `MoreRow`. Wider, the row shows its own buttons |
| A tile of Your stats | `StatsTile` |
| The welcome page: the deck, the line down it, and the app's own cards with nobody behind them | `Welcome`, with `WelcomeSamples` and `js/welcomeLine.js`. A card is a sample when its host is (`EntryHost.Sample`, `LogReading.Sample`): it changes on the page and asks the Gateway for nothing |
| The logo, as wide as what it is put in | `Logo`. Its outlines are in `index.html`, a letter each, with a copy for the preview picture in the Gateway (`Previews/Logo.svg`), and its colours are the header's (`--header-read`, `--header-left` in `css/app.css`) and `--marker`. The icons are `mark*.png` and `mark.svg`: give a new one a new name, because phones keep an old icon under its old address |
| The busy placeholder, for every wait after the first: the finished logo in the middle, its marker blinking | `Settling`. It carries `data-waiting`, which is how `js/opening.js` knows the page is not ready. A wait drawn any other way needs that attribute only if there is no page to show yet: the shelf's ghosts and a book's own colours are one, and the opening lands on them |
| Whether somebody has signed in on this device, which decides how the next visit opens and nothing else | `RememberedReader` (`SeenAsync` from the layout, `ForgetAsync` on signing out) |
| Fetching the shelf's covers in the background, so a tab opened for the first time has its jackets | `CoverWarmer` (once, on the shelf), driving `js/coverWarm.js` |
| Running the Book page's code once while the shelf is idle, so the first book opened after a load does not freeze | `BookPageWarmUp` (in the layout, on the shelf, once per load). A new heavy piece on the Book page belongs in its `pieces` too |
| Asking before removing a book, prompting to finish one | `RemovePrompt`, `FinishPrompt` |
| Exporting the shelf as a file (the Import page's foot) | `ShelfExport` |
| A secret shown once, with a copy button (a device token, the widget URL) | `SecretReveal` |
| Getting, replacing and revoking the widget URL (the Devices page's second panel) | `WidgetAddress`, under `WidgetPicture` |
| A book the library found, as a card under the shelf | `LibraryCard`: a row up to 1199px, the shelf's own card surface on a wide window (`Full`, `css/search.css`). Opened, it is `BookPreview` |
| A book from the top: its jacket (`Held` keeps its place on a page opened cold), then title, byline, categories | `BookJacket` and `BookIdent` (the Book page, which `BookReading` lays out twice, and a Book's public page) |
| A cover's larger picture faded in over the small one | `LargerCover` |
| A page in its book's jacket colours, its header too, put back when it is left | `JacketColours` (driving `js/coverPalette.js`). The header's logo, goal and monogram take their colours from `--header-read`, `--header-left` and `--header-ink`, not from `--amber`, so a jacket repaints them |
| The back chevron at the top left of a page about one book | `BookBack` |
| Share on the Book page: its button mirroring the back arrow, and the panel that names who recommends it and sends the link | `BookShare`, which opens `SharePanel` (styles in `css/share.css`) |
| "Ana recommends this book" on a Book's public page, asked of Library by the link's code | `RecommendedBy` |
| Your stats, a year told as full-screen cards | `Pages/Reading` is the page: the year at a glance, a tile a card with a small picture of it, `StatsPicture` (`css/stats.css`). `StoryPlayer` is the story over it, opened by `?card=` in the address, and turns the cards; `StoryCardView` draws one, `StoryEveryDay` the one with a dot for every day, `StoryJacket` a jacket on either, `StoryBook` a whole book in 3D (`css/story-book.css`). `StoryShare` is the sheet that shares one of the last three (`css/story-share.css`), as a picture whose words are `Services/Poster` and whose drawing is `js/poster.js`. Which cards a year has is `Services/YearStory`, what they say `StoryWords`, the kind of reader and its marks `ReaderKind`, all over `ReadingYear`. The marks for each day (the dots, the burst) are drawn by `js/story.js` from one string (`StoryMarks`), not by Blazor: drawn in .NET they froze a phone for over half a second. Which tiles are two wide, so the rows come out full, is `StatsTiles`. Styles in `css/story.css` |
| A Quote on its timeline: where it falls, its words folded to two lines until open | `QuoteRow` (the Book page's preview and `QuoteSheet` both draw it) |

## Browser side (`wwwroot/`)

| Job | Use |
| --- | --- |
| Anything leaving or arriving with an animation | `js/motion.js`: add the selector to `LEAVES` (put back with `.is-leaving` until its exit ends) and, to grow its height open, to `GROWS` (`.is-entering`) |
| A phone's window of one size over the page: the slide, the drag, the scrim, the page held behind it, room for the keyboard | `js/slidingWindow.js`, `css/sliding-window.css` (`ui-overlays.md` says why it is built as it is) |
| The two that are one: the search, with its turn to a book's page and the phone's back; and a book's Quotes | `js/findWindow.js`, `css/find.css`; `js/quotesWindow.js`, `css/quotes.css` |
| A book's details dragged between heights | `js/sheet.js`; `focusOpener(id)` puts focus back on what opened a sheet |
| The header going away on a phone while the reader scrolls down, and coming back | `js/headerAway.js` sets `data-header="away"` on the root; `app.css` moves it. The bar needs a `background-color` of its own there: Safari fills the strip behind an iPhone's clock with it |
| What opens from a button in the header | `AccountMenu` (from `LoginDisplay`) and `GoalMenu` (from `ReadingGoalBadge`, whose `Services/GoalKeeper` saves a goal as it is changed; `css/goal.css`), both a `Popup` |
| A phone sheet dragged down by its head to close, its steps, Tab and the focus kept in what is open and given back after; the arrow keys through a menu's rows | `js/dismissSheet.js`, which `Sheet` and `Menu` call (`Menu` is the inside of `Popup` on a wide screen: use `Popup`) |
| Bringing one thing in a scrolling box into view, gliding unless the reader asked for stillness | `js/reveal.js` (`reveal(el)`; `revealGrown(el)` for what moves as it arrives, once it has) |
| A sheet kept above the phone keyboard, the field being typed in kept in sight | `js/liftSheet.js` |
| How the site opens: R \| T for a visitor at the root, for anybody else the name following the download, one of three ways picked at random on each load (coloured from the middle, typed, opened up), then the flight to the page's logo. Something heavy to build on the first page waits for it with `readingTracker.opened` | `js/opening.js`, `css/splash.css`. It lifts the loading screen of `index.html` out of `#app`, so there is no handover to Blazor. The runtime's start stops scripts for up to two seconds, so what moves before the landing is a transform or an opacity given to the browser whole, never drawn frame by frame, with one movement of a node at a time, and no delay on anything that has to arrive (the marker's idle blink and breathing have one): while scripts are stopped Chrome does not start a node's second movement, nor older Safaris one that is still waiting. At a shared book's address it also asks for the book, before there is an app, then for its cover, and has `js/coverPalette.js` (`find`) put its colours on while the site loads; `PublicBook` takes the first answer (`readingTracker.sharedBook`) instead of asking again |
| Reduced motion, view transitions, waiting for an element or for covers | `window.readingTracker` in `index.html` (`prefersStillness`, `transition`, `coversSettled`) |
| Swiping between the shelf's status tabs, from anywhere on its page. Anything new that opens over the shelf is left alone if it is a `dialog` or a `menu`, or its scrim's class ends in `__scrim` | `js/shelfSwipe.js` |
| Keeping and restoring the reader's scroll on the shelf, after another page or the cover flow | `js/shelfPlace.js`, driven by `ShelfPlaceKeeper` |
| Colours taken from a book's jacket: a whole page's (the Book page), or one card's as `--jacket-*` (`wear`, the shelf's large card) | `js/coverPalette.js`. What it remembers of a book includes the finished tokens (`look`), which `js/opening.js` puts on before the first paint |
| A jacket on its way, on a shelf card or in the search window: its place held, a shimmer, a fade in, the initial if it never comes | `js/coverArrival.js` marks each jacket's `data-cover`; `css/covers.css` draws it |
| The stop slider's floor (it can't go behind where the reader was) | `js/stopSlider.js` |
| Whether a folded description shows all of itself already, so Read more is hidden (`data-fits`) | `js/fold.js`, set to watch by `BookDescription` |
| Your stats: the keys and the ten-second clock that turn its cards (the clock is the bar's own CSS animation), a figure counting up, the days and the burst drawn, picking a day | `js/story.js` |
| Copying a link, opening the phone's share menu with a link or a picture, and saying which happened | `js/share.js` (`send`, `copy`, `share`, `canShare`; `sharePicture`, `canSharePicture`), read as `ShareOutcome` / `LinkSent` and worded by `ShareLinks.Said` |
| Saving a text or a picture the page made as a file in the reader's downloads (the shelf's CSV export, a story's poster) | `js/download.js` (`save(fileName, content, type)`) |
| The raw Google ID token | `js/idToken.js`, through `IdTokenProvider` |
| The signed-in reader's token for a script that asks the Gateway itself (a poster's covers) | `ReaderToken`, passed to the script; never read in the script, which would miss the dev sign-in |
| The way in for somebody signed out | The header's round button (`LoginDisplay`). In a sentence, `SignInLink`. As a page's main action, a button calling `Navigation.NavigateToLogin("authentication/login")`. All three come back to the page they are on; a plain link to `authentication/login` ends on the shelf, which is right only there and on the sign-in page itself |
| Recording why a sign-in callback failed | `js/signInDiagnostics.js` |
| Is this a phone | Two phone widths, by what they hold today. `max-width: 40rem` is the page frame, the shelf and Your stats' tiles: `main`, the header and goal badge, the shelf cards (`.entry`), the Book page's head, form fields and the log form, the filters and the search button (and `shelfSwipe.js` asks the same query). `max-width: 560px` is what opens over the page and the other pages: the preview and other sheets, the status menu, settings, the pace stripe, the story of Your stats (with an upright tablet: a container query in `story.css`), import, the Devices page. Put a rule in the block its neighbours are in, and don't add a third. `900px` is a layout break for import; `min-width: 49rem` places the Book page's back arrow in the margin. For a phone on its side, use `Orientation` |
| Is this a wide window | `min-width: 1200px`, and nothing else: the shelf's rail and grid, the search, the Book page's columns, Devices, the wider frame. `css/wide.css` sets every page's width, once; `WideScreen` asks the same. Up to 1399px (an iPad on its side is about 1265px) the shelf is held to two columns and the figures' cards are tighter; a card under 470px wide, up to 1325px, has a smaller jacket |

## Styles (`wwwroot/css/app.css`)

- **Colours.** Green ground, gold for what is the app's own: page titles, the open tab, Search, the header off a book's page, Finished (`--amber`, `--amber-hover`, `--amber-soft`, `--amber-ink`). `--accent` is the reading colour: the shelf's green, a jacket's hue on its page, or a book's own warmth on its card. A page's ground is `--ground`, never `--page`, which is what a jacket's hue is mixed into. The Gateway's link previews keep a copy of these tokens (`Previews/DarkTheme.cs`).
- **The headings' font.** `var(--serif)`, Besley at 700 or 900, for page and book titles and the large figures. `css/type.css` serves it from `wwwroot/fonts/`; a page fetches its Cyrillic file only when it has a Cyrillic heading. Everything a reader operates stays in the system sans.
- **Status colours.** Every status dot reads `--dot`, set in one place in `app.css` from the statuses' own tokens, on a card and in a list alike: `--status-alive` (want to read, reading), `--status-done` (finished), `--ink-faint` (on hold, dropped). Never from `--accent`, which a jacket repaints. Add a new list's class to those selectors (and to the ring rule under them). Don't write the colours again.
- **Pop-ups, menus and sheets.** See `ui-overlays.md`.
- **A capped, scrolling list.** An item whose `overflow` is not visible may be squeezed below its content in a flex column with a capped height, rather than the column scrolling: give the list's items `flex-shrink: 0`.
- **Show more / Show less.** A fold toggle is `.button .button--small .book__more`: the book's description uses it ("Read more"), and so does the history (`SessionHistory`, which unfolds into `.days--scrolling` and says which way it is with `aria-expanded`). Use the same pill, not a plain link, and give a new one `aria-expanded` too.
- **Size.** `tools/check-web.sh` holds every file to 1000 lines, and lets a branch grow one already past that (today `app.css`) by 50 lines at most. When a stylesheet is full, a feature gets one of its own in `wwwroot/css/`, linked from `index.html` after `app.css` and using the same tokens: today `splash.css` (the logo, the loading screen and the opening), `wide.css`, `big-card.css`, `book-wide.css` and `search.css` (a wide window: every page's frame and the shelf, its large card, the Book page, the search and a result opened), `welcome.css`, `sliding-window.css` (what a phone's search and Quotes share, linked before the two), `find.css` (the phone's search window), `quotes.css` (the Book page's Quotes and their sheet), `covers.css` (shelf jackets on their way, and a larger one over a small), `buttons.css` (buttons, fields, switches and rows), `sheet.css` (`Sheet` and `Popup`), `panels.css` (a card's buttons and panels, Log reading, a History's days), `devices.css` (the Devices page's two panels and a device's row), `public-book.css` (a Book's public page: its held jacket, its foot and who recommends it), `share.css` (Share on the Book page), `goal.css` (the reading goal's ring and stepper), `stats.css` (Your stats) `story.css` (its story, over the whole window), `story-book.css` (the 3D book in it), `story-genres.css` (the shelves of Genres in it) and `story-share.css` (Share in it). When a page is full, move code out into a component.
- **Dropped patterns.** These live in `tools/check-web.sh`, which fails a commit that brings one back. When you replace a pattern for good, add it there.
