// Sending a shared book's link on (SharePanel.razor). The link is copied
// first, everywhere: copying spends nothing of the tap the browser counts. Then, on a phone, the
// phone's own share menu opens, which does spend it, so it goes wherever the reader already
// talks to people with the link on the clipboard as well.
//
// A browser lets a page do either only shortly after a tap, and the link is made first, which
// takes a trip to the server: so either may be refused ("blocked"). The panel always shows the
// link with buttons of its own, whose tap is fresh. "failed" is no clipboard at all; the link is
// on the screen to be selected by hand. The words are ShareOutcome's, in ShareLinks.cs.

const phone = () => matchMedia('(pointer: coarse)').matches;

/** Whether this browser has a share menu to open: then the panel offers Share too. */
export function canShare() {
    return phone() && typeof navigator.share === 'function';
}

/** Whether the share menu takes this picture (js/poster.js): on a phone, and in a browser that shares files. */
export function canSharePicture(file) {
    return canShare() && !!navigator.canShare?.({ files: [file] });
}

/** Opens the share menu with a picture: as share does with a link. */
export function sharePicture(file) {
    return offer({ files: [file] });
}

/** Copies the link, then opens the share menu where there is one: { copied, shared }. */
export async function send(url, title) {
    const copied = await copy(url);
    return { copied, shared: canShare() ? await share(url, title) : null };
}

/** Opens the share menu: "shared", "cancelled", or "blocked" when it was not straight after a tap. */
export function share(url, title) {
    return offer({ url, title });
}

async function offer(what) {
    try {
        await navigator.share(what);
        return 'shared';
    } catch (error) {
        return error?.name === 'AbortError' ? 'cancelled' : 'blocked';
    }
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
