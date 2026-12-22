// Whether a folded description has more than the fold shows (BookAbout.razor). Whether to fold is
// judged by the text's length for a phone; on a wider screen a description over that can end
// before the fold's last line, and Read more then unfolds nothing. So the folded box is measured:
// when all of the text is already there to read, data-fits on the description hides the button
// (app.css, .book__more).
//
// Measured only while folded and still: open, the button is Show less and stays; mid-glide, the
// box is between heights and says nothing about the fold. It is measured again whenever the box
// changes size (the window, a phone turning, the fonts arriving) and when a glide ends.
//
// data-fits rather than a class: Blazor owns the class attribute and rewrites it on folding and
// unfolding, but leaves alone an attribute it never wrote.

const watched = new WeakMap();

export function watch(about) {
    const text = about?.querySelector('.book__text');
    if (!text || watched.has(about)) {
        return;
    }

    const measure = () => {
        if (!about.classList.contains('book__about--folded') || text.getAnimations().length > 0) {
            return;
        }

        about.toggleAttribute('data-fits', text.scrollHeight <= text.clientHeight + 1);
    };

    const sized = new ResizeObserver(measure);
    sized.observe(text);
    text.addEventListener('transitionend', measure);
    watched.set(about, () => {
        sized.disconnect();
        text.removeEventListener('transitionend', measure);
    });
    measure();
}

export function unwatch(about) {
    watched.get(about)?.();
    watched.delete(about);
}
