// On a phone the header goes away while the reader scrolls down, and comes back as soon as they
// scroll up a little, wherever they are. This only says which, as data-header="away" on the root:
// the stylesheet moves it (app.css, under the phone's header), and on a wide screen does not.
//
// On the root and not on the header, which Blazor takes away and draws again (MainLayout.razor).

const root = document.documentElement;

// How far one way before it counts: a finger resting on the screen is never quite still.
const DOWN = 16, UP = 10;

// Further than this in one event is not a finger but the page being put somewhere. A flick that
// quick is only counted from the next event on.
const JUMP = 240;

// Where the page is, kept to its own length: Safari bounces past both ends, and coming back from the
// foot is not scrolling up.
const place = () => Math.min(Math.max(window.scrollY, 0), Math.max(root.scrollHeight - window.innerHeight, 0));

let last = place();
// Where the reader last turned round.
let turned = last;
let path = window.location.pathname;

function show(shown) {
    if (shown) {
        delete root.dataset.header;
    } else {
        root.dataset.header = 'away';
    }
}

/** The page was put here, by the browser or a script: counted from here, with the header there. */
function settle() {
    path = window.location.pathname;
    last = turned = place();
    show(true);
}

window.addEventListener('scroll', () => {
    const now = place();
    const by = now - last;

    if (window.location.pathname !== path) {
        settle();
        return;
    }

    if (Math.abs(by) > JUMP) {
        last = turned = now;
    } else if (by) {
        if (by > 0 !== last > turned) {
            turned = last;
        }
        last = now;
    }

    // At the top it is always there, until its own height has gone by.
    if (now <= (document.querySelector('header')?.offsetHeight ?? 0) || turned - now > UP) {
        show(true);
    } else if (now - turned > DOWN) {
        show(false);
    }
}, { passive: true });

// The shelf, put back where it was left (js/shelfPlace.js).
document.addEventListener('shelfplaced', settle);

// A control in it reached with a keyboard is to be seen.
document.addEventListener('focusin', e => {
    if (e.target.closest('header')) {
        turned = last;
        show(true);
    }
});
