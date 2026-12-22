// Whether a folded description already shows all of itself on this screen (BookDescription.razor,
// whose Folds says why it is measured). When it does, data-fits on the text hides Read more
// (app.css, .book__more).
//
// Measured only while folded and still: open, the button is Show less and stays; mid-glide, the
// box is between heights and says nothing about the fold. The paragraphs are watched as well as
// the box, since the box stays at the fold's height while the text under it grows or shrinks
// past it. A glide ending (its transitions bubble up from the paragraphs too) measures again.
//
// A button with the focus on it is not hidden out from under the keyboard: it goes once focus
// moves on.

export function watch(text) {
    const about = text?.parentElement;
    if (!about) {
        return;
    }

    const measure = () => {
        if (!about.classList.contains('book__about--folded') || text.getAnimations({ subtree: true }).length > 0) {
            return;
        }

        // A pixel's grace: heights in fractions of one round apart.
        const fits = text.scrollHeight <= text.clientHeight + 1;
        if (fits && about.contains(document.activeElement)) {
            return;
        }

        text.toggleAttribute('data-fits', fits);
    };

    const sized = new ResizeObserver(measure);
    sized.observe(text);
    for (const paragraph of text.children) {
        sized.observe(paragraph);
    }

    text.addEventListener('transitionend', measure);
    about.addEventListener('focusout', () => requestAnimationFrame(measure));
    measure();
}
