// How the site opens (#343). A visitor sees R | T split open into the name. Anybody else sees the name
// follow the download, one of three ways picked at random: coloured from the middle, typed, or opened
// up. Every way is then the finished logo, and flies to the page's own.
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
// A shared book's name is in the book's own colours, which are found while the site loads (#344).
//
// The app's side of it: whatever is still waiting carries data-waiting (Components/Settling.razor), and
// the page is ready when nothing does. If this file does not come, the loading screen stays in #app
// and Blazor replaces it.
(() => {
    const REMEMBERED = "readingtracker.reader";   // KEEP IN STEP with Services/RememberedReader.cs

    // The name, in the units of the logo's viewBox; on screen 100 of them are 1em (css/splash.css). The
    // marker is 9 wide and said here by its middle: KEEP IN STEP with its x in index.html, in
    // Components/Logo.razor, or the name jumps as it is put down, and in the Gateway's Previews/Logo.svg.
    // r: the right edge of R. gap: between R and T alone. mark: the marker at rest. t, tEnd: T's edges.
    const NAME = { width: 1310.87, r: 122.67, gap: 30, mark: 662.2, t: 677.2, tEnd: 780.33 };
    // Where each letter ends. The first seven are "Reading".
    const ENDS = [NAME.r, 206.2, 297.2, 395.3, 452.9, 555.3, 647.2, NAME.tEnd, 866.1, 957.1, 1038.4, 1141.5, 1223.1, NAME.width];
    const READ = 7, ALL = ENDS.length;

    // Milliseconds.
    const SPLIT = 800, PAUSE = 120;
    const WHOLE = 600, LEAST = 240;                // the whole name, if the download came at once; and the least a step takes, but a typed one
    const SETTLES = 70;                            // a typed letter that comes alone
    const QUIET = 300, BLINK = 900;                // how long without a letter until the marker blinks
    const LONGEST_HOLD = 300, STEADY_FRAME = 40;   // see painted()

    // A cubic is a bezier with its handles at the thirds. softly() is the first and then the second.
    const IN = "cubic-bezier(.3333,0,.6667,0)", OUT = "cubic-bezier(.3333,1,.6667,1)";
    const softly = (from, middle, to) => [{ ...from, easing: IN }, { ...middle, offset: .5, easing: OUT }, to];

    const root = document.documentElement;
    const still = window.readingTracker.prefersStillness();
    const mix = (from, to, k) => from + (to - from) * k;
    const clamp = x => Math.max(0, Math.min(1, x));
    const soft = x => x < .5 ? 4 * x ** 3 : 1 - (2 - 2 * x) ** 3 / 2;   // what softly() draws
    const at = x => `translateX(${x / 100}em)`;

    const nextFrame = () => new Promise(requestAnimationFrame);

    const el = (name, ...inside) => {
        const div = document.createElement("div");
        div.className = name;
        div.append(...inside);
        return div;
    };

    // Letters of the name, each in its place: from one to another, counted from 1, in their colours or in one given.
    function letters(from, to, colour) {
        const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        svg.setAttribute("viewBox", "0 -8 1311 158");
        for (let n = from; n <= to; n++) {
            const use = document.createElementNS(svg.namespaceURI, "use");
            use.setAttribute("href", `#wm-${n}`);
            use.setAttribute("class", `wordmark__${colour ?? (n <= READ ? "read" : "left")}`);
            svg.append(use);
        }
        return el("stage__letters", svg);
    }

    // An edge the letters are cut at: they show on one side of it only, and are placed from it.
    const leftOf = (...inside) => el("stage__left", el("stage__edge", ...inside));
    const rightOf = (...inside) => el("stage__right", ...inside);

    // The marker, with what moves with it.
    function stageOf(...inside) {
        const mark = el("stage__mark", el("stage__bar"));
        return { stage: el("stage", ...inside, mark), mark };
    }

    // What went on and on comes to rest, from wherever it was.
    function rest(node, endless) {
        const { opacity, transform } = getComputedStyle(node);
        endless.cancel();
        node.animate([{ opacity, transform }, { opacity: 1, transform: "none" }], PAUSE);
    }

    const breathe = (mark, least, delay) =>
        mark.animate([{ opacity: 1, easing: "ease-in-out" }, { opacity: least, easing: "ease-in-out" }, { opacity: 1 }],
            { delay, duration: 1700, iterations: Infinity });

    // R | T and the name it opens into, for how far that has gone (o) and how far R and T are apart (p), each
    // 0 to 1: where the marker is, how far R is from its own place, and T from the start of the name.
    const T = NAME.tEnd - NAME.t, FIRST = (NAME.width - T - NAME.r - NAME.gap) / 2;   // T's width; R | T alone, centred
    const markAt = o => mix(FIRST + NAME.r + NAME.gap / 2, NAME.mark, o);
    const rAt = (o, p) => FIRST * (1 - o) + (1 - p) * (NAME.r + NAME.gap);
    const tAt = (o, p) => mix(FIRST + NAME.r + NAME.gap, NAME.t, o) - (1 - p) * (T + NAME.gap);

    /** R | T, opening into the name. */
    function visitor(name) {
        const open = NAME.width - NAME.tEnd + 20;   // room for "racker"

        // "eading" keeps to the marker and is uncovered from R's right edge; "racker" keeps to T and is
        // uncovered from T's right edge, as far as it has opened.
        const r = letters(1, 1), eading = letters(2, READ), fromR = rightOf(eading);
        const t = letters(READ + 1, READ + 1), racker = letters(READ + 2, ALL), upTo = leftOf(racker), fromT = rightOf(upTo);
        const { stage, mark } = stageOf(leftOf(fromR, r), rightOf(fromT, t));
        const lens = el("stage__lens", stage);
        name.append(lens);

        const timing = { duration: SPLIT, fill: "both" };
        const when = ms => ms / SPLIT;
        const split = (node, look) => node.animate([
            { transform: look(0, 0) },
            { offset: when(60), transform: look(0, 0), easing: OUT },
            { offset: when(300), transform: look(0, 1) },
            { offset: when(450), transform: look(0, 1), easing: IN },
            { offset: when(625), transform: look(.5, 1), easing: OUT },
            { transform: look(1, 1) },
        ], timing);
        const move = (node, place) => split(node, (o, p) => at(place(o, p)));

        const moves = [
            split(lens, o => `scale(${mix(2.1, 1, o)})`),
            move(stage, markAt),
            move(r, (o, p) => rAt(o, p) - markAt(o)),
            move(fromR, (o, p) => rAt(o, p) + NAME.r - markAt(o)),
            move(eading, (o, p) => markAt(o) - NAME.mark - rAt(o, p) - NAME.r),
            move(t, (o, p) => tAt(o, p) - NAME.t - markAt(o)),
            move(fromT, (o, p) => tAt(o, p) + T - markAt(o)),
            move(upTo, o => o * open),
            move(racker, o => -NAME.tEnd - o * open),
            mark.firstChild.animate([{ transform: "scaleY(0)" }, { transform: "none" }], { duration: 200, easing: OUT, fill: "both" }),
            // Not a sliver of the rest of the name before it opens.
            ...[fromR, fromT].map(node => node.animate([{ opacity: 0 }, { opacity: 0, offset: when(450) }, { opacity: 1, offset: when(451) }, { opacity: 1 }], timing)),
        ];
        const breath = breathe(mark, .3, 1200);

        return {
            drawn: moves[0].finished,
            complete: () => rest(mark, breath),
            flight: 480,
            ground: [0, 400],
            taps: 300,   // as the button starts to show
            alongside(play, logo, putBack) {
                return logo?.closest(".welcome__bar") ? welcomeArrives(play, putBack) : undefined;
            },
        };
    }

    /** The name, following the download one of three ways: picked once a page load, and told how much has come. */
    function reader(name) {
        const ways = [fromTheMiddle, typed, opensUp], way = ways[Math.floor(Math.random() * ways.length)](name);
        const downloaded = () => clamp((parseFloat(root.style.getPropertyValue("--blazor-load-percentage")) || 0) / 100);

        // Told in a frame, whose time its movements then start from. That frame hands them to the browser, so
        // scripts cannot stop between the two, and all of them keep the same time.
        let asked;
        const follow = () => {
            asked ??= requestAnimationFrame(() => {
                asked = undefined;
                way.reach(downloaded());
            });
        };
        const progress = new MutationObserver(follow);

        follow();
        progress.observe(root, { attributes: true, attributeFilter: ["style"] });

        return {
            async complete() {
                progress.disconnect();
                await nextFrame();
                way.reach(1);
                await way.there();
                way.finish();
            },
            flight: 360,
            ground: [200, 420],
            taps: 200,
        };
    }

    // Moves each node smoothly to how much has come: [node, what it looks like with so much of it here, 0 to 1].
    // Once scripts stop, the browser starts neither a node's second movement nor, in older Safaris, one that still
    // waits on a delay. So each node has one, with any wait inside it, made again from where it was when more comes.
    function following(looks, least = LEAST) {
        let playing, from = 0, to = 0;
        looks.forEach(([node, look]) => Object.assign(node.style, look(0)));

        return {
            reach(part) {
                if (part <= to) {
                    return;
                }
                const old = playing;
                [from, to] = [mix(from, to, old?.[0].effect.getComputedTiming().progress ?? 0), part];
                const steps = Math.ceil((to - from) * ALL * 4), duration = Math.max(least, (to - from) * WHOLE);
                playing = looks.map(([node, look]) => node.animate(
                    Array.from({ length: steps + 1 }, (_, k) => look(mix(from, to, k / steps))), { duration, fill: "forwards" }));
                playing.forEach(animation => { animation.startTime = document.timeline.currentTime; });
                old?.forEach(animation => animation.cancel());
                return duration;
            },
            there: () => playing[0].finished,
        };
    }

    /** The whole name, dim. Its colours spread from the marker, which beats while a light goes out through the rest. */
    function fromTheMiddle(name) {
        const BEAT = 1500;
        const pairs = colour => Array.from({ length: READ }, (_, k) =>
            el("stage__row", letters(READ - k, READ - k, colour), letters(READ + 1 + k, READ + 1 + k, colour)));
        const dim = pairs("dim"), glow = pairs("glow"), lit = pairs();
        const under = dim.map((pair, k) => el("stage__row", pair, glow[k])), unlit = el("stage__row", ...under);
        const row = el("stage__row", unlit, ...lit), { stage, mark } = stageOf(el("stage__whole", row)), bar = mark.firstChild;

        stage.style.transform = at(NAME.mark);
        row.style.transform = at(-NAME.mark);
        name.append(stage);

        // Up and down again in the first half of each beat, and nothing in the second.
        const beat = (node, look, delay) => node.animate(
            [...Array.from({ length: 13 }, (_, k) => ({ offset: k / 24, ...look(Math.sin(k / 12 * Math.PI) ** 3) })), look(0)],
            { delay, duration: BEAT, iterations: Infinity });
        const beats = beat(bar, high => ({ transform: `scaleY(${1 + high * 18 / 136})` }), 0);
        // Each pair a little after the one before: begun in the past, so that none has a wait.
        glow.forEach((pair, k) => beat(pair, high => ({ opacity: high }), (k * .075 - .9) * BEAT));

        const litOf = (part, k) => soft(clamp(part * READ - k));
        const follow = following([
            ...lit.map((pair, k) => [pair, part => ({ opacity: litOf(part, k) })]),
            // A shared book's name may be see-through: the dim one under it makes way, or both would be seen.
            ...(shared ? under.map((pair, k) => [pair, part => ({ opacity: 1 - litOf(part, k) })]) : []),
        ]);
        return {
            ...follow,
            finish() {
                rest(bar, beats);
                // The dim name would show round the edges of the letters.
                unlit.animate([{ opacity: 1 }, { opacity: 0 }], { duration: PAUSE, fill: "forwards" });
            },
        };
    }

    /** R | T, moving apart as the site downloads until the whole name is out. */
    function opensUp(name) {
        // Two boxes each: the outer one opens, the inner one slides out from behind the marker at the start.
        const eading = letters(2, READ), tail = Array.from({ length: ALL - READ - 1 }, (_, k) => letters(READ + 2 + k, READ + 2 + k));
        const outR = el("stage__row", letters(1, 1), eading), outT = el("stage__row", letters(READ + 1, READ + 1), ...tail);
        const reading = el("stage__row", outR), tracker = el("stage__row", outT);
        const cut = leftOf(reading), { stage, mark } = stageOf(cut, rightOf(tracker)), lens = el("stage__lens", stage);
        name.append(lens);

        // At the marker's left edge, not its middle: a letter cut there would show through as the marker breathes.
        const EDGE = 4.5;
        cut.style.transform = at(-EDGE);

        const slide = (node, px) => node.animate([{ transform: at(px) }, { offset: .15, transform: at(px), easing: OUT }, { transform: at(0) }], { duration: 260, fill: "both" });
        slide(outR, NAME.r + NAME.gap);
        slide(outT, -T - NAME.gap);
        const breath = breathe(mark, .5, 0);

        // A letter after T comes in as the room for it opens.
        const span = (x, from, to) => clamp((x - from) / (to - from));
        const shownOf = (part, n) => soft(span(part * (NAME.width - NAME.tEnd + 30), ENDS[n - 2] - NAME.tEnd + 8, ENDS[n - 1] - NAME.tEnd + 26));
        const follow = following([
            [lens, part => ({ transform: `scale(${mix(1.55, 1, part)})` })],
            [stage, part => ({ transform: at(markAt(part)) })],
            [reading, part => ({ transform: at(rAt(part, 1) - markAt(part) + EDGE) })],
            [tracker, part => ({ transform: at(tAt(part, 1) - NAME.t - markAt(part)) })],
            // Not a sliver of it before it opens.
            [eading, part => ({ opacity: span(part, 0, .03) })],
            ...tail.map((letter, k) => [letter, part => {
                const here = shownOf(part, READ + 2 + k);
                return { opacity: here, transform: at(-16 * (1 - here)) };
            }]),
        ]);
        return { ...follow, finish: () => rest(mark, breath) };
    }

    /** The name, typed, with the marker for a cursor: a letter for every fourteenth of the download. */
    function typed(name) {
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
        tracker.style.transform = at(-NAME.mark);
        name.append(stage);

        // Solid until there has been no letter for a while, then on and off, a half each.
        let blinking;
        const blink = after => {
            blinking?.cancel();
            blinking = mark.animate([{ opacity: 1 }, { opacity: 1, offset: .499 }, { opacity: .12, offset: .5 }, { opacity: .12 }],
                { delay: after + QUIET, duration: BLINK, iterations: Infinity });
        };

        // With so many letters down, the last of them perhaps still coming.
        const settled = x => 1 - (1 - x) ** 3;
        const between = (place, x) => mix(place(Math.floor(x)), place(Math.ceil(x)), settled(x % 1));
        const follow = following([
            [stage, part => ({ transform: at(between(marker, part * ALL)) })],
            [reading, part => ({ transform: at(-between(caret, part * ALL)) })],
            ...row.map((letter, n) => [letter, part => {
                const here = clamp(part * ALL - n);
                return n < READ ? { opacity: clamp(here * 4) } : { opacity: settled(here), transform: at(-22 * (1 - settled(here))) };
            }]),
        ], SETTLES);

        blink(0);
        return {
            ...follow,
            reach(part) {
                const takes = follow.reach(Math.floor(part * ALL + 1e-6) / ALL);
                if (takes) {
                    blink(takes);
                }
            },
            finish: () => blinking.cancel(),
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
    async function land(opening, { splash, name, ground }, putBack) {
        const logo = logoUnder(splash);
        const from = name.getBoundingClientRect(), to = logo?.getBoundingClientRect();
        const over = Math.max(opening.flight, opening.ground[1]);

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

        const sheet = play(ground, [{ opacity: getComputedStyle(ground).opacity }, { opacity: 0 }], ...opening.ground);
        if (logo) {
            const dx = to.left + to.width / 2 - from.left - from.width / 2, dy = to.top + to.height / 2 - from.top - from.height / 2;
            const look = k => ({ transform: `translate(${dx * k}px,${dy * k}px) scale(${mix(1, to.width / from.width, k)})` });
            play(name, softly(look(0), look(.5), look(1)), 0, opening.flight);
        } else {
            play(name, [{ opacity: 1 }, { opacity: 0 }], 0, opening.flight);
        }
        const more = opening.alongside?.(play, logo, putBack);

        await painted();
        held.forEach(animation => animation.play());

        const clock = () => sheet.startTime === null ? 0 : document.timeline.currentTime - sheet.startTime;
        const flown = async () => {
            for (let now = 0; now < over;) {
                await nextFrame();
                now = clock();

                if (now >= opening.taps) {
                    splash.style.pointerEvents = "none";
                }
                if (logo?.isConnected) {
                    // The page may still be settling: a scrollbar turning up moves the logo being flown to.
                    const seen = logo.getBoundingClientRect(), k = clamp(now / opening.flight);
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
            splash.classList.toggle("splash--shared", !!shared);
            splash.prepend(ground);
            app().before(splash);

            // With less motion asked for, the finished logo stays as it is until the page takes its place.
            if (still) {
                await ready();
                return;
            }
            const opening = (!known && location.pathname === "/" ? visitor : reader)(name);
            drawn.remove();

            await opening.drawn;
            await ready();
            await opening.complete();
            await land(opening, { splash, name, ground }, putBack);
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

    // --- a shared link -----------------------------------------------------------------------

    const PALETTE = "readingtracker.palette.";    // KEEP IN STEP with js/coverPalette.js
    // Until the book's colours are known: see-through, as on the link's preview picture (the Gateway's Logo.cs).
    const UNKNOWN = { "--header-read": "rgb(255 255 255 / 40%)", "--header-left": "rgb(255 255 255 / 28%)" };

    // The book the address shares (Pages/PublicBook.razor), if it does, and the Gateway's answer about it.
    const shared = window.parent === window && /^\/books\/([\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12})\/?$/i.exec(location.pathname)?.[1].toLowerCase();
    let sharedAnswer = shared && askForBook();

    /** Dresses the page as it was last time or for the wait, and has the book's colours found. */
    function askForBook() {
        // Time enough to wait behind the site's own download on a slow connection: the Gateway answers in ten
        // seconds. It is for a connection that has died.
        const LONGEST_WAIT = 60000;
        // The same origin, but for the local stack's site: KEEP IN STEP with appsettings.json.
        const gateway = location.host === "localhost:5200" ? "http://localhost:5100/" : document.baseURI;
        const ask = (path, read) => fetch(gateway + path, { priority: "high", signal: AbortSignal.timeout(LONGEST_WAIT) })
            .then(answer => answer.ok ? read(answer) : null)
            .catch(() => null);

        let worn = UNKNOWN;
        try {
            worn = JSON.parse(localStorage.getItem(PALETTE + shared))?.look ?? UNKNOWN;
        } catch {
            // No storage: a first time.
        }
        Object.entries(worn).forEach(([name, value]) => root.style.setProperty(name, value));

        // Where this fails the app is told there is nothing, and asks again itself, to say what is wrong. It asks for
        // the cover again too, as for any page, and has it from what the browser kept.
        const book = ask(`api/books/${shared}`, answer => answer.json());
        const cover = book.then(found => found?.coverUrl
            ? ask(`api/covers?url=${encodeURIComponent(found.coverUrl)}`, answer => answer.arrayBuffer())
            : null);
        import(new URL("js/coverPalette.js", document.baseURI))
            .then(palette => palette.find(shared, cover))
            .catch(() => Object.keys(worn).forEach(name => root.style.removeProperty(name)));
        return book;
    }

    let opened;
    Object.assign(window.readingTracker, {
        // The book already asked for here, for the first who wants it: the page would be asking a second time.
        sharedBook: bookId => {
            const book = bookId === shared ? sharedAnswer : null;
            sharedAnswer = null;
            return book;
        },
        // Not in a frame: that is the sign-in library asking Google who is here, with nobody watching.
        open: () => { opened ??= window.parent === window ? run() : undefined; },
        opened: () => opened,
    });
})();
