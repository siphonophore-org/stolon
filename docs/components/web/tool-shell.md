# Tool Shell

The outer layout of a page that holds several tools. A wide shell lists the tools in a sidebar beside the current tool's heading and content. A narrow shell drops the sidebar and turns the heading into a title menu that lists every tool.

## Decision

| When | Use |
| :--- | :--- |
| A plugin's tools, swapped in place on one page | [Tool App](tool-app.md), which builds the shell |
| A page that lays out its own tools | Tool Shell |
| Switching tools in place, without leaving the page | `onSelect` with `event.preventDefault()` |
| Sections inside one tool | [Sub Tabs](sub-tabs.md) or [Tabs](tabs.md), inside the shell's `content` |
| An overview of every tool | A [Status Card](status-card.md) grid in the shell's `content` |

## Usage

```js
import { createToolShell } from './configurationpage?name=myplugin_stolon.js';

var shell = createToolShell({
    tools: [
        { key: 'dashboard', name: 'Dashboard', icon: 'dashboard', href: '#/configurationpage?name=myplugin' },
        { key: 'vpn', name: 'VPN', icon: 'vpn_lock', href: '#/configurationpage?name=myplugin_vpn', badge: { label: '2', color: 'orange' } },
        { key: 'storage', name: 'Storage', icon: 'storage', href: '#/configurationpage?name=myplugin_storage' }
    ],
    current: 'vpn'
});
view.querySelector('#page').appendChild(shell.element);
shell.content.appendChild(vpnPage);
```

Classes: `stolon-tool-shell`, with the parts `stolon-tool-shell-nav`, `stolon-tool-shell-list`, `stolon-tool-shell-entry`, `stolon-tool-shell-item`, `stolon-tool-shell-main`, `stolon-tool-shell-head`, `stolon-tool-shell-title`, `stolon-tool-shell-switcher`, and `stolon-tool-shell-content`, and the modifier `stolon-compact`. The handle is `{ element, content, getCurrent, setCurrent, setTools, destroy }`.

## States and Modifiers

* A tool is `{ key, name, icon, href, badge }`. A tool with an `href` is a link, so each tool keeps its own address and the back button works. A tool with no `href` is a button.
* `onSelect(key, tool, event)` runs when a tool is chosen in the sidebar or the menu, after the shell marks it current. A link follows its `href` unless `onSelect` calls `event.preventDefault()`. A click with Ctrl, Cmd, or Shift, or a middle click, opens the link as the browser does.
* `badge` is text or `{ label, color }` after the name, gray unless it names a color, in the sidebar and the menu.
* `title` sets the heading, which is the current tool's name by default. `setCurrent(key, title)` marks another tool and sets the heading to the title or the tool's name. `setTools(tools, current)` replaces the tools.
* The sidebar stays in view under Jellyfin's top bar while the page scrolls. It is no taller than the window below the bar, and a list that does not fit scrolls on its own, keeping the current tool in view. The shell measures the top bar when it fits and on a resize, and sets `--stolon-tool-shell-top` to how far down it reaches. On a compact shell the heading with its title menu stays in view under the bar instead.
* The shell turns compact by its own width, when the sidebar and 480 pixels of content no longer fit side by side. It carries `stolon-compact`, the sidebar hides, and the heading becomes the title menu, a button such as "VPN" with a dropdown chevron. The heading stays for a screen reader.
* `name` shows beside the fold button, such as the plugin's name. `foldable` puts a button atop the sidebar that folds it to its icons, with each name on hover, and back. `onFold(folded)` runs when it is used, and `setFolded` sets it from code.
* The sidebar is a `nav` landmark named by `label`, "Tools" by default. The current entry carries `aria-current="page"` and the shared selection look.
* The title menu is an [Overflow Menu](overflow-menu.md) with `text`. It opens on the current tool, the arrow keys move through the list, Home and End jump, and Escape closes it and returns focus to the button.

## Gotchas

* The shell draws no back link. The browser's own back button returns to the tool before.
* The sidebar sticks rather than being fixed in place. Jellyfin moves each page between wrapper boxes as it opens, so a fixed sidebar would jump on every tool change, while a sticky one stays in the page's flow. An ancestor with its own scrolling or hidden overflow stops it sticking, so on a page with a tool shell Jellyfin's content box, `div[data-role="content"]`, clips its overflow rather than hiding it.

