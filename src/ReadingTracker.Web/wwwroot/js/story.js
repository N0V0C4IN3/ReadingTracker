// The story of a year (Components/StoryPlayer.razor): where it opens from and closes to, the keys and the clock that turn its cards, the figures that
// count up as a card arrives, the days of the Every day card, drawn and picked, and the burst.

const arrows = { ArrowRight: 1, ArrowLeft: -1 };

/** The player, to tell what was done on it. */
let page = null;

/** The tile or banner of Your stats the story closes into, and the card it is for. */
let landing = null;
let landingFor = null;

/** The one it was opened from: the page is already where the reader had it, and closing there leaves it so. */
let opener = null;

// What was clicked rather than what has the focus: an iPhone gives a tapped link none.
let clicked = null;
addEventListener('click', e => clicked = e.target.closest?.('.stats__play, .stats__tile') ?? null, true);

/**
 * Points the story at a tile, for css/story.css to open from and close to. A tile out of view is
 * reckoned where show will bring it as the story closes. The page behind is not scrolled before
 * then: a phone's browser answers that with its address bar, and moves what is fixed over the page.
 */
function aim(story, tile) {
    landingFor = story.dataset.card;
    landing = tile ?? document.querySelector(`.stats__tile[data-card="${landingFor}"]`) ?? document.querySelector('.stats__play');
    if (!landing) {
        return;
    }
    const { top, right, bottom, left } = landing.getBoundingClientRect();
    const { scrollMarginTop, scrollMarginBottom } = getComputedStyle(landing);
    const above = top - parseFloat(scrollMarginTop), below = bottom + parseFloat(scrollMarginBottom) - innerHeight;
    const by = landing === opener ? 0 : above < 0 ? above : Math.max(0, Math.min(below, above));
    story.style.setProperty('--from', `${top - by}px ${innerWidth - right}px ${innerHeight - bottom + by}px ${left}px`);
}

/** Brings the tile into view, under the closing story, and gives it the focus. */
function show(tile) {
    tile?.focus({ preventScroll: true });
    if (!tile || tile === opener) {
        return;
    }
    const intoView = () => tile.scrollIntoView({ block: 'nearest', behavior: 'instant' });
    intoView();
    // Closing goes back in the history, and the browser then puts the page where it was before:
    // for a second it is brought back into view, unless the reader scrolls it themselves.
    const over = new AbortController();
    addEventListener('scroll', intoView, { signal: over.signal });
    for (const theirs of ['touchstart', 'wheel', 'keydown', 'mousedown']) {
        addEventListener(theirs, () => over.abort(), { signal: over.signal, passive: true });
    }
    setTimeout(() => over.abort(), 1000);
}

/**
 * Takes the window over for the story, until stop: the page behind is out of reach meanwhile, and
 * the focus goes back to the tile after.
 *
 * The arrow keys turn the cards, the space bar stops one, and a bar that has filled up turns to
 * the next, Escape closes. Not when something nearer has used the key, or it is a shortcut. The
 * bars wait while the window is out of sight.
 */
export function listen(told, story) {
    page = told;
    const behind = [...document.querySelectorAll('body header, .stats')];
    // The click may have been before this script was here to see it.
    opener = clicked?.isConnected ? clicked : document.activeElement?.closest('.stats__play, .stats__tile') ?? null;
    clicked = null;
    aim(story, opener);
    behind.forEach(part => part.inert = true);
    story.focus({ preventScroll: true });
    // Seen before anything has answered the key: a sheet over the story that Escape closes is gone
    // by the time the key comes here, and it was not for the story as well.
    let covered = false;
    const look = () => covered = !!document.querySelector('[aria-modal="true"]:not(.story)');
    const turn = e => {
        const by = arrows[e.key];
        const space = e.key === ' ' && !e.target.closest('button, a');
        const escape = e.key === 'Escape';
        if (!(by || space || escape) || e.defaultPrevented || e.repeat || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey
            || covered) {
            return;
        }
        e.preventDefault();
        if (space) {
            page.invokeMethodAsync('Space');
        } else if (escape) {
            page.invokeMethodAsync('Close');
        } else {
            page.invokeMethodAsync('Step', by);
        }
    };
    const timeUp = e => {
        if (e.animationName === 'story-time') {
            const bar = e.target.closest('button');
            page.invokeMethodAsync('TimeUp', [...bar.parentNode.children].indexOf(bar));
        }
    };
    // The page behind is back as soon as the story starts to leave, so the second half of a double
    // tap on its way out would open the tile under it.
    let closing = false;
    const once = e => {
        if (closing) {
            e.preventDefault();
            e.stopImmediatePropagation();
        }
        closing ||= !!e.target.closest?.('.story__close, .story__done');
    };
    const away = () => story.toggleAttribute('data-away', document.hidden);
    document.addEventListener('keydown', look, true);
    document.addEventListener('keydown', turn);
    document.addEventListener('animationend', timeUp);
    document.addEventListener('visibilitychange', away);
    addEventListener('click', once, true);
    away();
    return {
        stop: () => {
            document.removeEventListener('keydown', look, true);
            document.removeEventListener('keydown', turn);
            document.removeEventListener('animationend', timeUp);
            document.removeEventListener('visibilitychange', away);
            // Until it has gone from sight, and as long as a double tap takes.
            const over = () => document.querySelector('.story.is-leaving') ? requestAnimationFrame(over) : removeEventListener('click', once, true);
            setTimeout(over, closing ? 260 : 0);
            page = page === told ? null : page;
            behind.forEach(part => part.inert = false);
            show(landing);
        },
    };
}

