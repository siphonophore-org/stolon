import { make, clear } from './lib/dom.js';
import { stolonText } from './lib/stolon-text.js';
import { applyColor } from './lib/color.js';

// The screens every hosted page shows in place of its content: sign in, unauthorized, and not found. The sign in screen
// looks the same in every frame and on a page that is not hosted at all. In the web client frame the others use the classes
// of the web client's own login page (jellyfin-web 12.4, src/controllers/session/login), so Jellyfin's stylesheets, the
// viewer's theme, and custom CSS draw them, and in the user page frame they use the user page kit.

/** What Jellyfin answers to a sign in: the user, their token, and the server they signed in to. */
export interface SignInResult {
    User: { Id: string; Name?: string };
    AccessToken: string;
    ServerId: string;
}

/** What createSignIn takes. Every text replaces a default. */
export interface SignInOptions {
    serverId: string;
    serverName?: string | null;
    title?: string;
    message?: string;
    icon?: string;
    color?: string;
    root?: string;
    client?: string;
    version?: string;
    deviceId?: string;
    keepSignIn?: boolean;
    onSignedIn: (result: SignInResult, remember: boolean) => void;
}

/** A screen and how to take it down. */
export interface ScreenHandle {
    element: HTMLElement;
    destroy(): void;
}

/** What createUnauthorized and createNotFound take. */
export interface MessageScreenOptions {
    title?: string;
    message?: string;
    linkText?: string;
    href?: string;
}

// Where the web client keeps its sign-ins and its device id. They are the web client's own storage, not a public API.
var CREDENTIALS = 'jellyfin_credentials';
var DEVICE = '_deviceId2';
var AUTO_LOGIN = 'enableAutoLogin';
var TOKEN = /^[A-Za-z0-9]{16,128}$/;
var QUICK_CONNECT_CODE = /^[A-Za-z0-9]{4,12}$/;
var POLL_MS = 5000;
var QUICK_CONNECT_MS = 10 * 60 * 1000;

/** Whether the page is in the web client frame, where Jellyfin's own classes are styled. Internal to the web components. */
export function inWebClientFrame(): boolean {
    return typeof document !== 'undefined' && !!document.body && document.body.classList.contains('stolon-shell');
}

function storage(): Storage | null {
    try { return typeof localStorage !== 'undefined' ? localStorage : null; } catch (e) { return null; }
}

function readCredentials(): { Servers: Array<Record<string, unknown>> } {
    var raw = storage() ? storage()!.getItem(CREDENTIALS) : null;
    var creds = raw ? JSON.parse(raw) : {};
    if (!creds || typeof creds !== 'object' || Array.isArray(creds)) throw new Error('Unreadable credentials');
    if (creds.Servers === undefined) creds.Servers = [];
    if (!Array.isArray(creds.Servers)) throw new Error('Unreadable credentials');
    return creds;
}

/**
 * Keeps a sign in where the web client keeps its own, so the viewer is signed in to the web client too. Internal to the
 * web components.
 *
 * @param serverId the server's id
 * @param serverName the server's name, or null
 * @param result what Jellyfin answered to the sign in
 * @returns true when the sign in was kept
 */
export function saveSignIn(serverId: string, serverName: string | null, result: SignInResult): boolean {
    try {
        var creds = readCredentials();
        var server = creds.Servers.filter(function (s) { return s && s.Id === serverId; })[0];
        if (!server) {
            server = { Id: serverId, LastConnectionMode: 2 };
            var root = serverRoot();
            if (root) server.ManualAddress = root;
            creds.Servers.push(server);
        }
        if (serverName) server.Name = serverName;
        server.DateLastAccessed = Date.now();
        server.UserId = result.User.Id;
        server.AccessToken = result.AccessToken;
        storage()!.setItem(CREDENTIALS, JSON.stringify(creds));
        return true;
    } catch (e) {
        return false;
    }
}

// Whether the web client signs in on its own next time, its Remember me, which its login page reads and writes. It is on
// unless the viewer turned it off.
function autoLogin(): boolean {
    try { return !storage() || storage()!.getItem(AUTO_LOGIN) !== 'false'; } catch (e) { return true; }
}

function setAutoLogin(on: boolean): void {
    try { if (storage()) storage()!.setItem(AUTO_LOGIN, on ? 'true' : 'false'); } catch (e) { /* the choice lasts for this page only */ }
}

