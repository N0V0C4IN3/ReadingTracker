// A book's jacket flies between the shelf and the book's page (#287). Opening a book from a card,
// the card's jacket grows into the cover at the head of the page; coming back, by the page's own
// back arrow or the browser's, the cover flies home into its card, or into the deck's front jacket
// with the phone on its side. Opening from the deck (ShelfDeck) is the same flight the other way.
//
// It is one view transition: the jacket on the page being left and the one on the page arriving
// both carry the name book-cover for a moment, and the browser flies one into the other while the
// rest of the page fades (css/flight.css). Where the browser has no view transitions, or
// the reader has asked for less motion, nothing here steps in and the page simply changes.
//
// The landing has to be on screen within a beat, or the flight is a fade:
// - The book's page draws its head at once from what the shelf already knows, so its cover is
//   there in a frame or two; one opened cold waits on Library, and fades in.
// - The shelf comes back drawn from this visit's copy (ShelfMemory), scrolled back to where it
//   was (js/shelfPlace.js says so, "shelfplaced"). A card scrolled out of sight is not flown to:
//   the cover fades with the page, rather than flying off the edge of the screen.
//
// The screen holds still while the page underneath changes, so the wait is short.
//
// To or from the deck only the jacket is in the transition. The browser flies pictures, and Safari's
// picture of a page has no perspective: with the page in it, the deck's leaning jackets were drawn
// flat for the length of the flight and jerked back into their lean as it ended (#322). So the page
// itself stays on screen, live, and fades in by an animation of its own.
//
// On an iPhone every flight is flown that way. Safari's picture of a page ends at the top of its
// address bar, while the page runs on under it: the foot of the screen went dark for the length of
// the flight, and jerked back as it ended.

const NAME = 'book-cover';
const LANDING_MS = 450;
const FADE_MS = 220;

const lessMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
// Only WebKit on iOS knows this property.
const onIPhone = CSS.supports('-webkit-touch-callout', 'none');
const able = () => Boolean(document.startViewTransition) && !lessMotion.matches;

// The flight: names the jacket it leaves from, changes the page (go), and names the jacket it
// lands on (land, which resolves to it, or to null for a fade). deck: whether either end is the deck.
let current = null;
let currentFrom = null;

function fly(from, go, land, deck = false) {
    const live = deck || onIPhone;
    const dimmed = searching() !== null;
    from?.style.setProperty('view-transition-name', NAME);
    document.documentElement.classList.add('is-flying');
    document.documentElement.classList.toggle('is-flying--live', live);
    let to = null;
    currentFrom = from;
    const flight = current = document.startViewTransition(async () => {
        from?.style.removeProperty('view-transition-name');
        // Watching for the landing before the page changes, so nothing it waits on is missed.
        const landing = land();
        go();
        to = await landing;
        to?.style.setProperty('view-transition-name', NAME);
        if (live) {
            fadeIn(deck, dimmed);
        }
    });
    flight.ready.then(onlyMoves, () => {});
    // A flight cut short by the next one leaves the class to it, and its landing's name too when
    // that is where the next one leaves from.
    flight.finished.catch(() => {}).finally(() => {
        if (current !== flight) {
            if (to !== currentFrom) {
                to?.style.removeProperty('view-transition-name');
            }
            return;
        }
        current = null;
        to?.style.removeProperty('view-transition-name');
        document.documentElement.classList.remove('is-flying', 'is-flying--live');
    });
}

// The phone's search window, open and on screen (js/findWindow.js); null otherwise.
function searching() {
    const find = document.querySelector('.find.is-open');
    return find?.querySelector('.find__window').getClientRects().length ? find : null;
}

