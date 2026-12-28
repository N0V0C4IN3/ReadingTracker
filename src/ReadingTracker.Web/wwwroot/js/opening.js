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
    const ENDS = [NAME.r, 206.2, 297.2, 395.3, 452.9, 555.3, 647.2, NAME.tEnd, 866.1, 957.1, 1038.4, 1141.5, 1223.1, NAME.width];
    const READ = 7, ALL = ENDS.length;

    // Milliseconds.
    const SPLIT = 800, PAUSE = 120;
    const WHOLE = 600, LEAST = 240;                // following a download that came at once, and the least a part of it takes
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
    const span = (x, from, to) => clamp((x - from) / (to - from));
    const soft = x => x < .5 ? 4 * x ** 3 : 1 - (2 - 2 * x) ** 3 / 2;   // what SOFTLY draws
    const at = x => `translateX(${x / 100}em)`;

    const nextFrame = () => new Promise(requestAnimationFrame);

    // A movement that starts at a time of the page's clock, and stays where it ends.
    function starting(when, node, frames, timing) {
        const animation = node.animate(frames, { fill: "forwards", ...timing });
        animation.startTime = when;
        return animation;
    }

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
            drawn: split[0].finished,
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
        const come = () => clamp((parseFloat(root.style.getPropertyValue("--blazor-load-percentage")) || 0) / 100);

        // Told in a frame, whose time its movements then start from. That frame hands them to the browser, so
        // scripts cannot stop between the two, and all of them keep the same time.
        let asked;
        const follow = () => {
            asked ??= requestAnimationFrame(() => {
                asked = undefined;
                way.reach(come());
            });
        };
        const progress = new MutationObserver(follow);

        follow();
        progress.observe(root, { attributes: true, attributeFilter: ["style"] });

        return {
            async complete() {
                progress.disconnect();
                cancelAnimationFrame(asked);
                await nextFrame();
                way.reach(1);
                await way.finish();
            },
            flight: 360,
            ground: [200, 420],
            taps: 200,
        };
    }

    // Moves each node smoothly to how much has come: [node, what it looks like with so much of it here, 0 to 1].
    // One movement a node (see typed), made again from where it was when more comes.
    function following(looks) {
        let playing, from = 0, to = 0;
        looks.forEach(([node, look]) => Object.assign(node.style, look(0)));

        return {
            reach(part) {
                if (part <= to) {
                    return;
                }
                const old = playing;
                [from, to] = [mix(from, to, old?.[0].effect.getComputedTiming().progress ?? 0), part];
                const steps = Math.ceil((to - from) * 40), duration = Math.max(LEAST, (to - from) * WHOLE);
                playing = looks.map(([node, look]) => starting(document.timeline.currentTime, node,
                    Array.from({ length: steps + 1 }, (_, k) => look(mix(from, to, k / steps))), { duration }));
                old?.forEach(animation => animation.cancel());
            },
            there: () => playing[0].finished,
        };
    }

    /** The whole name, dim. Its colours spread from the marker, which beats while a light goes out through the rest. */
    function fromTheMiddle(name) {
        const BEAT = 1500;
        const pairs = colour => Array.from({ length: READ }, (_, k) =>
            el("stage__pair", letters(READ - k, READ - k, colour), letters(READ + 1 + k, READ + 1 + k, colour)));
        const glow = pairs("glow"), lit = pairs(), unlit = el("stage__pair", letters(1, ALL, "dim"), ...glow);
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

        const { reach, there } = following(lit.map((pair, k) => [pair, part => ({ opacity: soft(clamp(part * READ - k)) })]));
        return {
            reach,
            async finish() {
                await there();
                rest(bar, beats);
                // From under the edges of the letters, which are then the logo's own.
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
        const { stage, mark } = stageOf(leftOf(reading), rightOf(tracker)), lens = el("stage__lens", stage);
        name.append(lens);

        const slide = (node, px) => node.animate([{ transform: at(px) }, { offset: .15, transform: at(px), easing: OUT }, { transform: at(0) }], { duration: 260, fill: "both" });
        slide(outR, NAME.r + NAME.gap);
        slide(outT, -T - NAME.gap);
        const breath = breathe(mark, .5, 0);

        // A letter after T comes in as the room for it opens.
        const come = (part, n) => soft(span(part * (NAME.width - NAME.tEnd + 30), ENDS[n - 2] - NAME.tEnd + 8, ENDS[n - 1] - NAME.tEnd + 26));
        const { reach, there } = following([
            [lens, part => ({ transform: `scale(${mix(1.55, 1, part)})` })],
            [stage, part => ({ transform: at(markAt(part)) })],
            [reading, part => ({ transform: at(rAt(part, 1) - markAt(part)) })],
            [tracker, part => ({ transform: at(tAt(part, 1) - NAME.t - markAt(part)) })],
            // Not a sliver of it before it opens.
            [eading, part => ({ opacity: span(part, 0, .03) })],
            ...tail.map((letter, k) => [letter, part => {
                const here = come(part, READ + 2 + k);
                return { opacity: here, transform: at(-16 * (1 - here)) };
            }]),
        ]);
        return {
            reach,
            async finish() {
                await there();
                rest(mark, breath);
            },
        };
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

        row.forEach(letter => { letter.style.opacity = 0; });
        stage.style.transform = at(marker(0));
        reading.style.transform = at(-caret(0));
        tracker.style.transform = at(-NAME.mark);
        name.append(stage);

        // When each letter is down, one straight after another from when they began: idle time is not counted.
        const down = [0], coming = [];
        let began = -Infinity, moving = [], blinking;

        // Solid until there has been no letter for a while, then on and off, a half each.
        const blink = after => {
            blinking?.cancel();
            blinking = mark.animate([{ opacity: 1 }, { opacity: 1, offset: .499 }, { opacity: .12, offset: .5 }, { opacity: .12 }],
                { delay: after + QUIET, duration: BLINK, iterations: Infinity });
        };

        // A letter's wait is part of its movement: Safari may not start one that has a delay while scripts are stopped.
        const comes = n => {
            const offset = down[n - 1] / down[n], away = { opacity: 0, transform: at(n <= READ ? 0 : -22) }, here = { opacity: 1, transform: at(0) };
            return starting(began, row[n - 1],
                [away, { ...away, offset, easing: OUT }, ...(n <= READ ? [{ ...here, offset }] : []), here], { duration: down[n] });
        };

        // Every letter still to come is given to the browser at once. It carries on by itself only with one
        // movement of a node at a time, so more letters mean the whole of it again, from where it was.
        const typeTo = count => {
            const first = down.length;
            if (count < first) {
                return;
            }
            const now = document.timeline.currentTime, last = first - 1;
            began = Math.max(began, now - down[last]);
            if (last > 0 && began + down[last - 1] > now) {
                // The last one given has not begun, and now another waits behind it.
                down[last] = down[last - 1] + HURRIED;
                coming.pop().cancel();
                coming.push(comes(last));
            }
            for (let n = first; n <= count; n++) {
                down.push(down[n - 1] + (n < count ? HURRIED : SETTLES));
            }

            const old = moving, duration = down.at(-1);
            const move = (node, place) => starting(began, node,
                down.map((ms, n) => ({ offset: ms / duration, transform: at(place(n)), easing: OUT })), { duration });
            moving = [move(stage, marker), move(reading, n => -caret(n))];
            old.forEach(animation => animation.cancel());

            for (let n = first; n <= count; n++) {
                coming.push(comes(n));
            }
            blink(began + down[count - 1] - now);
        };

        blink(0);
        return {
            reach: part => typeTo(Math.floor(part * ALL + 1e-6)),
            finish() {
                blinking.cancel();
                return moving[0].finished;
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