// The server's address, from the page's base address, which HostedPage points at the server root under any base path.
function serverRoot(): string | null {
    try {
        if (typeof document === 'undefined' || !document.baseURI || typeof URL === 'undefined') return null;
        var href = new URL('.', document.baseURI).href;
        return href.charAt(href.length - 1) === '/' ? href.slice(0, -1) : href;
    } catch (e) {
        return null;
    }
}

function deviceId(): string {
    var id: string | null = null;
    try { id = storage() ? storage()!.getItem(DEVICE) : null; } catch (e) { id = null; }
    if (!id || !/^[A-Za-z0-9+/=._-]{8,512}$/.test(id)) {
        var bytes = new Uint8Array(16);
        if (typeof crypto !== 'undefined' && crypto.getRandomValues) crypto.getRandomValues(bytes);
        else for (var i = 0; i < bytes.length; i++) bytes[i] = Math.floor(Math.random() * 256);
        id = Array.prototype.map.call(bytes, function (b: number) { return ('0' + b.toString(16)).slice(-2); }).join('');
        try { if (storage()) storage()!.setItem(DEVICE, id as string); } catch (e) { /* the id lasts for this page only */ }
    }
    return id as string;
}

function deviceName(client: string): string {
    var agent = typeof navigator !== 'undefined' ? navigator.userAgent || '' : '';
    var known = [['iPhone', 'iPhone'], ['iPad', 'iPad'], ['Android', 'Android'], ['CrOS', 'ChromeOS'], ['Macintosh', 'Mac'], ['Windows', 'Windows'], ['Linux', 'Linux']];
    for (var i = 0; i < known.length; i++) {
        if (agent.indexOf(known[i][0]) >= 0) return client + ' on ' + known[i][1];
    }
    return client;
}

function clientHeader(client: string, version: string, device: string): string {
    return 'MediaBrowser Client="' + encodeURIComponent(client) + '", Device="' + encodeURIComponent(deviceName(client))
        + '", DeviceId="' + encodeURIComponent(device) + '", Version="' + encodeURIComponent(version) + '"';
}

// The server's logo, as the web client's login page draws it. In the web client frame it is the web client's own logo element,
// so the viewer's theme picks the logo and the server's custom CSS replaces it as it does on /web/. In the user page frame,
// which has no Jellyfin stylesheets, it is the logo file HostedPage read from the web client's theme, or nothing.
function serverLogo(web: boolean): HTMLElement {
    if (web) return make('div', 'pageTitle pageTitleWithLogo pageTitleWithDefaultLogo stolon-screen-logo', { 'aria-hidden': 'true' });
    var src = document.body ? document.body.getAttribute('data-stolon-logo') || '' : '';
    var logo = make('img', 'stolon-screen-logo', { src: src, alt: '', decoding: 'async' }) as HTMLImageElement;
    if (!src) logo.hidden = true;
    logo.onerror = function () { logo.hidden = true; };
    return logo;
}

// The page's own icon, which hides when it cannot be read.
function iconImage(src: string): HTMLElement {
    var icon = make('img', 'stolon-screen-logo', { src: src, alt: '', decoding: 'async' }) as HTMLImageElement;
    icon.onerror = function () { icon.hidden = true; };
    return icon;
}

// The screen's frame: the server's logo, a heading, a sentence, then the body. Text is always set as text.
function frame(title: string, message: string | null, web: boolean): { element: HTMLElement; body: HTMLElement; text: HTMLElement | null } {
    var section = make('section', 'stolon-screen' + (web ? ' stolon-screen-web' : ' stolon-user-page-card'), { role: 'region', 'aria-label': title });
    section.appendChild(serverLogo(web));
    section.appendChild(make('h1', 'stolon-screen-title' + (web ? ' sectionTitle' : ' stolon-user-page-title'), null, title));
    var text = message ? make('p', 'stolon-screen-text' + (web ? ' secondaryText' : ' stolon-user-page-lead'), null, message) : null;
    if (text) section.appendChild(text);
    var body = make('div', 'stolon-screen-body');
    section.appendChild(body);
    return { element: section, body: body, text: text };
}