const COUNT_MS = 900;

/** A card has arrived: the story will close into its tile, and its figures count up. */
export function count(card) {
    if (!card) {
        return;
    }

    const story = card.closest('.story');
    if (story.dataset.card !== landingFor) {
        aim(story);
    }

    countUp(card);
}

/** Counts each [data-count] in a card, or in the tiles of Your stats, up to the figure it was drawn with; leaves it be for a reader who asked for stillness. */
export function countUp(card) {
    if (!card || window.readingTracker.prefersStillness()) {
        return;
    }

    for (const el of card.querySelectorAll('[data-count]')) {
        // The text node itself is written, not replaced: it is Blazor's.
        const text = el.firstChild;
        const shown = text.data;
        const to = Number(shown.replace(/\D/g, ''));
        let last = 0, spent = 0;

        const step = now => {
            if (!el.isConnected) {
                return;
            }
            // Counts what was on screen, not the clock: a slow frame while the card is being
            // drawn is a pause in the count, not a jump over most of it.
            spent += last ? Math.min(now - last, 50) : 0;
            last = now;
            const t = spent / COUNT_MS;
            if (t >= 1) {
                text.data = shown;
                return;
            }
            text.data = Math.round(to * (1 - (1 - t) ** 3)).toLocaleString('en');
            requestAnimationFrame(step);
        };
        text.data = '0';
        requestAnimationFrame(step);
    }
}

const WEEKDAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

// A day with this many pages is drawn solid on a phone, its date over it in the card's colour;
// one with fewer is faint, the date in ink.
const SOLID = 22;
// The smallest dot of a day read, and the dot of a day not read, against the largest.
const SMALLEST = 0.34;
const NOT_READ = 0.16;

/** Every day of a year, from what Services/StoryMarks.cs says of the ones so far. */
function daysOf(year, marks) {
    const said = marks.split(',');
    const all = new Date(Date.UTC(year, 1, 29)).getUTCMonth() === 1 ? 366 : 365;
    return Array.from({ length: all }, (_, n) => {
        const date = new Date(Date.UTC(year, 0, n + 1));
        const mark = said[n] ?? '';
        return {
            n: n + 1,
            date: date.getUTCDate(),
            month: date.getUTCMonth(),
            weekday: date.getUTCDay(),
            ahead: n >= said.length,
            read: mark !== '',
            pages: (parseInt(mark, 10) || 0) / 10,
            unknown: mark.includes('?'),
            shows: mark.includes('*'),
        };
    });
}

/** As StoryWords.PagesOn has it in C#. */
function pagesOn(day) {
    if (!day.read) {
        return 'nothing read';
    }
    if (!day.pages) {
        return 'pages unknown';
    }
    const whole = Math.round(day.pages);
    const pages = whole === 0 ? 'under a page' : whole === 1 ? '1 page' : `${whole} pages`;
    return day.unknown ? `${pages} and some unknown` : pages;
}

/** The pages the largest mark stands for. */
const biggestOf = el => Math.max(1, Number(el.dataset.biggest));

/** A day's dot, its area the day's pages. Dates and figures only, so there is nothing to escape. */
function dot(day, biggest, dated) {
    const date = dated ? `<b>${day.date}</b>` : '';
    if (day.ahead) {
        return `<span class="dot dot--ahead">${date}</span>`;
    }
    const size = day.read ? Math.max(SMALLEST, Math.sqrt(Math.min(1, day.pages / biggest))) : NOT_READ;
    const kind = !day.read ? ' dot--none' : day.pages >= SOLID ? ' dot--solid' : '';
    const said = `${WEEKDAYS[day.weekday]} ${day.date} ${MONTHS[day.month]}: ${pagesOn(day)}`;
    return `<button type="button" class="dot${kind}" data-day="${day.n}" tabindex="-1" aria-pressed="false" aria-label="${said}"${dated ? '' : ` title="${said}"`}><i style="--r:${Math.round(size * 100)}%"></i>${date}</button>`;
}

const NO_DAY = '<span class="dot"></span>';
const fromMonday = day => (day.weekday + 6) % 7;

