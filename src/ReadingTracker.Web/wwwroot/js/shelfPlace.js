// Where the reader is on the shelf, for going back to it after a visit to another page, or after
// the cover flow of a phone on its side (Services/ShelfPlaceKeeper.cs): how far the page is
// scrolled. A phone's search window left open keeps its own place (js/findWindow.js).

// Noted as the shelf scrolls and not measured when it is left: the browser going back or forward has
// put the other page's scroll in by then. The welcome screen counts too: a reader who signs in where
// another signed out starts at the top.
let last = window.scrollY;

const shelfShows = () => document.querySelector('.shelf-kept')?.hidden === false;

// Called once the shelf is rendered again, so there is something to scroll.
export function putBack() {
    window.scrollTo({ top: last, behavior: 'instant' });
    // For a jacket flying home to its card (js/coverFlight.js), which lands once it is in place, and
    // for the header, which is there when the reader arrives (js/headerAway.js).
    document.dispatchEvent(new Event('shelfplaced'));
}

// How far down the list was while the phone was last upright. Kept as it scrolls, because by the
// time the page hears the phone has been turned, the shorter page has already moved it.
let upright = 0;

// The width of the window when it is upright: as it is when taller than wide, and otherwise the
// narrowest it has been, for an app first opened in half a screen.
let uprightWidth = Infinity;

function noteWidth() {
    uprightWidth = window.innerHeight > window.innerWidth ? window.innerWidth : Math.min(uprightWidth, window.innerWidth);
}

// A window taller than it is wide, or, on a phone that says it is upright, one that has only been
// shortened, by a keyboard (index.html) or another app. readingTracker.isSideways is no use here:
// it can still say upright halfway through a turn. The window is measured only against itself,
// since a zoomed page or a desktop site has pixels of its own that the screen's do not match.
const isUpright = () => window.innerHeight > window.innerWidth
    || (window.innerWidth === uprightWidth && !!window.screen.orientation?.type.startsWith('portrait'));

const listShows = () => !!document.querySelector('.entries:not(.entries--pending)')?.getClientRects().length;

// Ends the settling below; null when the list is not settling.
let settle = null;

noteWidth();
window.addEventListener('scroll', () => {
    noteWidth();
    if (shelfShows()) {
        last = window.scrollY;
    }
    if (!settle && isUpright() && listShows()) {
        upright = window.scrollY;
    }
}, { passive: true });

// Long enough for the window to follow a phone that has said it is upright, and for the header to
// fill in over the list.
const SETTLE_MS = 1000;

// The phone is upright again and the list is drawn: at the card of the book the cover flow was
// turned to, or, with no such book (or its card not among those shown), where the list was.
//
// The page may not have its shape yet. Browsers do not agree on whether the device or the window
// turns first (index.html), and a list placed in a window still wide is somewhere else in a narrow
// one. So for a moment the list is placed again whenever the page changes size, until the reader
// does anything themselves.
export function standUp(entry) {
    settle?.();
    const to = upright;
    const place = () => {
        if (!listShows()) {
            settle?.();
            return;
        }
        const card = entry && document.querySelector(`.entry-slot:not([hidden]) > .entry:has(> .entry__cover[href="shelf/${entry}"])`);
        if (card) {
            card.scrollIntoView({ block: 'center', behavior: 'instant' });
            // Not in a window already wide, with the phone on its way back onto its side.
            if (isUpright()) {
                upright = window.scrollY;
            }
        } else {
            window.scrollTo({ top: to, behavior: 'instant' });
        }
        document.dispatchEvent(new Event('shelfplaced'));
    };

    const sized = new ResizeObserver(place);
    const touched = new AbortController();
    const done = setTimeout(() => settle?.(), SETTLE_MS);
    settle = () => {
        settle = null;
        sized.disconnect();
        touched.abort();
        clearTimeout(done);
    };
    for (const touch of ['pointerdown', 'touchstart', 'wheel', 'keydown']) {
        window.addEventListener(touch, () => settle?.(), { capture: true, passive: true, signal: touched.signal });
    }

    // For a reader who asked for less motion every change of style is a transition of next to no
    // length (app.css), so the page still has the cover flow's padding here, and is too short to
    // scroll to the foot of the list. It is ended now.
    document.querySelector('main')?.getAnimations().forEach(change => change.finish());
    place();
    sized.observe(document.body);
    // And again before it is painted: a browser going back has put its own idea of the scroll in.
    requestAnimationFrame(() => settle && place());
}
