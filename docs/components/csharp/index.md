# C# Components

The C# helpers that `Siphonophore.Stolon` compiles into every plugin. These pages cover what each type is for, when to use it, how to wire it, and what can surprise you. The XML docs in the source are the reference for members and signatures, so your editor shows them as you type.

## What the Package Is

Stolon is a NuGet package of shared helpers for the Jellyfin plugins in this family. Every type lives in one namespace, `Siphonophore.Stolon`.

The package has no runtime assembly. It holds these files, and its targets file wires them into the plugin.

| Path in the package | What it holds | What the plugin build does with it |
| :--- | :--- | :--- |
| `src/*.cs` | The C# helpers | Compiles them into the plugin DLL |
| `assets/stolon.css` and `assets/stolon.js` | The bundled web components | Embeds them as `<RootNamespace>.Configuration.stolon.css` and `.js` |
| `assets/stolon.d.ts` | The typings of the JavaScript | Copies them to the plugin's `obj/` folder for the editor and never embeds them |
| `templates/*.html` | The HTML templates, such as `status.html` | Embeds each as `<RootNamespace>.Templates.<name>.html` |
| `build/Siphonophore.Stolon.targets` and `build/Siphonophore.Stolon.Translations.targets` | The build wiring | Runs in every build of the plugin |
| `build/BannedSymbols.txt` | The calls the guides rule out, such as `Thread.Sleep`, a blocking wait, and `new HttpClient()` | Hands it to `Microsoft.CodeAnalysis.BannedApiAnalyzers` when the plugin references it |
| `tasks/net10.0/Siphonophore.Stolon.Tasks.dll` | The translations task | Runs inside MSBuild to check and build the translations, and never reaches the plugin |
| `jellyfin/` | Jellyfin's strings, one file per language for the web client and the server, with their source and license | Takes the declared Jellyfin strings from it, and checks the local strings against it |
| `LICENSE` | The GNU General Public License v3.0 | Nothing |
| `README.md` | The package readme | Nothing |

Add one reference and nothing else ships. See [Using Stolon](../../Usage.md) for the steps.