## Reference

Generated from the code by `scripts/build-docs.mjs`. Edit the code, not this section.

<!-- reference:start -->

### `createToolShell`

<code>function createToolShell(options?: ToolShellOptions): ToolShellHandle</code>

The outer layout of a page that holds several tools. A wide shell lists the tools in a sidebar beside the content. A narrow shell, by its own width, drops the sidebar and turns the heading into a title menu that lists every tool.

| Option | Type | What it does |
| :--- | :--- | :--- |
| `tools` | <code>ToolShellTool[]</code> | array of { key, name, icon, href, badge }, where href is the tool's own address and badge is text or { label, color } [optional] |
| `current` | <code>string</code> | key of the tool shown, highlighted in the sidebar and the menu [optional] |
| `title` | <code>string</code> | heading over the content (default the current tool's name) |
| `label` | <code>string</code> | aria-label of the sidebar and the menu (default 'Tools') |
| `foldable` | <code>boolean</code> | true to put a button atop the sidebar that folds it to its icons and back [optional] |
| `folded` | <code>boolean</code> | true to start folded [optional] |
| `name` | <code>string</code> | name shown beside the fold button, such as the plugin's, hidden while folded [optional] |
| `onSelect` | <code>(key: string, tool: ToolShellTool, event: MouseEvent): void</code> | function(key, tool, event) called when a tool is chosen. A tool with an href follows it unless onSelect calls event.preventDefault() [optional] |
| `onFold` | <code>(folded: boolean): void</code> | function(folded) called when the sidebar is folded or unfolded by its button [optional] |

| Handle member | Type |
| :--- | :--- |
| `content` | <code>HTMLElement</code> |
| `getCurrent` | <code>(): string &#124; null</code> |
| `setCurrent` | <code>(key: string, title?: string): void</code> |
| `setTools` | <code>(next: ToolShellTool[], current?: string): void</code> |
| `isFolded` | <code>(): boolean</code> |
| `setFolded` | <code>(folded: boolean): void</code> |
| `destroy` | <code>(): void</code> |

| Type | What it is |
| :--- | :--- |
| `ToolShellTool` | One tool in a tool shell. href is the tool's own address, and badge is text or { label, color } after its name. |

| Class | What it looks like |
| :--- | :--- |
| `stolon-tool-shell` | Page of several tools, a sidebar of tools beside the current tool's heading and content, built by createToolShell |
| `stolon-tool-shell-nav` | Sidebar that lists every tool, five large controls wide, its top in line with the tool's heading. It stays in view under Jellyfin's top bar while the page scrolls, and a list taller than the window scrolls on its own |
| `stolon-tool-shell-item.stolon-menu-item` | One tool in the sidebar, a menu item one large control tall with its icon, name, and badge, the current one in the shared selection look |
| `stolon-tool-shell-main` | The current tool's heading and content, which take the width beside the sidebar |
| `stolon-tool-shell-title` | Heading over a tool's content in the page heading size, cut with an ellipsis |
| `stolon-tool-shell-switcher` | Title menu button that lists every tool, shown in place of the sidebar on a narrow shell, its text in line with the content's edge |
| `stolon-tool-shell-fold.stolon-menu-item` | Button atop the sidebar that folds it to its icons and back, drawn as a sidebar entry so its icon lines up with theirs |
| `stolon-tool-shell-name` | The plugin's name beside the fold button, in capitals in the weight of a heading |
| `stolon-tool-shell.stolon-folded` | A folded sidebar, one large control wide, each entry a square with its icon centered and its name on hover |
| `stolon-tool-shell.stolon-compact` | On a narrow shell the heading with its title menu stays in view under Jellyfin's top bar in place of the sidebar |

<!-- reference:end -->

## Example

<iframe class="stolon-preview" src="../../../assets/previews/tool-shell.html" title="Tool Shell example" loading="lazy"></iframe>

## Example Code

```html
--8<-- "tool-shell.html"
```
