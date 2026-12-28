// How the site opens (#343). A visitor sees R | T split open into the name; anybody else sees the name
// at once, as the loading bar. Either way the name then flies to the page's own logo.
//
// The loading screen in index.html is lifted out of #app before the first paint and laid over it, so
// Blazor replaces an empty box underneath, and one element lives from the first paint to the landing.
// There is no handover to hide.
//
// Starting the .NET runtime stops the page's scripts for up to two seconds at a time. So nothing that
// moves is drawn frame by frame: each movement is a transform or an opacity given to the browser
// whole, which carries on through that. Two things are drawn by the frame, both in the landing, when the
// runtime is up: the title's colours, and a small correction if the logo moves while it is flown to.
//
// The app's side of it: whatever is still waiting carries data-waiting (Components/Settling.razor), and
// the page is ready when nothing does. If this file does not come, the loading screen stays in #app
// and Blazor replaces it.
(() => {
    const REMEMBERED = "readingtracker.reader";   // KEEP IN STEP with Services/RememberedReader.cs

    // The name, in the units of the logo's viewBox; on screen 100 of them are 1em (css/splash.css). The
    // marker is 9 wide and said here by its middle: KEEP IN STEP with its x in index.html (EMPTY) and
    // in Components/Logo.razor (mark, FULL), or the name jumps as it is picked up or put down.
    // r: the right edge of R. gap: between R and T alone. mark: the marker at rest. t, tEnd: T's edges.
    const NAME = { width: 1310.87, r: 122.67, gap: 30, mark: 662.2, t: 677.2, tEnd: 780.33 };
    const EMPTY = -6, FULL = NAME.width + 4;       // where a reader's marker starts and ends

    // Milliseconds.
    const SPLIT = 800, PAUSE = 120;
    const LONGEST_HOLD = 300, STEADY_FRAME = 40;   // see painted()

    // A cubic is a bezier with its handles at the thirds. SOFTLY is the first and then the second.
    const IN = "cubic-bezier(.3333,0,.6667,0)", OUT = "cubic-bezier(.3333,1,.6667,1)";
    const softly = (from, middle, to) => [{ ...from, easing: IN }, { ...middle, offset: .5, easing: OUT }, to];

    const root = document.documentElement;
    const still = window.readingTracker.prefersStillness();
    const mix = (from, to, k) => from + (to - from) * k;
    const clamp = x => Math.max(0, Math.min(1, x));
    const at = x => `translateX(${x / 100}em)`;

    const el = (name, ...inside) => {
        const div = document.createElement("div");
        div.className = name;
        div.append(...inside);
        return div;
    };

    // Letters of the name in one colour, each in its place: a copy of the loading screen's own with the
    // rest taken out. All of them, unless some are named.
    const lettersOf = drawn => (colour, ...parts) => {
        const svg = drawn.cloneNode(true);
        svg.removeAttribute("class");
        for (const piece of [...svg.children]) {
            const part = piece.getAttribute("href")?.replace("#wm-", "");
            if (part && (parts.length === 0 || parts.includes(part))) {
                piece.setAttribute("class", `wordmark__${colour}`);
            } else {
                piece.remove();
            }
        }
        return el("stage__letters", svg);
    };

    // An edge the letters are cut at: they show on one side of it only, and are placed from it.
    const leftOf = (...inside) => el("stage__left", el("stage__edge", ...inside));
    const rightOf = (...inside) => el("stage__right", ...inside);

    // The marker, with what shows to its left and to its right. The whole of it moves with the marker.
    function stageOf(left, right) {
        const mark = el("stage__mark", el("stage__bar"));
        return { stage: el("stage", leftOf(...left), rightOf(...right), mark), mark };
    }

    /** R | T, opening into the name. */
    function visitor(name, letters) {
        const t = NAME.tEnd - NAME.t, rest = NAME.width - NAME.tEnd + 20;
        const first = (NAME.width - t - NAME.r - NAME.gap) / 2;   // R | T alone, centred

        // Where things are, for how far they have opened (o) and how far R and T are apart (p), each 0 to 1.
        const m = o => mix(first + NAME.r + NAME.gap / 2, NAME.mark, o);
        const r = (o, p) => first * (1 - o) + (1 - p) * (NAME.r + NAME.gap);
        const x = (o, p) => mix(first + NAME.r + NAME.gap, NAME.t, o) - (1 - p) * (t + NAME.gap);

        // "eading" keeps to the marker and is uncovered from R's right edge; "racker" keeps to T and is
        // uncovered from T's right edge, as far as it has opened.
        const R = letters("read", "r"), eading = letters("read", "eading"), fromR = rightOf(eading);
        const T = letters("left", "t"), racker = letters("left", "racker"), upTo = leftOf(racker), fromT = rightOf(upTo);
        const { stage, mark } = stageOf([fromR, R], [fromT, T]);
        const lens = el("stage__lens", stage);
        name.append(lens);

        const timing = { duration: SPLIT, fill: "both" };
        const when = ms => ms / SPLIT;
        const opening = (node, look) => node.animate([
            { transform: look(0, 0) },
            { offset: when(60), transform: look(0, 0), easing: OUT },
            { offset: when(300), transform: look(0, 1) },
            { offset: when(450), transform: look(0, 1), easing: IN },
            { offset: when(625), transform: look(.5, 1), easing: OUT },
            { transform: look(1, 1) },
        ], timing);
        const move = (node, place) => opening(node, (o, p) => at(place(o, p)));

        const split = [
            opening(lens, o => `scale(${mix(2.1, 1, o)})`),
            move(stage, m),
            move(R, (o, p) => r(o, p) - m(o)),
            move(fromR, (o, p) => r(o, p) + NAME.r - m(o)),
            move(eading, (o, p) => m(o) - NAME.mark - r(o, p) - NAME.r),
            move(T, (o, p) => x(o, p) - NAME.t - m(o)),
            move(fromT, (o, p) => x(o, p) + t - m(o)),
            move(upTo, o => o * rest),
            move(racker, o => -NAME.tEnd - o * rest),
            mark.firstChild.animate([{ transform: "scaleY(0)" }, { transform: "none" }], { duration: 200, easing: OUT, fill: "both" }),
            // Not a sliver of the rest of the name before it opens.
            ...[fromR, fromT].map(node => node.animate([{ opacity: 0 }, { opacity: 0, offset: when(450) }, { opacity: 1, offset: when(451) }, { opacity: 1 }], timing)),
        ];
        if (still) {
            split.forEach(a => a.finish());
        }
        const breath = still ? null : mark.animate([{ opacity: 1, easing: "ease-in-out" }, { opacity: .3, easing: "ease-in-out" }, { opacity: 1 }],
            { delay: 1200, duration: 1700, iterations: Infinity });

        return {
            drawn: split[0].finished,
            complete() {
                const opacity = getComputedStyle(mark).opacity;
                breath?.cancel();
                mark.animate([{ opacity }, { opacity: 1 }], PAUSE);
            },
            flight: 480,
            ground: [0, 400],
            taps: 300,   // as the button starts to show
            alongside(play, logo, putBack) {
                return logo?.closest(".welcome__bar") ? welcomeArrives(play, putBack) : undefined;
            },
        };
    }

    /** The name as the loading bar: gold up to the marker, green after it. */
    function reader(name, letters) {
        const read = letters("read"), left = letters("left");
        const { stage } = stageOf([read], [left]);
        name.append(stage);

        // The letters are held where they are while the marker, and the edges with it, moves over them.
        const moving = [[stage, 1], [read, -1], [left, -1]];
        const fillTo = (m, ms) => {
            for (const [node, way] of moving) {
                node.style.transition = ms && !still ? `transform ${ms}ms linear` : "none";
                node.style.transform = at(way * m);
            }
        };

        let had = 0;
        const follow = () => {
            const percent = parseFloat(root.style.getPropertyValue("--blazor-load-percentage")) || 0;
            if (percent > had) {
                had = percent;
                fillTo(mix(EMPTY, FULL, percent / 100), 200);
                name.setAttribute("aria-valuenow", Math.round(percent));
            }
        };
        const progress = new MutationObserver(follow);

        for (const [key, value] of Object.entries({ role: "progressbar", "aria-label": "Loading ReadingTracker", "aria-valuemin": 0, "aria-valuemax": 100 })) {
            name.setAttribute(key, value);
        }
        fillTo(EMPTY);
        follow();
        progress.observe(root, { attributes: true, attributeFilter: ["style"] });

        return {
            drawn: Promise.resolve(),
            complete() {
                progress.disconnect();
                fillTo(FULL, PAUSE);
            },
            flight: 360,
            ground: [200, 420],
            taps: 200,
            // The marker settles between the two words as the name shrinks.
            alongside(play, logo) {
                for (const [node, way] of logo ? moving : []) {
                    const look = m => ({ transform: at(way * m) });
                    play(node, softly(look(FULL), look(mix(FULL, NAME.mark, .5)), look(NAME.mark)), 0, 360);
                }
            },
        };
    }

    const shown = selector => [...document.querySelectorAll(selector)].find(node => node.getClientRects().length > 0);

    // The top of the welcome page comes up as the name lands on it. The headline waits until the name has crossed it.
    function welcomeArrives(play, putBack) {
        const rise = px => [{ opacity: 0, transform: `translateY(${px}px)` }, { opacity: 1, transform: "none" }];
        const h1 = shown(".welcome__top h1");

        play(shown(".welcome__top .flow"), rise(40), 200, 700, OUT);
        play(shown(".welcome__top .welcome__go"), rise(10), 300, 550, OUT);
        play(h1, [{ opacity: 0 }, { opacity: 1 }], 400, 550);

        return h1 ? turnGold(h1, 500, putBack) : undefined;
    }

    // The title turns from green to gold a letter at a time without being cut into letters: it is painted
    // by a gradient with a hard stop at each one, so it stays one heading and keeps the font's joined "fi".
    // Green from now; what is returned turns it, given the landing's clock, and settles when it is gold.
    function turnGold(h1, from, putBack) {
        const EACH = 140, APART = 20;
        const box = h1.getBoundingClientRect(), range = document.createRange(), lines = [];
        const text = document.createTreeWalker(h1, NodeFilter.SHOW_TEXT);
        let count = 0;

        for (let node; (node = text.nextNode());) {
            for (let c = 0; c < node.length; c++) {
                if (/\s/.test(node.data[c])) {
                    continue;
                }
                range.setStart(node, c);
                range.setEnd(node, c + 1);
                const letter = range.getBoundingClientRect();
                let line = lines.at(-1);
                if (!line || Math.abs(line.top - letter.top) > letter.height / 3) {
                    lines.push(line = { top: letter.top, bottom: letter.bottom, letters: [] });
                }
                line.letters.push({ left: letter.left - box.left, starts: from + count++ * APART });
            }
        }

        const tops = lines.map((line, k) => k ? (lines[k - 1].bottom + line.top) / 2 - box.top : 0);
        const look = {
            // Room for the last line's tails: a clipped background is not painted past the box.
            paddingBottom: ".3em",
            marginBottom: "-.3em",
            webkitBackgroundClip: "text",
            backgroundClip: "text",
            webkitTextFillColor: "transparent",
            backgroundRepeat: "no-repeat",
            backgroundPosition: tops.map(top => `0 ${top}px`).join(),
            backgroundSize: tops.map((top, k) => `100% ${k + 1 < tops.length ? `${tops[k + 1] - top}px` : "100%"}`).join(),
        };
        Object.assign(h1.style, look);
        putBack.push(() => {
            for (const property of ["backgroundImage", ...Object.keys(look)]) {
                h1.style[property] = "";
            }
        });

        const draw = now => {
            h1.style.backgroundImage = lines.map(({ letters }) => `linear-gradient(90deg,${letters.map(({ left, starts }, n) => {
                const colour = `color-mix(in srgb,var(--amber) ${Math.round(clamp((now - starts) / EACH) * 100)}%,var(--header-left))`;
                return `${colour} ${n ? left : 0}px,${colour} ${n + 1 < letters.length ? `${letters[n + 1].left}px` : "100%"}`;
            }).join()})`).join();
        };
        draw(0);

        const ends = from + (count - 1) * APART + EACH;
        return async clock => {
            for (let now = 0; now < ends;) {
                await nextFrame();
                draw(now = clock());
            }
        };
    }

    const app = () => document.getElementById("app");

    // Something is drawn, and nothing in it is waiting. The shelf is kept behind another page, and may wait there.
    function isReady() {
        const main = app().querySelector("main");
        return main?.childElementCount > 0 && !main.querySelector("[data-waiting]:not(.shelf-kept[hidden] *)");
    }

    const nextFrame = () => new Promise(requestAnimationFrame);

    /** Settles when the page is ready, and still is a frame later: one wait can give way to the next. */
    async function ready() {
        do {
            await new Promise(done => {
                const check = () => {
                    if (isReady()) {
                        changes.disconnect();
                        done();
                    }
                };
                const changes = new MutationObserver(check);
                changes.observe(app(), { childList: true, subtree: true, attributes: true, attributeFilter: ["data-waiting", "hidden"] });
                check();
            });
            await nextFrame();
        } while (!isReady());
    }

    // The pause before the flight. It goes on, a little, until frames come steadily: the page has just
    // been drawn for the first time, and a flight begun during that is mostly not seen.
    async function painted() {
        const from = performance.now();
        for (let last = from, steady = 0; ;) {
            const now = await nextFrame();
            steady = now - last < STEADY_FRAME ? steady + 1 : 0;
            last = now;
            if (now - from >= PAUSE && (steady >= 2 || now - from >= LONGEST_HOLD)) {
                return;
            }
        }
    }

    // The logo to land on: the page's own, if it is there to be seen. A story may be open over the header,
    // and a page may come back scrolled past its top.
    function logoUnder(splash) {
        const logo = shown("#app .welcome__bar .wordmark") ?? shown("#app header .wordmark");
        if (!logo) {
            return undefined;
        }
        const { left, top, width, height } = logo.getBoundingClientRect();
        const there = document.elementsFromPoint(left + width / 2, top + height / 2).find(node => !splash.contains(node));
        return there?.contains(logo) ? logo : undefined;
    }

    /** The name flies to the page's logo while the page shows from under it. */
    async function land(way, { splash, name, ground, picture }, putBack) {
        const logo = logoUnder(splash);
        const from = name.getBoundingClientRect(), to = logo?.getBoundingClientRect();
        const over = Math.max(way.flight, way.ground[1]);

        // Set up now and held at their first frames, so that they all start together, on a page already drawn.
        const held = [];
        const play = (node, frames, start, end, easing = "linear") => {
            const animation = node?.animate(frames, { delay: start, duration: end - start, easing, fill: "both" });
            if (animation) {
                animation.pause();
                held.push(animation);
                putBack.push(() => animation.cancel());
            }
            return animation;
        };

        const sheet = play(ground, [{ opacity: getComputedStyle(ground).opacity }, { opacity: 0 }], ...way.ground);
        play(picture, [{ opacity: 1 }, { opacity: 0 }], 0, 100);
        if (logo) {
            const dx = to.left + to.width / 2 - from.left - from.width / 2, dy = to.top + to.height / 2 - from.top - from.height / 2;
            const look = k => ({ transform: `translate(${dx * k}px,${dy * k}px) scale(${mix(1, to.width / from.width, k)})` });
            play(name, softly(look(0), look(.5), look(1)), 0, way.flight);
        } else {
            play(name, [{ opacity: 1 }, { opacity: 0 }], 0, way.flight);
        }
        const more = way.alongside(play, logo, putBack);

        await painted();
        held.forEach(animation => animation.play());

        const clock = () => sheet.startTime === null ? 0 : document.timeline.currentTime - sheet.startTime;
        const flown = async () => {
            for (let now = 0; now < over;) {
                await nextFrame();
                now = clock();

                if (now >= way.taps) {
                    splash.style.pointerEvents = "none";
                }
                if (logo?.isConnected) {
                    // The page may still be settling: a scrollbar turning up moves the logo being flown to.
                    const seen = logo.getBoundingClientRect(), k = clamp(now / way.flight);
                    name.style.translate = `${(seen.left - to.left) * k}px ${(seen.top - to.top) * k}px`;
                }
            }
            splash.remove();
        };
        await Promise.all([flown(), more?.(clock)]);
    }

    /** Called straight after the loading screen's markup, before anything has been painted. */
    async function run() {
        let known = false;
        try {
            known = localStorage.getItem(REMEMBERED) !== null;
        } catch {
            // No storage: nobody is remembered.
        }

        const splash = app().querySelector(".splash");
        const name = splash.querySelector(".splash__name"), picture = splash.querySelector(".splash__picture");
        const ground = el("opening__ground"), putBack = [];

        try {
            splash.id = "opening";
            splash.prepend(ground);
            app().before(splash);

            const visiting = !known && location.pathname === "/";
            const drawn = name.querySelector("svg");
            splash.classList.toggle("opening--visitor", visiting);
            const way = (visiting ? visitor : reader)(name, lettersOf(drawn));
            drawn.remove();

            await way.drawn;
            await ready();
            way.complete();
            if (!still) {
                await land(way, { splash, name, ground, picture }, putBack);
            }
        } catch (problem) {
            // The opening is only a way in: whatever became of it, the page shows once it is there.
            console.error("The opening stopped:", problem);
            await ready();
        } finally {
            splash.remove();
            putBack.forEach(undo => undo());
        }
    }

    let opened;
    Object.assign(window.readingTracker, {
        // Not in a frame: that is the sign-in library asking Google who is here, with nobody watching.
        open: () => { opened ??= window.parent === window ? run() : undefined; },
        opened: () => opened,
    });
})();
