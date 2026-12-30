// The pictures the story's last three cards are shared as (Components/StoryShare.razor): 1080 by
// 1920, drawn on the sheet's own canvas, which is the preview, and kept as a file, ready for the
// tap that sends it. What they say is Services/Poster.cs's.
//
// Laid out on a page 390 wide, a phone's, and drawn at the scale that makes it the picture.

import { canSharePicture, sharePicture } from './share.js';
import { save } from './download.js';
import { rays } from './story.js';

const WIDTH = 1080, HEIGHT = 1920, SCALE = WIDTH / 390;
const W = 390, H = HEIGHT / SCALE, EDGE = 24;

// The story's fields and inks (css/story.css).
const COLOURS = {
    amber: ['#f2b84b', '#2a1a02'],
    mint: ['#8ec5a4', '#0f2318'],
    blue: ['#8db4ee', '#0b1c38'],
    coral: ['#f0876f', '#2d0d06'],
    rose: ['#eda9c2', '#310a1e'],
    deep: ['#14402f', '#d9f2e2'],
};
const AMBER = COLOURS.amber[0], MINT = COLOURS.mint[0];

const FAMILY = 'system-ui, -apple-system, "Segoe UI", sans-serif';

// --- type --------------------------------------------------------------------------------------

/** Sets the type; tight is its spacing in ems, where the browser can space a canvas's letters. */
function type(g, size, weight, tight = 0) {
    g.font = `${weight} ${size}px ${FAMILY}`;
    if ('letterSpacing' in g) {
        g.letterSpacing = `${tight * size}px`;
    }
}

const TIGHT = -0.045;

/** The size, up to most, at which a line of the heaviest type is no wider than width. */
function sizeFor(g, text, width, most) {
    type(g, 100, 900, TIGHT);
    return Math.min(most, width / g.measureText(text).width * 100);
}

/** Text in lines no wider than width in the type now set. A word too long for one is broken. */
function wrap(g, text, width) {
    const fits = line => g.measureText(line).width <= width;
    const lines = [];
    let line = '';
    for (let word of text.split(/\s+/)) {
        const longer = line ? `${line} ${word}` : word;
        if (fits(longer)) {
            line = longer;
            continue;
        }
        if (line) {
            lines.push(line);
        }
        while (!fits(word)) {
            const letters = [...word];
            let n = letters.length - 1;
            while (n > 1 && !fits(letters.slice(0, n).join(''))) {
                n--;
            }
            lines.push(letters.slice(0, n).join(''));
            word = letters.slice(n).join('');
            if (letters.length <= 1) {
                break;
            }
        }
        line = word;
    }
    return line ? [...lines, line] : lines;
}

/** The lines there is room for, the last ending in "…" when there were more. */
function clamp(g, lines, most, width) {
    if (lines.length <= most) {
        return lines;
    }
    let last = lines[most - 1];
    while (last && g.measureText(`${last}…`).width > width) {
        last = [...last].slice(0, -1).join('');
    }
    return [...lines.slice(0, most - 1), `${last.trimEnd()}…`];
}

/** Text as large as fits a box, over as many lines as that takes: { size, lines }. No word is broken unless it must be at the smallest size. */
function fitBox(g, text, width, height, most, leading = 1) {
    const smallest = 19;
    for (let size = most; size > smallest; size -= 1) {
        type(g, size, 900, TIGHT);
        const whole = text.split(/\s+/).every(word => g.measureText(word).width <= width);
        const lines = whole ? wrap(g, text, width) : null;
        if (lines && lines.length * size * leading <= height) {
            return { size, lines };
        }
    }
    type(g, smallest, 900, TIGHT);
    return { size: smallest, lines: clamp(g, wrap(g, text, width), Math.max(1, Math.floor(height / (smallest * leading))), width) };
}

// --- covers ------------------------------------------------------------------------------------

/** Every cover asked for, by address, for as long as the page is open: a picture, or null for one that did not come. */
const covers = new Map();
const PATIENCE_MS = 8000;

async function fetchCover(address, token) {
    const signal = AbortSignal.timeout(PATIENCE_MS);
    // As the reader, whose pace has room for a year of covers; the one for callers without a token
    // is a fifth of it, and shared by everybody at the address (the Gateway's ReaderPace). A token
    // refused all the same (one known to have run out is not sent) leaves a cover anybody's to ask for.
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    const ask = async cache => {
        const answer = await fetch(address, { signal, cache, headers });
        return answer.status === 401 ? await fetch(address, { signal, cache }) : answer;
    };
    // The browser may hold the same cover from an <img>, kept without the header that lets a
    // script read it: refused, it is asked for afresh.
    const answer = await ask('default').catch(() => signal.aborted ? null : ask('reload'));
    if (!answer?.ok) {
        return null;
    }
    return await createImageBitmap(await answer.blob());
}

