# Page Screens

The three screens a hosted page shows in place of its content: sign in, unauthorized, and not found. Every Siphonophore page shows the same three, so a viewer meets one sign in and one set of messages everywhere. The sign in screen looks the same on every page: the page's icon and name over the form, with its button in the page's own color or the accent. In the [Web Client Shell](web-client-shell.md) the other two wear the classes of the web client's own login page, so Jellyfin's stylesheets, the viewer's theme, and custom CSS draw them as Jellyfin does. On a [User Page](user-page.md) they use the user page kit.

## Decision

| When | Use |
| :--- | :--- |
| A page for signed in viewers, and nobody is signed in or the sign in expired | Nothing. `startUserPage` and `startWebClientShell` show `createSignIn` |
| A signed in viewer the page does not admit | Nothing. They show `createUnauthorized` with the page's sentence |
| An address or item that does not exist | `HostedPage.NotFound(this)` in the controller, or `createNotFound` from the page's own script |
| A page that could not load, such as when the server answers with an error | `createErrorScreen` with the page's sentence |
| A message inside the page's content, such as a failed save | [Callout](callout.md) or `setUserPageMessage` |

## Usage

The page start functions draw the screens on their own. A plugin's controller answers a missing item with the not found screen and status code 404. The not found screen says it is going back to Jellyfin, then goes to the web client's home five seconds later, whether the server drew it or `createNotFound` did. `returnHomeSoon(href, seconds)` does the same for a screen of the plugin's own.

```csharp
[HttpGet("{code}")]
[AllowAnonymous]
public ContentResult Invite(string code) => _invites.Exists(code) ? Page.Serve(this, new Dictionary<string, string> { ["CODE"] = code }) : Page.NotFound(this);
```

A page's script can draw a screen itself, such as when an item it loads is gone.

```js
import { createNotFound, createErrorScreen } from './configurationpage?name=myplugin_stolon.js';

var screen = createNotFound({ message: 'That device was removed.' });
var failed = createErrorScreen({ message: 'The page could not load. Try again later.' });
view.querySelector('#content').replaceChildren(screen.element);
```

A page that `HostedPage` does not serve, such as an installed app with its own sign-in, draws the sign in screen itself. It gives its icon, name, and color, the server root's address, and a device id of its own, and keeps the sign-in where it likes.

```js
import { createSignIn } from '../../web/configurationpage?name=myplugin_stolon.js';

var signIn = createSignIn({
    serverId: serverId, root: '../../', title: 'Movie Night', icon: 'icon.png', color: '#c62828',
    client: 'My Plugin', deviceId: deviceId, keepSignIn: false,
    onSignedIn: function (result) { start(result.AccessToken, result.User.Id); }
});
```

Classes: `stolon-screen` for every screen, with `stolon-sign-in`, `stolon-unauthorized`, or `stolon-not-found`, and the parts `stolon-screen-logo`, `stolon-screen-title`, `stolon-screen-text`, `stolon-screen-body`, `stolon-screen-button`, `stolon-screen-warning`, and `stolon-screen-error`. The sign in screen adds `stolon-sign-in-form`, `stolon-sign-in-field`, `stolon-sign-in-remember`, `stolon-sign-in-quick-connect`, `stolon-sign-in-code`, and `stolon-sign-in-disclaimer`. Each handle is `{ element, destroy }`.

## Signing In

* The screen signs in through Jellyfin's own API, `Users/AuthenticateByName`, or Quick Connect through `QuickConnect/Initiate`, `QuickConnect/Connect`, and `Users/AuthenticateWithQuickConnect`. The password goes only in the request body and is cleared from the field after every try.
* With **Remember me** on, the sign in is kept where the web client keeps its own, so the viewer is signed in to the web client too. With it off, the page goes on with the sign in and keeps nothing. Either way the choice is kept as the web client's own Remember me, `enableAutoLogin`, which the box also starts from, as the web client's login page does. The screen does this in every frame and from any script, and `keepSignIn: false` leaves the web client's storage alone, with no Remember me, for a page that keeps the sign-in itself.
* The page then checks the viewer with `Users/Me` and the page's access rule, and goes on with the session as if the viewer had been signed in already.
* **Use Quick Connect** shows only when the server has Quick Connect on. The code expires after ten minutes.
* The server's login disclaimer from the branding configuration shows under the form, as text.
* On a connection that is not secure, a warning says others on the network could see the password.
* A stored sign in that the server no longer accepts shows the screen with "Your sign in expired. Sign in again."

## Gotchas

* The web client's storage, `jellyfin_credentials` and `_deviceId2` in local storage, is not a public API. If a Jellyfin update changes it, the viewer signs in on the page again.
* Jellyfin ends a viewer's earlier sign-in from the same device id. A page that keeps its own sign-in passes its own `deviceId`, or signing in there signs the viewer out of the web client.
* Jellyfin lists the page's sign in under its devices as `Jellyfin Web` on the viewer's platform.
* There is no forgotten password link. An administrator resets a password in Jellyfin's dashboard.
* Without an `icon` the screens show the server logo the web client's login page shows. In the web client shell it is the web client's own logo element, so the viewer's theme picks the logo and the server's custom CSS replaces it as it does on `/web/`. On a user page it is the logo file named in the web client's dark theme, read on every page load, and it hides when there is none.

## Reference

Generated from the code by `scripts/build-docs.mjs`. Edit the code, not this section.

<!-- reference:start -->

### `createSignIn`

<code>function createSignIn(options: SignInOptions): ScreenHandle</code>