function button(text: string, primary: boolean, type?: string): HTMLButtonElement {
    var cls = 'raised stolon-button stolon-large stolon-fill ' + (primary ? 'stolon-primary' : 'stolon-secondary');
    return make('button', cls + ' stolon-screen-button', { type: type || 'button' }, text) as HTMLButtonElement;
}

function link(text: string, href: string, primary: boolean, web: boolean): HTMLAnchorElement {
    var cls = web ? 'raised block emby-button' + (primary ? ' button-submit' : '') : 'raised stolon-button stolon-large stolon-fill ' + (primary ? 'stolon-primary' : 'stolon-secondary');
    return make('a', cls + ' stolon-screen-button', { href: href }, text) as HTMLAnchorElement;
}

function field(id: string, label: string, type: string, autocomplete: string): { row: HTMLElement; input: HTMLInputElement } {
    var row = make('div', 'stolon-sign-in-field');
    row.appendChild(make('label', null, { for: id }, label));
    var input = make('input', null, { id: id, name: id, type: type, autocomplete: autocomplete, maxlength: type === 'password' ? '1024' : '256' }) as HTMLInputElement;
    if (type === 'text') {
        input.setAttribute('autocapitalize', 'none');
        input.setAttribute('autocorrect', 'off');
        input.setAttribute('spellcheck', 'false');
    }
    row.appendChild(input);
    return { row: row, input: input };
}

/**
 * The sign in screen: the page's icon and name, user and password, Remember me, Sign in, Quick Connect when the server has it
 * on, and the server's login disclaimer. It looks the same on every page, in the page's own color or Stolon's accent. It signs
 * in through Jellyfin's own API, never keeps the password past the request, and hands the result to onSignedIn with whether to
 * remember it. As the web client's login page, it keeps a remembered sign-in where the web client keeps its own, so the viewer
 * is signed in to the web client too, and keeps the Remember me choice for the web client's next start.
 *
 * @param options {
 *   serverId   : the server's id, which the answer must match (required)
 *   serverName : the server's name, kept with the sign in [optional]
 *   title      : the heading (default 'Sign in to' the server's name, or 'Please sign in' without one)
 *   message    : the sentence under it (default none)
 *   icon       : the address of the page's own icon (default the server's logo)
 *   color      : the color of the Sign in button, as a hex code (default the accent color)
 *   root       : the server root's address, for a page whose base address is another one (default the page's base address)
 *   client     : the client name Jellyfin shows in its devices list (default 'Jellyfin Web')
 *   version    : the client version (default '1.0')
 *   deviceId   : the page's own device id, so its sign-in stands apart from the web client's in this browser (default the web client's)
 *   keepSignIn : false keeps nothing in the web client's storage and leaves out Remember me, for a page that keeps the sign-in itself (default true)
 *   onSignedIn : called with Jellyfin's answer and whether Remember me was on (required)
 * }
 * @returns { element, destroy }
 */
