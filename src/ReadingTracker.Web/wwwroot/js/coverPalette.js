// The book page in its jacket's colours.
//
// Two things are taken from the cover. The washes — the three broad fields of colour in the
// mesh behind the page (see body's background-image in app.css) — become the cover's three
// most present colours, at the tints the theme already uses. And the accent — buttons, the
// status, the progress bar, the monogram — becomes the cover's most saturated colour, made
// pale, and paler still where it needs to be to read on a card (see
// paint). Everything else is left to the theme; the ink never changes.
//
// The colours are read here rather than in Catalog because the reading is cheap — forty pixels
// across — and putting it there would mean a migration and a library to decode images for what
// is a tint. The bytes come from Blazor, which fetched them through the Gateway: a browser may
// not read the pixels of a cross-origin image, and Google Books sends no CORS headers.
//
// What was read is kept in localStorage by book, so a page revisited is painted from the first
// frame and only re-read afterwards; on a first visit the colours glide in a beat after the
// page appears, once the cover arrives (the tokens are registered in app.css so that they can,
// and data-jacket on <html> is what switches the transition on).

const STORAGE = "readingtracker.palette.";
const root = document.documentElement;
const washNames = ["--wash-accent", "--wash-warm", "--wash-cool"];
const accentNames = ["--accent", "--accent-hover", "--accent-soft", "--accent-ink"];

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

function paint() {
    if (!current) { return; }

    // The washes as tints — the mesh is a tint of the page, not a picture — with their
    // lightness and saturation brought to where the theme keeps its own.
    const tints = [17, 13, 13];
    current.washes.forEach((c, i) => {
        const l = clamp(c.l, 0.58, 0.78);
        const s = clamp(c.s, 0.35, 0.7);
        root.style.setProperty(washNames[i], `rgb(${hslToRgb(c.h, s, l).join(" ")} / ${tints[i]}%)`);
    });

    if (!current.accent) {
        accentNames.forEach(name => root.style.removeProperty(name));
        return;
    }

    // The accent's job is contrast: pale on dark, whatever the jacket's own lightness. The hue is
    // the jacket's.
    //
    // A fixed lightness is not a fixed contrast, though: at the same lightness a blue is far darker
    // to the eye than a yellow or a cyan. So from that starting lightness it goes on paling until
    // it reaches 4.6:1 against both the page and the card. The accent is drawn on either — a
    // link on the bare page, the figure on a card — and on everything between: a sheer card, or
    // its own soft tint under the monogram. Those two are the extremes, so clearing both clears
    // the lot, and the tenth over 4.5:1 (the figure for body-size text) is for the mesh showing
    // through. Many hues are there already and do not move.
    const { h } = current.accent;
    const s = clamp(current.accent.s, 0.35, 0.55);
    const grounds = [tokenColour("--page"), tokenColour("--card")].filter(Boolean);
    const reads = l => grounds.every(ground => contrast(hslToRgb(h, s, l), ground) >= 4.6);
    let l = 0.68;
    while (!reads(l) && l < 0.9) {
        l += 0.01;
    }
    const base = hslToRgb(h, s, l);
    const hover = hslToRgb(h, s, l + 0.06);
    const ink = hslToRgb(h, s, 0.12);
    root.style.setProperty("--accent", `rgb(${base.join(" ")})`);
    root.style.setProperty("--accent-hover", `rgb(${hover.join(" ")})`);
    root.style.setProperty("--accent-soft", `rgb(${base.join(" ")} / 15%)`);
    root.style.setProperty("--accent-ink", `rgb(${ink.join(" ")})`);
    root.style.setProperty("--wash-accent", `rgb(${base.join(" ")} / 17%)`);
}

function remember(bookId, palette) {
    try { localStorage.setItem(STORAGE + bookId, JSON.stringify(palette)); } catch { /* then next time is a first time */ }
}

function recall(bookId) {
    try {
        const kept = localStorage.getItem(STORAGE + bookId);
        return kept ? JSON.parse(kept) : null;
    } catch {
        return null;
    }
}

// --- what Book.razor calls -------------------------------------------------------------------

/** Paints the page from what was read of this book's cover last time, if anything was. */
export function begin(bookId) {
    current = recall(bookId);
    paint();

    // The transition is switched on a frame after what was remembered has been painted, so
    // that is on screen at once and only what comes after it glides.
    requestAnimationFrame(() => requestAnimationFrame(() => root.setAttribute("data-jacket", "")));
}

/** Reads the cover's bytes, paints the page from them, and keeps what was read for next time. */
export async function apply(bookId, bytes) {
    let bitmap;

    try {
        bitmap = await createImageBitmap(new Blob([bytes]));
    } catch {
        return;   // not an image after all; whatever was painted stays
    }

    try {
        current = read(bitmap);
    } finally {
        bitmap.close();
    }

    remember(bookId, current);
    paint();
}

/** The page is over: the theme's own colours come back for whatever is next. */
export function end() {
    current = null;
    root.removeAttribute("data-jacket");
    washNames.concat(accentNames).forEach(name => root.style.removeProperty(name));
}
