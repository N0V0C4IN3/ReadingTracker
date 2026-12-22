// The account menu on a phone (Layout/LoginDisplay.razor): a sheet from the foot, dragged down by
// its head to close it. It has one height, its content's, so unlike the sheets sheet.js drags
// between heights this one only follows the finger down, then goes or comes back.

// The width css/menu.css turns the dropdown into a sheet at.
const phone = window.matchMedia('(max-width: 560px)');

// How much of its height, or how far and how fast (px, px/ms), a drag must go to close it.
const enough = 0.3;
const flickDistance = 32;
const flick = 0.5;

/** Whether the menu opens as a sheet here, rather than as a dropdown. */
export function isSheet() {
    return phone.matches;
}

/**
 * Makes an open sheet draggable by its head. Dragged far enough it presses the scrim, so Blazor
 * closes it as it does for a tap there, and js/motion.js plays it out from where the finger left
 * it. The listeners go with the element.
 */
export function attach(sheet) {
    const head = sheet?.querySelector('.account__head');
    if (!head) {
        return;
    }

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
            sheet.parentElement.querySelector(':scope > .account__scrim')?.click();
            return;
        }

        sheet.style.transition = 'transform 260ms var(--ease-out)';
        sheet.style.transform = '';
    };

    head.addEventListener('pointerup', release);
    head.addEventListener('pointercancel', release);
}