// The page arrived at, where the transition does not fade it (is-flying--live). The header is on both
// pages, and fades only for the deck, which has none; the search window's scrim lies over it, and it
// darkens and lights up with that. Back at that window, the window is there at once and what is in it
// fades: faded whole, it would show the shelf through itself.
function fadeIn(deck, dimmed) {
    const timing = { duration: FADE_MS, easing: 'ease' };
    const fade = selector => document.querySelectorAll(selector).forEach(part => part.animate([{ opacity: 0 }, {}], timing));
    if (deck) {
        fade('#app header:not(main header), main');
    } else if (searching()) {
        fade('.find__scrim, .find__pane:not(.is-away)');
    } else {
        fade('main');
        if (dimmed) {
            document.querySelector('#app header:not(main header)')?.animate([{ filter: 'brightness(.55)' }, { filter: 'brightness(1)' }], timing);
        }
    }
}

// The browser flies the jacket by changing its box's size as well as moving it, and a size is
// worked out again on every frame by the page's own thread, which is busy just then drawing the
// page arrived at: the flight would stutter. So the box is given its landing size throughout and
// only moved and scaled, which the compositor does on its own, however busy the page is.
function onlyMoves() {
    const group = document.getAnimations().find(a => a.effect?.pseudoElement === `::view-transition-group(${NAME})`);
    const frames = group?.effect.getKeyframes();
    if (!frames || frames.length < 2) {
        return;
    }
    const [first, last] = [frames[0], frames[frames.length - 1]];
    const [w0, h0, w1, h1] = [first.width, first.height, last.width, last.height].map(parseFloat);
    if (![w0, h0, w1, h1].every(n => n > 0)) {
        return;
    }
    // No size in the frames at all: the box keeps the size the browser gives it at rest, the
    // landing's, and a frame that named one, even unchanging, would be the page's to draw. Only
    // where it starts, too: where it ends is left to the browser, which keeps it on the landing
    // jacket as that rises into place, and the ease is the one the stylesheet gave each frame.
    group.effect.setKeyframes([
        // At 0 said outright: a lone keyframe is otherwise taken as the end, and the flight runs backwards.
        { offset: 0, transform: `${first.transform} scale(${w0 / w1}, ${h0 / h1})`, easing: first.easing },
    ]);
}

const plainClick = e => e.button === 0 && !(e.ctrlKey || e.shiftKey || e.altKey || e.metaKey) && !e.defaultPrevented;

// Whether an element can be seen in the window, at least partly.
function inSight(element) {
    const box = element.getBoundingClientRect();
    return box.width > 0 && box.bottom > 0 && box.top < window.innerHeight && box.right > 0 && box.left < window.innerWidth;
}

// Resolves when check() answers something, checked as the page changes, or null after ms.
function soon(check, ms) {
    return new Promise(resolve => {
        const now = check();
        if (now) {
            resolve(now);
            return;
        }
        const watch = new MutationObserver(() => {
            const found = check();
            if (found) {
                done(found);
            }
        });
        const timer = setTimeout(() => done(null), ms);
        function done(found) {
            watch.disconnect();
            clearTimeout(timer);
            resolve(found);
        }
        watch.observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['hidden'] });
    });
}

// The book page's cover, once it is drawn.
const bookCover = () => soon(() => document.querySelector('.book__cover'), LANDING_MS);

// The jacket a book comes home to on the shelf: its card's, upright, or the deck's front jacket on
// its side, if the deck has this book at its front (a page come to by the browser's forward button
// need not be it). Only once the shelf has been put back where it was, and only if it is in sight.
async function home(entry) {
    const placed = new Promise(resolve => {
        document.addEventListener('shelfplaced', () => resolve(true), { once: true });
        setTimeout(() => resolve(false), LANDING_MS);
    });
    // Drawn, not merely there: the shelf is kept, hidden, while the book's page shows.
    const drawn = element => element?.getClientRects().length ? element : null;
    // Left from the phone's search window, it comes home to its row there, which covers the cards.
    const left = document.querySelector('.find.is-open');
    const jacket = await soon(() => left
        ? drawn(left.querySelector(`.find__row:not([hidden]) > .find__open[href="shelf/${entry}"] > .find__jacket`))
        : drawn(document.querySelector(`.entry-slot:not([hidden]) > .entry a.entry__cover[href="shelf/${entry}"]`))
        ?? drawn(document.querySelector(`.flow--shelf .flow__slot--front[data-key="${entry}"] > .cover:not(.cover--mirror)`)),
        LANDING_MS);
    if (!jacket) {
        return null;
    }
    // Only a shelf with a place to be put back to is put back (Home marks it so), and only the
    // cards are scrolled: the deck is not.
    if (jacket.matches('.entry__cover, .find__jacket') && document.querySelector('.shelf[data-returning]')) {
        await placed;
    }
    return inSight(jacket) ? jacket : null;
}