export function createSignIn(options: SignInOptions): ScreenHandle {
    var opts = options;
    var root = opts.root ? opts.root.replace(/\/*$/, '/') : '';
    var device = opts.deviceId || deviceId();
    var client = opts.client || 'Jellyfin Web';
    var version = opts.version || '1.0';
    var title = opts.title || (opts.serverName ? stolonText('Stolon.SignInTo').replace('{0}', opts.serverName) : stolonText('HeaderPleaseSignIn'));
    var screen = make('section', 'stolon-screen stolon-sign-in', { role: 'region', 'aria-label': title });
    screen.appendChild(opts.icon ? iconImage(opts.icon) : serverLogo(inWebClientFrame()));
    screen.appendChild(make('h1', 'stolon-screen-title', null, title));
    if (opts.message) screen.appendChild(make('p', 'stolon-screen-text', null, opts.message));
    var body = make('div', 'stolon-screen-body');
    screen.appendChild(body);

    if (typeof window !== 'undefined' && window.isSecureContext === false) {
        body.appendChild(make('p', 'stolon-screen-warning', { role: 'note' }, stolonText('Stolon.InsecureSignIn')));
    }

    var form = make('form', 'stolon-sign-in-form', { method: 'post', autocomplete: 'on', novalidate: true }) as HTMLFormElement;
    var user = field('stolonSignInUser', stolonText('LabelUser'), 'text', 'username');
    var password = field('stolonSignInPassword', stolonText('LabelPassword'), 'password', 'current-password');
    form.appendChild(user.row);
    form.appendChild(password.row);

    var remember = make('input', null, { type: 'checkbox', id: 'stolonSignInRemember' }) as HTMLInputElement;
    remember.checked = opts.keepSignIn === false || autoLogin();
    if (opts.keepSignIn !== false) {
        var rememberLabel = make('label', 'stolon-sign-in-remember');
        rememberLabel.appendChild(remember);
        rememberLabel.appendChild(make('span', null, null, stolonText('RememberMe')));
        form.appendChild(rememberLabel);
    }

    var submit = button(stolonText('ButtonSignIn'), true, 'submit');
    if (opts.color) {
        applyColor(submit, opts.color);
        applyColor(form, opts.color);
    }
    var quick = button(stolonText('ButtonUseQuickConnect'), false);
    quick.hidden = true;
    var error = make('div', 'stolon-screen-error', { role: 'alert', 'aria-live': 'assertive' });
    form.appendChild(submit);
    form.appendChild(quick);
    form.appendChild(error);
    body.appendChild(form);

    var quickPanel = make('div', 'stolon-sign-in-quick-connect', { role: 'status', 'aria-live': 'polite' });
    quickPanel.hidden = true;
    var quickPrompt = make('p', 'stolon-screen-text', null, stolonText('Stolon.QuickConnectPrompt'));
    var quickCode = make('p', 'stolon-sign-in-code');
    var quickCancel = button(stolonText('ButtonCancel'), false);
    quickPanel.appendChild(quickPrompt);
    quickPanel.appendChild(quickCode);
    quickPanel.appendChild(quickCancel);
    body.appendChild(quickPanel);

    var disclaimer = make('p', 'stolon-sign-in-disclaimer');
    disclaimer.hidden = true;
    body.appendChild(disclaimer);

    var busy = false;
    var destroyed = false;
    var quickSession: { secret: string; timer: ReturnType<typeof setTimeout> | null; expires: number } | null = null;

    function setBusy(on: boolean): void {
        busy = on;
        [user.input, password.input, remember, submit, quick].forEach(function (c) { c.disabled = on; });
    }

    function authenticate(path: string, body: Record<string, unknown>, rejected: string): Promise<SignInResult> {
        return fetch(root + path, {
            method: 'POST', credentials: 'omit', cache: 'no-store', referrerPolicy: 'no-referrer',
            headers: { Authorization: clientHeader(client, version, device), 'Content-Type': 'application/json', Accept: 'application/json' },
            body: JSON.stringify(body)
        }).catch(function () {
            throw new Error(stolonText('Stolon.ServerUnreachable'));
        }).then(function (r) {
            if (r.status === 400 || r.status === 401 || r.status === 403) throw new Error(rejected);
            if (!r.ok) throw new Error(stolonText('UnknownError'));
            return r.json().catch(function () { return null; });
        }).then(function (result: SignInResult | null) {
            if (!result || !result.User || typeof result.User.Id !== 'string' || !TOKEN.test(String(result.AccessToken)) || result.ServerId !== opts.serverId) {
                throw new Error(stolonText('UnknownError'));
            }
            return result;
        });
    }

    function signedIn(result: SignInResult): void {
        stopQuickConnect();
        password.input.value = '';
        if (destroyed) return;
        // As the web client's login page: Remember me is kept for its next start, and a remembered sign-in is kept where it keeps its own.
        if (opts.keepSignIn !== false) {
            setAutoLogin(remember.checked);
            if (remember.checked) saveSignIn(opts.serverId, opts.serverName || null, result);
        }
        opts.onSignedIn(result, remember.checked);
    }

    function stopQuickConnect(): void {
        if (quickSession && quickSession.timer) clearTimeout(quickSession.timer);
        quickSession = null;
        quickCode.textContent = '';
        quickPanel.hidden = true;
        form.hidden = false;
    }

    function failed(message: string): void {
        stopQuickConnect();
        setBusy(false);
        error.textContent = message;
    }

    form.addEventListener('submit', function (e) {
        e.preventDefault();
        if (busy) return;
        var name = user.input.value.trim();
        if (!name) { user.input.focus(); return; }
        error.textContent = '';
        setBusy(true);
        authenticate('Users/AuthenticateByName', { Username: name, Pw: password.input.value }, stolonText('MessageInvalidUser'))
            .then(signedIn, function (err: Error) {
                setBusy(false);
                password.input.value = '';
                error.textContent = err.message;
                password.input.focus();
            });
    });

    quick.addEventListener('click', function () {
        if (busy) return;
        error.textContent = '';
        setBusy(true);
        fetch(root + 'QuickConnect/Initiate', { method: 'POST', credentials: 'omit', cache: 'no-store', headers: { Authorization: clientHeader(client, version, device), Accept: 'application/json' } })
            .catch(function () { throw new Error(stolonText('Stolon.ServerUnreachable')); })
            .then(function (r) {
                if (!r.ok) throw new Error(stolonText('QuickConnectNotActive'));
                return r.json();
            })
            .then(function (data: { Secret?: unknown; Code?: unknown }) {
                if (!data || typeof data.Secret !== 'string' || !data.Secret || !QUICK_CONNECT_CODE.test(String(data.Code))) throw new Error(stolonText('UnknownError'));
                setBusy(false);
                var session = { secret: data.Secret, timer: null as ReturnType<typeof setTimeout> | null, expires: Date.now() + QUICK_CONNECT_MS };
                quickSession = session;
                quickCode.textContent = String(data.Code);
                form.hidden = true;
                quickPanel.hidden = false;
                quickCancel.focus();
                function poll(): void {
                    if (quickSession !== session) return;
                    if (Date.now() > session.expires) { failed(stolonText('Stolon.QuickConnectExpired')); return; }
                    fetch(root + 'QuickConnect/Connect?secret=' + encodeURIComponent(session.secret), { credentials: 'omit', cache: 'no-store', referrerPolicy: 'no-referrer', headers: { Accept: 'application/json' } })
                        .then(function (r) {
                            if (r.status === 400 || r.status === 401 || r.status === 403 || r.status === 404) return { expired: true };
                            return r.ok ? r.json() : null;
                        })
                        .then(function (state: { expired?: boolean; Authenticated?: boolean } | null): Promise<void> | void {
                            if (quickSession !== session) return;
                            if (state && state.expired) { failed(stolonText('Stolon.QuickConnectExpired')); return; }
                            if (!state || state.Authenticated !== true) { session.timer = setTimeout(poll, POLL_MS); return; }
                            return authenticate('Users/AuthenticateWithQuickConnect', { Secret: session.secret }, stolonText('Stolon.QuickConnectExpired'))
                                .then(function (result) { if (quickSession === session) signedIn(result); });
                        })
                        .catch(function (err: Error) {
                            if (quickSession !== session) return;
                            // A dropped connection is tried again, since the code is still good.
                            if (err instanceof TypeError || (err && err.message === stolonText('Stolon.ServerUnreachable'))) { session.timer = setTimeout(poll, POLL_MS); return; }
                            failed(err && err.message ? err.message : stolonText('UnknownError'));
                        });
                }
                session.timer = setTimeout(poll, POLL_MS);
            })
            .catch(function (err: Error) { failed(err.message); });
    });

    quickCancel.addEventListener('click', function () {
        stopQuickConnect();
        user.input.focus();
    });

    // Quick Connect shows only when the server has it on, and the disclaimer only when the server has one. Both are text.
    fetch(root + 'QuickConnect/Enabled', { credentials: 'omit', cache: 'no-store', headers: { Accept: 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : false; })
        .then(function (on) { if (on === true && !destroyed) quick.hidden = false; }, function () { /* left hidden */ });
    fetch(root + 'Branding/Configuration', { credentials: 'omit', cache: 'no-store', headers: { Accept: 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : null; })
        .then(function (branding: { LoginDisclaimer?: unknown } | null) {
            if (destroyed || !branding || typeof branding.LoginDisclaimer !== 'string' || !branding.LoginDisclaimer.trim()) return;
            disclaimer.textContent = branding.LoginDisclaimer;
            disclaimer.hidden = false;
        }, function () { /* no disclaimer */ });

    return {
        element: screen,
        destroy: function () {
            destroyed = true;
            stopQuickConnect();
            password.input.value = '';
            if (screen.parentNode) screen.parentNode.removeChild(screen);
        }
    };
}

