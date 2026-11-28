import { make } from './dom.js';
import { whenSettled } from './settle.js';
import { stolonText } from './stolon-text.js';

var RING_DELAY_MS = 200;
var MAX_WAIT_MS = 6000;

/**
 * Holds an element behind a spinner until a promise and every request it started have come back, so what it shows
 * draws all at once.
 *
 * @param element the page or panel to hold
 * @param pending the promise of its first load
 */
export function coverUntilSettled(element: HTMLElement, pending: PromiseLike<unknown>): void {
    element.classList.add('stolon-settling');
    var cover = make('div', 'stolon-settle-cover', { role: 'status' });
    cover.appendChild(make('span', 'stolon-loading-ring', { 'aria-hidden': 'true' }));
    cover.appendChild(make('span', 'stolon-sr-only', null, stolonText('Stolon.Loading')));
    element.appendChild(cover);
    // The ring shows only once the wait is long enough to notice, so a fast load never blinks a spinner.
    var ring = setTimeout(function () { cover.classList.add('stolon-visible'); }, RING_DELAY_MS);
    var done = function () {
        clearTimeout(ring);
        clearTimeout(cap);
        element.classList.remove('stolon-settling');
        if (cover.parentNode) cover.parentNode.removeChild(cover);
    };
    // The whole wait is capped, so a load that never ends still shows what it drew.
    var cap = setTimeout(done, MAX_WAIT_MS);
    var settle = function () { return whenSettled(); };
    Promise.resolve(pending).then(settle, settle).then(done, done);
}
