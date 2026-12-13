// PROTOTYPE — throwaway. The floating bar for css/prototype-glide.css: picks how a book page's
// jacket colours arrive (data-glide on <html>), replays the arrival on the page that is open,
// and after every arrival shows what the main thread made of it: frames missed and the worst one.
// Only on localhost. ?glide=now|a|b|c in the address picks one too; the choice is kept for the
// visit (sessionStorage), since the shelf's links drop the query.

const variants = [
    { key: "now", name: "as shipped — both glide 0.9–1.2 s" },
    { key: "a", name: "A — colours snap" },
    { key: "b", name: "B — mesh glides on body, accent snaps" },
    { key: "c", name: "C — both glide, 0.3–0.4 s" },
    { key: "late", name: "late — as shipped, started once the page is idle" },
    { key: "d", name: "D — both glide; the mesh on body, the accent on the root" },
];
const names = ["--accent", "--accent-hover", "--accent-soft", "--accent-ink", "--wash-accent", "--wash-warm", "--wash-cool"];
const KEY = "readingtracker.prototype.glide";
const root = document.documentElement;

if (["localhost", "127.0.0.1"].includes(location.hostname)) {
    start();
}

function start() {
    const asked = new URLSearchParams(location.search).get("glide");
    if (variants.some(v => v.key === asked)) sessionStorage.setItem(KEY, asked);
    let current = Math.max(0, variants.findIndex(v => v.key === sessionStorage.getItem(KEY)));

    const bar = document.createElement("div");
    bar.className = "proto-glide";
    bar.innerHTML = `
        <button type="button" data-step="-1" aria-label="Previous variant">←</button>
        <span class="proto-glide__label"></span>
        <button type="button" data-step="1" aria-label="Next variant">→</button>
        <button type="button" data-replay>Replay arrival</button>
        <button type="button" data-forget title="Forget every book's remembered colours, so the next book opened is a first visit">Forget colours</button>
        <span class="proto-glide__meter">open a book</span>`;
    const label = bar.querySelector(".proto-glide__label");
    const meter = bar.querySelector(".proto-glide__meter");

    const show = () => {
        const v = variants[current];
        sessionStorage.setItem(KEY, v.key);
        if (v.key === "now") root.removeAttribute("data-glide"); else root.setAttribute("data-glide", v.key);
        label.textContent = v.name;
    };
    const step = by => { current = (current + by + variants.length) % variants.length; show(); };

    bar.addEventListener("click", e => {
        const b = e.target.closest("button");
        if (!b) return;
        if (b.dataset.step) step(Number(b.dataset.step));
        if (b.hasAttribute("data-replay")) replay(meter);
        if (b.hasAttribute("data-forget")) {
            Object.keys(localStorage).filter(k => k.startsWith("readingtracker.palette.")).forEach(k => localStorage.removeItem(k));
            meter.textContent = "colours forgotten — open a book";
        }
    });
    addEventListener("keydown", e => {
        if (e.target.closest?.("input, textarea, [contenteditable]")) return;
        if (e.key === "ArrowLeft") step(-1);
        if (e.key === "ArrowRight") step(1);
    });

    const mount = () => document.body ? (document.body.append(bar), show(), watch(meter)) : requestAnimationFrame(mount);
    mount();
}

// The jacket's colours changing on <html> (a real arrival or a replay) starts a measurement.
function watch(meter) {
    let last = "";
    new MutationObserver(() => {
        const now = names.map(n => root.style.getPropertyValue(n)).join("|");
        if (now !== last && root.hasAttribute("data-jacket") && !root.hasAttribute("data-glide-hold")) measure(meter);
        last = now;
    }).observe(root, { attributes: true, attributeFilter: ["style", "data-jacket"] });
}

let refresh = 1000 / 60;
// The display's own frame interval, from a quiet second at start.
(() => {
    const ds = []; let prev;
    const tick = t => { if (prev) ds.push(t - prev); prev = t; if (ds.length < 40) requestAnimationFrame(tick); else refresh = ds.sort((a, b) => a - b)[20]; };
    requestAnimationFrame(tick);
})();

let measuring = 0;
function measure(meter) {
    const run = ++measuring;
    let prev, missed = 0, worst = 0;
    const end = performance.now() + 1600;
    meter.textContent = "measuring…";
    const tick = t => {
        if (run !== measuring) return;
        if (prev) {
            const d = t - prev;
            worst = Math.max(worst, d);
            missed += Math.max(0, Math.round(d / refresh) - 1);
        }
        prev = t;
        if (t < end) requestAnimationFrame(tick);
        else meter.textContent = `last arrival: ${missed} frames missed, worst ${Math.round(worst)} ms (display ${Math.round(1000 / refresh)} Hz)`;
    };
    requestAnimationFrame(tick);
}

// Back to the theme's colours in one frame, then the jacket's again, under the variant's rules.
function replay(meter) {
    const kept = names.map(n => [n, root.style.getPropertyValue(n)]).filter(([, v]) => v);
    if (!kept.length || !root.hasAttribute("data-jacket")) {
        meter.textContent = "no jacket on this page — open a book with a cover";
        return;
    }
    root.setAttribute("data-glide-hold", "");
    kept.forEach(([n]) => root.style.removeProperty(n));
    getComputedStyle(document.body).backgroundImage;   // the theme's colours, painted now
    requestAnimationFrame(() => requestAnimationFrame(() => {
        root.removeAttribute("data-glide-hold");
        kept.forEach(([n, v]) => root.style.setProperty(n, v));
    }));
}