* All public types are compiled into the plugin, used or not.
* The package declares no dependencies of its own. The plugin must reference `Jellyfin.Controller` and `Jellyfin.Model`, which bring the `MediaBrowser.*`, ASP.NET Core, and Data Protection types the sources compile against. Without them the build fails in the Stolon sources.
* The sources are compiled with the plugin's own analyzer settings, so a warning in a source file fails the plugin's build.
* `ActivityLogger.Current`, `PluginBase.Instance`, the `TemplateLoader` cache, and the `StableSecretProtection` provider cache are static state inside the plugin's own copy of the code. Two plugins never share them.
* The package version is the Jellyfin version Stolon targets, then a release count, such as `12.4.0`. See [Releasing](../../Releasing.md#versions).

In these pages, "plugin" means the consuming Jellyfin plugin, "task" means a Jellyfin scheduled task, and "entry" means one row of Jellyfin's activity log. The page and anchor for each type are listed below. For the web half of Stolon, see [Web Components](../web/index.md).

## Types

| Type | What it is for | Page |
| :--- | :--- | :--- |
| `ActivityLogger` | Writes entries to Jellyfin's activity log without ever throwing. | [Activity Log](activity-log.md#activitylogger) |
| `ActivityOutcome` | Defines one kind of summary entry. | [Activity Log](activity-log.md#activityoutcome) |
| `ActivitySummary` | Sums events into one activity entry per outcome. | [Activity Log](activity-log.md#activitysummary) |
| `ActivityTally` | Holds the counts an outcome's overview is built from. | [Activity Log](activity-log.md#activitytally) |
| `ActivityText` | Shared wording for counts, plurals, lists, and sentences. | [Activity Log](activity-log.md#activitytext) |
| `AddressKind` | What kind of network an IP address belongs to. | [Security and Secrets](security-and-secrets.md#addresskind) |
| `AtomicFile` | Replaces a file through a temp file so a reader never sees half of it. | [Files and Paths](files-and-paths.md#atomicfile) |
| `BackoffPolicy` | A stateless exponential pause for a repeatedly failing record. | [HTTP and Resilience](http-and-resilience.md#backoffpolicy) |
| `BackoffState` | The failure count and pause deadline a caller stores per record. | [HTTP and Resilience](http-and-resilience.md#backoffstate) |
| `StolonHttp` | Outbound HTTP that returns a status and body and does not throw. | [HTTP and Resilience](http-and-resilience.md#basehttp) |
| `StolonNotifier` | Sends one message to Discord, a webhook, Jellyfin, and web push, and previews each. | [Notifications](notifications.md#basenotifier) |
| `StolonPageScript` | The web push and casing helpers for a page that loads no bundle. | [Pages and Templates](pages-and-templates.md#basepagescript) |
| `StolonRetryHandler` | A handler that retries a read for a gateway error or a slow answer. | [HTTP and Resilience](http-and-resilience.md#baseretryhandler) |
| `StolonRetryOptions` | The attempts, waits, and timeout of a retry handler. | [HTTP and Resilience](http-and-resilience.md#baseretryoptions) |
| `StolonTranslations` | The plugin's strings in a language, with fallback, formatting, the endpoint answer, and the language of a request. | [Translations](translations.md#basetranslations) |
| `ByteSize` | Binary byte counts as `long` constants. | [Streams and Throttling](streams-and-throttling.md#bytesize) |
| `CancellationChecks` | Tells a timeout from a caller that gave up. | [HTTP and Resilience](http-and-resilience.md#cancellationchecks) |
| `CappedReadStream` | A read through stream that throws past a limit. | [Streams and Throttling](streams-and-throttling.md#cappedreadstream) |
| `CircuitBreaker` | Stops calls to a named service after repeated failures, for a cooldown. | [HTTP and Resilience](http-and-resilience.md#circuitbreaker) |
| `ConcurrentTaskRunner` | Runs a worker over items with bounded parallelism and progress. | [Plugin and Tasks](plugin-and-tasks.md#concurrenttaskrunner) |
| `DatabaseSchema` | Versions a SQLite database with a minimum reader and a backup. | [Data and Storage](data-and-storage.md#databaseschema) |
| `DiskSpace` | Reads the free space on the volume that holds a path. | [Files and Paths](files-and-paths.md#diskspace) |
| `ExpiringMap` | A bounded map that forgets each entry after a lifetime. | [Data and Storage](data-and-storage.md#expiringmap) |
| `FaviconResolver` | Finds the web client's favicon on disk. | [Pages and Templates](pages-and-templates.md#faviconresolver) |
| `FileNameSanitizer` | Makes a string a safe cross-platform file name. | [Files and Paths](files-and-paths.md#filenamesanitizer) |
| `FolderProbe` | Checks whether a folder can be written by trying it. | [Files and Paths](files-and-paths.md#folderprobe) |
| `FormatUtilities` | Formats byte counts and makes text safe for a log. | [Text and Formatting](text-and-formatting.md#formatutilities) |
| `HashUtilities` | Short SHA-256 fingerprints and the full SHA-256 hex of a string. | [Text and Formatting](text-and-formatting.md#hashutilities) |
| `HostedPage` | Serves a page at a root path of the server, in the user page frame or the web client shell, for anyone, signed in users, or administrators. | [Pages and Templates](pages-and-templates.md#hostedpage) |
| `HostedPageAccess` | Who may open a hosted page. | [Pages and Templates](pages-and-templates.md#hostedpageaccess) |
| `HostedPageContent` | What a hosted page serves, a template or an embedded fragment. | [Pages and Templates](pages-and-templates.md#hostedpagecontent) |
| `HostedPageFrame` | The frame a hosted page is drawn in, the user page, the web client shell, or the shell signed out. | [Pages and Templates](pages-and-templates.md#hostedpageframe) |
| `HttpResult` | The status and body that `StolonHttp` returns. | [HTTP and Resilience](http-and-resilience.md#httpresult) |
| `HttpRetry` | Names the statuses worth asking again and reads Retry-After. | [HTTP and Resilience](http-and-resilience.md#httpretry) |
| `INotifyHeldStore` | The plugin's store for Jellyfin messages that wait for a device. | [Notifications](notifications.md#inotifyheldstore) |
| `IpAddresses` | Names, masks, and reads IP addresses and networks. | [Security and Secrets](security-and-secrets.md#ipaddresses) |
| `ItemTitles` | Names a library item as Jellyfin does. | [Text and Formatting](text-and-formatting.md#itemtitles) |
| `IWebPushStore` | The plugin's store for the VAPID keys and web push subscriptions. | [Notifications](notifications.md#iwebpushstore) |
| `JsonFileStore` | A thread-safe atomic JSON file for one value. | [Data and Storage](data-and-storage.md#jsonfilestore) |
| `JsonNotifyHeldStore` | A ready made held message store in a JSON file, with a cap per user and an age limit. | [Notifications](notifications.md#jsonnotifyheldstore) |
| `JsonWebPushStore` | A ready made web push store, with the subscriptions in a JSON file and the VAPID keys made and kept through delegates. | [Notifications](notifications.md#jsonwebpushstore) |
| `KeptSecretConverter` | Writes a secret setting as the kept sentinel in any JSON but a server copy. | [Security and Secrets](security-and-secrets.md#keptsecretconverter) |
| `MeteredReadStream` | A read through stream that charges every byte to a meter and throws once it refuses. | [Streams and Throttling](streams-and-throttling.md#meteredreadstream) |
| `NotifyChannel` | The kind of place a destination is. | [Notifications](notifications.md#notifychannel) |
| `NotifyDestination` | One place messages go, with its secrets encrypted at rest. | [Notifications](notifications.md#notifydestination) |
| `NotifyField` | One name and value a message carries. | [Notifications](notifications.md#notifyfield) |
| `NotifyHeldMessage` | A Jellyfin message held until a device is online. | [Notifications](notifications.md#notifyheldmessage) |
| `NotifyHeldWatcher` | Shows held messages once a device comes online. | [Notifications](notifications.md#notifyheldwatcher) |
| `NotifyMessage` | One update, written once for every channel. | [Notifications](notifications.md#notifymessage) |
| `NotifyPreview` | What a destination would get, without sending. | [Notifications](notifications.md#notifypreview) |
| `NotifyResult` | What sending to one destination did. | [Notifications](notifications.md#notifyresult) |
| `NotifyTemplate` | Placeholders, custom bodies, headers, and escaping for notifications. | [Notifications](notifications.md#notifytemplate) |
| `OwnerOnly` | Keeps a folder private to the server's account on every OS. | [Files and Paths](files-and-paths.md#owneronly) |
| `PagedQuery` | The skip, take, search, and filter a list endpoint receives. | [Data and Storage](data-and-storage.md#pagedquery) |
| `PagedResult` | One page of results with the count and page metadata. | [Data and Storage](data-and-storage.md#pagedresult) |
| `PagedResultExtensions` | `ToPagedResult` for an already filtered collection. | [Data and Storage](data-and-storage.md#pagedresultextensions) |
| `PathContainment` | Whether a folder is, or is inside, one of some folders. | [Files and Paths](files-and-paths.md#pathcontainment) |
| `PerRunLookup` | Remembers a lookup's answer for each key until a run clears it. | [Data and Storage](data-and-storage.md#perrunlookup) |
| `PluginBase` | The plugin base class with locked configuration and shared pages. | [Plugin and Tasks](plugin-and-tasks.md#pluginbase) |
| `PluginScheduledTask` | A scheduled task base with defaults and trigger helpers. | [Plugin and Tasks](plugin-and-tasks.md#pluginscheduledtask) |
| `ProcessRunOptions` | The limits of one program run. | [Plugin and Tasks](plugin-and-tasks.md#processrunoptions) |
| `ProcessRunResult` | How a program run ended. | [Plugin and Tasks](plugin-and-tasks.md#processrunresult) |
| `ProcessRunner` | Runs a program within a time limit and an output limit. | [Plugin and Tasks](plugin-and-tasks.md#processrunner) |
| `ProgressReportingStream` | A write through stream that reports a download's progress in whole percent steps. | [Streams and Throttling](streams-and-throttling.md#progressreportingstream) |
| `ProtectedJsonFileStore` | A JSON file for one value, encrypted and owner only, for secrets. | [Data and Storage](data-and-storage.md#protectedjsonfilestore) |
| `PublicPage` | Hardening headers and the favicon for standalone pages. | [Pages and Templates](pages-and-templates.md#publicpage) |
| `RateUtilities` | Converts Mbps and older units to bytes per second. | [Streams and Throttling](streams-and-throttling.md#rateutilities) |
| `RedirectRefusingHandler` | A handler that refuses a redirect and names the address it pointed to. | [HTTP and Resilience](http-and-resilience.md#redirectrefusinghandler) |
| `RetryPolicy` | Exponential backoff retry for transient exceptions. | [HTTP and Resilience](http-and-resilience.md#retrypolicy) |
| `ScaledProgress` | Maps a step's progress onto its share of a whole, in order. | [Plugin and Tasks](plugin-and-tasks.md#scaledprogress) |
| `SchemaAction` | What opening a database did or what the caller must do next. | [Data and Storage](data-and-storage.md#schemaaction) |
| `SecretCompare` | Constant time secret comparison and random tokens. | [Security and Secrets](security-and-secrets.md#secretcompare) |
| `SecretJson` | The JSON options of a server copy, and a whole copy made through them. | [Security and Secrets](security-and-secrets.md#secretjson) |
| `SecretProtector` | Encrypts plugin secrets at rest with Data Protection. | [Security and Secrets](security-and-secrets.md#secretprotector) |
| `ServiceCollectionExtensions` | DI registration for the activity logger, the secret protector, and the notifier. | [Plugin and Tasks](plugin-and-tasks.md#servicecollectionextensions) |
| `SingleFlight` | Shares one running piece of work per key. | [HTTP and Resilience](http-and-resilience.md#singleflight) |
| `SlidingWindowLimiter` | Limits how often each caller may do something. | [HTTP and Resilience](http-and-resilience.md#slidingwindowlimiter) |
| `SpeedBucket` | A bytes per second rate that several streams share. | [Streams and Throttling](streams-and-throttling.md#speedbucket) |
| `SqliteConnections` | Opens SQLite connections, and replaces a database that cannot be used. | [Data and Storage](data-and-storage.md#sqliteconnections) |
| `SsrfGuard` | Refuses private, loopback, link local, and other unsafe targets. | [HTTP and Resilience](http-and-resilience.md#ssrfguard) |
| `StableSecretProtection` | Builds the provider and protector with launch-independent keys. | [Security and Secrets](security-and-secrets.md#stablesecretprotection) |
| `StatusPage` | Renders the themed standalone status card, or serves its screens in the web client shell. | [Pages and Templates](pages-and-templates.md#statuspage) |
| `StatusPageScreen` | A screen of the web client status page. | [Pages and Templates](pages-and-templates.md#statuspagescreen) |
| `StolonWorker` | The base of a background loop that runs on a timer or when woken. | [Plugin and Tasks](plugin-and-tasks.md#stolonworker) |
| `StreamLimits` | Reads a stream into memory with a size limit. | [Streams and Throttling](streams-and-throttling.md#streamlimits) |
| `StreamUtilities` | Copies a stream, alone or under a shared speed limit. | [Streams and Throttling](streams-and-throttling.md#streamutilities) |
| `StringNormalizationUtility` | Puts a list of strings in a canonical form. | [Text and Formatting](text-and-formatting.md#stringnormalizationutility) |
| `StringUtilities` | Escapes text for a JavaScript string literal. | [Text and Formatting](text-and-formatting.md#stringutilities) |
| `TaskTriggers` | Builds default trigger entries for a scheduled task. | [Plugin and Tasks](plugin-and-tasks.md#tasktriggers) |
| `TemplateLoader` | Loads and fills embedded HTML templates. | [Pages and Templates](pages-and-templates.md#templateloader) |
| `TextCase` | Title case and sentence case for English text, keeping the casing list's words. | [Translations](translations.md#textcase) |
| `ThrottledReadStream` | A read through stream held to the rate of a `SpeedBucket`. | [Streams and Throttling](streams-and-throttling.md#throttledreadstream) |
| `UrlUtilities` | Reads text as an absolute http or https URL. | [Security and Secrets](security-and-secrets.md#urlutilities) |
| `UtcTime` | Formats and parses stored times as UTC. | [Text and Formatting](text-and-formatting.md#utctime) |
| `WebClientApp` | The manifest and service worker that install a web client shell page as an app. | [Pages and Templates](pages-and-templates.md#webclientapp) |
| `WebClientAppIcon` | One icon of a web app manifest. | [Pages and Templates](pages-and-templates.md#webclientappicon) |
| `WebClientContentStyle` | The web client's look for author content in a frame. | [Pages and Templates](pages-and-templates.md#webclientcontentstyle) |
| `WebClientCheck` | Warns at startup about classes the web client lacks, and about a changed web client. | [Pages and Templates](pages-and-templates.md#webclientcheck) |
| `WebClientDetailsTemplate` | The web client's details page template, with Stolon's copy when the web client has none. | [Pages and Templates](pages-and-templates.md#webclientdetailstemplate) |
| `WebClientJson` | JSON options that read what the web client posts, as Jellyfin does. | [Data and Storage](data-and-storage.md#webclientjson) |
| `WebPushEncryption` | Encrypts a web push as RFC 8291 sets out. | [Notifications](notifications.md#webpushencryption) |
| `WebPushKeys` | The VAPID key pair that signs every web push. | [Notifications](notifications.md#webpushkeys) |
| `WebPushStoredKeys` | The VAPID keys and contact as a plugin stores them. | [Notifications](notifications.md#webpushstoredkeys) |
| `WebPushSubscription` | One browser signed up for a user's web push. | [Notifications](notifications.md#webpushsubscription) |
| `WebPushWorker` | The service worker script that shows a web push. | [Notifications](notifications.md#webpushworker) |

## Pages

| Page | Covers |
| :--- | :--- |
| [Plugin and Tasks](plugin-and-tasks.md) | The plugin base, scheduled tasks, background workers, bounded parallel work, programs, and DI registration. |
| [HTTP and Resilience](http-and-resilience.md) | Outbound HTTP, the SSRF guard, retries, the circuit breaker, backoff, rate limits, and shared requests. |
| [Security and Secrets](security-and-secrets.md) | Secrets at rest, constant time comparison, URL checks, and IP addresses. |
| [Files and Paths](files-and-paths.md) | File names, atomic and owner only writes, folder probes, free space, and folder containment. |
| [Streams and Throttling](streams-and-throttling.md) | Speed limits, shared rates, meters, and size caps. |
| [Text and Formatting](text-and-formatting.md) | Log and JavaScript escaping, titles, string lists, and hashes. |
| [Data and Storage](data-and-storage.md) | SQLite connections and versioning, an expiring map, JSON state and secret files, per run lookups, web client JSON, and paged results. |
| [Pages and Templates](pages-and-templates.md) | Standalone status pages, templates, favicons, and the standalone page script. |
| [Activity Log](activity-log.md) | Single and summed entries in Jellyfin's activity log. |
| [Translations](translations.md) | The plugin's strings in each language, for C# text and for its pages. |
| [Notifications](notifications.md) | Discord, webhooks, Jellyfin messages, and web push from one message. |

## Wiring Checklist

1. Reference the package, and reference `Jellyfin.Controller` and `Jellyfin.Model` too.
2. Derive the plugin class from `PluginBase`, and yield `GetSharedPages("<prefix>")` from `GetPages`.
3. Choose one stable plugin name for secrets, use the assembly name, and never change it.
4. In the service registrator, call `AddPluginSecretProtector(name)` and `AddActivityLogger()` as needed. See [ServiceCollectionExtensions](plugin-and-tasks.md#servicecollectionextensions).
5. Derive tasks from `PluginScheduledTask`, and background loops from `StolonWorker`. Reference `Microsoft.CodeAnalysis.BannedApiAnalyzers` with `PrivateAssets="all"`, so a blocking call fails the build.
6. Own the dispose of any `ActivitySummary` you create, so waiting events are written on shutdown.
7. For standalone pages, serve `StatusPage.Render` output with `PublicPage.ApplyHardeningHeaders` and a sibling `favicon.ico` route. For a user page, declare a `HostedPage` and serve it from a controller action.
8. For translations, add `Localization/en-us.json` and the `JellyfinString` items, and an endpoint that returns `StolonTranslations.Serve`. See [Translations](../../Translations.md).
9. For notifications, call `AddBaseNotifier()` and register the plugin's stores. See [Notifications](../../Notifications.md).
