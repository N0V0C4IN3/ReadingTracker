// Where the reader is on the shelf, for going back to it after a visit to another page, or after
// the cover flow of a phone on its side
// (Services/ShelfPlaceKeeper.cs): how far the page is scrolled, how far the results are scrolled
// inside the search dock, and the dock's height where it is a sheet (js/sheet.js's data-sheet).

export function where(dock) {
    return {
        page: window.scrollY,
        results: dock?.querySelector('.search__found')?.scrollTop ?? 0,
        size: dock?.dataset.sheet ?? null,
    };
}

// Puts the reader back where where() found them. Called once the shelf and its results are
// rendered again, and the dock attached at its old height, so there is something to scroll.
export function returnTo(dock, place) {
    const found = dock?.querySelector('.search__found');
    if (found) {
        found.scrollTop = place.results;
    }
    window.scrollTo({ top: place.page, behavior: 'instant' });
    // For a jacket flying home to its card (js/coverFlight.js), which lands once it is in place.
    document.dispatchEvent(new Event('shelfplaced'));
}

// How far down the list was while the phone was last upright. Kept as it scrolls, because by the
// time the page hears the phone has been turned, the shorter page has already moved it.
let upright = 0;
let uprightWidth = 0;

// A window taller than it is wide, or, on a phone that says it is upright, one that has only been
// shortened, by a keyboard (index.html). readingTracker.isSideways is no use here: it can still say
// upright halfway through a turn. The window is measured only against itself, since a zoomed page
// or a desktop site has pixels of its own that the screen's do not match.
function isUpright() {
    if (window.innerHeight > window.innerWidth) {
        uprightWidth = window.innerWidth;
        return true;
    }
    return window.innerWidth === uprightWidth && !!window.screen.orientation?.type.startsWith('portrait');
}

isUpright();
window.addEventListener('scroll', () => {
    if (isUpright() && document.querySelector('.entries:not(.entries--pending)')?.getClientRects().length) {
        upright = window.scrollY;
    }
}, { passive: true });

// The phone is upright again and the list is drawn: at the card of the book the cover flow was
// turned to, or, with no such book (or its card not among those shown), where the list was.
export function standUp(entry) {
    const to = upright;
    const place = () => {
        const card = entry && document.querySelector(`.entry-slot:not([hidden]) > .entry:has(> .entry__cover[href="shelf/${entry}"])`);
        if (card) {
            card.scrollIntoView({ block: 'center', behavior: 'instant' });
        } else {
            window.scrollTo({ top: to, behavior: 'instant' });
        }
    };
    // For a reader who asked for less motion every change of style is a transition of next to no
    // length (app.css), so the page still has the cover flow's padding here, and is too short to
    // scroll to the foot of the list. It is ended now.
    document.querySelector('main')?.getAnimations().forEach(change => change.finish());
    place();
    // And again before it is painted: a browser going back has put its own idea of the scroll in.
    requestAnimationFrame(place);
}
