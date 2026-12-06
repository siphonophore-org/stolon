# Translations

How Stolon's own words reach a person in their language, and how the translations build that every plugin runs works. Every word a person reads, on a page, in a refusal, or in an activity entry, comes through translations. Only the server log stays in English, per [logging.md](logging.md#messages). The public reference for plugin authors is [Translations](../docs/Translations.md).

## Where the Strings Live

| Strings | Where |
| :--- | :--- |
| Stolon's own strings | `strings/en-us.json`, in US English and sentence case. Every key starts with `Stolon.`, such as `Stolon.LoadAll`. |
| The Jellyfin strings Stolon uses | `strings/jellyfin.json`. Its `strings` array lists each key, with an optional `source` and `case`, and its `textMatches` lists the `Stolon.` keys whose English may match a Jellyfin string. |
| The same words in the bundle | `BASE_TEXT` in `src/js/lib/stolon-text.ts`, the US English each component shows when no translations are loaded. |
| Jellyfin's strings | `dist/jellyfin/`, fetched by `scripts/fetch-jellyfin-strings.mjs` at the tags in `jellyfin.json`, and packed under `jellyfin/`. See [release.md](release.md#move-to-another-jellyfin-release). |
| The build | `build/Siphonophore.Stolon.Translations.targets`, which runs the `StolonBuildTranslations` task from `tasks/`. |
| C# at runtime | `StolonTranslations` in `src/StolonTranslations.cs`. |
| JS at runtime | `loadTranslations` and `createTranslations` in `src/js/translations.ts`, and `stolonText` in `src/js/lib/stolon-text.ts`. |
| The test strings | `Siphonophore.Stolon.Tests/Fixtures/Translations/`, with `en-us`, `de`, `pt`, and `pt-br`, embedded the way the build embeds them in a plugin. |

## How a Plugin Build Uses Them

`StolonBuildTranslations` runs in every plugin's build, before `PrepareResources` and `CoreCompile`.

1. It reads the plugin's `Localization/*.json`, its `JellyfinString` and `JellyfinTextMatch` items, its `Localization/casing.json`, and Stolon's `strings/`.
2. It checks the plugin's strings against the Jellyfin strings in the package, and reports each problem as a `STOL` error or warning with its file and line. Stolon's own strings are checked in Stolon's tests instead, by `StolonStrings_FollowThePluginRules`.
3. It embeds one `Stolon.Translations.<language>.json` per language, with the declared Jellyfin strings, Stolon's own strings, and the plugin's own strings together.
4. It embeds the casing list as `Stolon.Casing.json`, Stolon's defaults and the plugin's words together.
5. It compiles the `TranslationKeys` class when the plugin has strings of its own.

Stolon's own strings reach every plugin, even one with no strings of its own. A Jellyfin key that Stolon and the plugin both declare is built in once, from the plugin's `Source`, in the plugin's `Case`, or else in Stolon's. Where MSBuild cannot run the task, a plugin with no strings of its own builds without Stolon's strings, and Stolon's text shows in US English.

## How a Component Gets Its Words

