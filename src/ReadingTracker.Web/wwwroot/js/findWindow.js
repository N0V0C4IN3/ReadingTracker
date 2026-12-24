// The phone's search window (Components/FindBook.razor): how it opens, closes, is dragged, and turns
// to a book's page and back. Blazor owns what is in it; everything that moves is moved here, because
// a phone raises its keyboard only for a focus() made inside the tap, and because a movement that
// waits on .NET is a movement seen starting late.
//
// Only transform and opacity ever animate, which the browser does without laying the page out
// again. The window has one size: the keyboard and Safari's bar cover its foot, and never change it.
//
// It is part of the page and not position: fixed. Safari on an iPhone cuts what is fixed off at the
// top of its address bar and shows the page itself under the bar. So the window is laid at the
// reader's place in the page as it opens (place), long enough to run under the bar, and the page is
// held still while it is open (hold).

import { keepTab } from './dismissSheet.js';

const EASE = 'cubic-bezier(.32, .72, 0, 1)';
const GLIDE = 'cubic-bezier(.22, 1, .36, 1)';
// Leaving, it gathers speed first: the keyboard goes at the same moment, and a frame lost to that is not a leap.
const LEAVE = 'cubic-bezier(.4, .08, .2, 1)';
const OPEN_MS = 420, CLOSE_MS = 320, TURN_MS = 380, BACK_MS = 340, ROWS_MS = 280;

// How dark the page behind goes.
const DIM = 0.45;

// The scrim starts this far above the screen, where there is page above it: Safari shows the page
// behind the phone's clock as well.
const ABOVE = 112;

// How long a finger rests on a row before it shows as pressed, and its book's page is drawn ahead of the tap.
const PRESS_MS = 70;

// How long after a slide should have ended it is taken to have.
const LATE_MS = 200;

// How long a swipe can run on after the finger has left it.
const GLIDES_ON_MS = 3000;