function messageScreen(title: string, message: string, linkText: string, href: string, extra: string): ScreenHandle {
    var web = inWebClientFrame();
    var parts = frame(title, message, web);
    parts.element.classList.add(extra);
    parts.element.setAttribute('role', 'alert');
    parts.body.appendChild(link(linkText, href, true, web));
    return { element: parts.element, destroy: function () { if (parts.element.parentNode) parts.element.parentNode.removeChild(parts.element); } };
}

/**
 * The screen for a signed in viewer the page does not admit, such as a page for administrators or for selected people.
 *
 * @param options { title (default 'You cannot open this page'), message (default Jellyfin's unauthorized sentence), linkText (default 'Home'), href (default 'web/') } [optional]
 * @returns { element, destroy }
 */
export function createUnauthorized(options?: MessageScreenOptions): ScreenHandle {
    var opts = options || {};
    return messageScreen(opts.title || stolonText('Stolon.UnauthorizedTitle'), opts.message || stolonText('MessageUnauthorizedUser'),
        opts.linkText || stolonText('Home'), opts.href || 'web/', 'stolon-unauthorized');
}

/**
 * The screen for a page that could not load, such as when the server answers with an error.
 *
 * @param options { title (default Jellyfin's 'Error'), message (default Jellyfin's unknown error sentence), linkText (default 'Home'), href (default 'web/') } [optional]
 * @returns { element, destroy }
 */
