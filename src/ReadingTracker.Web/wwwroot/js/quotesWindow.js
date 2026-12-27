// A book's Quotes on a phone (Components/QuoteSheet.razor): the same sliding window the search is
// (js/slidingWindow.js), over the book's page. On a wide screen they are the sheet from the side, by
// the stylesheet alone, and all of this stands aside.
//
// Loaded with the page rather than imported when wanted, and asked without waiting: Blazor calls
// attach in the same breath as it draws the window, so it is placed and moving in the frame it is
// first seen in.

import { slidingWindow, listener, ABOVE } from './slidingWindow.js';

const phone = window.matchMedia('(max-width: 560px)');

let current = null;

/* The phone's own back closes it: a step in the browser's history at the page's own address, which
   Blazor is not told of (index.html asks onQuotesBack before Blazor hears). `page` and `index` are
   whose page it was: its section, which both its layouts are in, and its place in Blazor's own count of the pages visited. */
let stepped = false, skipping = 0, page = null, index = 0;

const indexOf = state => state?._index ?? 0;

function stepIn() {
    if (!stepped) {
        stepped = true;
        page = document.querySelector('section.book');
        index = indexOf(history.state);
        history.pushState({ ...history.state, quotes: true }, '');
    }
}

function stepOut() {
    if (stepped) {
        stepped = false;
        // Gone to another page meanwhile, there is nothing to step out of.
        if (history.state?.quotes) {
            skip();
        }
    }
}

/** A step back unseen: nothing is to move for it. */
function skip() {
    skipping++;
    history.back();
}

window.readingTracker.onQuotesBack = e => {
    if (skipping) {
        skipping--;
        return true;
    }
    // To another page, over the ones between: Blazor takes it there, and the window goes with its page.
    const here = Boolean(page?.isConnected) && indexOf(e.state) === index;
    if (!here) {
        stepped = false;
    }
    // Forward, to a window since closed: there is nothing to go forward to.
    if (e.state?.quotes && !stepped) {
        skip();
        return here;
    }
    if (stepped) {
        stepped = false;
        // A swipe back from the phone's edge has already shown the step: to move again would be twice.
        current?.close(0, e.hasUAVisualTransition);
        return current !== null;
    }
    return false;
};

// A reload keeps the step but not the window it was for.
if (history.state?.quotes) {
    skip();
}

function attach(sheet, scrim, dotnet) {
    const scroller = sheet.querySelector('.preview__body');
    const life = new AbortController();
    const on = listener(life.signal);

    // Whether it is the phone's window, and not the wide sheet.
    let active = false;

    const win = slidingWindow({
        box: sheet, scrim, signal: life.signal,
        sized: [sheet, scrim],
        lay(at) {
            // Whatever they are laid out against: the page, or something in it that holds its own.
            for (const [part, up] of [[sheet, 0], [scrim, Math.min(at, ABOVE)]]) {
                const holder = part.offsetParent;
                const from = !holder || (holder === document.body && getComputedStyle(holder).position === 'static')
                    ? { left: 0, top: -at } : holder.getBoundingClientRect();
                part.style.top = -from.top - (holder?.clientTop ?? 0) - up + 'px';
                part.style.left = -from.left - (holder?.clientLeft ?? 0) + 'px';
                part.style.width = document.documentElement.clientWidth + 'px';
            }
        },
        far: () => sheet.offsetHeight - 4,
        showing: () => active,
        // A pin on the map takes a tap; a finger that moves off it has the window, and the pin no tap.
        handle: target => target.closest('.quotes__title, .quotes__head'),
        scroller: '.preview__body',
        typing: 'textarea',
        closed() {
            if (life.signal.aborted) {
                return;
            }
            // It has left already: js/motion.js has nothing to play out.
            sheet.dataset.gone = scrim.dataset.gone = '';
            stepOut();
            dotnet.invokeMethodAsync('Dismissed');
        },
    });

    function become() {
        active = phone.matches;
        sheet.classList.toggle('sliding', active);
        scrim.classList.toggle('sliding__scrim', active);
        if (active) {
            paintGlass();
            win.show();
            stepIn();
        } else {
            // Turned on its side, or a window made wide: the sheet from the side again.
            win.halt();
            for (const part of [sheet, scrim]) {
                part.removeAttribute('style');
            }
            stepOut();
        }
    }

    /** The jacket, drawn into a few pixels and stretched back out: a blur painted once, before anything moves. */
    function paintGlass() {
        const tint = sheet.querySelector('.sliding__tint');
        const cover = document.querySelector('.book__cover img');
        if (!cover?.naturalWidth) {
            return;
        }
        const small = document.createElement('canvas');
        [small.width, small.height] = [6, 10];
        const [a, b] = [small, tint].map(canvas => canvas.getContext('2d'));
        a.imageSmoothingQuality = b.imageSmoothingQuality = 'high';
        a.drawImage(cover, 0, 0, small.width, small.height);
        // Larger than the glass, or its own soft edge would show.
        b.drawImage(small, -4, -4, tint.width + 8, tint.height + 8);
    }

    // Heard here first, so that it moves with the tap; Blazor hears it too, and finds it on its way.
    on(sheet, 'click', e => active && e.target.closest('.preview__close') && win.close());

    // With the focus in it, Blazor hears Escape, and puts down a note being written first. Asked before
    // Blazor hears it: the note's box goes at once, and the focus with it.
    on(window, 'keydown', e => active && e.key === 'Escape' && !sheet.contains(document.activeElement) && win.close(), { capture: true });

    // Scrolled away from its top, the list has a line over it.
    on(scroller, 'scroll', () => sheet.classList.toggle('is-under', scroller.scrollTop > 4), { passive: true });

    /** Brings a row, or the box a note is written in, clear of the edges that can be seen: the keyboard covers the foot. */
    function reveal(row, instant) {
        const view = window.visualViewport;
        const foot = (view?.height ?? window.innerHeight) + (view?.offsetTop ?? 0);
        const at = row.getBoundingClientRect();
        // While it slides, it is where it is going that counts.
        const under = at.bottom - win.offset + 20 - foot;
        const over = at.top - scroller.getBoundingClientRect().top - 12;
        const by = over < 0 ? over : Math.min(Math.max(0, under), over);
        if (by) {
            scroller.scrollBy({ top: by, behavior: instant || win.still() ? 'instant' : 'smooth' });
        }
    }

    const seen = () => {
        const box = document.activeElement;
        if (active && box?.matches('textarea') && scroller.contains(box)) {
            reveal(box.closest('.quotes__edit') ?? box, true);
        }
    };
    on(window.visualViewport, 'resize', seen);
    on(sheet, 'focusin', () => requestAnimationFrame(seen));
    on(phone, 'change', become);

    if (phone.matches) {
        become();
    }

    return {
        get active() { return active; },
        close: win.close,
        reveal,
        detach() {
            life.abort();
            stepOut();
        },
    };
}

window.readingTracker.quotes = {
    attach(sheet, scrim, dotnet) {
        current?.detach();
        current = attach(sheet, scrim, dotnet);
    },

    /** Whether it is the phone's window, which then sees itself out and says when it has (Dismissed). */
    close() {
        if (!current?.active) {
            return false;
        }
        current.close();
        return true;
    },

    /** Whether it is the phone's window, which has brought the row into view. For the wide sheet js/reveal.js does. */
    reveal(row, instant) {
        if (!current?.active) {
            return false;
        }
        current.reveal(row, instant);
        return true;
    },

    detach() {
        current?.detach();
        current = null;
    },
};