// The book whose page is showing, and its cover; null anywhere else.
function onBookPage() {
    const cover = document.querySelector('.book__cover[data-entry]');
    return cover ? { cover, entry: cover.dataset.entry } : null;
}

// Whether the shelf come home to is the deck, or was: a search left open keeps it a list (Home), which
// only goes without the page's cross-fade.
const onItsSide = () => window.readingTracker.isSideways();

const isShelf = url => new URL(url, document.baseURI).href === new URL('.', document.baseURI).href;

// Opening, upright: a card's jacket or title, on the shelf, or a book of the reader's in the phone's
// search window (not in search's results from the catalogue, which are not on the shelf yet).
document.addEventListener('click', e => {
    const link = e.target.closest?.('.shelf .entry-slot > .entry :is(a.entry__cover, .entry__title a), a.find__open');
    if (!link || !plainClick(e) || !able()) {
        return;
    }
    e.preventDefault();
    const jacket = link.closest('.entry')?.querySelector('.entry__cover') ?? link.querySelector('.find__jacket');
    fly(inSight(jacket) ? jacket : null, () => Blazor.navigateTo(link.href), bookCover);
}, true);

// Back, by the page's own arrow.
document.addEventListener('click', e => {
    const link = e.target.closest?.('a.book__back');
    const page = onBookPage();
    if (!link || !page || !plainClick(e) || !able()) {
        return;
    }
    e.preventDefault();
    fly(page.cover, () => Blazor.navigateTo(link.href), () => home(page.entry), onItsSide());
}, true);

// Back, by the browser's button (or a phone's swipe back). The address has already changed when
// the browser says so, but the page has not: Blazor hears of it from this same event. So the
// event is kept from Blazor until the flight has taken its picture of the book's page, and then
// told to it again. Heard before Blazor's own listener, by one index.html adds ahead of it.
//
// The browser has also put the shelf's scroll back by then, on the book's page still on screen,
// which scrolls it as far as it goes. It is put back where the reader had it before the picture is
// taken, so the cover sets off from where it was; the shelf then puts its own place back.
let retelling = false;
let bookScroll = 0;
window.addEventListener('scroll', () => {
    if (!retelling && onBookPage()) {
        bookScroll = window.scrollY;
    }
}, { passive: true });

window.readingTracker.onBack = e => {
    const page = onBookPage();
    // A phone's swipe back has already shown the shelf sliding in: a flight then would be twice.
    if (retelling || e.hasUAVisualTransition || !page || !isShelf(location.href) || !able()) {
        return;
    }
    e.stopImmediatePropagation();
    window.scrollTo({ top: bookScroll, behavior: 'instant' });
    const state = e.state;
    fly(page.cover, () => {
        retelling = true;
        try {
            window.dispatchEvent(new PopStateEvent('popstate', { state }));
        } finally {
            retelling = false;
        }
    }, () => home(page.entry), onItsSide());
};

// Opening from the deck, with the phone on its side (ShelfDeck): its front jacket grows into the
// page's cover. Where the flight cannot be flown the page simply changes.
window.readingTracker.openBook = url => {
    const go = () => Blazor.navigateTo(url);
    if (!able()) {
        go();
        return;
    }
    fly(document.querySelector('.flow--shelf .flow__slot--front > .cover:not(.cover--mirror)'), go, bookCover, true);
};
