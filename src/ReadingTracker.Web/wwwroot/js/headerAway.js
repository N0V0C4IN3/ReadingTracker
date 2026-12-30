// On a phone the header goes away while the reader scrolls down, and comes back as soon as they
// scroll up a little, wherever they are. This only says which, as data-header="away" on the root:
// the stylesheet moves it (app.css, under the phone's header), and on a wide screen does not.
//
// On the root and not on the header, which Blazor takes away and draws again (MainLayout.razor).

const root = document.documentElement;

// How far one way before it counts: a finger resting on the screen is never quite still.
const DOWN = 16, UP = 10;

// Further than this in one event is not a finger. A flick that quick counts from the next event on.
const LEAP = 240;

// Where the page is, kept to its own length: Safari bounces past both ends, and coming back from the
// foot is not scrolling up.
const where = () => Math.min(Math.max(window.scrollY, 0), Math.max(root.scrollHeight - window.innerHeight, 0));

let away, last, address, length;
// The furthest the reader has been up the page with the header there, or down it with the header away.
let furthest;

function set(isAway) {
    away = isAway;
    if (away) {
        root.dataset.header = 'away';
    } else {
        delete root.dataset.header;
    }
}

/** The header is there, and what the reader scrolls counts from here. */
function startHere() {
    furthest = last = where();
    address = window.location.href;
    length = root.scrollHeight;
    set(false);
}

startHere();

window.addEventListener('scroll', () => {
    const now = where();

    // Another page, or the top of this one, where the header always is until its own height has gone by.
    if (window.location.href !== address || now <= (document.querySelector('header')?.offsetHeight ?? 0)) {
        startHere();
        return;
    }

    // Not the reader: a leap, a page that has changed its length under them (another tab's books), or
    // one that Safari moves about behind the search window (js/slidingWindow.js, hold). That window stays
    // open, hidden with the shelf, while a book opened from it shows: there the reader is scrolling.
    const moved = Math.abs(now - last) > LEAP || root.scrollHeight !== length || document.querySelector('.find.is-open:not(.shelf-kept[hidden] *), .preview--quotes');
    furthest = moved ? now : away ? Math.max(furthest, now) : Math.min(furthest, now);
    last = now;
    length = root.scrollHeight;

    if (Math.abs(now - furthest) > (away ? UP : DOWN)) {
        furthest = now;
        set(!away);
    }
}, { passive: true });

// The shelf, put back where it was left (js/shelfPlace.js).
document.addEventListener('shelfplaced', startHere);

// A control in it reached with a keyboard is to be seen.
document.addEventListener('focusin', e => {
    if (e.target.closest('header')) {
        startHere();
    }
});
