import { test, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { installFakeDom } from './fake-dom.mjs';

var dom = installFakeDom();
var { startUserPage, showUserPageView, setUserPageMessage, storedTokens, pageAccess, resetUserPage } = await import('../../src/js/user-page.js');

var SERVER = '0123456789abcdef0123456789abcdef';
var GOOD = 'a'.repeat(32);
var OLD = 'b'.repeat(32);
var calls;

// The web client's storage, with its sign-ins for the servers given. What the page saves is kept in saved.
var saved;
function storage(servers) {
    saved = {};
    return {
        getItem: function (key) {
            if (key in saved) return saved[key];
            return key === 'jellyfin_credentials' ? JSON.stringify({ Servers: servers }) : null;
        },
        setItem: function (key, value) { saved[key] = String(value); }
    };
}

// Lets the promises the page started settle.
function settle() {
    return new Promise(function (resolve) { setTimeout(resolve, 0); });
}

function reply(status, body) {
    return Promise.resolve({ ok: status >= 200 && status < 300, status: status, json: function () { return Promise.resolve(body); } });
}

// A server whose stored sign-ins answer by token, and whose user is an administrator when admin is true.
function server(options) {
    globalThis.fetch = function (url, init) {
        var auth = init && init.headers ? (init.headers.Authorization || (init.headers.get && init.headers.get('Authorization'))) : null;
        calls.push({ url: url, auth: auth });
        if (options.down) return Promise.reject(new TypeError('Failed to fetch'));
        if (url === 'System/Info/Public') return reply(200, { Id: SERVER, ServerName: 'Den' });
        if (url === 'Users/Me') {
            if (auth === 'MediaBrowser Token="' + GOOD + '"') return reply(200, { Id: 'u1', Name: 'Ana', Policy: { IsAdministrator: !!options.admin } });
            return reply(401, null);
        }
        if (url === 'MyPlugin/Access') return reply(options.listed ? 204 : 403, null);
        if (url === 'QuickConnect/Enabled') return reply(200, false);
        if (url === 'Branding/Configuration') return reply(200, { LoginDisclaimer: options.disclaimer || '' });
        if (url === 'Users/AuthenticateByName') {
            var sent = JSON.parse(init.body);
            if (sent.Username === 'ana' && sent.Pw === 'secret') return reply(200, { User: { Id: 'u1', Name: 'Ana' }, AccessToken: GOOD, ServerId: SERVER });
            return reply(401, null);
        }
        return reply(200, { url: url });
    };
}

function page(access) {
    document.body.setAttribute('data-stolon-access', access);
    var gate = dom.el('div', { class: 'stolon-user-page-gate', hidden: true });
    var content = dom.el('div', { class: 'stolon-user-page-content' });
    document.body.appendChild(gate);
    document.body.appendChild(content);
    return { gate: gate, content: content };
}

beforeEach(function () {
    dom = installFakeDom();
    resetUserPage();
    calls = [];
    globalThis.localStorage = storage([{ Id: 'other', AccessToken: 'c'.repeat(32) }, { Id: SERVER, AccessToken: OLD }, { Id: SERVER, AccessToken: GOOD }]);
});

test('storedTokens reads the web client sign-ins for one server and skips malformed ones', function () {
    var store = storage([{ Id: SERVER, AccessToken: GOOD }, { Id: SERVER, AccessToken: 'bad token' }, { Id: SERVER, AccessToken: GOOD }, { Id: 'other', AccessToken: OLD }]);
    assert.deepEqual(storedTokens(SERVER, store), [GOOD]);
    assert.deepEqual(storedTokens(null, store), []);
    assert.deepEqual(storedTokens(SERVER, { getItem: function () { return '{not json'; } }), []);
    assert.deepEqual(storedTokens(SERVER, { getItem: function () { throw new Error('blocked'); } }), []);
});

test('pageAccess reads the body and falls back to anyone', function () {
    document.body.setAttribute('data-stolon-access', 'administrator');
    assert.equal(pageAccess(), 'administrator');
    document.body.setAttribute('data-stolon-access', 'everyone');
    assert.equal(pageAccess(), 'anyone');
});

test('an anyone page is ready at once and asks the server nothing', async function () {
    page('anyone');
    server({});
    var session = await startUserPage();
    assert.equal(session.access, 'anyone');
    assert.equal(session.user, null);
    assert.equal(document.body.hasAttribute('data-stolon-ready'), true);
    assert.equal(calls.length, 0);
});

test('a user page tries each stored sign-in until one answers', async function () {
    var parts = page('user');
    server({});
    var session = await startUserPage();
    assert.equal(session.user.Name, 'Ana');
    assert.equal(session.token, GOOD);
    assert.equal(session.serverId, SERVER);
    assert.equal(document.body.hasAttribute('data-stolon-ready'), true);
    assert.equal(parts.gate.hidden, true);
    assert.deepEqual(calls.map(function (c) { return c.url; }), ['System/Info/Public', 'Users/Me', 'Users/Me']);
});

test('the session calls the API as the viewer', async function () {
    page('user');
    server({});
    var session = await startUserPage();
    await session.request('MyPlugin/Devices');
    var last = calls[calls.length - 1];
    assert.equal(last.url, 'MyPlugin/Devices');
    assert.equal(last.auth, 'MediaBrowser Token="' + GOOD + '"');
});

test('a viewer with no sign-in gets the sign in screen and the content stays hidden', async function () {
    var parts = page('user');
    document.body.setAttribute('data-stolon-logo', 'web/banner-light.1.png');
    globalThis.localStorage = storage([]);
    server({ disclaimer: 'Family use only.' });
    startUserPage();
    await settle();
    assert.equal(document.body.hasAttribute('data-stolon-ready'), false);
    assert.equal(parts.gate.hidden, false);
    var screen = parts.gate.querySelector('.stolon-sign-in');
    assert.equal(screen.querySelector('.stolon-screen-title').textContent, 'Sign in to Den');
    assert.equal(screen.querySelector('.stolon-screen-text').textContent, 'Sign in to Jellyfin to open this page.');
    assert.equal(screen.querySelector('#stolonSignInUser').getAttribute('autocomplete'), 'username');
    assert.equal(screen.querySelector('#stolonSignInPassword').getAttribute('autocomplete'), 'current-password');
    assert.equal(screen.querySelector('.stolon-sign-in-disclaimer').textContent, 'Family use only.');
    assert.equal(screen.querySelector('img.stolon-screen-logo').getAttribute('src'), 'web/banner-light.1.png');
});

test('signing in with the form continues the page as the viewer and keeps the sign in for the web client', async function () {
    var parts = page('user');
    globalThis.localStorage = storage([]);
    server({});
    var started = startUserPage();
    await settle();
    var screen = parts.gate.querySelector('.stolon-sign-in');
    screen.querySelector('#stolonSignInUser').value = 'ana';
    screen.querySelector('#stolonSignInPassword').value = 'secret';
    screen.querySelector('form').dispatch('submit');
    var session = await started;
    assert.equal(session.user.Name, 'Ana');
    assert.equal(session.token, GOOD);
    var kept = JSON.parse(saved.jellyfin_credentials).Servers.filter(function (s) { return s.Id === SERVER; })[0];
    assert.equal(kept.AccessToken, GOOD);
    assert.equal(kept.UserId, 'u1');
    var signIn = calls.filter(function (c) { return c.url === 'Users/AuthenticateByName'; })[0];
    assert.match(signIn.auth, /^MediaBrowser Client="Jellyfin%20Web", Device="[^"]*", DeviceId="[0-9a-f]{32}", Version="1\.0"$/);
    assert.ok(calls.every(function (c) { return c.url.indexOf('secret') === -1; }), 'the password never goes in an address');
});

test("a wrong password shows Jellyfin's message and clears the password, and Remember me off keeps nothing", async function () {
    var parts = page('user');
    globalThis.localStorage = storage([]);
    server({});
    var started = startUserPage();
    await settle();
    var screen = parts.gate.querySelector('.stolon-sign-in');
    screen.querySelector('#stolonSignInUser').value = 'ana';
    screen.querySelector('#stolonSignInPassword').value = 'wrong';
    screen.querySelector('form').dispatch('submit');
    await settle();
    await settle();
    assert.equal(screen.querySelector('.stolon-screen-error').textContent, 'Invalid username or password. Please try again.');
    assert.equal(screen.querySelector('#stolonSignInPassword').value, '');
    screen.querySelector('#stolonSignInRemember').checked = false;
    screen.querySelector('#stolonSignInPassword').value = 'secret';
    screen.querySelector('form').dispatch('submit');
    assert.equal((await started).token, GOOD);
    assert.equal(saved.jellyfin_credentials, undefined);
});

test('a stored sign in that expired asks the viewer to sign in again', async function () {
    var parts = page('user');
    globalThis.localStorage = storage([{ Id: SERVER, AccessToken: OLD }]);
    server({});
    startUserPage();
    await settle();
    await settle();
    assert.equal(parts.gate.querySelector('.stolon-sign-in .stolon-screen-text').textContent, 'Your sign in expired. Sign in again.');
});

test('a page the server answered with not found shows the not found screen and asks nothing', async function () {
    var parts = page('user');
    document.body.setAttribute('data-stolon-screen', 'not-found');
    server({});
    assert.equal(await startUserPage(), null);
    var screen = parts.gate.querySelector('.stolon-not-found');
    assert.equal(screen.querySelector('.stolon-screen-title').textContent, 'Page not found');
    assert.equal(screen.querySelector('.stolon-screen-text').textContent, 'This is not the page you are looking for.');
    assert.equal(screen.querySelector('a').getAttribute('href'), 'web/');
    assert.deepEqual(calls, []);
});

test('an administrator page turns away a signed in viewer who is not an administrator', async function () {
    var parts = page('administrator');
    server({ admin: false });
    var session = await startUserPage({ deniedMessage: 'Admins only.' });
    assert.equal(session, null);
    var screen = parts.gate.querySelector('.stolon-unauthorized');
    assert.equal(screen.querySelector('.stolon-screen-title').textContent, "You cannot open this page");
    assert.equal(screen.querySelector('.stolon-screen-text').textContent, 'Admins only.');
    assert.equal(screen.querySelector('a').textContent, 'Home');
});

test('an administrator page opens for an administrator', async function () {
    page('administrator');
    server({ admin: true });
    var session = await startUserPage();
    assert.equal(session.user.Policy.IsAdministrator, true);
});

test('a selected users page turns away a viewer the plugin does not list', async function () {
    var parts = page('selected');
    document.body.setAttribute('data-stolon-access-check', 'MyPlugin/Access');
    server({ listed: false });
    var session = await startUserPage();
    assert.equal(session, null);
    assert.equal(parts.gate.querySelector('.stolon-unauthorized .stolon-screen-text').textContent, "This page is for selected people. Ask your server's administrator for access.");
    assert.equal(calls[calls.length - 1].auth, 'MediaBrowser Token="' + GOOD + '"');
});

test('a selected users page opens for a listed viewer, and an administrator skips the check', async function () {
    page('selected');
    document.body.setAttribute('data-stolon-access-check', 'MyPlugin/Access');
    server({ listed: true });
    assert.equal((await startUserPage()).access, 'selected');
    resetUserPage();
    calls = [];
    server({ admin: true, listed: false });
    assert.ok(await startUserPage());
    assert.ok(calls.every(function (c) { return c.url !== 'MyPlugin/Access'; }));
});

test('a server that does not answer shows the unreachable card', async function () {
    var parts = page('user');
    server({ down: true });
    var session = await startUserPage();
    assert.equal(session, null);
    assert.equal(parts.gate.querySelector('.stolon-user-page-done').getAttribute('data-stolon-state'), 'error');
    assert.equal(parts.gate.querySelector('.stolon-user-page-lead').textContent, 'Could not reach the server.');
});

test('later calls return the first check', async function () {
    page('user');
    server({});
    var first = startUserPage();
    var second = startUserPage({ signInMessage: 'Other' });
    assert.equal(first, second);
    await first;
    assert.equal(calls.filter(function (c) { return c.url === 'System/Info/Public'; }).length, 1);
});

test('showUserPageView shows one view and hides the rest', function () {
    var form = dom.el('form', { 'data-stolon-view': 'form' });
    var done = dom.el('section', { 'data-stolon-view': 'done', hidden: true });
    document.body.appendChild(form);
    document.body.appendChild(done);
    showUserPageView('done');
    assert.equal(form.hidden, true);
    assert.equal(done.hidden, false);
});

test('setUserPageMessage draws a callout with the state icon and hides when empty', function () {
    var box = dom.el('div', {});
    setUserPageMessage(box, 'error', 'That username is taken.');
    assert.equal(box.className, 'stolon-user-page-message stolon-icon-text stolon-error');
    assert.equal(box.getAttribute('role'), 'alert');
    assert.equal(box.querySelector('.material-icons').textContent, 'error');
    assert.equal(box.hidden, false);
    setUserPageMessage(box, 'success', 'Saved.');
    assert.equal(box.getAttribute('role'), 'status');
    assert.equal(box.querySelector('.material-icons').textContent, 'check_circle');
    setUserPageMessage(box, 'warn', '');
    assert.equal(box.hidden, true);
    assert.equal(box.children.length, 0);
});

var { createSignIn } = await import('../../src/js/page-screens.js');

// Signs in on a screen created alone, as a page's own loader does, and waits for the answer.
async function signInAlone(options) {
    globalThis.localStorage = storage([]);
    server({});
    var results = [];
    var screen = createSignIn(Object.assign({ serverId: SERVER, serverName: 'Den', onSignedIn: function (result, remember) { results.push(remember); } }, options || {}));
    document.body.appendChild(screen.element);
    return { screen: screen, results: results, submit: async function (remember) {
        if (remember !== undefined) screen.element.querySelector('#stolonSignInRemember').checked = remember;
        screen.element.querySelector('#stolonSignInUser').value = 'ana';
        screen.element.querySelector('#stolonSignInPassword').value = 'secret';
        screen.element.querySelector('form').dispatch('submit');
        await settle(); await settle(); await settle();
    } };
}

test('createSignIn alone keeps a remembered sign-in where the web client keeps its own, with Remember me for its next start', async function () {
    var alone = await signInAlone();
    await alone.submit(true);
    assert.deepEqual(alone.results, [true]);
    var kept = JSON.parse(saved.jellyfin_credentials).Servers.filter(function (s) { return s.Id === SERVER; })[0];
    assert.deepEqual([kept.AccessToken, kept.UserId, kept.Name], [GOOD, 'u1', 'Den']);
    assert.equal(saved.enableAutoLogin, 'true');
});

test('createSignIn with Remember me off keeps no sign-in and turns the web client\'s Remember me off', async function () {
    var alone = await signInAlone();
    await alone.submit(false);
    assert.deepEqual(alone.results, [false]);
    assert.equal(saved.jellyfin_credentials, undefined);
    assert.equal(saved.enableAutoLogin, 'false');
});

test('createSignIn with keepSignIn false leaves the web client\'s storage alone', async function () {
    var alone = await signInAlone({ keepSignIn: false });
    await alone.submit();
    assert.deepEqual(alone.results, [true]);
    // The device id is the client's own, kept as the web client keeps it, and nothing of the sign-in is.
    assert.deepEqual(Object.keys(saved), ['_deviceId2']);
});

test('Remember me starts as the web client\'s own choice', function () {
    globalThis.localStorage = { getItem: function (k) { return k === 'enableAutoLogin' ? 'false' : null; }, setItem: function () {} };
    server({});
    var screen = createSignIn({ serverId: SERVER, onSignedIn: function () {} });
    assert.equal(screen.element.querySelector('#stolonSignInRemember').checked, false);
    screen.destroy();
});

test('the sign in screen looks the same in the web client frame, with no forgotten password link', function () {
    globalThis.localStorage = storage([]);
    server({});
    var shape = function () {
        var screen = createSignIn({ serverId: SERVER, icon: 'my/icon.png', onSignedIn: function () {} });
        var classes = [];
        (function walk(el) { classes.push(el.tagName + '.' + el.className); (el.children || []).forEach(walk); })(screen.element);
        assert.equal(screen.element.querySelectorAll('a').length, 0);
        screen.destroy();
        return classes;
    };
    document.body.classList.remove('stolon-shell');
    var plain = shape();
    document.body.classList.add('stolon-shell');
    assert.deepEqual(shape(), plain);
    document.body.classList.remove('stolon-shell');
});

test('a page gives the sign in screen its icon, name, and color, and the accent is used without one', function () {
    globalThis.localStorage = storage([]);
    server({});
    var own = createSignIn({ serverId: SERVER, title: 'Movie Night', icon: 'my/icon.png', color: '#c62828', keepSignIn: false, onSignedIn: function () {} });
    assert.equal(own.element.querySelector('h1').textContent, 'Movie Night');
    assert.equal(own.element.querySelector('.stolon-screen-logo').getAttribute('src'), 'my/icon.png');
    assert.ok(own.element.querySelector('button.stolon-primary').classList.contains('stolon-custom'));
    assert.equal(own.element.querySelector('#stolonSignInRemember'), null);
    own.destroy();
    var base = createSignIn({ serverId: SERVER, onSignedIn: function () {} });
    assert.ok(!base.element.querySelector('button.stolon-primary').classList.contains('stolon-custom'));
    base.destroy();
});

test('a page of its own signs in at the server root it names, as its own device', async function () {
    globalThis.localStorage = storage([]);
    server({});
    var answer = globalThis.fetch;
    var asked = [];
    globalThis.fetch = function (path, init) { asked.push([path, (init && init.headers || {}).Authorization || '']); return answer(String(path).replace('http://a/jf/', ''), init); };
    var results = [];
    var screen = createSignIn({ serverId: SERVER, root: 'http://a/jf', client: 'Mine', deviceId: 'device0001', keepSignIn: false, onSignedIn: function (r) { results.push(r.AccessToken); } });
    screen.element.querySelector('#stolonSignInUser').value = 'ana';
    screen.element.querySelector('#stolonSignInPassword').value = 'secret';
    screen.element.querySelector('form').dispatch('submit');
    await settle(); await settle(); await settle();
    assert.deepEqual(results, [GOOD]);
    assert.ok(asked.every(function (a) { return a[0].indexOf('http://a/jf/') === 0; }));
    var sent = asked.filter(function (a) { return /AuthenticateByName/.test(a[0]); })[0][1];
    assert.match(sent, /Client="Mine".*DeviceId="device0001"/);
    assert.deepEqual(Object.keys(saved), []);
});
