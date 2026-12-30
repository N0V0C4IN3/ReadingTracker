// What opens over the page and is shut again: a phone's sheet (Components/Sheet.razor), dragged down
// by its head to close it, and the menu beside its button that the same content is on a wide
// screen (Components/Menu.razor). While either is open the focus stays in it: Tab goes round,
// since everything behind it is covered and out of reach of Escape. When it goes, the focus goes
// back to what opened it. A sheet is also kept above the keyboard (js/liftSheet.js).

import { attach as lift, detach as unlift } from './liftSheet.js';
import { revealGrown } from './reveal.js';

// How much of its height, or how far and how fast (px, px/ms), a drag must go to close it.
const enough = 0.3;
const flickDistance = 32;
const flick = 0.5;

// Dragged only where it is a sheet from the foot: the story's Share is a panel in the middle of a wide screen.
const phone = window.matchMedia('(max-width: 560px)');

/** What can take focus in it, in order; what is hidden or inert cannot. */
const stops = el => [...el.querySelectorAll('a[href], button, input, select, textarea')].filter(s => !s.disabled && s.getClientRects().length && !s.closest('[inert]'));

/** What had the focus as each opened, which is what opened it. */
const openers = new WeakMap();

const nowhere = at => !at || at === document.body;

function remember(el) {
    const at = document.activeElement;
    const opener = nowhere(at) ? expanded(el) : at;
    if (opener instanceof HTMLElement && !el.contains(opener)) {
        openers.set(el, opener);
    }
}

/** A button turned off as it was pressed (its change is in flight) has lost the focus already: it is the nearest that says it is open. */
function expanded(el) {
    for (let around = el.parentElement; around && around !== document.body; around = around.parentElement) {
        const button = [...around.querySelectorAll('button[aria-expanded="true"]')].find(b => !el.contains(b));
        if (button) {
            return button;
        }
    }
}

/** What is open, the topmost last. */
const open = [];

// The control that had the focus can go, or be turned off while something is saved, and the keys then
// reach nothing: what is open takes the focus again, and the key.
document.addEventListener('keydown', e => {
    const top = open.at(-1);
    if (top?.isConnected && nowhere(document.activeElement) && (e.key === 'Escape' || e.key === 'Tab')) {
        e.preventDefault();
        top.focus({ preventScroll: true });
        top.dispatchEvent(new KeyboardEvent('keydown', { key: e.key, shiftKey: e.shiftKey, bubbles: true, cancelable: true }));
    }
});

/** A menu beside its button: the focus goes to the row it is on, if it says one, or to the menu. */
export function openMenu(menu) {
    if (!menu) {
        return;
    }

    remember(menu);
    open.push(menu);
    keepTab(menu);
    (menu.querySelector('[data-first]') ?? menu).focus({ preventScroll: true });
    // One that opens past the window's foot is brought into it whole, and again if it grows, as a list
    // does with why a status was refused. The header's stay where the header is.
    if (!menu.closest('header')) {
        const watch = new ResizeObserver(() => revealGrown(menu, () => menus.has(menu)));
        watch.observe(menu);
        menus.set(menu, watch);
    }
}

/** A sheet or a menu that has gone: the focus back where it came from, unless it has moved on by itself. */
export function detach(el) {
    if (!el) {
        return;
    }

    unlift(el);
    if (open.includes(el)) {
        open.splice(open.indexOf(el), 1);
    }
    heights.get(el)?.watch.disconnect();
    heights.delete(el);
    menus.get(el)?.disconnect();
    menus.delete(el);

    const opener = openers.get(el);
    const at = document.activeElement;
    openers.delete(el);
    if (opener?.isConnected && (nowhere(at) || el.contains(at) || at.matches('.sheet__scrim, .popup__scrim'))) {
        opener.focus({ preventScroll: true });
        whenOn(opener);
    }
}

/** A button still off while what was asked for is saved cannot take the focus: it gets it as it comes back on, unless something else has it by then. */
function whenOn(button) {
    if (!button.disabled) {
        return;
    }

    const watch = new MutationObserver(() => {
        if (!button.disabled) {
            watch.disconnect();
            if (nowhere(document.activeElement)) {
                button.focus({ preventScroll: true });
            }
        }
    });
    watch.observe(button, { attributeFilter: ['disabled'] });
    setTimeout(() => watch.disconnect(), 15000);
}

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

    remember(sheet);
    open.push(sheet);
    keepTab(sheet);
    lift(sheet);
    measure(sheet);

    let from = null, began = 0, travelled = 0, frame = 0;

    const write = () => {
        frame = 0;
        sheet.style.transform = travelled ? `translateY(${travelled}px)` : '';
    };

    head.addEventListener('pointerdown', e => {
        if (!phone.matches || from !== null || !e.isPrimary || e.target.closest('button')) {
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

/** What watches each open menu grow. */
const menus = new WeakMap();

// How tall each open sheet last was, for the step after it to grow or shrink from.
const heights = new WeakMap();

function measure(sheet) {
    const known = { height: sheet.offsetHeight, moving: null };
    known.watch = new ResizeObserver(() => {
        if (!known.moving) {
            known.height = sheet.offsetHeight;
        }
    });
    known.watch.observe(sheet);
    heights.set(sheet, known);
}

/**
 * An open sheet has gone on to another step, or back from one: it starts at its top, and the glass
 * grows or shrinks to what it now holds, its foot staying where it is.
 */
export function stepped(sheet) {
    const known = heights.get(sheet);
    if (!known) {
        return;
    }

    sheet.querySelector('.sheet__body')?.scrollTo(0, 0);
    known.moving?.cancel();
    const from = known.height, to = sheet.offsetHeight;
    known.height = to;

    if (matchMedia('(prefers-reduced-motion: reduce)').matches) {
        return;
    }

    for (const part of sheet.querySelectorAll('.sheet__names, .sheet__body, .sheet__foot')) {
        part.animate({ opacity: [0, 1] }, { duration: 200, easing: 'ease-out' });
    }

    if (from !== to) {
        known.moving = sheet.animate({ height: [from + 'px', to + 'px'] }, { duration: 260, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' });
        known.moving.onfinish = known.moving.oncancel = () => { known.moving = null; };
    }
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