The sign in screen: the page's icon and name, user and password, Remember me, Sign in, Quick Connect when the server has it on, and the server's login disclaimer. It looks the same on every page, in the page's own color or Stolon's accent. It signs in through Jellyfin's own API, never keeps the password past the request, and hands the result to onSignedIn with whether to remember it. As the web client's login page, it keeps a remembered sign-in where the web client keeps its own, so the viewer is signed in to the web client too, and keeps the Remember me choice for the web client's next start.

| Option | Type | What it does |
| :--- | :--- | :--- |
| `serverId` (required) | <code>string</code> | the server's id, which the answer must match (required) |
| `serverName` | <code>string &#124; null</code> | the server's name, kept with the sign in [optional] |
| `title` | <code>string</code> | the heading (default 'Sign in to' the server's name, or 'Please sign in' without one) |
| `message` | <code>string</code> | the sentence under it (default none) |
| `icon` | <code>string</code> | the address of the page's own icon (default the server's logo) |
| `color` | <code>string</code> | the color of the Sign in button, as a hex code (default the accent color) |
| `root` | <code>string</code> | the server root's address, for a page whose base address is another one (default the page's base address) |
| `client` | <code>string</code> | the client name Jellyfin shows in its devices list (default 'Jellyfin Web') |
| `version` | <code>string</code> | the client version (default '1.0') |
| `deviceId` | <code>string</code> | the page's own device id, so its sign-in stands apart from the web client's in this browser (default the web client's) |
| `keepSignIn` | <code>boolean</code> | false keeps nothing in the web client's storage and leaves out Remember me, for a page that keeps the sign-in itself (default true) |

| Handle member | Type |
| :--- | :--- |
| `element` | <code>HTMLElement</code> |
| `destroy` | <code>(): void</code> |

### `createUnauthorized`

<code>function createUnauthorized(options?: MessageScreenOptions): ScreenHandle</code>

The screen for a signed in viewer the page does not admit, such as a page for administrators or for selected people.

| Option | Type | What it does |
| :--- | :--- | :--- |
| `title` | <code>string</code> |  |
| `message` | <code>string</code> |  |
| `linkText` | <code>string</code> |  |
| `href` | <code>string</code> |  |

| Handle member | Type |
| :--- | :--- |
| `element` | <code>HTMLElement</code> |
| `destroy` | <code>(): void</code> |

### `createErrorScreen`

<code>function createErrorScreen(options?: MessageScreenOptions): ScreenHandle</code>

The screen for a page that could not load, such as when the server answers with an error.

| Option | Type | What it does |
| :--- | :--- | :--- |
| `title` | <code>string</code> |  |
| `message` | <code>string</code> |  |
| `linkText` | <code>string</code> |  |
| `href` | <code>string</code> |  |

| Handle member | Type |
| :--- | :--- |
| `element` | <code>HTMLElement</code> |
| `destroy` | <code>(): void</code> |

### `createNotFound`

<code>function createNotFound(options?: MessageScreenOptions): ScreenHandle</code>

The screen for an address or an item that does not exist.

| Option | Type | What it does |
| :--- | :--- | :--- |
| `title` | <code>string</code> |  |
| `message` | <code>string</code> |  |
| `linkText` | <code>string</code> |  |
| `href` | <code>string</code> |  |

| Handle member | Type |
| :--- | :--- |
| `element` | <code>HTMLElement</code> |
| `destroy` | <code>(): void</code> |

### `returnHomeSoon`

<code>function returnHomeSoon(href?: string, seconds?: number): ReturnType&lt;typeof setTimeout&gt;</code>

Goes to an address a few seconds from now, such as Jellyfin's home after a not found screen.

### `showScreen`

<code>function showScreen(screen: ScreenHandle): void</code>

Puts a screen in the page's gate, in place of anything there, and shows the gate, such as a status page's script that finds the page is gone and shows createNotFound().

| Option | Type | What it does |
| :--- | :--- | :--- |
| `element` (required) | <code>HTMLElement</code> |  |
| `destroy` (required) | <code>(): void</code> |  |

| Type | What it is |
| :--- | :--- |
| `SignInResult` | What Jellyfin answers to a sign in: the user, their token, and the server they signed in to. |

| Class | What it looks like |
| :--- | :--- |
| `stolon-screen` | A screen in place of a page's content, sign in, unauthorized, or not found: the server's mark, a heading, a sentence, and its body in a narrow centered column |
| `stolon-screen-logo` | The server's logo at the top of a screen. In the web client frame the web client's own logo element, whose image its theme and custom CSS set, centered over the heading. In the user page frame the logo file from the web client's theme, hidden when there is none |
| `stolon-screen-title` | A screen's heading and its sentence |
| `stolon-screen-body` | A screen's form and buttons, a field gap apart and as wide as the column |
| `stolon-sign-in` | The sign in screen: the page's icon and name over the form, from the left, in the middle of the page. Its button takes the page's own color, set as --stolon-custom, or the accent |
| `stolon-sign-in-field` | A field of the sign in screen, its label over a filled box |
| `stolon-sign-in-remember` | Remember me under the password, its box and text on one line |
| `stolon-screen-warning` | A warning before signing in, such as on a connection that is not secure, and a sign in error, both in their status colors |
| `stolon-sign-in-quick-connect` | Quick Connect: the code to enter on a signed in device, large and spaced so it reads at a glance |
| `stolon-sign-in-disclaimer` | The server's login disclaimer, under the form |

<!-- reference:end -->

## Example

<iframe class="stolon-preview" src="../../../assets/previews/page-screens.html" title="Page Screens example" loading="lazy"></iframe>

## Example Code

```html
--8<-- "page-screens.html"
```
