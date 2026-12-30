// A phone's window over the page: how it slides up and out, follows a finger, and stays put while the
// keyboard and Safari have their way with the page. The search window (js/findWindow.js) and a book's
// Quotes (js/quotesWindow.js) are both one of these, so the two behave the same; css/sliding-window.css
// is how both look.
//
// Only transform and opacity ever animate, which the browser does without laying the page out
// again. The window has one size: the keyboard and Safari's bar cover its foot, and never change it.
//
// It is part of the page and not position: fixed. Safari on an iPhone cuts what is fixed off at the
// top of its address bar and shows the page itself under the bar. So the window is laid at the
// reader's place in the page as it opens (lay), long enough to run under the bar, and the page is
// held still while it is open (hold).

import { keepTab } from './dismissSheet.js';

export const EASE = 'cubic-bezier(.32, .72, 0, 1)';
// Leaving, it gathers speed first: the keyboard goes at the same moment, and a frame lost to that is not a leap.
const LEAVE = 'cubic-bezier(.4, .08, .2, 1)';
// Leaving on a flick, it is already as fast as it will be.
const FLUNG = 'cubic-bezier(.2, .6, .35, 1)';
export const TURN_MS = 380;
const OPEN_MS = 420, CLOSE_MS = 320;

// How long after a movement should have ended it is taken to have: a browser that has set the page aside
// for a moment may never say so, and a window left part of the way is over everything.
export const LATE_MS = 200;

// How dark the page behind goes.
const DIM = 0.45;

// The scrim starts this far above the screen, where there is page above it: Safari shows the page
// behind the phone's clock as well.
export const ABOVE = 112;

// How far a finger moves before it is a drag or a scroll, and not a tap (px).
const SLOP = 7;

// A drag closes the window past this share of the way down, or let go of at this speed (px/ms).
const ENOUGH = 0.33, FLICK = 0.45;

// How long a swipe can run on after the finger has left it.
const GLIDES_ON_MS = 3000;

/** Listens for some events, by their names with spaces between, until a signal says to stop. */
export const listener = signal => (target, names, heard, options) => {
    for (const name of names.split(' ')) {
        target?.addEventListener(name, heard, { signal, ...options });
    }
};

/**
 * Takes charge of a window (box) and the scrim behind it, until signal says to stop.
 *
 * sized     what has a height to be measured once: the box, the scrim, and whatever holds them
 * lay       lays the box and the scrim at a place in the page, given as its scroll
 * far       how far down the box is out of sight
 * showing   whether it is on screen as this window
 * handle    what in the box a finger on this element drags the window by, or null
 * scroller  a selector of what scrolls in the box: pulled down past its top, it drags the window too
 * typing    a selector of what in there keeps a finger to itself
 * closed    done once it has slid out
 * leaving   done as it starts to
 * fingers   what else a finger does in a scroller: down(event, scroller), moves(mode) as it turns out to
 *           'drag' or 'scroll', up(mode), whose mode is null for a tap
 */
