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
//
// Two requests at a time to each host. An Open Library cover takes four or five seconds to come
// through its redirects, so one at a time would take most of a minute over a shelf of them; more
// than two to the one host is a burst, and now and then Open Library answers one with something
// that is not an image, which the browser refuses outright (ERR_BLOCKED_BY_ORB). A cover that
// fails is tried again later, a couple of times, rather than given up on for the rest of the
// visit; its card still fetches it itself either way.

const AT_ONCE = 4;
const PER_HOST = 2;
// The jackets the reader can see: a shelf card's (Components/ShelfEntry.razor), or, with the phone
// on its side, the cover flow's (Components/FlowStage.razor).
const ON_SCREEN = '.entry__cover > img, .flow__stage .cover__art';
// The covers on screen are waited for, but not for ever: one stuck behind a slow redirect must not
// hold up the rest of the shelf.
const ON_SCREEN_WAIT_MS = 4000;

// After a failure, how long before the next try, and so how many tries there are.
const RETRY_AFTER_MS = [5000, 20000];

const asked = new Set();
const waiting = [];
const busyHosts = new Map();
const failures = new Map();
let running = 0;

function hostOf(cover) {
    try {
        return new URL(cover, location.href).host;
    } catch {
        return cover;
    }
}

const idle = then => 'requestIdleCallback' in window
    ? requestIdleCallback(then, { timeout: 2000 })
    : setTimeout(then, 200);

function retryLater(cover) {
    const tries = failures.get(cover) ?? 0;
    if (tries >= RETRY_AFTER_MS.length) {
        return;
    }

    failures.set(cover, tries + 1);
    // Spread out, so covers refused in one burst do not all come back in another.
    setTimeout(() => {
        waiting.push(cover);
        idle(pump);
    }, RETRY_AFTER_MS[tries] * (1 + Math.random() / 2));
}

function pump() {
    while (running < AT_ONCE) {
        const next = waiting.findIndex(cover => (busyHosts.get(hostOf(cover)) ?? 0) < PER_HOST);
        if (next < 0) {
            return;
        }

        const [cover] = waiting.splice(next, 1);
        const host = hostOf(cover);
        running++;
        busyHosts.set(host, (busyHosts.get(host) ?? 0) + 1);

        const img = new Image();
        img.decoding = 'async';
        img.fetchPriority = 'low';
        const done = failed => {
            running--;
            busyHosts.set(host, busyHosts.get(host) - 1);
            if (failed) {
                retryLater(cover);
            }
            idle(pump);
        };
        img.onload = () => done(false);
        img.onerror = () => done(true);
        img.src = cover;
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

    // Asked each time rather than once: a shelf that changed (a book added, the shelf loaded
    // again) has new cards of its own to let draw first.
    window.readingTracker.coversSettled(ON_SCREEN, ON_SCREEN_WAIT_MS, true).then(() => idle(pump));
}
