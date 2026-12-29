// A sheet at the foot of the screen (Components/Sheet.razor) kept above the keyboard: how far it is
// lifted is its --lift, which css/sheet.css adds to the gap at its foot and takes from its height.
// On iOS the keyboard comes up over the layout viewport without shrinking it, so what is pinned to
// its foot is pinned under the keyboard; the sheet is lifted by however much of the layout viewport
// lies below the part that can be seen. On Android the page asks the keyboard to shrink the
// viewport instead (interactive-widget in index.html, which asks iOS not to), and the lift comes
// out as nothing. The sheets that are dragged do the same for themselves: see sheet.js.
//
// Worked out a frame after the event that asked, when the window and the visual viewport have
// both settled: measured between the two, the lift is a keyboard's worth of nothing.

const lifts = new WeakMap();

export function attach(el) {
    const vv = window.visualViewport;
    if (!el || !vv || lifts.has(el)) {
        return;
    }

    let frame = 0;
    let seen = vv.height;
    const follow = () => {
        frame ||= requestAnimationFrame(() => {
            frame = 0;
            const lift = Math.max(0, Math.round(window.innerHeight - vv.height - vv.offsetTop));
            el.style.setProperty('--lift', lift + 'px');
            el.toggleAttribute('data-lifted', lift > 0);
            if (vv.height < seen) {
                keepInSight(el);
            }
            seen = vv.height;
        });
    };

    vv.addEventListener('resize', follow);
    vv.addEventListener('scroll', follow);
    lifts.set(el, { follow, cancel: () => cancelAnimationFrame(frame) });
    follow();
}

/** The field being typed in, when the sheet has just got shorter round it. Only the sheet scrolls: the page behind is held. */
function keepInSight(el) {
    const field = document.activeElement;
    const body = field?.matches('input, textarea') && el.contains(field) && field.closest('.sheet__body');
    if (!body) {
        return;
    }

    const [f, b] = [field, body].map(e => e.getBoundingClientRect());
    const over = f.bottom + 12 - b.bottom;
    const under = f.top - 12 - b.top;
    body.scrollTop += over > 0 ? over : Math.min(under, 0);
}

export function detach(el) {
    const lift = el && lifts.get(el);
    if (!lift) {
        return;
    }

    window.visualViewport?.removeEventListener('resize', lift.follow);
    window.visualViewport?.removeEventListener('scroll', lift.follow);
    lift.cancel();
    lifts.delete(el);
}