export function slidingWindow({ box, scrim, signal, sized, lay, far, showing, handle, scroller, typing, closed, leaving, fingers }) {
    const on = listener(signal);
    const still = () => window.readingTracker.prefersStillness();

    let open = false;
    let y = 0;          // how far down from open it is
    let moving = [];    // the slide under way
    let pageAt = 0;     // the page's scroll while it is open

    /* Where it is ------------------------------------------------------------- */

    const dimAt = v => DIM * Math.max(0, 1 - Math.max(0, v) / far());
    const shift = v => `translate3d(0, ${v}px, 0)`;
    const now = () => moving.length ? new DOMMatrixReadOnly(getComputedStyle(box).transform).m42 : y;

    function put(v) {
        y = v;
        box.style.transform = shift(v);
        scrim.style.opacity = dimAt(v);
    }

    // Sized from the screen with no keyboard up: on Android the keyboard shortens the page, and the
    // stylesheet's own heights with it (interactive-widget in index.html).
    let width = 0, height = 0;

    /** Sizes it, and lays it at the part of the page being read. */
    function settle() {
        width = window.innerWidth;
        height = window.innerHeight;
        for (const part of sized) {
            part.style.height = '';
            part.style.height = part.offsetHeight + 'px';
        }
        pageAt = window.scrollY;
        lay(pageAt);
    }

    /* Opening and closing ------------------------------------------------------ */

    /** Lets go of a movement where it is, so the next starts from what is on screen. */
    function catchIt() {
        const from = now();
        halt();
        put(from);
        return from;
    }

    function halt() {
        moving.forEach(a => a.cancel());
        moving = [];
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
        const finish = () => {
            if (moving === mine) {
                halt();
                done?.();
            }
        };
        slid.onfinish = finish;
        setTimeout(finish, ms + LATE_MS);
    }

    /** Slides it up. ready is done first, with the window where it will end up. */
    function show(ready) {
        // Asked for again while it was still closing, it comes back from where it is, as it was.
        const fresh = !moving.length;
        open = true;
        if (fresh) {
            settle();
            // iOS moves the page to a field it finds off the screen, so one that takes the focus here
            // is found in its place: the slide starts after, not before.
            put(0);
            box.getBoundingClientRect();
        }
        ready?.();
        if (fresh) {
            y = far();
        }
        slide(0, OPEN_MS, EASE);
    }

    function close(speed = 0, instant = false) {
        if (!open) {
            return;
        }
        open = false;
        drag = held = finger = null;
        leaving?.();
        letGo();
        const flung = speed > 0.3;
        const ms = instant ? 0 : flung ? Math.min(300, Math.max(160, (far() - y) / speed * 1.6)) : CLOSE_MS;
        slide(far(), ms, flung ? FLUNG : LEAVE, closed);
    }

    /** The keyboard goes with the focus. */
    function letGo() {
        if (box.contains(document.activeElement)) {
            document.activeElement.blur();
        }
    }

    on(scrim, 'click', () => showing() && close());
    on(scrim, 'wheel touchmove', e => showing() && e.cancelable && e.preventDefault(), { passive: false });
    keepTab(box);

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
    let held = null;
    on(box, 'pointerdown', e => {
        const by = open && showing() && !held && e.isPrimary && !e.button && handle(e.target);
        if (by) {
            held = { id: e.pointerId, at: e.clientY, by };
        }
    });
    on(window, 'pointermove', e => {
        if (!held || e.pointerId !== held.id) {
            return;
        }
        if (!drag) {
            if (Math.abs(e.clientY - held.at) < SLOP) {
                return;
            }
            held.by.setPointerCapture(held.id);
            grab(e.clientY);
        }
        pull(e.clientY);
    });
    on(window, 'pointerup pointercancel', e => {
        if (held && e.pointerId === held.id) {
            held = null;
            drop(e.type === 'pointercancel');
        }
    });

    let finger = null;
    // What was last swiped, and when (hold).
    let swiped = null;
    on(box, 'touchstart', e => {
        // A second finger ends a drag, and the window goes back up.
        if (finger) {
            lift(true);
        }
        const list = open && showing() && e.touches.length === 1 && !(typing && e.target.closest(typing)) && e.target.closest(scroller);
        if (list) {
            const touch = e.touches[0];
            swiped = null;
            finger = { list, x: touch.clientX, y: touch.clientY, atTop: list.scrollTop <= 0, mode: null };
            fingers?.down(e, list);
        }
    }, { passive: true });
    on(box, 'touchmove', e => {
        if (!showing()) {
            return;
        }
        // Where nothing scrolls, a swipe would otherwise scroll the page the window lies in. A slider's is its own.
        if (!finger) {
            if (e.cancelable && !e.target.closest(`${scroller}, input`)) {
                e.preventDefault();
            }
            return;
        }
        const { clientX, clientY } = e.touches[0];
        const [dx, dy] = [clientX - finger.x, clientY - finger.y];
        if (!finger.mode && Math.hypot(dx, dy) > SLOP) {
            finger.mode = finger.atTop && dy > Math.abs(dx) && e.cancelable ? 'drag' : 'scroll';
            if (finger.mode === 'drag') {
                grab(clientY);
            }
            fingers?.moves(finger.mode);
        }
        if (finger.mode === 'scroll') {
            swiped = { list: finger.list, at: performance.now() };
        } else if (finger.mode === 'drag') {
            if (e.cancelable) {
                e.preventDefault();
            }
            pull(clientY);
        }
    }, { passive: false });
    on(box, 'touchend touchcancel', e => finger && lift(e.type === 'touchcancel'));

    function lift(cancelled) {
        const { mode } = finger;
        finger = null;
        fingers?.up(mode);
        if (mode === 'drag') {
            drop(cancelled);
        }
    }

    /* The keyboard. Nothing moves for it: it only makes room under the last row, and lifts a foot over
       itself. If Safari moves the page for it, the page is put back. */
    const view = window.visualViewport;

    /** The room the keyboard takes now, and the window sized again where the screen has changed. */
    function room() {
        if (open && showing() && (window.innerWidth !== width || window.innerHeight > height)) {
            settle();
        }
        const covered = whole => Math.max(0, Math.round(whole - (view?.height ?? whole))) + 'px';
        box.style.setProperty('--covered', covered(height));
        box.style.setProperty('--lift', covered(window.innerHeight));
    }

    const hold = () => {
        const by = window.scrollY - pageAt;
        if (open && showing() && Math.max(view?.offsetTop ?? 0, Math.abs(by)) > 1) {
            // Safari has given a swipe on the list to the page behind. It was meant for the list, which
            // has it instead, for as long as the swipe runs on.
            if (swiped && performance.now() - swiped.at < GLIDES_ON_MS) {
                swiped.list.scrollTop += by;
            }
            window.scrollTo({ top: pageAt, behavior: 'instant' });
        }
    };
    on(view, 'resize', room);
    on(window, 'resize', room);
    on(view, 'scroll', hold);
    on(window, 'scroll', hold, { passive: true });

    return {
        /** Up, or on its way there. */
        get isOpen() { return open; },
        /** Sliding, either way. */
        get isMoving() { return moving.length > 0; },
        /** How far down from open it is on screen just now. */
        get offset() { return now(); },
        show,
        close,
        settle,
        room,
        letGo,
        halt,
        still,
    };
}