// A drag closes the window past this share of the way down, or let go of at this speed (px/ms).
const ENOUGH = 0.33, FLICK = 0.45;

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
    const on = (target, names, heard, options) => {
        for (const name of names.split(' ')) {
            target?.addEventListener(name, heard, { signal: life.signal, ...options });
        }
    };
    const still = () => window.readingTracker.prefersStillness();
    const shown = () => stage.getClientRects().length > 0;

    let open = false;
    let reading = false;
    let y = 0;
    let moving = [];
    let turning = [];
    let pageAt = 0;

    /* Where it is ------------------------------------------------------------- */

    const far = () => stage.offsetHeight - box.offsetTop + 12;
    const dimAt = v => DIM * Math.max(0, 1 - Math.max(0, v) / far());
    const nowAt = () => new DOMMatrixReadOnly(getComputedStyle(box).transform).m42;
    const shift = v => `translate3d(0, ${v}px, 0)`;

    function put(v) {
        y = v;
        box.style.transform = shift(v);
        scrim.style.opacity = dimAt(v);
    }

    /** Lays the window at the part of the page being read. */
    function place() {
        pageAt = window.scrollY;
        stage.style.top = pageAt + 'px';
        scrim.style.top = Math.max(0, pageAt - ABOVE) + 'px';
    }

    /** Closed, it waits below the part being read, already drawn, and never past the page's end. */
    function wait() {
        if (open || moving.length) {
            return;
        }
        const top = Math.max(0, Math.min(window.scrollY, document.body.offsetHeight - window.innerHeight));
        stage.style.top = scrim.style.top = top + 'px';
    }

    // Sized once, from the screen with no keyboard up: on Android the keyboard shortens the page,
    // and the stylesheet's own heights with it (interactive-widget in index.html). The stage and the
    // scrim as well: a stage cut short cuts the window short, and is where a closing one stops.
    let width = 0, height = 0;

    function fit() {
        width = window.innerWidth;
        height = window.innerHeight;
        for (const part of [stage, scrim, box]) {
            part.style.height = '';
            part.style.height = part.offsetHeight + 'px';
        }
    }

    let resting = 0;
    on(window, 'scroll', () => {
        clearTimeout(resting);
        if (!open) {
            resting = setTimeout(wait, 140);
        }
    }, { passive: true });

    /* Opening and closing ------------------------------------------------------ */

    /** Lets go of a movement where it is, so the next starts from what is on screen. */
    function catchIt() {
        const from = moving.length ? nowAt() : y;
        moving.forEach(a => a.cancel());
        moving = [];
        put(from);
        return from;
    }

    function slide(to, ms, easing, done) {
        const from = catchIt();
        put(to);
        if (still() || !ms) {
            done?.();
            return;
        }
        const options = { duration: ms, easing };
        const slid = box.animate([{ transform: shift(from) }, { transform: shift(to) }], options);
        const mine = moving = [slid, scrim.animate([{ opacity: dimAt(from) }, { opacity: dimAt(to) }], options)];
        // Once, and whatever becomes of the animation: a browser that has set the page aside for a
        // moment may never say it has finished, and a window left part of the way is over everything.
        const finish = () => {
            if (moving === mine) {
                mine.forEach(a => a.cancel());
                moving = [];
                done?.();
            }
        };
        slid.onfinish = finish;
        setTimeout(finish, ms + LATE_MS);
    }

    function show() {
        if (open) {
            return;
        }
        // Tapped again while it was still closing, it comes back from where it is, as it was.
        const fresh = !moving.length;
        open = true;
        root.classList.add('is-open');
        box.inert = false;
        if (fresh) {
            if (performance.now() - paintedAt > 1000) {
                paintGlass();
            }
            fit();
            place();
            // Inside the tap, and with the field where it will end up: iOS raises the keyboard only
            // for the first, and moves the page to a field it finds off the screen. So the slide
            // starts after the focus, not before.
            put(0);
            box.getBoundingClientRect();
        }
        // Closed from a book's page, it opens at the list, and is a step back in the history too.
        turn(false, 0);
        unwind(level - 1);
        field.focus({ preventScroll: true });
        if (fresh) {
            y = far();
        }
        if (!level) {
            push();
        }
        slide(0, OPEN_MS, EASE);
        dotnet.invokeMethodAsync('Opened');
    }

    function close(speed = 0, instant = false) {
        if (!open) {
            return;
        }
        open = false;
        clearTimeout(finger?.timer);
        finger?.row?.classList.remove('is-pressed');
        drag = head = finger = null;
        letGo();
        const flicked = speed > 0.3;
        const ms = instant ? 0 : flicked ? Math.min(300, Math.max(160, (far() - y) / speed * 1.6)) : CLOSE_MS;
        slide(far(), ms, flicked ? 'cubic-bezier(.2, .6, .35, 1)' : LEAVE, () => {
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
        });
    }

    /** The keyboard goes with the focus. */
    function letGo() {
        if (box.contains(document.activeElement)) {
            document.activeElement.blur();
        }
    }

    on(opener, 'click', show);
    // As the finger lands, so that the tap itself has only the slide to start.
    on(opener, 'pointerdown', () => {
        if (!open && !moving.length) {
            paintGlass();
        }
    });
    on(scrim, 'click', () => close());
    on(box, 'click', e => {
        openedFrom = e.target.closest('.find__open')?.closest('.find__row') ?? openedFrom;
        if (e.target.closest('[data-find="close"]')) {
            close();
        } else if (e.target.closest('[data-find="back"]')) {
            back();
        }
    });
    on(document, 'keydown', e => {
        if (e.key === 'Escape' && open && shown()) {
            reading ? back() : close();
        }
    });
    on(scrim, 'wheel', e => e.preventDefault(), { passive: false });
    keepTab(box);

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

    /* A drag: by a head, or by pulling a list down past its top ------------------ */

    let drag = null, frame = 0;

    function grab(at) {
        const from = catchIt();
        drag = { at, from, want: from, points: [[performance.now(), at]] };
    }

    function pull(at) {
        const to = drag.from + at - drag.at;
        // Up past open it gives a little, and no more.
        drag.want = to < 0 ? -14 * (1 - Math.exp(to / 60)) : to;
        drag.points.push([performance.now(), at]);
        if (drag.points.length > 6) {
            drag.points.shift();
        }
        frame ||= requestAnimationFrame(() => {
            frame = 0;
            if (drag) {
                put(drag.want);
            }
        });
    }

    function drop(cancelled) {
        if (!drag) {
            return;
        }
        cancelAnimationFrame(frame);
        frame = 0;
        put(drag.want);
        const [first, last] = [drag.points[0], drag.points.at(-1)];
        const took = last[0] - first[0];
        const speed = performance.now() - last[0] > 80 || took < 8 ? 0 : (last[1] - first[1]) / took;
        drag = null;
        if (!cancelled && (speed > FLICK || (y > far() * ENOUGH && speed > -0.2))) {
            close(speed);
        } else if (Math.abs(y) > 0.5) {
            slide(0, TURN_MS, EASE);
        }
    }

    // A window on its way out is not to be caught: it was, and stayed where it was let go of.
    let head = null;
    on(box, 'pointerdown', e => {
        if (!open) {
            return;
        }
        const held = e.target.closest('.find__head');
        if (held && e.isPrimary && !e.button && !e.target.closest('button')) {
            head = { id: e.pointerId, at: e.clientY, held };
        }
    });
    on(window, 'pointermove', e => {
        if (!head || e.pointerId !== head.id) {
            return;
        }
        if (!drag) {
            if (Math.abs(e.clientY - head.at) < 6) {
                return;
            }
            head.held.setPointerCapture(head.id);
            grab(e.clientY);
        }
        pull(e.clientY);
    });
    on(window, 'pointerup pointercancel', e => {
        if (head && e.pointerId === head.id) {
            head = null;
            drop(e.type === 'pointercancel');
        }
    });

    let finger = null;
    // The list or page last swiped, and when (hold).
    let swiped = null;
    on(box, 'touchstart', e => {
        clearTimeout(finger?.timer);
        // A second finger ends a drag, and the window goes back up.
        if (finger?.mode === 'drag') {
            drop(true);
        }
        finger = null;
        const scroller = open && e.touches.length === 1 && e.target.closest('.find__scroll');
        if (!scroller) {
            return;
        }
        const touch = e.touches[0];
        const row = e.target.closest('.find__open')?.closest('.find__row');
        swiped = null;
        finger = { scroller, x: touch.clientX, y: touch.clientY, atTop: scroller.scrollTop <= 0, row, mode: null };
        if (row) {
            finger.timer = setTimeout(() => {
                row.classList.add('is-pressed');
                // A book on the shelf is a link, to a page of its own.
                if (!reading && !turning.length && row.querySelector('button.find__open')) {
                    dotnet.invokeMethodAsync('Prepare', row.dataset.book);
                }
            }, PRESS_MS);
        }
    }, { passive: true });
    on(box, 'touchmove', e => {
        // Where nothing scrolls, a swipe would otherwise scroll the page the window lies in. A slider's is its own.
        if (!finger) {
            if (e.cancelable && !e.target.closest('.find__scroll, input')) {
                e.preventDefault();
            }
            return;
        }
        const { clientX, clientY } = e.touches[0];
        const [dx, dy] = [clientX - finger.x, clientY - finger.y];
        if (!finger.mode && Math.hypot(dx, dy) > 7) {
            clearTimeout(finger.timer);
            finger.row?.classList.remove('is-pressed');
            finger.mode = finger.atTop && dy > Math.abs(dx) && e.cancelable ? 'drag' : 'scroll';
            if (finger.mode === 'drag') {
                grab(clientY);
            } else if (document.activeElement === field) {
                // A scroll puts the keyboard away, as in the phone's own apps, and the cursor with it.
                field.blur();
                window.getSelection()?.removeAllRanges();
            }
        }
        if (finger.mode === 'scroll') {
            swiped = { scroller: finger.scroller, at: performance.now() };
        }
        if (finger.mode === 'drag') {
            if (e.cancelable) {
                e.preventDefault();
            }
            pull(clientY);
        }
    }, { passive: false });
    on(box, 'touchend touchcancel', e => {
        if (!finger) {
            return;
        }
        const { row, mode, timer } = finger;
        clearTimeout(timer);
        finger = null;
        setTimeout(() => row?.classList.remove('is-pressed'), mode ? 0 : 140);
        if (mode === 'drag') {
            drop(e.type === 'touchcancel');
        }
    });
    on(scrim, 'touchmove', e => e.cancelable && e.preventDefault(), { passive: false });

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
        if (box.contains(e.target) && (!open || (turning.length && !e.target.closest('[data-find="close"], [data-find="back"]')))) {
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
        letGo();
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
            close(0, true);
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
                close(0, e.hasUAVisualTransition);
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

    /* The keyboard. Nothing moves for it: it only makes room under the last row, and lifts a book's
       foot over itself. If Safari moves the page for it, the page is put back. */
    const view = window.visualViewport;
    const room = () => {
        if (window.innerWidth !== width || window.innerHeight > height) {
            if (open && shown()) {
                fit();
                place();
            }
        }
        box.style.setProperty('--find-covered', Math.max(0, Math.round(height - (view?.height ?? height))) + 'px');
        box.style.setProperty('--find-lift', Math.max(0, Math.round(window.innerHeight - (view?.height ?? window.innerHeight))) + 'px');
    };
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
    const hold = () => {
        const by = window.scrollY - pageAt;
        if (open && shown() && Math.max(view?.offsetTop ?? 0, Math.abs(by)) > 1) {
            // Safari has given a swipe on the list to the page behind. It was meant for the list, which
            // has it instead, for as long as the swipe runs on.
            if (swiped && performance.now() - swiped.at < GLIDES_ON_MS) {
                swiped.scroller.scrollTop += by;
            }
            window.scrollTo({ top: pageAt, behavior: 'instant' });
        }
    };
    on(view, 'resize', () => { room(); seen(); });
    on(window, 'resize', room);
    on(box, 'focusin', () => requestAnimationFrame(seen));
    on(view, 'scroll', hold);
    on(window, 'scroll', hold, { passive: true });

    /* Its rows are drawn once the shelf has settled, so the first tap finds them there; and then a
       book's page, out of sight, so that the first one opened is not the first time its code runs. */
    let settling = setTimeout(async () => {
        if (!opener.getClientRects().length) {
            return;
        }
        await dotnet.invokeMethodAsync('Build');
        settling = setTimeout(() => {
            const first = list.querySelector('.find__row')?.dataset.book;
            if (first && !open && shown()) {
                dotnet.invokeMethodAsync('Prepare', first);
            }
        }, 600);
    }, 900);

    wait();

    return {
        rearranged,

        /** The book's page is drawn: turns to it. */
        turnToBook() {
            if (!open || reading) {
                return;
            }
            letGo();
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

        close: () => close(),

        /** The phone has been turned. */
        turned() {
            if (open && shown()) {
                fit();
                place();
            }
        },

        /**
         * The shelf shows again after another page, with the window open as it was left: its lists
         * are put back where they were, and so are its steps in the history, where the reader came
         * by a link and not by going back.
         */
        cameBack() {
            if (!open) {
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
                room();
                if (open && shown()) {
                    place();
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