export function createErrorScreen(options?: MessageScreenOptions): ScreenHandle {
    var opts = options || {};
    return messageScreen(opts.title || stolonText('HeaderError'), opts.message || stolonText('UnknownError'),
        opts.linkText || stolonText('Home'), opts.href || 'web/', 'stolon-error-screen');
}

/**
 * The screen for an address or an item that does not exist.
 *
 * @param options { title (default 'Page not found'), message (default Jellyfin's not found sentence), linkText (default 'Home'), href (default 'web/') } [optional]
 * @returns { element, destroy }
 */
export function createNotFound(options?: MessageScreenOptions): ScreenHandle {
    var opts = options || {};
    var href = opts.href || 'web/';
    var screen = messageScreen(opts.title || stolonText('HeaderPageNotFound'), opts.message || stolonText('PageNotFound'),
        opts.linkText || stolonText('Home'), href, 'stolon-not-found');
    // The screen counts down under its button, then goes back to Jellyfin.
    var left = 5;
    var say = function () { return stolonText(left === 1 ? 'Stolon.ReturningHomeOne' : 'Stolon.ReturningHomeMany').replace('{0}', String(left)); };
    var note = make('p', 'stolon-screen-text secondaryText stolon-returning', { 'aria-live': 'off' }, say());
    var body = screen.element.querySelector('.stolon-screen-body') || screen.element;
    body.appendChild(note);
    var tick = setInterval(function () {
        left--;
        if (left <= 0) { clearInterval(tick); return; }
        note.textContent = say();
    }, 1000);
    // A screen put in its place no longer goes home.
    var timer = setTimeout(function () {
        var place = typeof window !== 'undefined' ? window.location : null;
        if (note.isConnected !== false && place && place.assign) place.assign(href);
    }, left * 1000);
    return {
        element: screen.element,
        destroy: function () { clearTimeout(timer); clearInterval(tick); screen.destroy(); }
    };
}

/**
 * Goes to an address a few seconds from now, such as Jellyfin's home after a not found screen.
 *
 * @param href the address, relative to the page's base, which is the server root on a Stolon page (default 'web/')
 * @param seconds how long to wait (default 5)
 * @returns the timer, for clearTimeout
 */
export function returnHomeSoon(href?: string, seconds?: number): ReturnType<typeof setTimeout> {
    return setTimeout(function () {
        var place = typeof window !== 'undefined' ? window.location : null;
        if (place && place.assign) place.assign(href || 'web/');
    }, (seconds || 5) * 1000);
}

/**
 * Puts a screen in the page's gate, in place of anything there, and shows the gate, such as a status page's script that
 * finds the page is gone and shows createNotFound().
 *
 * @param screen the screen
 */
export function showScreen(screen: ScreenHandle): void {
    var gate = document.querySelector('.stolon-user-page-gate') as HTMLElement | null;
    if (!gate) return;
    clear(gate);
    gate.appendChild(screen.element);
    gate.hidden = false;
}
