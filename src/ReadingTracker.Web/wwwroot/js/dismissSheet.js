// A phone's sheet of one height, dragged down by its head to close it (the header's
// menus, Layout/HeaderMenu.razor). Unlike the sheets sheet.js drags between heights this one only follows
// the finger down, then goes or comes back. While it is open the focus stays in it, too: Tab goes
// round, since everything behind it is covered and out of reach of Escape. That holds for the
// dropdown the same element is on a wide screen, where only the drag is off.

// How much of its height, or how far and how fast (px, px/ms), a drag must go to close it.
const enough = 0.3;
const flickDistance = 32;
const flick = 0.5;

/** What can take focus in it, in order; what is hidden or inert cannot. */
const stops = el => [...el.querySelectorAll('a[href], button, input')].filter(s => !s.disabled && s.getClientRects().length && !s.closest('[inert]'));

/** Pinned to the screen, as the stylesheet pins a sheet; a dropdown hangs from its button. */
const isSheet = el => getComputedStyle(el).position === 'fixed';

/** Keeps Tab inside an open sheet: from its last stop round to its first, and back. */
export function keepTab(sheet) {
    sheet.addEventListener('keydown', e => {
        if (e.key !== 'Tab') {
            return;
        }

        const all = stops(sheet);
        const at = document.activeElement;
        if (e.shiftKey ? at === all[0] || at === sheet : at === all.at(-1)) {
            e.preventDefault();
            all.at(e.shiftKey ? -1 : 0).focus();
        }
    });
}

/**
 * Makes an open sheet draggable by its head. Dragged far enough it presses the scrim, so Blazor
 * closes it as it does for a tap there, and js/motion.js plays it out from where the finger left
 * it. The listeners go with the element.
 */
export function attach(sheet, head, scrim) {
    if (!sheet || !head || !scrim) {
        return;
    }

    keepTab(sheet);

    let from = null, began = 0, travelled = 0, frame = 0;

    const write = () => {
        frame = 0;
        sheet.style.transform = travelled ? `translateY(${travelled}px)` : '';
    };

    head.addEventListener('pointerdown', e => {
        if (!isSheet(sheet) || from !== null || !e.isPrimary || e.target.closest('button')) {
            return;
        }

        from = e.clientY;
        began = e.timeStamp;
        travelled = 0;
        // The finger wins over the slide the sheet arrives with.
        sheet.style.animation = 'none';
        sheet.style.transition = 'none';
        head.setPointerCapture(e.pointerId);
    });

    head.addEventListener('pointermove', e => {
        if (from === null || !e.isPrimary) {
            return;
        }

        travelled = Math.max(0, e.clientY - from);
        frame ||= requestAnimationFrame(write);
    });

    const release = e => {
        if (from === null || !e.isPrimary) {
            return;
        }

        from = null;
        if (frame) {
            cancelAnimationFrame(frame);
            write();
        }

        const fast = travelled > flickDistance && travelled / Math.max(1, e.timeStamp - began) > flick;
        if (e.type === 'pointerup' && (travelled > sheet.offsetHeight * enough || fast)) {
            scrim.click();
            return;
        }

        sheet.style.transition = 'transform 260ms var(--ease-out)';
        sheet.style.transform = '';
    };

    head.addEventListener('pointerup', release);
    head.addEventListener('pointercancel', release);
}

/** The up and down keys move through a menu's rows, round from either end; Home and End jump to them. */
export function arrows(menu) {
    menu?.addEventListener('keydown', e => {
        const all = stops(menu);
        const at = all.indexOf(document.activeElement);
        const to = {
            ArrowDown: (at + 1) % all.length,
            ArrowUp: at < 1 ? all.length - 1 : at - 1,
            Home: 0,
            End: all.length - 1,
        }[e.key];

        if (to !== undefined && !e.ctrlKey && !e.altKey && !e.metaKey) {
            e.preventDefault();
            all[to]?.focus();
        }
    });
}
