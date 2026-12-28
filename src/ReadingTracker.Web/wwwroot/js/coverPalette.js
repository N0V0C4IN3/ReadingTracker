// A book's page in its jacket's colours, and the shelf's big card in its own.
//
// Two things are taken from the cover. The washes — the broad fields of colour in the mesh behind
// the page (--mesh in app.css) — become the cover's three most present colours. And the accent —
// buttons, the progress bar — becomes the cover's most saturated colour, made pale,
// and paler still where it needs to be to read (see coloursOf), with a little of its hue in the
// ground under it all. The header (the logo, the goal, the monogram) is in the accent too, "Tracker" in a
// softer shade of it. Everything else is left to the theme; the ink never changes.
//
// The colours are read here rather than in Catalog because the reading is cheap — forty pixels
// across — and putting it there would mean a migration and a library to decode images for what
// is a tint. The bytes come from Blazor, which fetched them through the Gateway: a browser may
// not read the pixels of a cross-origin image, and Google Books sends no CORS headers.
//
// What was read is kept in localStorage by book, so a page revisited is painted from the first
// frame and only re-read afterwards; on a first visit the colours glide in a beat after the
// page appears, once the cover arrives (the tokens are registered in app.css so that they can,
// and data-jacket on <html> is what switches the transition on). A shared link does not wait for
// the app to ask: js/opening.js has the colours found as the site loads (find).

const STORAGE = "readingtracker.palette.";
const root = document.documentElement;
const washNames = ["--wash-accent", "--wash-warm", "--wash-cool"];
const accentNames = ["--accent", "--accent-hover", "--accent-soft", "--accent-ink", "--ground"];
// The header under any jacket, whatever its accent turns out to be: the theme's, if it has no colour of its own.
const headerNames = ["--header-read", "--header-left", "--header-ink"];
const headerWorn = ["var(--accent)", "color-mix(in srgb, var(--accent) 74%, var(--ground))", "var(--accent-ink)"];
const washTints = [30, 25, 18];   // percent. The Gateway's link previews read a cover as this file does (Previews/JacketPalette.cs).

let current = null;   // the colours read from the cover on screen, or null

// --- colour arithmetic -----------------------------------------------------------------------

function rgbToHsl(r, g, b) {
    r /= 255; g /= 255; b /= 255;
    const max = Math.max(r, g, b), min = Math.min(r, g, b), l = (max + min) / 2;
    let h = 0, s = 0;
    if (max !== min) {
        const d = max - min;
        s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        if (max === r) { h = (g - b) / d + (g < b ? 6 : 0); }
        else if (max === g) { h = (b - r) / d + 2; }
        else { h = (r - g) / d + 4; }
        h *= 60;
    }
    return { h, s, l };
}

function hslToRgb(h, s, l) {
    const c = (1 - Math.abs(2 * l - 1)) * s, x = c * (1 - Math.abs((h / 60) % 2 - 1)), m = l - c / 2;
    let r, g, b;
    if (h < 60) { r = c; g = x; b = 0; } else if (h < 120) { r = x; g = c; b = 0; }
    else if (h < 180) { r = 0; g = c; b = x; } else if (h < 240) { r = 0; g = x; b = c; }
    else if (h < 300) { r = x; g = 0; b = c; } else { r = c; g = 0; b = x; }
    return [Math.round((r + m) * 255), Math.round((g + m) * 255), Math.round((b + m) * 255)];
}

function hueGap(a, b) {
    const d = Math.abs(a - b) % 360;
    return d > 180 ? 360 - d : d;
}

const clamp = (value, low, high) => Math.min(high, Math.max(low, value));

