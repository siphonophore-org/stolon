# Data and Storage

Versioned SQLite files, one value in a JSON file, and paged results for list endpoints.

Use `JsonFileStore` for small runtime state, `DatabaseSchema` for data with many rows, and `PagedResult` to return either one to a page.

## DatabaseSchema

Versions a SQLite database that a plugin owns. The version lives in `PRAGMA user_version`. A small `SchemaInfo` table records the oldest version that can still read the file, the minimum reader. A build that only adds tables, columns, or indexes leaves the minimum alone, so going back to an older build keeps the database. Raise the minimum only when a migration changes or removes something older builds rely on.

The class takes a `DbConnection`, so the plugin chooses the SQLite package.

```csharp
var action = DatabaseSchema.Open(
    connection,
    SchemaVersion,
    MinReaderSchemaVersion,
    create: _ => CreateSchema(),
    migrate: (_, fromVersion) =>
    {
        MigrateSchema(fromVersion);
        return true;
    });

if (action is SchemaAction.TooNew or SchemaAction.MigrationFailed)
{
    connection.Close();
    connection.Dispose();
    DatabaseSchema.SetAside(dbPath, action == SchemaAction.TooNew ? "newer" : "failed", 3, logger);
    // Open a new connection and call DatabaseSchema.Open again.
}
```

**Gotchas**

* The SQL is SQLite specific, since it uses `PRAGMA` and `sqlite_master`.
* "Empty" means `user_version` is 0, not that the file has no tables. A database that was never stamped is passed to `create`, so make `create` safe to run on existing tables with `CREATE TABLE IF NOT EXISTS` when you adopt such files.
* `Open` reads the minimum reader only when the stored version is above the current one.
* `transactional: true` runs the create or migrate step and the stamp in one transaction, and rolls back a throwing step or a migration that returns false. Pass it only when `create` and `migrate` open no transaction of their own and run nothing SQLite refuses inside a transaction, such as `VACUUM` or a `journal_mode` change. The connection must not already be in a transaction.
* `SetAside` moves the file and its `-wal` and `-shm` files to `<path>.<reason>-<yyyyMMdd-HHmmss UTC>` and keeps only the newest `keep` backups for that reason. Close every connection first.
* A second backup with the same reason in one second gets a counter, such as `-001`, after the time.
* `SetAside` with `keep` of 0 deletes every backup including the one it just made, and still returns that path.
* A failed move leaves the file and its journals in place and returns null. Check for that before you open a new database at the same path, or let `SqliteConnections.OpenOrReplace` do it.

## SchemaAction

What opening a plugin's database did, or what the caller must do next. `DatabaseSchema.Open` and `Decide` return it.

```csharp
if (action is SchemaAction.TooNew or SchemaAction.MigrationFailed)
{
    // Close the connection, set the file aside, and open a fresh database.
}
```

**Gotchas**

* `Created`, `Migrated`, and `Current` need nothing from the caller.
* `UsedNewer` means a newer build wrote the file and says this build can still read it. The file is used as is and its version is left alone.
* `TooNew` and `MigrationFailed` both mean the caller must close the connection, call `DatabaseSchema.SetAside`, and open a fresh database.
* `Decide` never returns `MigrationFailed`. Only `Open` does.

## JsonFileStore

A thread-safe JSON file for one value, for runtime state a plugin keeps beside its configuration, such as usage counters, lockouts, cursors, and caches. A missing or damaged file yields a fresh value, and a save is atomic and durable.

Do not use it for data with many rows or for several writer processes. Use a database for that.

`T` must be a class with a public parameterless constructor that round trips through `System.Text.Json` defaults. `Dictionary<Guid, X>` works.

```csharp
private readonly JsonFileStore<TimerFile> _store;

_store = new JsonFileStore<TimerFile>(Path.Combine(appPaths.DataPath, "myplugin", "timers.json"), logger);

var timers = _store.Load();
_store.Update(f => f.Items.Add(newTimer));
var changed = _store.UpdateIf(f => f.Items.RemoveAll(t => t.Expired) > 0);
```

**Gotchas**

* The lock is per instance. Two instances on one path do not share it, though each swap is still whole-file atomic. Use one instance per file.
* `Load` is forgiving. A missing, empty, or `null` file, and an unreadable or invalid one, gives a new `T`, with a warning when a logger was given.
* `TryLoad` gives the same value and returns false when the file holds something it could not read. Use it when a first run and a damaged file must not look alike.
* Before a save replaces a file it could not read, it moves that file to `<path>.unreadable-<UTC time>` and keeps the newest three. When the move fails, the save throws and writes nothing.
* `Update` on a file that could not be opened, such as one another program holds, throws an `IOException` and changes nothing. `UpdateIf` does the same once there is a change to save.
* `Save` lets I/O errors propagate.

## ProtectedJsonFileStore

A `JsonFileStore` for secrets. The whole JSON is encrypted with a `SecretProtector`, and the file is private to the account the server runs as on every OS.

Use it to keep secrets out of the configuration file, such as passwords, private keys, and addresses with tokens in them, while the configuration keeps the rest.

```csharp
private readonly ProtectedJsonFileStore<MySecrets> _secretsFile = new(Path.Join(paths.PluginConfigurationsPath, "MyPlugin.Secrets.json"), secrets, logger);

_secretsFile.Update(s => s.SmtpPassword = incoming.Smtp.Password);
var password = _secretsFile.Load().SmtpPassword;
```

**Gotchas**