/** The first of a book's covers that comes: the large one, then the one the shelf has. */
async function coverOf(book, token) {
    for (const address of book.covers) {
        if (!covers.has(address)) {
            covers.set(address, fetchCover(address, token).catch(() => null));
        }
        const cover = await covers.get(address);
        if (cover) {
            return cover;
        }
        // It may be there later, but not in the moment it takes to switch the name on.
        setTimeout(() => covers.delete(address), 30000);
    }
    return null;
}

/** A jacket: the cover, filling it, or the title on a plain one. */
function jacket(g, book, x, y, w) {
    const h = w * 1.5;
    g.save();
    g.beginPath();
    g.roundRect(x, y, w, h, Math.min(6, w * 0.05));
    g.save();
    g.shadowColor = 'rgb(0 0 0 / 34%)';
    // Shadows are not scaled with the rest.
    g.shadowBlur = 14 * SCALE;
    g.shadowOffsetY = 5 * SCALE;
    g.fillStyle = '#2d343d';
    g.fill();
    g.restore();
    g.clip();

    if (book.cover) {
        const { width, height } = book.cover;
        const by = Math.max(w / width, h / height);
        g.drawImage(book.cover, x + (w - width * by) / 2, y + (h - height * by) / 2, width * by, height * by);
    } else {
        const plain = g.createLinearGradient(x, y, x + w * 0.5, y + h);
        plain.addColorStop(0, '#54606e');
        plain.addColorStop(1, '#2d343d');
        g.fillStyle = plain;
        g.fillRect(x, y, w, h);
        const size = w * 0.135, inside = w * 0.86;
        type(g, size, 750);
        g.fillStyle = '#ffffff';
        const lines = clamp(g, wrap(g, book.title, inside), Math.floor(h * 0.9 / (size * 1.12)), inside);
        lines.forEach((line, i) => g.fillText(line, x + w * 0.07, y + h - w * 0.09 - (lines.length - 1 - i) * size * 1.12));
    }
    g.restore();
}

// --- the three posters ---------------------------------------------------------------------------

function field(g, colour, y = 0, h = H) {
    g.fillStyle = COLOURS[colour][0];
    // A little over, so no seam shows between two.
    g.fillRect(0, y, W, h + 0.5);
    g.fillStyle = COLOURS[colour][1];
}

function foot(g, said) {
    type(g, 14, 700);
    g.fillText(said, EDGE, H - 24);
    const name = 'ReadingTracker';
    g.fillText(name, W - EDGE - g.measureText(name).width, H - 24);
}

function heading(g, text, y) {
    const size = Math.min(25, sizeFor(g, text, W - 2 * EDGE, 25));
    type(g, size, 800, -0.025);
    g.fillText(text, EDGE, y);
}

/** A tilted wall of the covers, in as many columns as makes them largest, over the count. */
function finished(g, poster) {
    field(g, 'blue');

    const gap = 8, wide = 364, high = 400, count = poster.books.length;
    let best = { w: 0, across: 1 };
    for (let across = 1; across <= 8; across++) {
        const down = Math.ceil(count / across);
        const w = Math.min((wide - gap * (across - 1)) / across, (high - gap * (down - 1)) / down / 1.5, 215);
        if (w > best.w) {
            best = { w, across };
        }
    }

    const { w, across } = best, down = Math.ceil(count / across);
    g.save();
    g.translate(W / 2, 230);
    g.rotate(-4 * Math.PI / 180);
    poster.books.forEach((book, i) => {
        const row = Math.floor(i / across), inRow = Math.min(across, count - row * across);
        const x = (i % across - inRow / 2) * (w + gap) + gap / 2;
        const y = (row - down / 2) * (w * 1.5 + gap) + gap / 2;
        jacket(g, book, x, y, w);
    });
    g.restore();

    g.fillStyle = COLOURS.blue[1];
    const base = H - 62, size = sizeFor(g, poster.figure, 220, 178);
    type(g, size, 900, TIGHT);
    g.fillText(poster.figure, EDGE - size * 0.03, base);
    const beside = EDGE + g.measureText(poster.figure).width + 14;
    heading(g, poster.heading, base - size * 0.72 - 20);
    const said = poster.says.split('\n');
    // No wider than what the figure leaves of the picture: «у 2026 році» is, beside "28".
    type(g, 30, 850, -0.03);
    const small = 30 * Math.min(1, ...said.map(line => (W - EDGE - beside) / g.measureText(line).width));
    type(g, small, 850, -0.03);
    said.forEach((line, i) => g.fillText(line, beside, base - (said.length - 1 - i) * (small + 1)));
    foot(g, poster.period);
}

