# Pop-ups, menus and sheets

Every surface that opens over the page (a menu, a sheet, a panel, a dialog) is the same kind of thing and looks and moves like the others. Before adding one, copy an existing one rather than inventing a style:

| Kind | Reference in `wwwroot/css/app.css` |
| --- | --- |
| Dropdown menu | `.status__menu`, `.header-menu` |
| Bottom sheet | `.sheet` (log reading, history, settings), `.header-menu` on a phone (`css/menu.css`: one height, dragged down to close) |
| Side sheet | `.preview` (a search result opened, or a book's Quotes, on a wide screen) |
| Sliding window | `.sliding` in `css/sliding-window.css` (a phone's search, and a book's Quotes there), a kind of its own: see below |

All the values below are tokens that already exist on `:root`. Never hard-code a colour, blur, radius, shadow or curve that a token already names. The app has one theme, and it is dark.

## Surface

- **Glass.** Set `background-color: var(--card-frosted)` with `backdrop-filter: var(--blur-soft)` (and `-webkit-backdrop-filter`) inside `@supports ((backdrop-filter: blur(1px)) or (-webkit-backdrop-filter: blur(1px)))`. Outside it, fall back to `var(--card-raised)`. The page behind should show through as soft shapes, not as flat paint. A panel that covers much of a jacket's page takes the page's hue, `var(--bar)`, as the Quotes do.
- **Edge.** Use `1px solid var(--line-strong)` on the side facing the page, with `box-shadow: var(--shadow-lifted)`.
- **Corners.**
  - Menus: `var(--radius-sm)`. The header's, which hold panels, use `var(--radius)`.
  - Phone bottom sheets: `22px 22px 0 0` (the sliding windows and the result sheet). The older sheets use `18px`.
  - Menu rows: `8px`.

## Scrim and layering

- Put a `<button type="button" class="…__scrim" tabindex="-1" aria-hidden="true">` behind the surface. A tap on it closes the surface.
- The scrim is `rgb(0 0 0 / 40%)` on a phone. Behind a desktop dropdown it's transparent.
- Layers:
  - The header is 20.
  - A sheet's scrim is 21, the sheet 22.
  - A sheet opened over another sheet (a book's details from Settings' edition search) is one layer pair up: scrim 23, sheet 24 (`.preview--over`), so its scrim dims the sheet beneath.
  - The story of Your stats covers the page, header and all, at 30; its share sheet is 31 for the scrim and 32.
  - The search button is 10. The search window is a sheet's pair, scrim 21 and stage 22.
  - The header is moved on a phone as the reader scrolls (`js/headerAway.js`). It holds still while it has a `.header-menu` in it, which is `position: fixed` there. Anything else that opens inside the header has to be added to that rule in `app.css`.
  - Mount an overlay beside the panel that opens it, never inside a sheet or a card: a transform, a backdrop filter or opacity below 1 on an ancestor makes a `position: fixed` overlay lay out against that ancestor instead of the screen, and its layers count only inside it. A card with a change in flight fades (`.entry--working`), except while a sheet is open from it.
- **Nothing behind scrolls.** Add `html:has(<surface>:not(.is-leaving, .shelf-kept[hidden] *)) { overflow: hidden; }` (the shelf is kept, hidden, while another page shows, and nothing in it may lock that page) and `touch-action: none` on the scrim. Give the surface's own scroll area `overscroll-behavior: contain`.
- Hide the phone's search button while a sheet is up: `body:has(<surface>) .search__fab { visibility: hidden; }`.

## Phone: a sheet from the foot

- **Breakpoint.** At `@media (max-width: 560px)` a surface becomes a bottom sheet, pinned `left/right/bottom: 0`, with `env(safe-area-inset-bottom)` in its bottom padding. The search window is the exception: once open it stays open however the phone is turned. The Quotes, turned on their side, are the side sheet.
- **Resizable.** A sheet that holds more than a short list is resizable:
  - Put a `<button type="button" class="search__grip" aria-label="…">` first inside it.
  - Call `js/sheet.js`: `attach(el, "default")` after the first render, and `detach(el, true)` on dispose. A sheet whose content is a long read opens nearly full, `attach(el, "full")`, as a book's details do.
  - Set `--sheet-peek` to what should stay visible when peeked. Add the height `attach` opens it at, so the first paint agrees with the script (`55dvh` for the half, `92dvh` for nearly full, `var(--sheet-peek)` for the peek), and `transition: height 260ms var(--ease-out)`.
  - Hide what a peek would cut off, for example `[data-sheet="peek"] … { visibility: hidden; }`.
- **Grip.** A short list, like the status menu, stays a fixed sheet with a grip pill drawn by `::before`: `2.25rem × 4px`, `var(--line-strong)`. The header's menus are short too but are dragged down to close (`js/dismissSheet.js`), so their pill is the draggable sheets' `2.5rem`.

## Phone: a sliding window

The search (`FindBook.razor`, `js/findWindow.js`, `css/find.css`) and a book's Quotes (`QuoteSheet.razor`, `js/quotesWindow.js`, `css/quotes.css`) are both one: `slidingWindow` in `js/slidingWindow.js` moves it and `css/sliding-window.css` paints it. It opens over a page of blurred jackets, so it is built to move without the page being laid out or blurred again. Use it for another window that is long, or opens on a text field, and change the two through it rather than one at a time:

- **Only `transform` and `opacity` animate**, through the Web Animations API. Never its height.
- **One size.** Its foot runs under the keyboard and Safari's address bar. The keyboard only adds room under the last row (`--covered`) and lifts a foot (`--lift`).
- **In the page, not `position: fixed`.** Safari on an iPhone cuts fixed content off at the top of its address bar and shows the page under it. The script lays the window at the reader's scroll position as it opens and holds the page there.
- **Painted glass.** No `backdrop-filter`: the jackets behind (the search) or the book's own (the Quotes) are drawn small into a canvas (`.sliding__tint`) and stretched, once.
- **It moves in the frame it is asked for in.** The search is drawn ahead, and its script opens it inside the tap and focuses the field before the slide starts; .NET is told afterwards. The Quotes are drawn by Blazor when opened, and their script, loaded with the page, is called without waiting on an import.
- **One search window.** A book the reader does not have takes the list's place in it; one on their shelf goes to its own page. Going back from either finds the list as it was. Nothing opens over it.
- **Where it differs from a sheet**, on purpose: its scrim is 45%, drawn by the script as the window moves; it closes by a `2.9rem` chevron pointing down, not a `×`; and the search's focus goes to the field, not to that button.
- **The phone's back** closes it, and steps back through the search: each step is a history entry at the page's own address (`find` or `quotes` in its state), which `index.html` keeps from Blazor.

## Motion

- **Arriving.**
  - Menus and panels: `unfold` (240ms, `var(--ease-out)`). A panel in a card also grows its height open (`grow`, through `GROWS` in `js/motion.js`).
  - Phone sheets: `dock` (260ms).
  - Scrims: `fade` (200ms).
  - Side sheets: a short slide in from their edge.
- **Leaving.** Add the surface and its scrim to `LEAVES` in `js/motion.js`, and give each an `.is-leaving` rule:
  - Menus: `lift`.
  - Phone sheets: `undock` (220ms, `cubic-bezier(0.4, 0, 1, 1)`).
  - Scrims: `clear`.
  - Side sheets: back out to their edge.

  Without this, Blazor removes the surface in one frame. A panel in a card folds its height away (`fold`).
- **Items in a list.** A history's unfolded days (`.day--more`) are in `GROWS` and `LEAVES` too, with keyframes of their own (`day-grow`, `day-fold`) that close the list's gap as well. A list that unfolds the same way does the same.
- **Curves.** Use `var(--ease-out)` for anything arriving or coming to rest, and `var(--ease)` for state changes under the pointer. The one exception is a height that travels a screen or more, like the book description's fold (`--fold-curve` in `app.css`): it takes `var(--ease)`, since `--ease-out` covers most of so long a way in its first frames and reads as a jump. `var(--quick)` (160ms) is for hover and fill changes.
- **Reduced motion.** `prefers-reduced-motion` is handled globally. Don't add motion that bypasses it.

## Type and colour

- Use the system sans (`system-ui, -apple-system, "Segoe UI", sans-serif`) for everything a reader operates. A surface's title may be in the headings' font (`var(--serif)`, Besley), as the header's menus are. Georgia is only for prose, such as a book's description (`.book__about`) and a Quote.
- Ink:
  - `var(--ink)` for content.
  - `var(--ink-soft)` for secondary text.
  - `var(--ink-faint)` for tertiary text and labels.
  - On glass the two quiet inks are lighter (the rule under `.status__row` in `app.css`): add a new surface to it.
- The one action is `.button--primary` (`var(--accent)` / `var(--accent-ink)`). The rest are the default soft-fill button, or `.link-button`.
- **Menu rows.**
  - Base: `.status__row` — transparent, `var(--fill)` on hover and focus, `0.92rem`, weight 500.
  - The current row is tinted in its own colour.
- **Statuses** always carry their dot (`.status__dot`, colours from `.status`):
  - Reading: solid `--status-alive`.
  - Want to read: `--status-alive` as a ring.
  - Finished: solid `--status-done`.
  - On hold: solid `--ink-faint`.
  - Dropped: `--ink-faint` as a ring.

  A selected status is washed in its colour: `color-mix(in srgb, var(--dot) 16%, transparent)`, ringed at 55%.

## Behaviour

- **Dialog semantics.** A sheet is `role="dialog" aria-modal="true"`, labelled by its heading. Focus goes to its Close button when it opens, and Escape closes it.
- **Close control.** A round `2.75rem` button with the `×` path used across the app, labelled `aria-label="Close"`. On a phone it sits at the right end of the grip strip.
- **Touch targets.** At least 44px on a phone.