* A file of plain JSON reads too, so the store can take over a file written before it. The next save encrypts it.
* Without a Data Protection provider the JSON is written in plain text, still owner only. Check `SecretProtector.IsAvailable` when that must not happen.
* A file that cannot be decrypted, such as after the key ring was lost, reads as a fresh value, and the next save moves it aside first. `TryLoad` returns false for it.
* The lock is per instance, as for `JsonFileStore`.

## PerRunLookup

Remembers what a lookup answered for each key until `Clear`, so a run that asks the same question for every item asks it once. Threads that ask at the same moment share one lookup.

```csharp
private readonly PerRunLookup<string, BaseItem?> _folders = new(StringComparer.OrdinalIgnoreCase);

var folder = _folders.Get(path, p => _library.FindByPath(p, true));
// When the run ends:
_folders.Clear();
```

**Gotchas**

* Nothing expires. Clear it when a run ends, or it grows with every key asked.
* A `null` answer is remembered. A lookup that throws is remembered too, and throws again for its key until `Clear`.

## WebClientJson

`WebClientJson.Options` read JSON the web client posts as Jellyfin reads a plugin configuration: Jellyfin's default JSON options, such as a Guid written without dashes, with property names matched in any case.

Use them in a controller that takes a configuration, or part of one, as the web client sends it.

```csharp
var config = await JsonSerializer.DeserializeAsync<MyConfiguration>(Request.Body, WebClientJson.Options, token).ConfigureAwait(false);
```

**Gotchas**

* The options are read only. Copy them with `new JsonSerializerOptions(WebClientJson.Options)` to add a converter.
* They come from `Jellyfin.Extensions`, which `Jellyfin.Model` brings.

## PagedResult

One page of results with the total count and the page metadata. It serializes in the shape `createPaginatedTable` reads, and the shape the `fetch` of `createDataTable` and `createFilteredList` may return.

```csharp
return Ok(new PagedResult<SyncItemDto>(
    items.Select(i => i.ToDto()).ToList(),
    totalCount,
    skip,
    take));
```

**Gotchas**

* `skip` and `take` are used as given. A negative `skip` can give a page below 1, so hold them to the endpoint's bounds first, with `PagedQuery.Clamp`.
* A `take` of zero or less means all, and uses `totalCount` as the page size.
* The constructor with only items and a total describes a full result that is not paged.

## PagedQuery

The paging and search values a list endpoint receives. Bind it from the request.

```csharp
[HttpGet("items")]
public ActionResult<PagedResult<ItemDto>> Items([FromQuery] PagedQuery query)
    => Ok(Filter(query.Search).ToPagedResult(query));
```

**Gotchas**

* `Take` defaults to 50, and `ToPagedResult` treats zero or less as 50.
* `Clamp(maxTake)` gives a copy with a `Skip` of at least 0 and a `Take` from 1 to `maxTake`, which is 200 by default. Call it before the values reach a database query.
* `Search` and `Filter` are carried but never applied by the package. The endpoint applies them before it pages.

## PagedResultExtensions

Adds `ToPagedResult` to a collection that is already filtered.

```csharp
var page = filtered.ToPagedResult(new PagedQuery { Skip = 20, Take = 10 });
```

**Gotchas**

* It takes `Skip` and `Take` from the collection and returns the full count as the total. A `List<T>` or an array qualifies.
* It does not apply `Search` or `Filter`.
* `maxTake` limits the page size. It is unlimited by default.

## ExpiringMap

A thread safe map that forgets each entry after a lifetime and never holds more than its capacity. Use it to remember things for a while, such as answers, links already used, or files the plugin just wrote.

```csharp
private readonly ExpiringMap<string, byte> _seen = new(capacity: 10_000, lifetime: TimeSpan.FromMinutes(5));

if (!_seen.TryAdd(nonce, 0))
{
    return Unauthorized();
}
```

**Gotchas**

* A full map drops the entry set longest ago. Reading an entry does not make it newer, and setting it does.
* `Snapshot` copies the entries, so a caller can sort or filter them while others write. Sorting a live `ConcurrentDictionary` can throw.
* The function passed to `Update`, and the one passed to `RemoveWhere`, runs under the map's lock. Keep it short, and never call the map from it.
* An entry with a shorter lifetime of its own is never returned once it expired, but may be counted by `Count` until the entries set before it expire.
* Values are not disposed when they are dropped.

## SqliteConnections

Opens a plugin's SQLite connections the same way each time, and replaces a database that cannot be used. The plugin brings the SQLite package and the connection string.

```csharp
SqliteConnection Open() => SqliteConnections.Open(new SqliteConnection(connectionString));

_connection = SqliteConnections.OpenOrReplace(
    dbPath,
    Open,
    c => DatabaseSchema.Open(c, SchemaVersion, MinReader, Create, Migrate),
    ex => ex is SqliteException { SqliteErrorCode: 11 or 26 },
    keep: 3,
    logger,
    release: () => SqliteConnection.ClearPool(new SqliteConnection(connectionString)));

using var reader = SqliteConnections.Open(new SqliteConnection(connectionString), readOnly: true);
```

**Gotchas**

* `Open` sets a busy timeout of 5 seconds. A writer also gets write ahead logging and `synchronous=NORMAL`, and a reader gets `query_only`.
* `OpenOrReplace` moves the database aside only for `SchemaAction.TooNew`, `SchemaAction.MigrationFailed`, or an exception `isDamaged` accepts. A locked or denied file is thrown and left alone.
* Pass `release` when a connection pool or another reader holds the file. Clear only the plugin's own pool, since `ClearAllPools` reaches every pool of the library.
* It throws an `IOException` when the bad database could not be moved, so a new one never lands on top of it.
