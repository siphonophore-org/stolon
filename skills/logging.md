# Logging

How Stolon's activity log helpers behave, and how Stolon's own server log lines read. Every Siphonophore plugin follows the same rules for its own entries and lines, in its own logging.md.

The activity log is for the admin. It says what happened, to whom, in one short line. The server log is for diagnosis. It says enough to find a fault, and stays quiet on a normal day.

## Activity Log

Stolon writes no activity entry of its own. Every entry is a plugin's, written through three helpers, so entries from every plugin read the same. A change to one of them reaches every plugin's entries.

| Helper | What it does |
| :--- | :--- |
| `ActivityLogger` | Writes one entry. `Log` returns at once, and `LogAndWaitAsync` completes once the entry is stored or the write failed. Neither throws. It cuts the name and the overview to `MaxTextLength`, 512 characters. A plugin registers it with `services.AddActivityLogger()`. |
| `ActivitySummary` | Sums events into one entry per `ActivityOutcome`, written once the events go quiet, so a busy run leaves one entry. |
| `ActivityText` | The shared wording. `Sentence` writes an overview with no full stop, and `CountedList` lists names with their counts. |

Every name and overview comes from a key, in the server's language from `StolonTranslations.ServerLanguage(config)`, per [translations.md](translations.md).

### When to Write One

* A person did something an admin would want to see, such as a request approved or a user disabled.
* The plugin changed something on its own, such as sessions logged out or items synced.
* Something failed that the admin has to fix, such as a server that cannot be reached.
* Never for a run that changed nothing, a page load, or a setting read.
* Never one entry per item in a busy run. Sum them with `ActivitySummary`.
* A Stolon helper never writes an entry on a plugin's behalf. The plugin decides what is worth an entry.

### The Name

The name says what kind of thing happened. It is generic, so the same event always has the same name.

* Write it as a noun and a past tense verb, in sentence case, such as "Issue reported" or "Items synced".
* Put no person, title, server, or count in it. Those go in the overview.
* Use the plural form when the entry covers more than one, such as "Item synced" and "Items synced".
* Build an `ActivityOutcome` with its keyed constructor, which takes `nameOne` for a count of 1 and `nameMany` for any other count. It fills a `{0}` in the name with the count, so leave `{0}` out of a name's text.
* `ActivityText.SummaryName` and the English only `ActivityOutcome` constructor write a title case name with a count, such as "12 Items Synced". A new outcome never uses them.

### The Overview

The overview says what the event was. It is one short sentence with every detail the admin needs, and nothing else.

* Name who did it, what it was done to, and where, such as the user, the title, and the client or server.
* Say each fact once. Nothing in the name is repeated, and no fact appears twice.
* Leave out notes, comments, and other free text a person typed. They are bloat, and the plugin's own page shows them.
* Leave out a count in brackets when it is 1, such as "Jellyfin Web" rather than "Jellyfin Web (1)". `ActivityText.CountedList` writes a count after every name, `(1)` included, so an overview that can list a name counted once does not use it.
* End with no full stop, as Jellyfin's own entries do. `ActivityText.Sentence` does this, and `ActivitySummary` runs every overview through it. `ActivityLogger` writes the overview as given, so a plugin that calls `Log` passes it through `Sentence`.
* Pass the user's id as `userId` to `Log` or `LogAndWaitAsync` when the entry is about one user. `ActivitySummary` writes with no user, since a summary covers many.

### Examples

| Name | Overview |
| :--- | :--- |
| Issue reported | Johnny reported a video issue on Toy Story (1995) |
| Session logged out | Logged out Johnny's stale session on Jellyfin Web |
| Items synced | Synced 12 items from source-a (9) and source-b (3) |
| Records added | Added 3 records to Requests |

These break the rules.

| Name | Overview | What is wrong |
| :--- | :--- | :--- |
| 12 Items Synced | 12 items were synced from source-a (9), source-b (2), source-c (1). | The name holds a count and uses title case, the count appears twice, a name counted once has "(1)", and the overview ends with a full stop. |
| Issue reported by Johnny | Johnny reported an issue with Toy Story (1995) (Video), noting: TEST | The name holds the user, the user appears twice, and the note is bloat. |

### Severity

The severity is the `severity` argument of `Log` and `LogAndWaitAsync`, and of each `ActivityOutcome`. It is Information by default.

