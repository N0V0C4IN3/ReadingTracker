// The phone's search window (Components/FindBook.razor): what it does besides open, close and be
// dragged, which js/slidingWindow.js does for it. It paints its glass, glides its rows, turns to a
// book's page and back, and is a step or two in the browser's history. Blazor owns what is in it;
// everything that moves is moved here, because a phone raises its keyboard only for a focus() made
// inside the tap, and because a movement that waits on .NET is a movement seen starting late.

import { slidingWindow, listener, ABOVE, EASE, LATE_MS, TURN_MS } from './slidingWindow.js';

const GLIDE = 'cubic-bezier(.22, 1, .36, 1)';
const BACK_MS = 340, ROWS_MS = 280;

// How long a finger rests on a row before it shows as pressed, and its book's page is drawn ahead of the tap.
const PRESS_MS = 70;

const isShelf = () => location.pathname === new URL(document.baseURI).pathname;

/**
 * Takes charge of the window. root holds the scrim and the stage; opener is the round button that
 * opens it; dotnet hears Opened, Closed, Build (its rows, once the shelf
 * has settled) and Prepare (a row under a finger).
 */
export function attach(root, opener, dotnet) {
    const part = name => root.querySelector(`[data-find="${name}"]`);
    const [scrim, stage, box, tint, listPane, bookPane, list, field] =
        ['scrim', 'stage', 'window', 'tint', 'list-pane', 'book-pane', 'list', 'field'].map(part);
    const life = new AbortController();
    const on = listener(life.signal);
    const shown = () => stage.getClientRects().length > 0;
    const shift = v => `translate3d(0, ${v}px, 0)`;

    let reading = false;
    let turning = [];

    const win = slidingWindow({
        box, scrim, signal: life.signal,
        // The stage as well: one cut short cuts the window short, and is where a closing one stops.
        sized: [stage, scrim, box],
        lay(at) {
            stage.style.top = at + 'px';
            scrim.style.top = Math.max(0, at - ABOVE) + 'px';
        },
        far: () => stage.offsetHeight - box.offsetTop + 12,
        showing: shown,
        handle: target => target.closest('button') ? null : target.closest('.find__head'),
        scroller: '.find__scroll',
        leaving: unpress,
        closed,
        fingers: { down: press, moves, up: mode => unpress(mode ? 0 : 140) },
    });
    const still = win.still;

    /** Closed, it waits below the part being read, already drawn, and never past the page's end. */
    function wait() {
        if (win.isOpen || win.isMoving) {
            return;
        }
        const top = Math.max(0, Math.min(window.scrollY, document.body.offsetHeight - window.innerHeight));
        stage.style.top = scrim.style.top = top + 'px';
    }

    let resting = 0;
    on(window, 'scroll', () => {
        clearTimeout(resting);
        if (!win.isOpen) {
            resting = setTimeout(wait, 140);
        }
    }, { passive: true });

    /* Opening and closing ------------------------------------------------------ */

    function show() {
        if (win.isOpen) {
            return;
        }
        root.classList.add('is-open');
        box.inert = false;
        if (!win.isMoving && performance.now() - paintedAt > 1000) {
            paintGlass();
        }
        // Inside the tap: iOS raises the keyboard for nothing else.
        win.show(() => {
            // Closed from a book's page, it opens at the list, and is a step back in the history too.
            turn(false, 0);
            unwind(level - 1);
            field.focus({ preventScroll: true });
            if (!level) {
                push();
            }
        });
        dotnet.invokeMethodAsync('Opened');
    }

    function closed() {
        root.classList.remove('is-open');
        stage.style.height = scrim.style.height = '';
        box.inert = true;
        turn(false, 0);
        // Not before: a step back in the history can hold the page still while it is taken.
        unwind(level);
        list.scrollTop = kept.list = 0;
        wait();
        opener.focus({ preventScroll: true });
        dotnet.invokeMethodAsync('Closed');
    }

    on(opener, 'click', show);
    // As the finger lands, so that the tap itself has only the slide to start.
    on(opener, 'pointerdown', () => {
        if (!win.isOpen && !win.isMoving) {
            paintGlass();
        }
    });
    on(box, 'click', e => {
        openedFrom = e.target.closest('.find__open')?.closest('.find__row') ?? openedFrom;
        if (e.target.closest('[data-find="close"]')) {
            win.close();
        } else if (e.target.closest('[data-find="back"]')) {
            back();
        }
    });
    on(document, 'keydown', e => {
        if (e.key === 'Escape' && win.isOpen && shown()) {
            reading ? back() : win.close();
        }
    });

    /* The glass: the covers behind, drawn into a few pixels and stretched back out, which is a blur
       painted once, before the window moves. A live one is worked out again on every frame of it. */
    let paintedAt = -Infinity;

    function paintGlass() {
        paintedAt = performance.now();
        const small = document.createElement('canvas');
        const middle = document.createElement('canvas');
        [small.width, small.height, middle.width, middle.height] = [12, 24, 36, 72];
        const [a, b, c] = [small, middle, tint].map(canvas => canvas.getContext('2d'));
        const top = box.offsetTop;
        const [across, down] = [small.width / window.innerWidth, small.height / window.innerHeight];
        a.imageSmoothingQuality = b.imageSmoothingQuality = c.imageSmoothingQuality = 'high';
        for (const card of document.querySelectorAll('.shelf .entry-slot:not([hidden]) > .entry')) {
            const at = card.getBoundingClientRect();
            if (at.top > window.innerHeight) {
                break;
            }
            const cover = card.querySelector('.entry__cover img');
            if (at.bottom >= top && cover?.naturalWidth) {
                a.drawImage(cover, at.left * across, (at.top - top) * down, at.width * across, Math.min(at.height, 190) * down);
            }
        }
        b.drawImage(small, 0, 0, middle.width, middle.height);
        c.clearRect(0, 0, tint.width, tint.height);
        // Each larger than the glass by what it is moved, or its own edge would show as a line down it.
        for (const [dx, dy] of [[0, 0], [-5, -5], [5, -5], [-5, 5], [5, 5]]) {
            c.globalAlpha = dx ? 0.4 : 1;
            c.drawImage(middle, dx - 5, dy - 5, tint.width + 10, tint.height + 10);
        }
    }

    /* A finger on a row ---------------------------------------------------------- */

    let pressed = null, pressing = 0;

    function press(e) {
        const row = e.target.closest('.find__open')?.closest('.find__row');
        if (!row) {
            return;
        }
        pressed = row;
        pressing = setTimeout(() => {
            row.classList.add('is-pressed');
            // A book on the shelf is a link, to a page of its own.
            if (!reading && !turning.length && row.querySelector('button.find__open')) {
                dotnet.invokeMethodAsync('Prepare', row.dataset.book);
            }
        }, PRESS_MS);
    }

    /** After a tap, the row shows as pressed a moment longer. */
    function unpress(after = 0) {
        clearTimeout(pressing);
        const row = pressed;
        pressed = null;
        if (after) {
            setTimeout(() => row?.classList.remove('is-pressed'), after);
        } else {
            row?.classList.remove('is-pressed');
        }
    }

    function moves(mode) {
        unpress();
        if (mode === 'scroll' && document.activeElement === field) {
            // A scroll puts the keyboard away, as in the phone's own apps, and the cursor with it.
            field.blur();
            window.getSelection()?.removeAllRanges();
        }
    }

    /* Scrolled away from its top, a page's head has a line under it. The places are kept for coming
       back from another page: the shelf is hidden meanwhile, and what is not drawn is not scrolled. */
    const kept = { list: 0, book: 0 };
    on(box, 'scroll', e => {
        const scroller = e.target;
        if (!scroller.classList?.contains('find__scroll') || !shown()) {
            return;
        }
        kept[scroller === list ? 'list' : 'book'] = scroller.scrollTop;
        scroller.closest('.find__pane').classList.toggle('is-under', scroller.scrollTop > 4);
    }, { capture: true, passive: true });

    /* The field ------------------------------------------------------------------ */

    // Heard here before Blazor hears it, while the rows are still where they were.
    on(field, 'input', remember);
    on(field.form, 'submit', () => field.blur());

    // Clear keeps the keyboard up, so it must never take the focus from the field.
    const clear = part('clear');
    const empty = () => {
        field.value = '';
        field.dispatchEvent(new Event('input', { bubbles: true }));
        field.focus({ preventScroll: true });
    };
    on(clear, 'mousedown', e => e.preventDefault());
    on(clear, 'click', empty);
    on(clear, 'touchend', e => {
        if (e.cancelable) {
            e.preventDefault();
        }
        empty();
    });

    /* The rows: what stays glides to its new place, what is new fades in. Only what is on screen. */
    let were = null;
    let gliding = [];

    function* onScreen() {
        const view = list.getBoundingClientRect();
        for (const piece of list.querySelectorAll('[data-glides]:not([hidden])')) {
            const at = piece.getBoundingClientRect();
            if (at.top >= view.bottom - 96) {
                return;
            }
            if (at.bottom > view.top) {
                yield [piece, at.top];
            }
        }
    }

    function remember() {
        were = still() ? null : new Map(onScreen());
    }

    function rearranged() {
        gliding.forEach(a => a.cancel());
        gliding = [];
        list.scrollTop = 0;
        const from = were;
        were = null;
        if (!from) {
            return;
        }
        for (const [piece, top] of [...onScreen()]) {
            const was = from.get(piece);
            if (was === undefined) {
                gliding.push(piece.animate([{ opacity: 0 }, { opacity: 0, offset: 0.35 }, { opacity: 1 }], { duration: ROWS_MS, easing: 'ease-out' }));
            } else if (Math.abs(was - top) > 1) {
                gliding.push(piece.animate([{ transform: shift(was - top) }, { transform: 'none' }], { duration: ROWS_MS, easing: GLIDE }));
            }
        }
    }

    /* A book's page, in the same window ------------------------------------------- */

    /** ms is how long it takes; settled is done once it has turned. */
    function turn(toBook, ms, settled) {
        if (!toBook && !reading && !turning.length) {
            return;
        }
        turning.forEach(a => a.cancel());
        turning = [];
        reading = toBook;
        const [to, from] = toBook ? [bookPane, listPane] : [listPane, bookPane];
        to.classList.remove('is-away');
        // Last, not first: to make a page of fifty rows inert is to style them all again, and that
        // would be waited for before the turn is seen to start.
        const done = () => {
            from.classList.add('is-away');
            from.inert = true;
            to.inert = false;
            settled?.();
        };
        if (still() || !ms) {
            done();
            return;
        }
        from.classList.remove('is-away');
        const aside = `translate3d(${-box.clientWidth * 0.28}px, 0, 0)`;
        const off = `translate3d(${box.clientWidth}px, 0, 0)`;
        const options = { duration: ms, easing: EASE, fill: 'both' };
        turning = toBook
            ? [listPane.animate([{ transform: 'none', opacity: 1 }, { opacity: 0, offset: 0.55 }, { transform: aside, opacity: 0 }], options),
                bookPane.animate([{ transform: off }, { transform: 'none' }], options)]
            : [listPane.animate([{ transform: aside, opacity: 0 }, { opacity: 0, offset: 0.12 }, { transform: 'none', opacity: 1 }], options),
                bookPane.animate([{ transform: 'none' }, { transform: off }], options)];
        const mine = turning;
        const finish = () => {
            if (turning === mine) {
                done();
                mine.forEach(a => a.cancel());
                turning = [];
            }
        };
        mine[1].onfinish = finish;
        setTimeout(finish, ms + LATE_MS);
    }

    // Until it has turned, both pages are there to be tapped, and neither is meant; nor is anything in a
    // window on its way out. Heard on the window, before the document hears of a book to fly to (coverFlight.js).
    on(window, 'click', e => {
        if (box.contains(e.target) && (!win.isOpen || (turning.length && !e.target.closest('[data-find="close"], [data-find="back"]')))) {
            e.preventDefault();
            e.stopImmediatePropagation();
        }
    }, { capture: true });

    /** The row whose book was opened last, here or on its own page. */
    let openedFrom = null;

    function back(instant = false) {
        if (!reading) {
            return;
        }
        win.letGo();
        turn(false, instant ? 0 : BACK_MS, () => {
            // Its button is a link by now if the book was added.
            openedFrom?.querySelector('.find__open').focus({ preventScroll: true });
            unwind(level - 1);
        });
    }

    /* The phone's own back, a swipe from its edge included: the book turns back to the list, the list
       closes. Each step is an entry in the browser's history at the shelf's own address, carrying
       Blazor's own state, so Blazor takes them all for the shelf and is told of none of them. */
    let level = 0, index = 0, skipping = 0, owed = 0;
    const indexOf = state => state?._index ?? 0;

    function push() {
        if (skipping) {
            owed++;
            return;
        }
        index = indexOf(history.state);
        step(++level);
    }

    /** An entry for a step into the window. Stepping back out of it, the browser leaves the page's scroll alone. */
    function step(to) {
        history.scrollRestoration = 'manual';
        history.pushState({ ...history.state, find: to }, '');
        history.scrollRestoration = 'manual';
    }

    /** The shelf's own entry, back at it, has the browser's ways again. */
    function steppedOut() {
        if (!level && !skipping) {
            history.scrollRestoration = 'auto';
        }
    }

    function unwind(steps) {
        owed = 0;
        if (steps > 0) {
            level -= steps;
            // Gone to another page meanwhile: the steps are taken on coming back (leaveStale).
            if (isShelf()) {
                skip(steps);
            }
        }
    }

    /** Steps back unseen: nothing is to move for it. */
    function skip(steps) {
        skipping++;
        history.go(-steps);
    }

    /** At an entry of a window that is no longer there, after a reload or on the way back from another page: steps out of it. */
    function leaveStale() {
        index = indexOf(history.state);
        level = 0;
        if (history.state?.find) {
            skip(history.state.find);
        }
    }

    // A window's listeners are heard in the order they were added, and Blazor's is there already, so
    // index.html hears it first and asks here (readingTracker.onFindBack).
    window.readingTracker.onFindBack = e => {
        const to = e.state?.find ?? 0;
        // Whether the shelf shows, not the window: closed on a phone on its side, the window has given
        // way to the cover flow by the time its last step is taken.
        if (root.closest('[hidden]') || !isShelf()) {
            return false;
        }
        // Straight from one visit to the shelf to another, over the pages between them: a window left
        // open belongs to the visit that was left.
        if (indexOf(e.state) !== index) {
            level = 0;
            win.close(0, true);
            leaveStale();
            return false;
        }
        if (!(skipping || level || to)) {
            return false;
        }
        if (skipping) {
            skipping--;
            while (!skipping && owed) {
                owed--;
                push();
            }
        } else if (to < level) {
            // A swipe back from the phone's edge has already shown the step: to move again would be twice.
            level = to;
            if (to) {
                back(e.hasUAVisualTransition);
            } else {
                win.close(0, e.hasUAVisualTransition);
            }
        } else if (to > level) {
            // Forward, to a window since closed: there is nothing to go forward to.
            skip(to - level);
        }
        steppedOut();
        return true;
    };

    // A reload keeps the entry but not the window it was for.
    leaveStale();

    /* The keyboard ------------------------------------------------------------- */

    const view = window.visualViewport;
    // A box of a form in the list (a book added by hand) is brought up from under the keyboard. The
    // browser would move the page for it, which is held.
    const seen = () => {
        const box = document.activeElement;
        const scroller = box !== field && box?.matches('.find input') && box.closest('.find__scroll');
        const under = scroller ? box.getBoundingClientRect().bottom + 24 - (view?.height ?? window.innerHeight) : 0;
        if (under > 0) {
            scroller.scrollTop += under;
        }
    };
    on(view, 'resize', seen);
    on(box, 'focusin', () => requestAnimationFrame(seen));

    /* Its rows are drawn once the shelf has settled, so the first tap finds them there; and then a
       book's page, out of sight, so that the first one opened is not the first time its code runs. */
    let settling = setTimeout(async () => {
        if (!opener.getClientRects().length) {
            return;
        }
        await dotnet.invokeMethodAsync('Build');
        settling = setTimeout(() => {
            const first = list.querySelector('.find__row')?.dataset.book;
            if (first && !win.isOpen && shown()) {
                dotnet.invokeMethodAsync('Prepare', first);
            }
        }, 600);
    }, 900);

    wait();

    return {
        rearranged,

        /** The book's page is drawn: turns to it. */
        turnToBook() {
            if (!win.isOpen || reading) {
                return;
            }
            win.letGo();
            // Another book is another page (FindPage), at its top; the same one is put back there.
            if (kept.book) {
                bookPane.querySelector('.find__scroll').scrollTop = kept.book = 0;
            }
            bookPane.classList.remove('is-under');
            push();
            turn(true, TURN_MS, () => bookPane.querySelector('[data-find="back"]').focus({ preventScroll: true }));
        },

        /** The library has been asked: where the shelf's own matches fill the screen, its heading comes into sight. */
        toLibrary() {
            const top = part('library').offsetTop - list.offsetTop;
            if (top - list.scrollTop > list.clientHeight * 0.5) {
                list.scrollTo({ top: top - list.clientHeight * 0.15, behavior: still() ? 'instant' : 'smooth' });
            }
        },

        /** The library's rows are in, from this one on. */
        arrived(from) {
            if (still()) {
                return;
            }
            [...part('library').querySelectorAll('.find__row')].slice(from, from + 9).forEach((row, at) => row.animate(
                [{ opacity: 0, transform: shift(10) }, { opacity: 1, transform: 'none' }],
                { duration: 360, delay: at * 28, easing: GLIDE, fill: 'backwards' }));
        },

        close: () => win.close(),

        /** The phone has been turned. */
        turned() {
            if (win.isOpen && shown()) {
                win.settle();
            }
        },

        /**
         * The shelf shows again after another page, with the window open as it was left: its lists
         * are put back where they were, and so are its steps in the history, where the reader came
         * by a link and not by going back.
         */
        cameBack() {
            if (!win.isOpen) {
                leaveStale();
                wait();
                return;
            }
            list.scrollTop = kept.list;
            const page = bookPane.querySelector('.find__scroll');
            if (page) {
                page.scrollTop = kept.book;
            }
            index = indexOf(history.state);
            let at = history.state?.find ?? 0;
            if (at > level) {
                skip(at - level);
            }
            while (at < level) {
                step(++at);
            }
            requestAnimationFrame(() => {
                // The phone may have been turned on the other page.
                win.room();
                if (win.isOpen && shown()) {
                    win.settle();
                    // From the heading of the shelf behind, where a page come to puts it (App.razor).
                    (reading ? bookPane.querySelector('.find__page') : openedFrom?.querySelector('.find__open'))?.focus({ preventScroll: true });
                }
            });
        },

        detach() {
            clearTimeout(settling);
            clearTimeout(resting);
            life.abort();
            delete window.readingTracker.onFindBack;
        },
    };
}
