// How a shelf card's jacket arrives (css/covers.css draws each stage).
//
// A jacket comes from the book's provider, not from here, and can take a second or more to arrive:
// two and a half behind Open Library's redirects. Until it does, its card shows a shimmer in the
// jacket's place; when it lands it fades in; if it never does, the book's initial, drawn under it
// (ShelfEntry.razor), is what shows. Each jacket carries its stage as data-cover:
//
//   loading  on its way: hidden, with the shimmer under it
//   arrived  came over the network: fades in
//   ready    was already to hand (the browser's cache): simply there, no shimmer and no fade, so a
//            tab switched back to does not replay its arrival
//   failed   never came: hidden, so the initial shows
//
// A jacket that lands within a beat of being asked for counts as ready, not arrived: one read from
// the disk cache is not complete the moment its card is drawn, but is there a frame or two later,
// and a fade then would be the shelf flickering at the reader on every tab switch. The beat is
// covers.css's --cover-beat, which the shimmer waits too, so nothing flashes in between.
//
// The beat runs from when the card is drawn. A lazy jacket far below the screen is only fetched
// once it is scrolled near, so one from the disk cache can count as arrived and fade; the browser
// fetches lazy jackets well before they reach the screen, so that fade plays out of sight.
//
// The observer runs before the next paint, so no jacket is ever drawn unmarked and then hidden.

// The search window's jackets come in the same way (css/find.css).
const JACKET = '.entry__cover > img, .find__jacket > img';
const READY_WITHIN_MS =
    parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--cover-beat')) || 120;

// A jacket that fails is asked for once more, this long after. Open Library refuses a burst of
// requests now and then, and a refused answer is not an image, so the jacket fails outright; a
// moment later it is usually there, often already in the cache, fetched ahead (js/coverWarm.js).
// Until then the initial shows, as for a jacket that never comes.
const RETRY_AFTER_MS = 4000;

const askedAt = new WeakMap();
// The address each jacket was asked for again, so it is asked for again only once.
const retried = new WeakMap();

function settle(e) {
    const img = e.currentTarget;
    if (img.dataset.cover !== 'loading') {
        return;
    }
    img.dataset.cover = e.type === 'error' ? 'failed'
        : performance.now() - askedAt.get(img) < READY_WITHIN_MS ? 'ready'
        : 'arrived';

    // Once it has faded in it is simply there: a card hidden and shown again (a shelf tab left
    // and come back to keeps its cards) would otherwise play the fade again.
    // Cut short (its card hidden mid-fade) counts as played too.
    if (img.dataset.cover === 'arrived') {
        const played = () => {
            img.removeEventListener('animationend', played);
            img.removeEventListener('animationcancel', played);
            if (img.dataset.cover === 'arrived') {
                img.dataset.cover = 'ready';
            }
        };
        img.addEventListener('animationend', played);
        img.addEventListener('animationcancel', played);
    }

    if (e.type === 'error' && retried.get(img) !== img.src) {
        const src = img.src;
        retried.set(img, src);
        // Setting the same address asks for it again; the observer below marks it loading.
        setTimeout(() => {
            if (img.isConnected && img.src === src && img.dataset.cover === 'failed') {
                img.src = src;
            }
        }, RETRY_AFTER_MS * (1 + Math.random() / 2)); // spread out, not one burst again
    }
}

function mark(img) {
    if (!askedAt.has(img)) {
        img.addEventListener('load', settle);
        img.addEventListener('error', settle);
    }
    askedAt.set(img, performance.now());
    img.dataset.cover = !img.complete ? 'loading'
        : img.naturalWidth > 0 ? 'ready'
        : 'failed';
}

new MutationObserver(records => {
    for (const record of records) {
        // A card that changes edition keeps its jacket element and changes its address.
        if (record.type === 'attributes') {
            if (record.target.matches(JACKET)) {
                mark(record.target);
            }
            continue;
        }
        for (const node of record.addedNodes) {
            if (node.nodeType !== Node.ELEMENT_NODE) {
                continue;
            }
            if (node.matches(JACKET)) {
                mark(node);
            }
            node.querySelectorAll(JACKET).forEach(mark);
        }
    }
}).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['src'] });

document.querySelectorAll(JACKET).forEach(mark);