* A component reads each default label with `stolonText(key)` while it draws. It takes the key from the page's current translations, the handle `loadTranslations` gave last, else the US English in `BASE_TEXT`. So a plugin loads its translations before it builds a component.
* A value fills `{0}`, `{1}` through `formatText`. A label the caller passes fills a named placeholder, such as `{value}` in `Stolon.AllOf`, through `fillLabel`, which writes it in sentence case for its place.
* A count takes two keys, one for exactly one and one for any other count, such as `Stolon.ReturningHomeOne` and `Stolon.ReturningHomeMany`. A component picks one with `count === 1`, and a plugin page uses `t.plural(count, oneKey, manyKey)`, which puts the count in `{0}`.
* Every default label is an option the caller can replace, such as `cancelText` on the Confirm Dialog. See [style.md](style.md#default-labels).
* Marked markup takes its words from `t.apply(root)`, through `data-str`, `data-str-title`, `data-str-label`, and `data-str-placeholder`. A key with no string keeps the markup's own text.
* The shared bag's requests send the page's language in the `X-Jellyfin-Plugin-Language` header, from the current translations, else `currentLanguage()`, so the plugin's API can answer in it.

## How Stolon's C# Gets Its Words

* A helper writes a sentence for a person with `StolonTranslations.Text(key, english)`, such as a refusal from `SsrfGuard` or the button on a `StatusPage`. It reads the key in `StolonTranslations.CurrentLanguage`, else the English in the call. `Text` is internal.
* A plugin sets that language for a request with `StolonTranslations.UseLanguage(StolonTranslations.RequestLanguage(Request))`. Without it, Stolon's text is in US English.
* An activity entry is written in the server's language. `ActivitySummary` takes it as `language`, and an `ActivityOutcome` built with keys uses it. `ActivityText.SummaryName`, `Count`, and `WasOrWere` write English only, so a new entry never uses them. See [logging.md](logging.md#activity-log).
* A log line and an exception for a developer stay in English and need no key.

## How a Plugin Supplies or Replaces Words

* **Its own strings.** The plugin adds `Localization/en-us.json` and `JellyfinString` items, serves them with `StolonTranslations.Serve`, and loads them with `loadTranslations`, per [Translations](../docs/Translations.md).
* **A component's default.** The plugin passes the component's text option. Only that one place changes.
* **The case of a shared Jellyfin string.** The plugin declares the same key with its own `Case`, and its case wins in that plugin.
* **A `Stolon.` key.** A plugin never owns one. A plugin key that starts with `Stolon.` fails with `STOL021`.

## Add a String

1. Search Jellyfin's US English strings, `dist/jellyfin/web/en-us.json` and `dist/jellyfin/server/en-us.json`, for the words.
2. Found: add `{"key": "Key"}` to `strings/jellyfin.json`, with `"case": "sentence"` when Jellyfin writes it in title case, and add the key to `BASE_TEXT` with the English the build writes.
3. Not found: add `"Stolon.Key": "English"` to `strings/en-us.json` in sentence case, and to `BASE_TEXT` when a component shows it.
4. Use it.
    * A component: `stolonText('Stolon.Key')`, with the key written as a literal, so the test that every key is drawn sees it.
    * C#: `StolonTranslations.Text("Stolon.Key", "English")`, with the same English as `strings/en-us.json`.
5. Run the JS tests and `dotnet test`.
    * `translations.test.mjs` checks that `BASE_TEXT` matches `strings/en-us.json` and `strings/jellyfin.json`, that no string has a contraction, and that every key in `BASE_TEXT` is drawn by some component.
    * `StolonStrings_FollowThePluginRules` checks Stolon's own strings by every rule a plugin's strings follow.
    * `StolonText_InTheCodeMatchesTheShippedStrings` checks that every `Text` key in `src/*.cs` is in `strings/en-us.json`, with the same English.
6. Build a plugin against a local pack, per [testing.md](testing.md#consumer-build), and fix every `STOL` error and warning.

## Rules

* Use a Jellyfin string whenever Jellyfin has the words, since it arrives in every language Jellyfin has.
* One string, one key. Stolon's own strings follow every rule a plugin's do, so no English is said twice and none repeats a Jellyfin string's, unless its key is in `textMatches`.
* Never build a sentence from pieces, since word order differs by language. Put every value in a placeholder.
* A key says what the text is, such as `Stolon.LoadAll`, `Stolon.SsrfLoopback`, or `Stolon.WorldMap`.
* Every string follows the [writing rules](style.md#writing).

## Casing

Every string Stolon ships is in sentence case, as Jellyfin's are. See [style.md](style.md#casing).

* Stolon's defaults for the casing list are `TextCase.DefaultExceptions` in C# and `DEFAULT_CASING` in `src/js/lib/text-case.ts`. Change both together, since `TextCaseTests` checks the C# list and `Fixtures/casing-cases.json` runs the same cases in C# and JS.
* A Jellyfin string Stolon uses keeps Jellyfin's words. Add `"case": "sentence"` to its entry in `strings/jellyfin.json` when Jellyfin writes it in title case.
* Only English changes. A language other than English keeps Jellyfin's text.

## Add a Language

`strings/` holds only `en-us.json` for Stolon's own strings, so they show in US English in every other language. The Jellyfin strings Stolon declares come in every language Jellyfin has, with no file.

To translate Stolon's own strings, add `strings/<code>.json`, such as `strings/de.json`, with only keys `en-us.json` has. The build reads every language file in `strings/`, and a missing key falls back to the language's base and then to US English.

## Checklist

* [ ] No word a person reads is a literal in a component or a helper. Each comes from `stolonText` or `StolonTranslations.Text`.
* [ ] A Jellyfin string is used wherever Jellyfin has the words.
* [ ] Every new key is in `strings/en-us.json` or `strings/jellyfin.json`, and in `BASE_TEXT` when a component shows it.
* [ ] Every new default label can be replaced by an option.
* [ ] Every string is in sentence case and follows the writing rules.
* [ ] The JS tests and `dotnet test` pass, and a plugin builds against a local pack with no `STOL` error or warning.
