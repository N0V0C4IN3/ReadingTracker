// The welcome page's line (Components/Welcome.razor): it runs down the page as it is scrolled, fills
// each step's badge as it passes, and takes the page's green with it, from the first page's to the
// last's (--welcome, css/welcome.css).
//
// Its end follows a point a little below the middle of the window, on a spring, so it moves like a
// thing with weight and not like a scroll bar. However short the page under the last step, it reaches
// the end of the book by the end of the page.
//
// Where everything is, is read when something changes size and never while scrolling, and the line
// moves by transforms alone: nothing is laid out as it runs.

// The page's colour and the line's at each badge, and at the end. The line's are the cards' own as a
// book goes on (Services/Warmth.cs), and the badges' (Welcome.razor).
const STOPS = [
    ['#0d2a1f', '#8ec5a4'],
    ['#14402f', '#a6cb92'],
    ['#184c37', '#b7cc86'],
    ['#1d583f', '#c8cc7a'],
    ['#2f6636', '#e4c65f'],
    ['#4c6d22', '#f2b84b'],
];

// How far down the window the line's end sits.
const EYE = 0.62;

// The spring's stiffness (rad/s). Critically damped, so it never runs past and comes back.
const PULL = 10;

// How far past a badge the colours hold before they start towards the next one's.
const HOLD = 0.1;

const clamp = (value, low, high) => Math.min(high, Math.max(low, value));

export function start(root) {
    const lessMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const line = root.querySelector('[data-line]');
    const run = line.firstElementChild;     // the part of the line drawn so far, cut off at its end
    const ink = run.firstElementChild;      // its colours, held still inside it
    const end = root.querySelector('[data-end]');
    const badges = [...root.querySelectorAll('[data-node]')];

    let places = null;
    let at = null;          // where the line's end is, down the page; null until first drawn
    let speed = 0;
    let last = 0;           // when the frame before was drawn
    let frame = 0;

    function measure() {
        const top = root.getBoundingClientRect().top;
        const place = element => {
            const box = element.getBoundingClientRect();
            return { element, top: box.top - top, height: box.height };
        };
        const nodes = badges.map(place);
        const track = place(line);

        places = {
            nodes,
            track,
            stops: [...nodes.map(node => node.top + node.height / 2), place(end).top],
            window: window.innerHeight,
            offset: top + window.scrollY,
            scrolls: Math.max(1, document.documentElement.scrollHeight - window.innerHeight),
        };

        ink.style.background = gradient();
        // Drawn at once: the badges may have moved under a line that has not.
        if (at !== null) { draw(); }
        wake();
    }

    function gradient() {
        const { stops, track } = places;
        const colours = [`${STOPS[0][1]} 0px`];
        for (let i = 0; i < STOPS.length - 1; i++) {
            const from = stops[i] + (stops[i + 1] - stops[i]) * HOLD;
            colours.push(`${STOPS[i][1]} ${Math.round(from - track.top)}px`, `${STOPS[i + 1][1]} ${Math.round(stops[i + 1] - track.top)}px`);
        }
        return `linear-gradient(to bottom in oklab, ${colours.join(', ')})`;
    }

    // Where the line's end belongs for the scroll there is now: the eye, and whatever more it takes to
    // have got to the end by the bottom of the page, a little of it at a time.
    function aim() {
        const finish = places.stops.at(-1);
        const eye = places.window * EYE;
        const short = Math.max(0, finish - (places.scrolls + eye) + 40);
        const reached = window.scrollY - places.offset + eye + short * clamp(window.scrollY / places.scrolls, 0, 1);
        return Math.min(finish, reached);
    }

    function wake() {
        if (places && !frame) {
            last = 0;
            frame = requestAnimationFrame(step);
        }
    }

    function step(now) {
        frame = 0;
        const to = aim();

        if (at === null || lessMotion.matches) {
            settle(to);
            return;
        }

        const seconds = last ? Math.min(0.05, (now - last) / 1000) : 1 / 60;
        last = now;

        // Never more than a window behind: a leap to the foot of the page is not watched from the top.
        const far = places.window * EYE;
        const gap = clamp(at - to, -far, far);
        const push = (speed + PULL * gap) * seconds;
        const decay = Math.exp(-PULL * seconds);
        const left = (gap + push) * decay;
        speed = (speed - PULL * push) * decay;

        if (Math.abs(left) < 0.2 && Math.abs(speed) < 4) {
            settle(to);
            return;
        }

        at = to + left;
        draw();
        frame = requestAnimationFrame(step);
    }

    function settle(to) {
        at = to;
        speed = 0;
        draw();
    }

    function draw() {
        const { nodes, track, stops } = places;

        // The run is slid up out of the track by what is still to come, and its colours down by as much.
        const hidden = track.height - clamp(at - track.top, 0, track.height);
        run.style.transform = `translate3d(0, ${(-hidden).toFixed(2)}px, 0)`;
        ink.style.transform = `translate3d(0, ${hidden.toFixed(2)}px, 0)`;

        for (const { element, top, height } of nodes) {
            element.style.setProperty('--f', `${(clamp((at - top) / height, 0, 1) * 100).toFixed(1)}%`);
        }

        let i = 0;
        while (i < STOPS.length - 2 && at > stops[i + 1]) { i++; }
        const through = clamp(((at - stops[i]) / (stops[i + 1] - stops[i]) - HOLD) / (1 - HOLD), 0, 1);
        const eased = through * through * (3 - 2 * through);
        document.documentElement.style.setProperty(
            '--welcome', `color-mix(in oklab, ${STOPS[i][0]}, ${STOPS[i + 1][0]} ${(eased * 100).toFixed(2)}%)`);
    }

    // The page's own size covers a font arriving and a card changing its height; the window's, a phone
    // whose address bar comes and goes.
    const sizes = new ResizeObserver(measure);
    sizes.observe(root);
    window.addEventListener('scroll', wake, { passive: true });
    window.addEventListener('resize', measure);

    return {
        stop() {
            cancelAnimationFrame(frame);
            sizes.disconnect();
            window.removeEventListener('scroll', wake);
            window.removeEventListener('resize', measure);
            document.documentElement.style.removeProperty('--welcome');
        },
    };
}
