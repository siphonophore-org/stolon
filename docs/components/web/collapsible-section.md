# Collapsible Section

A section whose header toggles a body. The header is a native button. Its header can also hold an icon tile, a subtitle, and an aside, and with `collapsible: false` it is a fixed panel that is always open.

## Decision

| When | Use |
| :--- | :--- |
| Optional or long groups of settings | Collapsible Section |
| A framed panel with a rich header, such as one card per library mapping with its route and its mode | `collapsible: false` |
| Content that must stay visible | [Section](section.md) |

## Usage

```html
<div class="stolon-collapsible-section">
    <button type="button" class="stolon-collapsible-header stolon-collapsed" aria-expanded="false" data-target="advancedBody">
        <span class="stolon-collapsible-title">Advanced</span>
        <span class="stolon-collapsible-icon"></span>
    </button>
    <div id="advancedBody" class="stolon-collapsible-content stolon-collapsed">
        <div class="inputContainer"><label for="txtName">Name</label><input is="emby-input" type="text" id="txtName" /></div>
        <div class="stolon-collapsible-actions">
            <button is="emby-button" type="button" class="raised stolon-button stolon-primary stolon-small"><span>Save</span></button>
        </div>
    </div>
</div>
```

```js
import { initCollapsibles } from './configurationpage?name=myplugin_stolon.js';
initCollapsibles(view); // safe to call again after you add more sections
```

Or build one in code, with an optional badge in its header:

```js
import { createCollapsibleSection } from './configurationpage?name=myplugin_stolon.js';

var section = createCollapsibleSection({
    title: 'Certificate',
    badge: { label: 'Expires Soon', color: 'orange' },
    content: '<p>The certificate expires in 9 days.</p>',
    collapsed: true
});
view.querySelector('#host').appendChild(section.element);
section.setBadge({ label: 'Renewed', color: 'green' });
```

The handle is `{ element, header, content, getValue, setValue, setTitle, setBadge, setSubtitle, setAside, setIconColor, destroy }`, where `getValue` is whether it is open.

A header with slots, as a fixed panel:

```js
var route = document.createElement('span');
route.textContent = 'Main Server Movies to Movies';
var mode = document.createElement('span');
mode.className = 'stolon-badge gray';
mode.textContent = 'Copy';

var card = createCollapsibleSection({
    title: 'Movies',
    icon: 'video_library',
    subtitle: route,
    aside: mode,
    collapsible: false,
    content: fieldsNode
});
card.setSubtitle('Main Server Shows to Shows');
```

A tile that follows a feature's switch, green while it is on and gray while it is off, in markup or built:

```js
import { bindTileToSwitch, setCollapsibleTile } from './configurationpage?name=myplugin_stolon.js';

var tile = bindTileToSwitch(view.querySelector('#syncSection'), view.querySelector('#chkSyncEnabled'));
shared.setChecked('chkSyncEnabled', config.SyncEnabled);
tile.refresh();
setCollapsibleTile(view.querySelector('#cacheSection'), 'red');
```

The same panel written by hand. A fixed header is a `div`, and `initCollapsibles` leaves it alone:

```html
<div class="stolon-collapsible-section stolon-fixed stolon-panel">
    <div class="stolon-collapsible-header">
        <span class="stolon-collapsible-tile" aria-hidden="true"><span class="material-icons">video_library</span></span>
        <span class="stolon-collapsible-heading">
            <span class="stolon-collapsible-title" title="Movies">Movies</span>
            <span class="stolon-collapsible-subtitle">Main Server to This Server</span>
        </span>
        <span class="stolon-collapsible-aside"><span class="stolon-badge stolon-gray">Copy</span></span>
    </div>
    <div class="stolon-collapsible-content">Fields go here.</div>
</div>
```

A collapsible header with an aside written by hand. A button cannot hold a control, so the header button, the aside, and the chevron sit side by side in a `stolon-collapsible-bar`, and `initCollapsibles` makes a click on the bar outside the aside toggle it:

```html
<div class="stolon-collapsible-section">
    <div class="stolon-collapsible-bar">
        <button type="button" class="stolon-collapsible-header" data-target="relayBody">
            <span class="stolon-collapsible-heading"><span class="stolon-collapsible-title">Relay</span></span>
        </button>
        <span class="stolon-collapsible-aside"><button is="emby-button" type="button" class="raised stolon-button stolon-small"><span>Test</span></button></span>
        <span class="stolon-collapsible-icon"></span>
    </div>
    <div id="relayBody" class="stolon-collapsible-content">Fields go here.</div>
</div>
```

Also on the bag as `shared.initCollapsibles()`. Classes: `stolon-collapsible-section`, `stolon-collapsible-header`, `stolon-collapsible-title`, `stolon-collapsible-badge`, `stolon-collapsible-icon`, `stolon-collapsible-content`, `stolon-collapsible-actions`, `stolon-collapsible-tile`, `stolon-collapsible-heading`, `stolon-collapsible-subtitle`, `stolon-collapsible-aside`, `stolon-collapsible-bar`, and the `stolon-fixed`, `stolon-compact`, `stolon-has-tile`, and `stolon-icon-aside` modifiers.

## States and Modifiers

* Start collapsed by putting `collapsed` on both the header and the content.
* `initCollapsibles` binds each header once, sets `aria-controls` from `data-target`, and keeps `aria-expanded` in step.
* The icon is replaced by the web client's `expand_more` Material icon, whatever glyph the markup holds.
* A click opens or closes the content to match the header, so the two never drift apart.
* `stolon-collapsible-icon` turns with `aria-expanded` on any control that holds it, so the [Sortable Card List](sortable-card-list.md) head shares the same chevron.
* Enter and Space toggle it because the header is a button. The state is not stored.
* A built section calls `onToggle(open)` when its header opens or closes it, and `className` adds classes to the section.
* `stolon-collapsible-actions` is a footer row inside a body, with a rule above it. Its buttons and any `stolon-status-text` sit centered on one line. `flush` drops the rule and the space above it, for a row that follows its fields directly.
* A header can show a badge or a status dot between its title and its chevron. `setCollapsibleBadge(header, { label, color, dot })` adds or replaces it on any header, built or bound, and `null` removes it. `color` is a status color name, a hex code, or a [Badge](badge.md) state name, and `dot: true` draws a [Status Dot](status-dot.md) named by `label`. In markup, put `stolon-collapsible-badge` on a `stolon-badge` before the icon.
* `icon` draws a Material icon in a rounded tile before the title, the size of a large avatar, on the accent wash. `iconColor` is a status color name or a hex code.
* `setCollapsibleTile(target, color)` colors the tile later, on a section in markup or a built one, found from the section, its header, or the tile. No color gives the accent back. A built section's `setIconColor(color)` does the same.
* `bindTileToSwitch(section, input, { on, off })` colors the tile `on` (default green) while the checkbox is checked and `off` (default gray) while it is not, and follows each `change`. Its handle is `{ refresh, destroy }`.
* `subtitle` is a dimmed line under the title, as text that ends in an ellipsis with its tooltip, or a node such as a From and To route. `setSubtitle` replaces it, and `null` removes it.
* `aside` is a node at the right of the header, such as a badge, a button, or a toggle, centered on the header's line. `setAside` replaces it, and `null` empties it. A collapsible header with an aside sits in a `stolon-collapsible-bar` with the chevron beside it, so a control in the aside never sits inside the header button, and a click on the aside never toggles the section.
* With any slot the title sits in `stolon-collapsible-heading` and ends in an ellipsis with its full text in its tooltip. A section with no slot keeps the plain markup above.
* A section with an aside narrower than 480 pixels, by its own width, takes `stolon-compact` and puts the aside on its own line under the title, so the title is never squeezed. The heading keeps its own width, so the aside drops to its own line rather than covering the title. Hand written markup can add `stolon-compact` itself.
* An aside of icons alone, such as a Refresh icon button, takes `stolon-icon-aside` on the section and stays beside the title at every width, since it never squeezes the title. The title ends in an ellipsis instead. Hand written markup can add `stolon-icon-aside` itself.
* `collapsible: false` draws a fixed panel: the section takes `stolon-fixed` and `stolon-panel`, so it is framed on the panel surface, the header is a `div` with no chevron, it is always open, `setValue` does nothing, and `onToggle` never runs. `stolon-panel` on a collapsible section, through `className`, frames it the same way.
* `stolon-flow` on `stolon-collapsible-content` lays the open section out as a [stack](utility-classes.md), one column of blocks a wide gap apart with their own margins zeroed. Add it in markup, or through the handle with `section.content.classList.add('stolon-flow')`. A closed section stays hidden. `stolon-divided` with it draws a line between its blocks, for groups of settings.
* A section inside another section's body is indented under it, so it reads as part of that section. A `stolon-panel` keeps the full width, and a section in a [`stolon-indent`](indent.md) group takes no more indent.
* `numbered` on each section of a run numbers their titles 1, 2, 3 in order, for a form split into ordered steps. The number comes from a CSS counter, so markup holds no numbers, and a numbered title keeps the case it is written in. Sections that share a parent count as one run.

