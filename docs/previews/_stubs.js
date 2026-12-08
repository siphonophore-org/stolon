// Stubs of the Jellyfin dashboard globals (Dashboard, ApiClient) with mock users and mock paged rows.
// The docs preview shell and the gallery both load this before the bundle, so they share one set of mock data.
// Names that a preview snippet may use: window.__gallery (svg, rect, userPage, webClientShell) and window.__galleryData (USERS, ITEMS, COLORS, STATUSES, MEDIA).
(function () {
    function svg(w, h, bg, label) {
        var s = '<svg xmlns="http://www.w3.org/2000/svg" width="' + w + '" height="' + h + '">' +
            '<rect width="' + w + '" height="' + h + '" rx="' + Math.min(w, h) / 2 + '" fill="' + bg + '"/>' +
            '<text x="50%" y="54%" font-size="' + (h * 0.4) + '" fill="#fff" text-anchor="middle" ' +
            'dominant-baseline="middle" font-family="sans-serif">' + label + '</text></svg>';
        return 'data:image/svg+xml;utf8,' + encodeURIComponent(s);
    }
    function rect(w, h, bg, label) {
        var s = '<svg xmlns="http://www.w3.org/2000/svg" width="' + w + '" height="' + h + '">' +
            '<rect width="' + w + '" height="' + h + '" rx="4" fill="' + bg + '"/>' +
            '<text x="50%" y="55%" font-size="' + (h * 0.5) + '" fill="#fff" text-anchor="middle" ' +
            'dominant-baseline="middle" font-family="sans-serif">' + label + '</text></svg>';
        return 'data:image/svg+xml;utf8,' + encodeURIComponent(s);
    }
    // Fills the user page template the way HostedPage.Render does, with the content of a <template> element, and shows
    // it in a frame that grows with it. With ?page in the address it replaces the whole preview, as a server would serve it.
    // Options: content (the template element), values (for its tokens), frame (the iframe), title, server, mark, markIcon, wide, access.
    function userPage(options) {
        var encode = function (value) { return String(value).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); };
        return fetch('./base/page.html').then(function (r) { return r.text(); }).then(function (template) {
            var mark = options.mark
                ? '<span class="stolon-user-page-mark stolon-icon-text">' + (options.markIcon ? '<span class="material-icons" aria-hidden="true">' + encode(options.markIcon) + '</span>' : '') + '<span>' + encode(options.mark) + '</span></span>'
                : '';
            var values = {
                LANGUAGE: 'en-us',
                ROOT: './',
                ACCESS: options.access || 'anyone',
                TITLE: encode(options.title || options.server || 'Jellyfin'),
                FAVICON: '',
                ICONS: '<link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/material-design-icons-iconfont@6.7.0/dist/material-design-icons.min.css" />',
                FONTS: '',
                STYLESHEET: './base/stolon.css',
                SCRIPT: './base/stolon.js',
                SERVER: encode(options.server || 'Jellyfin'),
                MARK: mark,
                COLUMN: options.wide ? ' stolon-wide' : '',
                OPTIONS: '',
                CONTENT: options.content.innerHTML.replace(/\{\{(\w+)\}\}/g, function (all, key) { return options.values && key in options.values ? encode(options.values[key]) : all; })
            };
            var html = template.replace(/\{\{(\w+)\}\}/g, function (all, key) { return key in values ? values[key] : all; });
            if (new URLSearchParams(location.search).has('page')) {
                document.open();
                document.write(html);
                document.close();
                return;
            }
            var frame = options.frame;
            frame.addEventListener('load', function () {
                var doc = frame.contentDocument;
                var fit = function () { frame.style.height = doc.documentElement.scrollHeight + 'px'; };
                if (frame.contentWindow.ResizeObserver) new frame.contentWindow.ResizeObserver(fit).observe(doc.body);
                fit();
            });
            frame.srcdoc = html;
        });
    }
    // Fills the web client shell template the way HostedPage.RenderShell does, with no web client stylesheets, and answers the
    // shell's calls with a signed in viewer, so the bar, the user menu, and the drawer fill. It shows in a frame of a fixed height.
    // Options: content (the template element), frame (the iframe), server, mark, markIcon, signedOut (the signed out frame, with
    // no stored sign-in), gate (a status screen's markup, as StatusPage.ServeWebClient places it), logo (the bar's logo address).
    function webClientShell(options) {
        var encode = function (value) { return String(value).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); };
        var answers = {
            'System/Info/Public': { Id: 'preview', ServerName: options.server || 'Jellyfin', Version: '12.4.0' },
            'Users/Me': { Id: 'u1', Name: 'Alice', Policy: { IsAdministrator: true } },
            'web/config.json': { menuLinks: [] },
            'UserViews?userId=u1': { Items: [{ Id: 'm', Name: 'Movies', CollectionType: 'movies' }, { Id: 't', Name: 'Shows', CollectionType: 'tvshows' }, { Id: 'a', Name: 'Music', CollectionType: 'music' }, { Id: 'b', Name: 'Books', CollectionType: 'books' }] },
            'QuickConnect/Enabled': true
        };
        var signedOut = !!(options.signedOut || options.gate);
        // The frame's own fetch and storage answer for a server, so the preview writes nothing to the site's storage.
        var stub = '<script>(function () { var answers = ' + JSON.stringify(answers) + ';'
            + 'window.fetch = function (url) { var key = String(url); var found = Object.prototype.hasOwnProperty.call(answers, key);'
            + 'return Promise.resolve({ ok: found, status: found ? 200 : 404, json: function () { return Promise.resolve(found ? answers[key] : null); } }); };'
            + 'var read = Storage.prototype.getItem; Storage.prototype.getItem = function (key) {'
            + 'return key === "jellyfin_credentials" ? ' + (options.signedOut ? '"{}"' : 'JSON.stringify({ Servers: [{ Id: "preview", AccessToken: "' + 'a'.repeat(32) + '", UserId: "u1" }] })') + ' : read.call(this, key); }; })();<\/script>';
        return fetch('./base/webclient.html').then(function (r) { return r.text(); }).then(function (template) {
            var values = {
                LANGUAGE: 'en-us',
                ROOT: './',
                SERVER_ID: 'preview',
                ACCESS: signedOut ? 'anyone' : 'user',
                ACCESS_CHECK: '',
                TITLE: encode(options.mark || 'Jellyfin'),
                FAVICON: '',
                MANIFEST: '',
                TOUCH_ICON: '',
                THEME_COLOR: '<meta name="theme-color" content="#202020" />',
                WEB_CLIENT: '<link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/material-design-icons-iconfont@6.7.0/dist/material-design-icons.min.css" />',
                FONTS: '',
                STYLESHEET: './base/stolon.css',
                SCRIPT: './base/stolon.js',
                SERVER: encode(options.server || 'Jellyfin'),
                LOGO: options.logo ? '<img src="' + encode(options.logo) + '" alt="" />' : '',
                FRAME: signedOut ? ' stolon-shell-signed-out' : '',
                SESSION: options.gate ? 'follow' : '',
                COLUMN: signedOut ? ' standalonePage padded-left padded-right padded-bottom-page' : '',
                FORM: signedOut ? ' readOnlyContent margin-auto-x' : '',
                GATE_HIDDEN: options.gate ? '' : ' hidden',
                GATE: options.gate || '',
                MARK: encode(options.mark || ''),
                MARK_ICON: encode(options.markIcon || ''),
                DETAILS: '',
                OPTIONS: '',
                CONTENT: options.gate ? '' : options.content.innerHTML
            };
            var html = template.replace(/\{\{(\w+)\}\}/g, function (all, key) { return key in values ? values[key] : all; }).replace('<head>', '<head>' + stub);
            options.frame.srcdoc = html;
        });
    }
    window.__gallery = { svg: svg, rect: rect, userPage: userPage, webClientShell: webClientShell };

    var COLORS = ['#0088cc', '#9b59b6', '#5cb85c', '#f0ad4e', '#d9534f', '#3498db'];
    var USERS = [
        { Id: 'u1', Name: 'Alice',   Policy: { IsAdministrator: true },  PrimaryImageTag: 't1' },
        { Id: 'u2', Name: 'Bob',     Policy: { IsAdministrator: false }, PrimaryImageTag: 't2' },
        { Id: 'u3', Name: 'Carol',   Policy: { IsAdministrator: false }, PrimaryImageTag: null },
        { Id: 'u4', Name: 'Dave',    Policy: { IsAdministrator: true },  PrimaryImageTag: 't4' },
        { Id: 'u5', Name: 'Eve',     Policy: { IsAdministrator: false }, PrimaryImageTag: 't5' }
    ];

    // Mock media rows for the paginated table.
    var STATUSES = ['Synced', 'Queued', 'Errored', 'Downloading', 'Ignored', 'Imported'];
    var ITEMS = [];
    for (var i = 1; i <= 57; i++) {
        ITEMS.push({
            id: 'item-' + i,
            name: 'Episode ' + i + ', The One With The ' + ['Cache', 'Sync', 'Retry', 'Backoff', 'Token'][i % 5],
            sizeBytes: (i * 37 % 900 + 20) * 1024 * 1024,
            status: STATUSES[i % STATUSES.length]
        });
    }

    // Mock library items for the media card and media picker, with artwork drawn by getImageUrl.
    var MEDIA = [
        { Id: 'media-1', Name: 'Example Movie', Type: 'Movie', ProductionYear: 2010, ImageTags: { Primary: 'p1' } },
        { Id: 'media-2', Name: 'Example Series', Type: 'Series', ProductionYear: 2015, ImageTags: { Primary: 'p2' } },
        { Id: 'media-3', Name: 'Example Episode', Type: 'Episode', ProductionYear: 2016, ImageTags: { Primary: 'p3' } },
        { Id: 'media-4', Name: 'Example Album', Type: 'MusicAlbum', ProductionYear: 2019, ImageTags: { Primary: 'p4' } },
        { Id: 'media-5', Name: 'Example Without Art', Type: 'Movie', ProductionYear: 2021, ImageTags: {} },
        { Id: 'media-6', Name: 'Second Example Movie', Type: 'Movie', ProductionYear: 2022, ImageTags: { Primary: 'p6' } }
    ];

    window.Dashboard = { alert: function (m) { window.alert(typeof m === 'string' ? m : (m && m.message) || 'alert'); } };

    var config = { Demo: true, Count: 1 };
    window.ApiClient = {
        getImageUrl: function (id, o) {
            var m = MEDIA.filter(function (x) { return x.Id === id; })[0];
            var type = m ? m.Type : 'Movie';
            var wide = type === 'Episode' || type === 'Video', square = type === 'MusicAlbum' || type === 'Audio';
            return rect(wide ? 192 : square ? 150 : 120, wide ? 108 : square ? 150 : 180, COLORS[MEDIA.indexOf(m) % COLORS.length] || COLORS[0], m ? m.Name.charAt(8) : '?');
        },
        getUsers: function () { return Promise.resolve(USERS.slice()); },
        getUserImageUrl: function (id, o) {
            var u = USERS.filter(function (x) { return x.Id === id; })[0];
            return svg(56, 56, COLORS[USERS.indexOf(u) % COLORS.length], (u ? u.Name[0] : '?'));
        },
        getPluginConfiguration: function () { return Promise.resolve(JSON.parse(JSON.stringify(config))); },
        updatePluginConfiguration: function (id, c) { config = c; return Promise.resolve(c); },
        getUrl: function (u) { return u; },
        fetch: function (opts) {
            // Serve the mock paginated table from the query string.
            var q = {};
            (opts.url.split('?')[1] || '').split('&').forEach(function (p) {
                var kv = p.split('='); if (kv[0]) q[kv[0]] = decodeURIComponent(kv[1] || '');
            });
            var skip = parseInt(q.skip || '0', 10), take = parseInt(q.take || '50', 10);
            var filtered = ITEMS.filter(function (it) {
                return !q.search || it.name.toLowerCase().indexOf(q.search.toLowerCase()) !== -1;
            });
            return Promise.resolve({ Items: filtered.slice(skip, skip + take), TotalCount: filtered.length });
        }
    };
    window.__galleryData = { USERS: USERS, ITEMS: ITEMS, COLORS: COLORS, STATUSES: STATUSES, MEDIA: MEDIA };
})();
