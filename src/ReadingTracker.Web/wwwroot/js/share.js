// Sending a shared book's link on (BookShare.razor, the Shared links page). On a phone it is the
// phone's own share menu, so it goes wherever the reader already talks to people; elsewhere, and
// wherever there is no such menu, the link is copied.
//
// A browser lets a page do either only straight after a tap, and the link is made first, which
// takes a trip to the server: so this may be refused ("blocked"), and the caller then shows the
// link with a button of its own, whose tap is fresh. "failed" is no clipboard at all; the link is
// on the screen to be selected by hand.

const phone = () => matchMedia('(pointer: coarse)').matches;

/** Whether this browser has a share menu to open: then a phone's Share button says Share. */
export function canShare() {
    return phone() && typeof navigator.share === 'function';
}

/** Opens the share menu where there is one, else copies: "shared", "cancelled", "copied", "blocked" or "failed". */
export async function send(url, title) {
    if (canShare()) {
        try {
            await navigator.share({ url, title });
            return 'shared';
        } catch (error) {
            if (error?.name === 'AbortError') { return 'cancelled'; }
            if (error?.name === 'NotAllowedError') { return 'blocked'; }
            // Anything else: try the clipboard instead.
        }
    }

    return copy(url);
}

/** Copies the link: "copied", "blocked" when it was not straight after a tap, or "failed". */
export async function copy(url) {
    try {
        await navigator.clipboard.writeText(url);
        return 'copied';
    } catch (error) {
        return error?.name === 'NotAllowedError' ? 'blocked' : 'failed';
    }
}

/** Selects the whole link in its box, ready to copy by hand. */
export function select(input) {
    input?.select();
}