/** The burst, running off the edges, over the kind of reader and what the rays are. */
function kind(g, poster) {
    field(g, 'deep');
    const ink = COLOURS.deep[1];

    const inside = W - 2 * EDGE;
    type(g, 15, 600);
    const says = clamp(g, wrap(g, poster.says, inside), 5, inside);

    g.save();
    // Up out of the way of the words, when there are more lines of them than usual.
    g.translate(W / 2, 236 - Math.max(0, says.length - 3) * 21);
    g.scale(1.04, 1.04);
    g.lineWidth = 2.9;
    g.lineCap = 'round';
    const paths = rays(poster);
    for (const [name, colour, alpha] of [['ahead', ink, 0.1], ['unread', ink, 0.22], ['others', MINT, 1], ['shows', AMBER, 1]]) {
        g.globalAlpha = alpha;
        g.strokeStyle = colour;
        g.stroke(new Path2D(paths[name]));
    }
    g.globalAlpha = 1;
    type(g, 62, 900, -0.05);
    const year = String(poster.year);
    g.fillText(year, -g.measureText(year).width / 2, 22);
    g.restore();

    type(g, 15, 600);
    const from = H - 62 - (says.length - 1) * 21;
    says.forEach((line, i) => g.fillText(line, EDGE, from + i * 21));

    const size = sizeFor(g, poster.figure, inside, 96), base = from - 34;
    g.fillStyle = AMBER;
    type(g, size, 900, TIGHT);
    g.fillText(poster.figure, EDGE - size * 0.02, base);
    g.fillStyle = ink;
    heading(g, poster.heading, base - size * 0.74 - 16);
    foot(g, poster.period);
}

/** The year in a band for each figure, as large as it fits. */
function allInOne(g, poster) {
    const top = 72, last = 26, { bands } = poster;
    const high = (H - top - last) / bands.length;
    field(g, 'amber', 0, top);
    heading(g, poster.heading, 47);

    bands.forEach((band, i) => {
        const y = top + i * high;
        field(g, band.colour, y, i === bands.length - 1 ? high + last : high);
        type(g, 15, 700);
        g.fillText(band.name, EDGE, y + 25);

        const book = band.book, jacketWide = Math.min(62, (high - 24) / 1.5);
        const inside = W - 2 * EDGE - (book ? jacketWide + 18 : 0);
        const room = high - 42;
        const { size, lines } = book
            ? fitBox(g, band.figure, inside, room, Math.min(82, room), 1.02)
            : { size: sizeFor(g, band.figure, inside, Math.min(82, room)), lines: [band.figure] };
        type(g, size, 900, TIGHT);
        if (band.colour === 'deep') {
            g.fillStyle = AMBER;
        }
        // The block of lines in the middle of what is left under the name.
        const leading = size * 1.02, middle = y + 31 + room / 2;
        lines.forEach((line, n) => g.fillText(line, EDGE - size * 0.02, middle + size * 0.35 + (n - (lines.length - 1) / 2) * leading));
        if (book) {
            jacket(g, book, W - EDGE - jacketWide, y + (high - jacketWide * 1.5) / 2, jacketWide);
        }
    });

    g.fillStyle = COLOURS[bands.at(-1).colour][1];
    foot(g, '');
}

const DRAW = { Finished: finished, Kind: kind, AllInOne: allInOne };

// --- the sheet's -----------------------------------------------------------------------------------

/** What each canvas's poster was last asked to be, and its file once it is made. */
const made = new WeakMap();

/**
 * Draws a poster, as Services/Poster.cs says it, and makes its file. "share" when a tap can send
 * it through the phone's share menu, "save" when it can only be saved, "failed" when the browser
 * would not make it, and null when another was asked for meanwhile. Covers are asked for with the
 * reader's token, where there is one.
 */
export async function draw(canvas, said, token = null) {
    const poster = JSON.parse(said);
    const turn = { file: null };
    made.set(canvas, turn);

    const books = [...poster.books, ...poster.bands.map(band => band.book).filter(Boolean)];
    await Promise.all(books.map(async book => book.cover = await coverOf(book, token)));
    if (made.get(canvas) !== turn) {
        return null;
    }

    try {
        canvas.width = WIDTH;
        canvas.height = HEIGHT;
        const g = canvas.getContext('2d');
        g.imageSmoothingQuality = 'high';
        g.scale(SCALE, SCALE);
        DRAW[poster.card](g, poster);
        const blob = await new Promise(done => canvas.toBlob(done, 'image/png'));
        if (made.get(canvas) !== turn) {
            return null;
        }
        // What the browser hands over when it could not, short of memory say.
        if (!blob) {
            return 'failed';
        }
        turn.file = new File([blob], poster.fileName, { type: 'image/png' });
    } catch {
        return 'failed';
    }
    return canSharePicture(turn.file) ? 'share' : 'save';
}

/** Sends the poster through the phone's share menu, or saves it where there is none or it would not open: "shared", "cancelled", "saved" or "failed". */
export async function send(canvas) {
    const file = made.get(canvas)?.file;
    if (!file) {
        return 'failed';
    }
    if (canSharePicture(file)) {
        const outcome = await sharePicture(file);
        if (outcome !== 'blocked') {
            return outcome;
        }
    }
    save(file.name, file, file.type);
    return 'saved';
}