/** The year as columns of weeks from Monday, each month named over the week it starts in. */
function yearOf(all, biggest) {
    const cells = [...Array(fromMonday(all[0])).fill(null), ...all];
    let html = '';
    for (let week = 0; week * 7 < cells.length; week++) {
        const days = cells.slice(week * 7, week * 7 + 7);
        const first = days.find(day => day?.date === 1);
        html += `<div style="--o:${week}"><em>${first ? MONTHS[first.month].slice(0, 3) : ''}</em>${days.map(day => day ? dot(day, biggest, false) : NO_DAY).join('')}</div>`;
    }
    return html;
}

/** One month as a calendar, its rows weeks from Monday. */
function monthOf(all, month, biggest) {
    const days = all.filter(day => day.month === month);
    return NO_DAY.repeat(fromMonday(days[0])) + days.map(day => dot(day, biggest, true)).join('');
}

/** What each Every day card was drawn from, for its other months. */
const drawn = new WeakMap();

/**
 * Draws the days, and picks one by a click, or by the arrow keys from the day picked: a day up or
 * down and a week across on the year, whose columns are weeks; the other way about on a month,
 * whose rows are.
 */
export function days(root) {
    const all = daysOf(Number(root.dataset.year), root.dataset.marks);
    drawn.set(root, { all, month: -1 });
    root.querySelector('.year-dots').innerHTML = yearOf(all, biggestOf(root));

    const dayOf = el => el instanceof Element ? el.closest('[data-day]') : null;

    root.addEventListener('click', e => {
        const day = dayOf(e.target);
        if (day) {
            page?.invokeMethodAsync('Pick', Number(day.dataset.day), false);
        }
    });

    root.addEventListener('keydown', e => {
        const day = dayOf(e.target);
        if (!day || e.altKey || e.ctrlKey || e.metaKey) {
            return;
        }

        const [across, down] = day.closest('.month') ? [1, 7] : [7, 1];
        const at = Number(day.dataset.day);
        const to = { ArrowRight: at + across, ArrowLeft: at - across, ArrowDown: at + down, ArrowUp: at - down, Home: 1, End: 366 }[e.key];
        if (to === undefined) {
            return;
        }

        // Used here even at either end of the year, where it goes nowhere: it is not for the next card.
        e.preventDefault();
        page?.invokeMethodAsync('Pick', to, true);
    });
}

/**
 * Marks the picked day in the year and in its month, which is drawn if another was there.
 */
export function mark(root) {
    const day = Number(root.dataset.picked);
    const card = drawn.get(root);
    const { month } = card.all[day - 1];
    if (month !== card.month) {
        card.month = month;
        root.querySelector('.month__days').innerHTML = monthOf(card.all, month, biggestOf(root));
    }

    for (const was of root.querySelectorAll('[data-day][aria-pressed="true"]')) {
        was.setAttribute('aria-pressed', 'false');
        was.tabIndex = -1;
    }
    for (const now of root.querySelectorAll(`[data-day="${day}"]`)) {
        now.setAttribute('aria-pressed', 'true');
        now.tabIndex = 0;
    }
}

/** Marks the day the arrow keys walked to, and takes the focus along. */
export function markAndFocus(root) {
    mark(root);
    [...root.querySelectorAll('[aria-pressed="true"][data-day]')].find(day => day.getClientRects().length)?.focus({ preventScroll: true });
}

/**
 * The burst: a ray for every day from the top round, longer for more pages, on a page 500 square
 * with its middle at 0 0. The days that make the reader their kind are one path and the rest
 * others, so it is four shapes to paint and turn rather than 365.
 */
export function rays({ year, marks, biggest }) {
    const INNER = 96;
    const all = daysOf(year, marks);
    const most = Math.max(1, biggest);
    const paths = { ahead: '', unread: '', others: '', shows: '' };

    for (const day of all) {
        const angle = ((day.n - 1) / all.length * 360 - 90) * Math.PI / 180;
        const [x, y] = [Math.cos(angle), Math.sin(angle)];
        const outer = INNER + (day.read ? 10 + Math.min(1, day.pages / most) * 138 : 3);
        const at = r => `${(r * x).toFixed(1)} ${(r * y).toFixed(1)}`;
        paths[day.ahead ? 'ahead' : !day.read ? 'unread' : day.shows ? 'shows' : 'others'] += `M${at(INNER)}L${at(outer)}`;
    }

    return paths;
}

/** Draws the burst of the element's year. */
export function burst(el) {
    const paths = rays({ year: Number(el.dataset.year), marks: el.dataset.marks, biggest: biggestOf(el) });
    el.innerHTML = `<svg viewBox="-250 -250 500 500" aria-hidden="true">${Object.entries(paths).map(([name, d]) => `<path class="burst__${name}" d="${d}"/>`).join('')}</svg>`;
}