// WCAG's relative luminance and the contrast ratio between two colours, as [r, g, b] in 0–255.
function luminance(rgb) {
    const [r, g, b] = rgb.map(v => {
        v /= 255;
        return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contrast(a, b) {
    const x = luminance(a), y = luminance(b);
    return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
}

// A colour token of the theme's, as [r, g, b], or null where it is not a plain #rrggbb: read
// from the stylesheet so that a change of theme there needs no change here, and never guessed
// at, so a token written some other way is skipped rather than measured against stale numbers.
function tokenColour(name) {
    const hex = /^#([0-9a-f]{6})$/i.exec(getComputedStyle(root).getPropertyValue(name).trim());
    return hex ? [0, 2, 4].map(i => parseInt(hex[1].slice(i, i + 2), 16)) : null;
}

// --- reading the cover -----------------------------------------------------------------------

// Draws the cover forty pixels wide, counts its pixels into coarse buckets, and picks three
// washes that are colours and unlike one another, and the one colour most fit to be an accent.
function read(bitmap) {
    const w = 40, h = Math.max(1, Math.round(40 * bitmap.height / bitmap.width));
    const canvas = document.createElement("canvas");
    canvas.width = w; canvas.height = h;
    const context = canvas.getContext("2d", { willReadFrequently: true });
    context.drawImage(bitmap, 0, 0, w, h);
    const data = context.getImageData(0, 0, w, h).data;

    const buckets = new Map();
    for (let i = 0; i < data.length; i += 4) {
        if (data[i + 3] < 128) { continue; }
        const key = ((data[i] >> 4) << 8) | ((data[i + 1] >> 4) << 4) | (data[i + 2] >> 4);
        let bucket = buckets.get(key);
        if (!bucket) { bucket = { n: 0, r: 0, g: 0, b: 0 }; buckets.set(key, bucket); }
        bucket.n++; bucket.r += data[i]; bucket.g += data[i + 1]; bucket.b += data[i + 2];
    }

    const colours = [...buckets.values()].map(bucket => {
        const { h, s, l } = rgbToHsl(bucket.r / bucket.n, bucket.g / bucket.n, bucket.b / bucket.n);
        return { n: bucket.n, h, s, l };
    });

    // Black and white grounds are most of many jackets and tint nothing, so they are left out
    // of the washes unless there is nothing else.
    const coloured = colours.filter(c => c.l > 0.12 && c.l < 0.94 && c.s > 0.12);
    const byPresence = (coloured.length >= 3 ? coloured : colours)
        .sort((a, b) => b.n * (0.15 + b.s) - a.n * (0.15 + a.s));

    const washes = [];
    for (const c of byPresence) {
        if (washes.length === 3) { break; }
        if (!washes.some(o => hueGap(o.h, c.h) < 28 && Math.abs(o.l - c.l) < 0.25)) { washes.push(c); }
    }
    while (washes.length < 3) { washes.push(washes[washes.length - 1] ?? { h: 0, s: 0, l: 0.5 }); }

    // Saturated, mid-toned and present: a stripe of red on a beige jacket beats the beige.
    const accent = colours
        .filter(c => c.s > 0.3 && c.l > 0.18 && c.l < 0.82)
        .sort((a, b) => b.n * b.s - a.n * a.s)[0] ?? null;

    const trim = ({ h, s, l }) => ({ h: Math.round(h), s: +s.toFixed(3), l: +l.toFixed(3) });

    return { washes: washes.map(trim), accent: accent ? trim(accent) : null };
}

// --- painting the page -----------------------------------------------------------------------

/**
 * What a jacket gives whatever wears it: three washes as bare numbers ("r g b"), so each wearer picks
 * their strength; and the accent, its hover, its soft tint, the ink on it and the ground under it, in
 * the order of accentNames, or none where the jacket has no colour fit to be one.
 */
function coloursOf(palette) {
    const washes = palette.washes.map(c => hslToRgb(c.h, clamp(c.s, 0.35, 0.7), clamp(c.l, 0.5, 0.72)).join(" "));

    if (!palette.accent) {
        return { washes, accents: null };
    }

    // The accent's job is contrast: pale on dark, whatever the jacket's own lightness. A fixed
    // lightness is not a fixed contrast, though: at the same lightness a blue is far darker to the
    // eye than a yellow. So from 68% it goes on paling until it reaches 4.6:1 against both the page
    // and a card, the extremes of what it is drawn on; the tenth over 4.5:1 is for the mesh showing
    // through.
    const { h } = palette.accent;
    const s = clamp(palette.accent.s, 0.35, 0.55);
    const grounds = [tokenColour("--page"), tokenColour("--card")].filter(Boolean);
    const reads = l => grounds.every(ground => contrast(hslToRgb(h, s, l), ground) >= 4.6);
    let l = 0.68;
    while (!reads(l) && l < 0.9) {
        l += 0.01;
    }
    const base = hslToRgb(h, s, l).join(" ");

    return {
        washes,
        accents: [
            `rgb(${base})`,
            `rgb(${hslToRgb(h, s, l + 0.06).join(" ")})`,
            `rgb(${base} / 15%)`,
            `rgb(${hslToRgb(h, s, 0.12).join(" ")})`,
            `color-mix(in srgb, var(--page) 45%, hsl(${h} 34% 11%))`,
        ],
    };
}

function putOn(element, names, values) {
    names.forEach((name, i) => values ? element.style.setProperty(name, values[i]) : element.style.removeProperty(name));
}

/** What a page in these colours sets, token by token. */
function lookOf(palette) {
    const { washes, accents } = coloursOf(palette);
    const look = washes.map((rgb, i) => [washNames[i], `rgb(${rgb} / ${washTints[i]}%)`]);
    accents?.forEach((value, i) => look.push([accentNames[i], value]));
    headerWorn.forEach((value, i) => look.push([headerNames[i], value]));
    return Object.fromEntries(look);
}

/** The page in the current colours; with none, in the theme's own. */
function paint() {
    const look = current ? lookOf(current) : {}, names = [...washNames, ...accentNames, ...headerNames];
    putOn(root, names, names.map(name => look[name] ?? ""));
}

// The transition is switched on a frame after what is on the page now has been painted, so that is on
// screen at once and only what comes after it glides.
function glideFromHere() {
    requestAnimationFrame(() => requestAnimationFrame(() => root.setAttribute("data-jacket", "")));
}

/** The colours of a cover's bytes, kept for next time; null where they are not an image after all. */
async function readAndKeep(bookId, bytes) {
    try {
        const bitmap = await createImageBitmap(new Blob([bytes]));
        const palette = read(bitmap);
        bitmap.close();
        remember(bookId, palette);
        return palette;
    } catch {
        return null;
    }
}

// With the look it gives a page: js/opening.js puts that on before the first paint, which is before this file can have come.
function remember(bookId, palette) {
    try { localStorage.setItem(STORAGE + bookId, JSON.stringify({ ...palette, look: lookOf(palette) })); } catch { /* then next time is a first time */ }
}

function recall(bookId) {
    try {
        const kept = localStorage.getItem(STORAGE + bookId);
        return kept ? JSON.parse(kept) : null;
    } catch {
        return null;
    }
}

// --- the page (JacketColours.razor) ----------------------------------------------------------

/** The book the page is about; null once it is over. */
let shown = null;

/** Milliseconds until a cover that does not come is one that cannot be had: a little more than the Gateway gives it. */
const LONGEST_WAIT = 15000;

/** The address of its cover, if find() is reading that or has read it. */
let found = null;

/**
 * A shared link's colours, found while the site loads (js/opening.js, which has asked for the book and dressed
 * the page for the wait). With no book, no cover or none that can be read, the page goes to the theme's own.
 */
export async function find(bookId, asked, gateway) {
    shown = bookId;
    current = recall(bookId);
    if (current) {
        paint();
    }
    glideFromHere();

    const cover = (await asked)?.coverUrl;
    if (cover && bookId === shown) {
        found = cover;
    }
    const palette = cover && await fetch(`${gateway}api/covers?url=${encodeURIComponent(cover)}`, { priority: "high", signal: AbortSignal.timeout(LONGEST_WAIT) })
        .then(answer => answer.ok ? answer.arrayBuffer() : null)
        .then(bytes => bytes && readAndKeep(bookId, bytes))
        .catch(() => null);

    if (bookId === shown) {
        found = palette ? cover : null;
        current = palette || current;
        paint();
    }
}

/** Whether the page has this cover's colours from find(), or is about to. */
export const isFound = (bookId, coverUrl) => bookId === shown && coverUrl === found;

/** Paints the page from what was read of this book's cover last time, if anything was. The page may have been another book's. */
export function begin(bookId) {
    // find() is on it.
    if (bookId === shown) { return; }

    shown = bookId;
    current = recall(bookId);
    paint();
    glideFromHere();
}

/** Reads the cover's bytes, paints the page from them, and keeps what was read for next time. */
export async function apply(bookId, bytes) {
    const palette = await readAndKeep(bookId, bytes);

    // Not an image after all, or the page is another book's by now: whatever was painted stays.
    if (palette && bookId === shown) {
        current = palette;
        paint();
    }
}

/** The page is over: the theme's own colours come back for whatever is next. */
export function end() {
    shown = current = found = null;
    root.removeAttribute("data-jacket");
    paint();
}

// --- one card (BigCard.razor) ----------------------------------------------------------------

/**
 * Puts a book's colours on the card an element is in and nothing else, as --jacket-*: from its
 * cover's bytes, or, with none, from what was read of it before.
 */
export async function wear(inside, bookId, bytes) {
    const palette = bytes ? await readAndKeep(bookId, bytes) : recall(bookId);
    const element = inside?.closest(".entry");

    if (!palette || !element) { return; }

    const { washes, accents } = coloursOf(palette);
    putOn(element, washNames.map(asWorn), washes);
    putOn(element, accentNames.map(asWorn), accents);
}

const asWorn = name => name.replace("--", "--jacket-");
