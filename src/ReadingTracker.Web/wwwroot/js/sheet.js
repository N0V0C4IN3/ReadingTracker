// A phone's bottom sheet you can drag between three heights: a peek (just its foot or its field, and
// its handle), a half, and nearly full. Blazor owns whether the sheet is open; this owns only how
// tall it is while it is, so a drag never round-trips to .NET — the height is written straight to
// the element on every frame of a drag and snapped on release.
//
// A tap on the grip of a peeked sheet goes back to the height it opened at: nearly full for a
// book's details, which are what a reader came to look down; the half for the rest.
//
// Everything here is a no-op where it cannot apply: called on a wide screen, or where pointer
// events are missing, it attaches nothing and the sheet keeps whatever height the stylesheet gave
// it.
//
// A book's details (BookPreview.razor), the Quotes (QuoteSheet.razor) and finding an edition inside
// Settings (EntrySettings.razor) are these. Each has a .search__grip, which the stylesheet shows only
// where the sheet can be dragged; a grip that is not shown means it is not a sheet here, and nothing
// is attached. The shelf's own search on a phone is not one: see findWindow.js.

// A sheet whose head is more than the strip — a title under it, as the Quotes sheet has — marks
// that head data-sheet-handle, and it drags the sheet as the grip does: the title is where a thumb
// lands to pull the sheet up, and a head that only scrolled nothing would let the swipe go by.
// Only the grip takes a tap as well: a title is tapped by accident, or to read it, as often as on
// purpose. Mark a head that holds nothing else to press.

const SNAP = { default: 0.55, full: 0.92 };

const controllers = new WeakMap();

/** How much of the screen can actually be seen: with the keyboard up, that is not the window. */
function visible() {
    return window.visualViewport?.height ?? window.innerHeight;
}

function heights(el) {
    const h = visible();
    // The peek is the stylesheet's.
    const peek = parseFloat(getComputedStyle(el).getPropertyValue('--sheet-peek')) || 132;
    // Fractions of what is visible, never less than the peek: a keyboard can take more than half
    // the screen, and the half of what is left may be shorter than the field itself.
    return {
        peek,
        default: Math.max(peek, Math.round(h * SNAP.default)),
        full: Math.max(peek, Math.round(h * SNAP.full)),
    };
}

function nearest(el, value) {
    const h = heights(el);
    return Object.entries(h).reduce((best, [name, px]) =>
        Math.abs(px - value) < Math.abs(h[best] - value) ? name : best, 'default');
}

