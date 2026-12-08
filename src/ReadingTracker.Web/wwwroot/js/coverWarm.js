// The shelf's covers, fetched ahead of the reader (Components/CoverWarmer.razor).
//
// Every tab is already in hand, but a jacket is only fetched once its card is first drawn, so the
// first visit to a tab waited on a cold fetch for each of its cards: a second for a Google cover,
// two and a half for one behind Open Library's redirects. Fetched here first, the jacket is in the
// browser's cache by the time the tab is opened, and its card draws it at once.
//
// Quiet work, and it waits its turn: it starts only once the covers on screen have arrived (or a
// few seconds have passed), fetches a few at a time at low priority, and only when the page is
// idle. Nothing at all where the reader has asked the browser to save data. A cover is asked for
// once per page: a shelf that changes hands over only what it has not had before.

const AT_ONCE = 3;
// The covers on screen are waited for, but not for ever: one stuck behind a slow redirect must not
// hold up the rest of the shelf.
const ON_SCREEN_WAIT_MS = 4000;

const asked = new Set();
const waiting = [];
let running = 0;
let ready = null;

const idle = then => 'requestIdleCallback' in window
    ? requestIdleCallback(then, { timeout: 2000 })
    : setTimeout(then, 200);

/** Resolves once every jacket on screen has arrived or failed, or the wait is up. */
function onScreenSettled() {
    const loading = [...document.querySelectorAll('.entry__cover img')]
        .filter(img => !img.complete && img.getBoundingClientRect().top < window.innerHeight)
        .map(img => new Promise(settled => {
            img.addEventListener('load', settled, { once: true });
            img.addEventListener('error', settled, { once: true });
        }));

    return Promise.race([
        Promise.all(loading),
        new Promise(giveUp => setTimeout(giveUp, ON_SCREEN_WAIT_MS)),
    ]);
}

function pump() {
    while (running < AT_ONCE && waiting.length > 0) {
        running++;
        const img = new Image();
        img.decoding = 'async';
        img.fetchPriority = 'low';
        img.onload = img.onerror = () => {
            running--;
            idle(pump);
        };
        img.src = waiting.shift();
    }
}

/** Fetches the covers not asked for yet, once the page has room for it. */
export function warm(covers) {
    if (navigator.connection?.saveData) {
        return;
    }

    for (const cover of covers ?? []) {
        if (cover && !asked.has(cover)) {
            asked.add(cover);
            waiting.push(cover);
        }
    }

    if (waiting.length === 0) {
        return;
    }

    ready ??= onScreenSettled();
    ready.then(() => idle(pump));
}