| Severity | Use it when |
| :--- | :--- |
| Error | Something failed and stays failed until the admin acts. |
| Warning | Something failed or was skipped, and the plugin will retry or carry on. |
| Information | Anything else. |

### How the Helpers Behave

* A helper never throws from a write, since an entry must never break the flow it documents. `ActivityLogger` catches a failed write and logs it at Debug with the entry's type.
* A helper that writes from a timer, as `ActivitySummary` does, catches its own failure and logs it once, so it never ends Jellyfin's process.
* Each outcome is a dictionary key in `ActivitySummary`, so a plugin builds it once and keeps it.
* New wording a helper adds is a key in `strings/en-us.json`, never English alone, per [translations.md](translations.md).

## Server Log

Stolon's helpers log through `ILogger`. Some take an `ILogger<T>` of their own, such as `ActivityLogger`, `StolonNotifier`, and `NotifyHeldWatcher`. Others log to the `ILogger` the plugin passes in, such as `RetryPolicy`, `CircuitBreaker`, `DatabaseSchema`, `SecretProtector`, and `WebClientCheck`. Jellyfin shows Information and above by default, so the level decides what the admin sees in every plugin.

The translations task in `tasks/` runs in MSBuild, not in Jellyfin. It reports through MSBuild's own log as `STOL` errors and warnings, per [translations.md](translations.md), and none of the rules below apply to it.

### Levels

| Level | Use it when | Example |
| :--- | :--- | :--- |
| Error | An operation failed and was not recovered. A feature is broken until someone acts. | Could not read the key ring at {Path}, so stored secrets stay locked |
| Warning | Something went wrong and the helper handled it, by retrying, skipping, or falling back. It is worth a look if it repeats. | The web client has no details page template, so the {Page} uses Stolon's copy |
| Information | A rare milestone the admin would want in the log. Never per item, per call, or per loop pass. | Circuit breaker for {Service} manually reset |
| Debug | Anything that helps diagnose a fault, such as each item, each decision, each call, a timing, or an expected condition. | Checked {Count} classes of the {Page} against the web client |
| Trace | Raw payloads and step by step detail. Rarely needed. | Response from {Url}: {Body} |

* A normal day leaves a handful of Information lines across every plugin. A helper that every plugin calls for each item logs Debug at most.
* A failure is logged once, where it is handled. Never log and rethrow, and never log the same failure at two layers.
* A retry logs Debug on each attempt and one Warning or Error when it gives up.
* An expected condition, such as no web client to check against, is Debug, not Warning.
* Cancellation is not an error. Log it at Debug, or not at all, as `WebClientCheck` and `NotifyHeldWatcher` do.

### Who Logs It

* A helper never logs on behalf of a plugin what the plugin will log itself. A helper that returns its failure, such as `StolonHttp.SendAsync` with its status and body, logs nothing, and the plugin logs it where it handles it.
* A helper that throws logs nothing first. The plugin that catches the exception logs it.
* A helper that swallows a failure logs it once, since nothing else sees it. `ActivityLogger` and a background send in `StolonNotifier` do this.
* A failure that can repeat on every call logs once per run of failures, not once per call.

### Messages

* Use a static template with named placeholders in PascalCase, such as `"Could not send to {Destination}"`. Never build the message with interpolation.
* Write a short sentence in sentence case with no full stop.
* Name the thing it is about, such as the item, user, server, page, or path, so a reader can find it.
* Pass the exception as the first argument. Never put `ex.Message` in the template.
* Never log a secret, an API key, a token, or a password. Pass text from a request, a remote service, a file, or a user through `FormatUtilities.SanitizeForLog` before logging it.
* Server log lines stay in English and never go through `StolonTranslations`. Only text a person reads on a page or in the activity log is translated.
* A log line in a hot loop costs even when its level is off. See [profiling.md](profiling.md#logging).

## Checklist

* [ ] Every activity name is generic, in sentence case, with no person, title, or count, and comes from a key for one and a key for many.
* [ ] Every activity overview names who, what, and where, once each, with no note, no "(1)", and no full stop.
* [ ] Bursts go through `ActivitySummary`, not one entry each.
* [ ] No helper throws from an activity write, and none writes an entry on its own.
* [ ] Each server log line has the level the table above gives it.
* [ ] Information lines are rare. Per item and per call lines are Debug.
* [ ] Each failure is logged once, where it is handled, with its exception first, and no secret.
* [ ] No helper logs what the plugin will log itself.