/** Makes a sheet draggable, at startState now, which is also where a tap on the grip of the peeked sheet goes. */
export function attach(el, startState = 'default') {
    if (!el || controllers.has(el) || !window.PointerEvent) {
        return;
    }

    const opened = startState === 'peek' ? 'default' : startState;

    const grip = el.querySelector('.search__grip');
    if (!grip || getComputedStyle(grip).display === 'none') {
        return;
    }

    const setState = name => {
        el.dataset.sheet = name;
        el.style.height = heights(el)[name] + 'px';
    };

    let dragging = false, startY = 0, startH = 0, moved = false;
    // The height the last pointer move asked for, and the frame that will write it. Pointer
    // events can arrive faster than the screen repaints; writing the height on each one is
    // layout work nobody sees. One write per frame is what tracks a finger.
    let wanted = 0, frame = 0;

    const write = () => {
        frame = 0;
        el.style.height = wanted + 'px';
    };

    // Which handle the finger is on: the grip, or a head marked to drag with it.
    let held = grip;

    const down = e => {
        dragging = true;
        held = e.currentTarget;
        moved = false;
        startY = e.clientY;
        startH = el.getBoundingClientRect().height;
        el.style.transition = 'none';
        // The sheet arrives with a short slide; a drag begun inside it would be fighting that
        // slide for the same element. The finger wins.
        el.style.animation = 'none';
        e.currentTarget.setPointerCapture(e.pointerId);
    };

    const move = e => {
        if (!dragging) {
            return;
        }
        const h = heights(el);
        wanted = Math.min(h.full, Math.max(h.peek, startH + (startY - e.clientY)));
        if (Math.abs(wanted - startH) > 3) {
            moved = true;
        }
        frame ||= requestAnimationFrame(write);
    };

    const up = () => {
        if (!dragging) {
            return;
        }
        dragging = false;
        if (frame) {
            cancelAnimationFrame(frame);
            write();
        }
        el.style.transition = '';
        // A tap on the grip with no drag toggles between the peek and the height the sheet shows
        // its content at, so it can be got out of the way and back without a deliberate drag. A
        // tap on a head only stays put.
        const state = moved
            ? nearest(el, el.getBoundingClientRect().height)
            : held !== grip ? el.dataset.sheet
            : (el.dataset.sheet === 'peek' ? opened : 'peek');
        setState(state);
    };

    const handles = [grip, ...el.querySelectorAll('[data-sheet-handle]')];
    for (const handle of handles) {
        handle.addEventListener('pointerdown', down);
        handle.addEventListener('pointermove', move);
        handle.addEventListener('pointerup', up);
        handle.addEventListener('pointercancel', up);
    }

    // The scroll area and the drag must not fight: a drag that starts on the results should scroll
    // them, not resize the sheet, so the handles are the only drag surfaces and this is left alone.
    // The sheet is pinned to the foot of the layout viewport, and on iOS the keyboard comes up
    // over that viewport without shrinking it — so a sheet pinned to its foot is pinned under
    // the keyboard, field and all. The visual viewport is the part that can be seen; the sheet
    // is lifted by however much of the layout viewport lies below it, and its heights are
    // worked out again from what is left. On Android the page asks the keyboard to shrink the
    // layout viewport instead (interactive-widget in index.html), so there the window is
    // already the visible part and the lift is nothing.
    //
    // Worked out one frame after whichever event asked, never in the event itself. When the
    // keyboard comes up the window and the visual viewport do not change in the same instant,
    // and a lift measured between the two — the visual viewport already short, the window not
    // yet — is a whole keyboard's worth of nothing: the sheet leapt up over a page that had
    // already made room for it, and stayed there. By the next frame both have settled.
    const vv = window.visualViewport;
    let settling = 0;
    const follow = () => {
        settling ||= requestAnimationFrame(() => {
            settling = 0;
            const lift = vv ? Math.max(0, Math.round(window.innerHeight - vv.height - vv.offsetTop)) : 0;
            el.style.bottom = lift ? lift + 'px' : '';
            if (el.dataset.sheet && !dragging) {
                el.style.height = heights(el)[el.dataset.sheet] + 'px';
            }
        });
    };
    window.addEventListener('resize', follow);
    vv?.addEventListener('resize', follow);
    vv?.addEventListener('scroll', follow);
    controllers.set(el, { handles, down, move, up, follow, cancel: () => cancelAnimationFrame(settling) });
    // The keyboard may already be up by the time this runs, so the lift is taken now rather than
    // waited for.
    follow();
    // Set, not eased: the stylesheet's first paint cannot know about a keyboard, so this may be
    // a correction to what is on screen, and a correction that glides is a sheet seen sliding
    // for no reason. The transition is the snaps', from the next frame on. The read in between
    // makes the browser take the height while the transition is off; without it the height and
    // the transition coming back would be styled together, and the height would ease after all.
    el.style.transition = 'none';
    setState(startState);
    el.getBoundingClientRect();
    requestAnimationFrame(() => { el.style.transition = ''; });
}

/**
 * Start a new page of results from its first result. On a phone the results scroll inside the
 * sheet, so that is what goes back to the top; on a wide screen they are part of the page, and
 * the page is brought back to them only if it has been scrolled past them — results that are
 * already in view are left alone rather than nudged.
 */
export function showTop(el) {
    const found = el?.querySelector('.search__found');
    if (!found) {
        return;
    }

    if (controllers.has(el)) {
        found.scrollTop = 0;
        return;
    }

    const header = document.querySelector('header')?.getBoundingClientRect().bottom ?? 0;
    if (found.getBoundingClientRect().top < header) {
        found.scrollIntoView({ block: 'start' });
    }
}

/**
 * Lets the sheet go. keepSize leaves it at the height and lift it has, for a sheet that is
 * leaving the page (js/motion.js plays it out) rather than staying on it at another height.
 */
export function detach(el, keepSize = false) {
    const c = el && controllers.get(el);
    if (!c) {
        return;
    }
    for (const handle of c.handles) {
        handle.removeEventListener('pointerdown', c.down);
        handle.removeEventListener('pointermove', c.move);
        handle.removeEventListener('pointerup', c.up);
        handle.removeEventListener('pointercancel', c.up);
    }
    window.removeEventListener('resize', c.follow);
    window.visualViewport?.removeEventListener('resize', c.follow);
    window.visualViewport?.removeEventListener('scroll', c.follow);
    c.cancel();
    controllers.delete(el);
    if (keepSize) {
        return;
    }
    el.style.height = '';
    el.style.bottom = '';
    el.style.transition = '';
    el.style.animation = '';
    delete el.dataset.sheet;
}

/**
 * Puts focus back on the control that opened a sheet, once the sheet has gone. Blazor removes
 * the sheet with the focus still inside it, which leaves focus on the page and a keyboard
 * reader having to tab back to where they were.
 */
export function focusOpener(id) {
    document.getElementById(id)?.focus({ preventScroll: true });
}
