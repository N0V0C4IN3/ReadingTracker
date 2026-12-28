// How the site opens (#343). A visitor sees R | T split open into the name; anybody else sees the name
// typed, a letter for every fourteenth of the download. Either way it is then the finished logo, and
// flies to the page's own.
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
    // marker is 9 wide and said here by its middle: KEEP IN STEP with its x in index.html and in
    // Components/Logo.razor, or the name jumps as it is put down.
    // r: the right edge of R. gap: between R and T alone. mark: the marker at rest. t, tEnd: T's edges.
    const NAME = { width: 1310.87, r: 122.67, gap: 30, mark: 662.2, t: 677.2, tEnd: 780.33 };
    // Where each letter ends. The first seven are "Reading".
    const ENDS = [122.7, 206.2, 297.2, 395.3, 452.9, 555.3, 647.2, 780.3, 866.1, 957.1, 1038.4, 1141.5, 1223.1, NAME.width];
    const READ = 7, ALL = ENDS.length;

    // Milliseconds.
    const SPLIT = 800, PAUSE = 120;
    const HURRIED = 40, SETTLES = 70;              // a letter, with another waiting and without
    const QUIET = 300, BLINK = 900;                // how long without a letter until the marker blinks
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

    // Letters of the name, each in its place and its colour: from one to another, counted from 1.
    function letters(from, to) {
        const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        svg.setAttribute("viewBox", "0 -8 1311 158");
        for (let n = from; n <= to; n++) {
            const use = document.createElementNS(svg.namespaceURI, "use");
            use.setAttribute("href", `#wm-${n}`);
            use.setAttribute("class", n <= READ ? "wordmark__read" : "wordmark__left");
            svg.append(use);
        }
        return el("stage__letters", svg);
    }

    // An edge the letters are cut at: they show on one side of it only, and are placed from it.
    const leftOf = (...inside) => el("stage__left", el("stage__edge", ...inside));
    const rightOf = (...inside) => el("stage__right", ...inside);

    // The marker, with what is to its left and to its right. The whole of it moves with the marker.
    function stageOf(left, right) {
        const mark = el("stage__mark", el("stage__bar"));
        return { stage: el("stage", left, right, mark), mark };
    }

    /** R | T, opening into the name. */
    function visitor(name) {
        const t = NAME.tEnd - NAME.t, rest = NAME.width - NAME.tEnd + 20;
        const first = (NAME.width - t - NAME.r - NAME.gap) / 2;   // R | T alone, centred

        // Where things are, for how far they have opened (o) and how far R and T are apart (p), each 0 to 1.
        const m = o => mix(first + NAME.r + NAME.gap / 2, NAME.mark, o);
        const r = (o, p) => first * (1 - o) + (1 - p) * (NAME.r + NAME.gap);
        const x = (o, p) => mix(first + NAME.r + NAME.gap, NAME.t, o) - (1 - p) * (t + NAME.gap);

        // "eading" keeps to the marker and is uncovered from R's right edge; "racker" keeps to T and is
        // uncovered from T's right edge, as far as it has opened.
        const R = letters(1, 1), eading = letters(2, READ), fromR = rightOf(eading);
        const T = letters(READ + 1, READ + 1), racker = letters(READ + 2, ALL), upTo = leftOf(racker), fromT = rightOf(upTo);
        const { stage, mark } = stageOf(leftOf(fromR, R), rightOf(fromT, T));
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
        const breath = mark.animate([{ opacity: 1, easing: "ease-in-out" }, { opacity: .3, easing: "ease-in-out" }, { opacity: 1 }],
            { delay: 1200, duration: 1700, iterations: Infinity });

        return {
            drawn: split[0].finished,
            complete() {
                const opacity = getComputedStyle(mark).opacity;
                breath.cancel();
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

    /** The name, typed as the site downloads, with the marker for a cursor. */
    function reader(name) {
        // Where the text ends with n letters down, a little air after each of the first word's; the marker
        // goes no further than its place between the words. The text is centred, so all of it moves over.
        const end = n => n === 0 ? 0 : n < READ ? ENDS[n - 1] + 9 : n === READ ? NAME.mark : ENDS[n - 1];
        const caret = n => Math.min(end(n), NAME.mark);
        const marker = n => caret(n) + (NAME.width - end(n)) / 2;

        // "Reading" is cut at the marker, so each letter comes out from behind it. The letters keep their
        // places while the marker, and the cut with it, moves over them.
        const row = ENDS.map((_, n) => letters(n + 1, n + 1));
        const reading = el("stage__row", ...row.slice(0, READ)), tracker = el("stage__row", ...row.slice(READ));
        const { stage, mark } = stageOf(leftOf(reading), el("stage__whole", tracker));

        row.forEach(letter => { letter.style.opacity = 0; });
        stage.style.transform = at(marker(0));
        reading.style.transform = at(-caret(0));
        tracker.style.transform = at(-NAME.mark);
        name.append(stage);

        // When each letter is down, one straight after another from the first: idle time is not counted.
        const down = [0];
        let moving = [], blinking;

        // Solid until there has been no letter for a while, then on and off, a half each.
        const blink = after => {
            blinking?.cancel();
            blinking = mark.animate([{ opacity: 1 }, { opacity: 1, offset: .499 }, { opacity: .12, offset: .5 }, { opacity: .12 }],
                { delay: after + QUIET, duration: BLINK, iterations: Infinity });
        };

        // Every letter still to come is given to the browser at once. It carries on by itself only with one
        // movement of a node at a time, so more letters mean the whole of it again, from where it was.
        const typeTo = count => {
            const first = down.length;
            if (count < first) {
                return;
            }
            for (let n = first; n <= count; n++) {
                down.push(down[n - 1] + (n < count ? HURRIED : SETTLES));
            }
            const old = moving, [before] = old, now = before?.currentTime ?? 0, total = down.at(-1);
            const give = (node, frames, timing) => {
                const animation = node.animate(frames, { fill: "forwards", ...timing });
                if (before?.playState === "running" && before.startTime !== null) {
                    animation.startTime = before.startTime;
                } else {
                    animation.currentTime = now;
                }
                return animation;
            };
            const move = (node, place) =>
                give(node, down.map((ms, n) => ({ offset: ms / total, transform: at(place(n)), easing: OUT })), { duration: total });

            moving = [move(stage, marker), move(reading, n => -caret(n))];
            old.forEach(animation => animation.cancel());
            for (let n = first; n <= count; n++) {
                const timing = { delay: down[n - 1], duration: down[n] - down[n - 1] };
                if (n <= READ) {
                    give(row[n - 1], [{ opacity: 0 }, { opacity: 1, offset: .01 }, { opacity: 1 }], timing);
                } else {
                    give(row[n - 1], [{ opacity: 0, transform: at(-22) }, { opacity: 1, transform: "none" }], { ...timing, easing: OUT });
                }
            }
            blink(down[count - 1] - now);
        };

        const follow = () => {
            const percent = parseFloat(root.style.getPropertyValue("--blazor-load-percentage")) || 0;
            typeTo(Math.min(ALL, Math.floor(percent / 100 * ALL + 1e-6)));
        };
        const progress = new MutationObserver(follow);

        blink(0);
        follow();
        progress.observe(root, { attributes: true, attributeFilter: ["style"] });

        return {
            drawn: Promise.resolve(),
            complete() {
                progress.disconnect();
                typeTo(ALL);
                blinking.cancel();
                return moving[0].finished;
            },
            flight: 360,
            ground: [200, 420],
            taps: 200,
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
    async function land(way, { splash, name, ground }, putBack) {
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
        if (logo) {
            const dx = to.left + to.width / 2 - from.left - from.width / 2, dy = to.top + to.height / 2 - from.top - from.height / 2;
            const look = k => ({ transform: `translate(${dx * k}px,${dy * k}px) scale(${mix(1, to.width / from.width, k)})` });
            play(name, softly(look(0), look(.5), look(1)), 0, way.flight);
        } else {
            play(name, [{ opacity: 1 }, { opacity: 0 }], 0, way.flight);
        }
        const more = way.alongside?.(play, logo, putBack);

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

        const splash = app().querySelector(".splash"), name = splash.querySelector(".splash__name");
        const drawn = name.firstElementChild, ground = el("opening__ground"), putBack = [];

        try {
            splash.id = "opening";
            splash.prepend(ground);
            app().before(splash);

            // With less motion asked for, the finished logo stays as it is until the page takes its place.
            if (still) {
                await ready();
                return;
            }
            const way = (!known && location.pathname === "/" ? visitor : reader)(name);
            drawn.remove();

            await way.drawn;
            await ready();
            await way.complete();
            await land(way, { splash, name, ground }, putBack);
        } catch (problem) {
            // The opening is only a way in: whatever became of it, the page shows once it is there.
            console.error("The opening stopped:", problem);
            name.replaceChildren(drawn);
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