## Gotchas

* Use `type="button"`, or the header submits a surrounding form.
* Setting `checked` in code fires no `change`, so call `refresh()` on a `bindTileToSwitch` handle after loading the config.
* The content is found inside the `view` you pass, so a section in a body level dialog is not found by a page level call.
* The title shows exactly as written, so a name such as `yt-dlp` keeps its case. Write a title in Title Case.

## Reference

Generated from the code by `scripts/build-docs.mjs`. Edit the code, not this section.

<!-- reference:start -->

### `initCollapsibles`

<code>function initCollapsibles(view: ParentNode): void</code>

Binds every collapsible header in the view so a click toggles its target, once per header. The arrow becomes the web client expand_more icon, and the header gets aria-controls and aria-expanded.

### `setCollapsibleBadge`

<code>function setCollapsibleBadge(header: Element, badge: CollapsibleBadge &#124; null &#124; undefined): void</code>

Shows a badge, or a status dot, in a collapsible header between its title and its chevron, replacing any it already shows. Null removes it.

### `setCollapsibleTile`

<code>function setCollapsibleTile(target: Element, color?: string &#124; null): HTMLElement &#124; null</code>

Colors the icon tile of a collapsible section, in markup or built by createCollapsibleSection. No color gives the accent.

### `bindTileToSwitch`

<code>function bindTileToSwitch(section: Element, input: HTMLInputElement, colors?: TileSwitchColors &#124; null): TileSwitchHandle</code>

Colors a collapsible section's tile by a checkbox and follows the checkbox as it changes, such as green while a feature's switch is on and gray while it is off. Setting checked in code fires no change, so call refresh after it.

| Handle member | Type |
| :--- | :--- |
| `refresh` | <code>(): void</code> |
| `destroy` | <code>(): void</code> |

### `createCollapsibleSection`

<code>function createCollapsibleSection(options?: CollapsibleSectionOptions): CollapsibleSectionHandle</code>

Builds a collapsible section, the same markup initCollapsibles binds, with an optional badge in its header. The header also takes a Material icon in a rounded tile, a dimmed subtitle under the title, and an aside on the right, such as a badge, a button, or a toggle. With collapsible false it is a fixed panel, always open, whose header is a plain heading.

| Option | Type | What it does |
| :--- | :--- | :--- |
| `title` | <code>string</code> | the header title [optional] |
| `badge` | <code>CollapsibleBadge &#124; null</code> | { label, color, dot } shown in the header, as setCollapsibleBadge takes it [optional] |
| `content` | <code>string &#124; Node</code> | HTML or a node for the body [optional] |
| `collapsed` | <code>boolean</code> | true starts it closed (default false) |
| `numbered` | <code>boolean</code> | true numbers it within a run of numbered sections (default false) |
| `className` | <code>string</code> | classes added to the section [optional] |
| `icon` | <code>string</code> | a Material icon shown in a rounded tile before the title [optional] |
| `iconColor` | <code>string</code> | the tile's status color name or hex code (default the accent) [optional] |
| `subtitle` | <code>string &#124; Node &#124; null</code> | a dimmed line under the title, as text or a node such as a route [optional] |
| `aside` | <code>Node &#124; null</code> | a node at the right of the header, such as a badge, a button, or a toggle, that goes under the title when the section is narrow. An aside of icons alone, such as a Refresh icon button, stays beside the title [optional] |
| `collapsible` | <code>boolean</code> | false draws a fixed panel, framed, always open, with no chevron and a header that is not a button (default true) |
| `onToggle` | <code>(open: boolean): void</code> | function(open) called when the header opens or closes it [optional] |

| Handle member | Type |
| :--- | :--- |
| `element` | <code>HTMLDivElement</code> |
| `header` | <code>HTMLButtonElement</code> |
| `content` | <code>HTMLDivElement</code> |
| `getValue` | <code>(): boolean</code> |
| `setValue` | <code>(open: boolean): void</code> |
| `setTitle` | <code>(text: string): void</code> |
| `setBadge` | <code>(badge: CollapsibleBadge &#124; null): void</code> |
| `setSubtitle` | <code>(subtitle: string &#124; Node &#124; null): void</code> |
| `setAside` | <code>(aside: Node &#124; null): void</code> |
| `setIconColor` | <code>(color: string &#124; null): void</code> |
| `destroy` | <code>(): void</code> |

| Type | What it is |
| :--- | :--- |
| `CollapsibleBadge` | A badge or status dot in a collapsible header. color is a status color name, a hex code, or a badge state name, and dot draws a dot named by label. |
| `TileSwitchColors` | The tile colors bindTileToSwitch paints, while the switch is on and while it is off. |

| Class | What it looks like |
| :--- | :--- |
| `stolon-collapsible-section` | Flat collapsible section so its fields align with the rest of the form |
| `stolon-collapsible-header` | Clickable header row that toggles the section, flush with the form left edge |
| `stolon-collapsible-title` | Header title, shown as written, that takes the free width |
| `stolon-collapsible-badge` | A badge or status dot in the header, between the title and the chevron, that keeps its own size |
| `stolon-collapsible-icon` | The expand_more chevron, down while collapsed and turned up while open, as Jellyfin's expanders turn. Any control with aria-expanded that holds it turns it too, such as a card head |
| `stolon-collapsible-content` | Section body, flush left, hidden when collapsed |
| `stolon-collapsible-actions` | Footer action row inside a section, with a divider above, its buttons and status text centered on one line |
| `stolon-collapsible-actions.stolon-flush` | A footer action row with no divider or space above it, for a row that follows its fields directly |
| `stolon-collapsible-section.stolon-numbered` | A section in a numbered run, whose title starts with a round number counted from the sections before it |
| `stolon-collapsible-tile` | A Material icon in a rounded tile before the title, the size of an avatar, in the accent or a status color or hex code |
| `stolon-collapsible-heading` | The title and its subtitle stacked in the free width, the title ending in an ellipsis with the full text in its tooltip |
| `stolon-collapsible-subtitle` | A dimmed line under the title, as text that ends in an ellipsis or a node such as a route |
| `stolon-collapsible-aside` | A node at the right of the header, such as a badge, a button, or a toggle, centered on the header's line |
| `stolon-collapsible-bar` | The row of a collapsible header that has an aside: the header button, the aside beside it, and the chevron, since a button cannot hold a control |
| `stolon-collapsible-section.stolon-compact` | A narrow section, chosen by its own width, puts its aside on a line of its own under the title |
| `stolon-collapsible-section.stolon-icon-aside` | A section whose aside is icons alone, such as a Refresh icon button, keeps it beside the title at every width, set by createCollapsibleSection |
| `stolon-collapsible-section.stolon-fixed` | A fixed panel, always open, whose header is a plain heading with no chevron |
| `stolon-collapsible-section.stolon-panel` | A section on the panel surface, its header and body inset by the panel's padding, collapsible or fixed |

<!-- reference:end -->

## Example

<iframe class="stolon-preview" src="../../../assets/previews/collapsible-section.html" title="Collapsible Section example" loading="lazy"></iframe>

## Example Code

```html
--8<-- "collapsible-section.html"
```
